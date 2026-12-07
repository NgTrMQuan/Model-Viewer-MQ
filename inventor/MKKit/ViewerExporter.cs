using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Inventor;
using Path = System.IO.Path;
using File = System.IO.File;

namespace MKKit
{
    /// <summary>Xuat .obj (mm) + .json (iProperties) cho MK Model Viewer. Logic giong rule XuatChoViewer.iLogic.vb.</summary>
    public static class ViewerExporter
    {
        // Do min luoi (cm, don vi noi bo Inventor). Nho hon = min hon.
        public const double Tolerance = 0.01;
        static readonly CultureInfo CI = CultureInfo.InvariantCulture;

        public static void Run(Inventor.Application app)
        {
            Document doc = app.ActiveDocument;
            if (doc == null || (doc.DocumentType != DocumentTypeEnum.kAssemblyDocumentObject &&
                                doc.DocumentType != DocumentTypeEnum.kPartDocumentObject))
            { Dialog.Warn("Hãy mở một file .iam hoặc .ipt."); return; }
            if (string.IsNullOrEmpty(doc.FullFileName))
            { Dialog.Warn("Hãy lưu file trước khi xuất."); return; }

            _bodies = 0; _failed = 0; _lastError = ""; _bodyName.Clear();
            string baseName = Path.Combine(Path.GetDirectoryName(doc.FullFileName), Path.GetFileNameWithoutExtension(doc.FullFileName));
            var obj = new StringBuilder("# MK Model Viewer export - don vi mm\n");
            var parts = new Dictionary<string, Document>();
            int vOffset = 0;

            if (doc is AssemblyDocument asm)
            {
                var count = new Dictionary<string, int>();
                foreach (ComponentOccurrence occ in asm.ComponentDefinition.Occurrences.AllLeafOccurrences)
                {
                    if (occ.Suppressed || !occ.Visible) continue;
                    Document pdoc = (Document)occ.Definition.Document;
                    string code = Key(pdoc);   // khoa = ten file chi tiet (Part Number co the trung)
                    if (!parts.ContainsKey(code)) parts[code] = pdoc;
                    count[code] = count.TryGetValue(code, out int n) ? n + 1 : 1;
                    // Lay khoi goc trong file chi tiet roi tu bien doi theo vi tri lap (on dinh hon proxy)
                    if (!(occ.Definition is PartComponentDefinition pdef)) continue;
                    Matrix m = occ.Transformation;
                    foreach (SurfaceBody body in pdef.SurfaceBodies)
                        vOffset = WriteBody(obj, body, code + ":" + count[code], vOffset, m);
                }
            }
            else if (doc is PartDocument prt)
            {
                // Chi tiet nhieu khoi: moi khoi la mot muc rieng
                string file = Key(doc);
                int i = 0;
                foreach (SurfaceBody body in prt.ComponentDefinition.SurfaceBodies)
                {
                    // Xuat ca khoi dang an de du so khoi nhu muc Solid Bodies
                    i++;
                    string bname = string.IsNullOrWhiteSpace(body.Name) ? "Body" + i : body.Name;
                    string code = file + "/" + bname.Replace(' ', '_');
                    parts[code] = doc;
                    _bodyName[code] = bname;
                    vOffset = WriteBody(obj, body, code + ":1", vOffset);
                }
            }

            if (_bodies == 0)
            {
                Dialog.Warn("Không xuất được hình học nào (" + _failed + " khối lỗi).\n" + _lastError +
                    "\n\nChi tiết: %TEMP%\\MKKit.log");
                return;
            }
            var enc = new UTF8Encoding(false);
            File.WriteAllText(baseName + ".obj", obj.ToString(), enc);
            File.WriteAllText(baseName + ".json", BuildJson(doc, parts), enc);
            string drawMsg = ExportPackage(app, doc, parts, baseName);

            if (Dialog.YesNo($"Đã xuất {parts.Count} chi tiết, {_bodies} khối" + (_failed > 0 ? $" ({_failed} khối lỗi)" : "") + $":\n{baseName}.obj\n{baseName}.json\n{drawMsg}\n\nMở thư mục chứa file?"))
                System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + baseName + "_MKViewer.zip\"");
        }

        // Goi CalculateFacets qua IDispatch voi mang khoi tao san, truyen ByRef (giong VB/iLogic).
        // Goi truc tiep tu C# .NET 8 voi tham so 'out' bi DISP_E_TYPEMISMATCH.
        static void Facets(SurfaceBody body, double tol, out int vc, out int fc, out double[] coords, out int[] idx)
        {
            object[] args = { tol, 0, 0, new double[] { }, new double[] { }, new int[] { } };
            var mod = new System.Reflection.ParameterModifier(6);
            for (int i = 1; i < 6; i++) mod[i] = true;
            body.GetType().InvokeMember("CalculateFacets", System.Reflection.BindingFlags.InvokeMethod,
                null, body, args, new[] { mod }, null, null);
            vc = Convert.ToInt32(args[1]);
            fc = Convert.ToInt32(args[2]);
            coords = ToDoubles(args[3]);
            idx = ToInts(args[5]);
        }

        static double[] ToDoubles(object o)
        {
            if (o is double[] d) return d;
            var a = (Array)o; var r = new double[a.Length]; int k = 0;
            foreach (var v in a) r[k++] = Convert.ToDouble(v);
            return r;
        }

        static int[] ToInts(object o)
        {
            if (o is int[] d) return d;
            var a = (Array)o; var r = new int[a.Length]; int k = 0;
            foreach (var v in a) r[k++] = Convert.ToInt32(v);
            return r;
        }

        // ---------- Ban ve: tim .idw/.dwg cua tung chi tiet (ca trong thu muc Pack and Go), xuat PDF ----------
        const string PdfAddinId = "{0AC6FD96-2F4D-42CE-8BE0-8AEA580399E4}";

        static string FindDrawing(string name, IEnumerable<string> dirs, string rootDir)
        {
            foreach (var dir in dirs.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
                foreach (var ext in new[] { ".idw", ".dwg" })
                {
                    string f = Path.Combine(dir, name + ext);
                    if (File.Exists(f)) return f;
                }
            // Pack and Go: ban ve co the nam o thu muc con
            try
            {
                foreach (var ext in new[] { ".idw", ".dwg" })
                {
                    var f = Directory.EnumerateFiles(rootDir, name + ext, SearchOption.AllDirectories).FirstOrDefault();
                    if (f != null) return f;
                }
            }
            catch { }
            return null;
        }

        static bool DrawingToPdf(Inventor.Application app, string src, string pdf)
        {
            Document drw = null; bool opened = false;
            try
            {
                foreach (Document d in app.Documents)
                    if (string.Equals(d.FullFileName, src, StringComparison.OrdinalIgnoreCase)) { drw = d; break; }
                if (drw == null) { drw = app.Documents.Open(src, false); opened = true; }
                if (drw.DocumentType != DocumentTypeEnum.kDrawingDocumentObject) return false;
                var addin = (TranslatorAddIn)app.ApplicationAddIns.get_ItemById(PdfAddinId);
                if (!addin.Activated) addin.Activate();
                var ctx = app.TransientObjects.CreateTranslationContext();
                ctx.Type = IOMechanismEnum.kFileBrowseIOMechanism;
                var opts = app.TransientObjects.CreateNameValueMap();
                if (addin.get_HasSaveCopyAsOptions(drw, ctx, opts))
                {
                    try { opts.set_Value("All_Color_AS_Black", 1); } catch { }
                    try { opts.set_Value("Sheet_Range", PrintRangeEnum.kPrintAllSheets); } catch { }
                }
                var data = app.TransientObjects.CreateDataMedium();
                data.FileName = pdf;
                addin.SaveCopyAs(drw, ctx, opts, data);
                return File.Exists(pdf);
            }
            catch (Exception ex)
            {
                StandardAddInServer.Log("DrawingToPdf " + src + ": " + ex);
                return false;
            }
            finally { if (opened && drw != null) try { drw.Close(true); } catch { } }
        }

        /// Xuat ban ve cua ca cum + tung chi tiet, dong goi .obj + .json + PDF vao <Ten>_MKViewer.zip
        static string ExportPackage(Inventor.Application app, Document root, Dictionary<string, Document> parts, string baseName)
        {
            string rootDir = Path.GetDirectoryName(root.FullFileName);
            string tmp = Path.Combine(Path.GetTempPath(), "MKKit_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            var targets = new List<(string key, Document d)> { (Key(root), root) };
            foreach (var kv in parts)
            {
                string k = kv.Key.Split('/')[0];
                if (!targets.Any(t => t.key.Equals(k, StringComparison.OrdinalIgnoreCase))) targets.Add((k, kv.Value));
            }
            int found = 0, ok = 0;
            foreach (var (key, d) in targets)
            {
                string name = Path.GetFileNameWithoutExtension(d.FullFileName);
                string src = FindDrawing(name, new[] { Path.GetDirectoryName(d.FullFileName), rootDir }, rootDir);
                if (src == null) continue;
                found++;
                if (DrawingToPdf(app, src, Path.Combine(tmp, key + "_banve.pdf"))) ok++;
            }
            string zip = baseName + "_MKViewer.zip";
            try
            {
                if (File.Exists(zip)) File.Delete(zip);
                using (var z = System.IO.Compression.ZipFile.Open(zip, System.IO.Compression.ZipArchiveMode.Create))
                {
                    z.CreateEntryFromFile(baseName + ".obj", Path.GetFileName(baseName) + ".obj");
                    z.CreateEntryFromFile(baseName + ".json", Path.GetFileName(baseName) + ".json");
                    foreach (var f in Directory.GetFiles(tmp, "*.pdf")) z.CreateEntryFromFile(f, Path.GetFileName(f));
                }
            }
            catch (Exception ex) { StandardAddInServer.Log("Zip: " + ex); return "(Đóng gói zip lỗi: " + ex.Message + ")"; }
            finally { try { Directory.Delete(tmp, true); } catch { } }
            return $"Gói cho web: {zip}\nBản vẽ: {ok}/{targets.Count} (tìm thấy {found} file .idw/.dwg)";
        }

        static int _bodies, _failed;
        static string _lastError = "";

        static int WriteBody(StringBuilder sb, SurfaceBody body, string name, int vOffset, Matrix m = null)
        {
            int vc, fc;
            double[] coords;
            int[] idx;
            try { Facets(body, Tolerance, out vc, out fc, out coords, out idx); }
            catch (Exception ex)
            {
                _failed++; _lastError = name + ": " + ex.Message;
                StandardAddInServer.Log("CalculateFacets " + name + ": " + ex);
                return vOffset;
            }
            if (vc == 0) return vOffset;
            _bodies++;
            if (m != null)
            {
                // Bien doi toa do tu he chi tiet sang he lap rap: p' = M * p
                double[] c = new double[16];
                for (int r = 0; r < 4; r++) for (int k = 0; k < 4; k++) c[r * 4 + k] = m.get_Cell(r + 1, k + 1);
                for (int i = 0; i < vc; i++)
                {
                    double x = coords[i * 3], y = coords[i * 3 + 1], z = coords[i * 3 + 2];
                    coords[i * 3]     = c[0] * x + c[1] * y + c[2] * z + c[3];
                    coords[i * 3 + 1] = c[4] * x + c[5] * y + c[6] * z + c[7];
                    coords[i * 3 + 2] = c[8] * x + c[9] * y + c[10] * z + c[11];
                }
            }
            sb.Append("o ").Append(name.Replace(' ', '_')).Append('\n');
            for (int i = 0; i < vc; i++)   // cm -> mm
                sb.Append("v ").Append((coords[i * 3] * 10).ToString("0.####", CI)).Append(' ')
                  .Append((coords[i * 3 + 1] * 10).ToString("0.####", CI)).Append(' ')
                  .Append((coords[i * 3 + 2] * 10).ToString("0.####", CI)).Append('\n');
            for (int i = 0; i < fc; i++)   // chi so dinh bat dau tu 1
                sb.Append("f ").Append(idx[i * 3] + vOffset).Append(' ')
                  .Append(idx[i * 3 + 1] + vOffset).Append(' ')
                  .Append(idx[i * 3 + 2] + vOffset).Append('\n');
            return vOffset + vc;
        }

        static string Prop(Document d, string set, string name)
        {
            try { return Convert.ToString(d.PropertySets[set][name].Value, CI)?.Trim() ?? ""; }
            catch { return ""; }
        }

        static readonly Dictionary<string, string> _bodyName = new Dictionary<string, string>();

        static string Key(Document d) => Path.GetFileNameWithoutExtension(d.FullFileName).Replace(' ', '_');

        static string PartNo(Document d)
        {
            string p = Prop(d, "Design Tracking Properties", "Part Number");
            if (p == "") p = Path.GetFileNameWithoutExtension(d.FullFileName);
            return p.Replace(' ', '_');
        }

        static string Mass(Document d)
        {
            try
            {
                double m = d is PartDocument p ? p.ComponentDefinition.MassProperties.Mass
                         : ((AssemblyDocument)d).ComponentDefinition.MassProperties.Mass;
                return m.ToString("0.###", CI) + " kg";
            }
            catch { return ""; }
        }

        static string Material(Document d)
        {
            try { if (d is PartDocument p) return p.ActiveMaterial.DisplayName; } catch { }
            return Prop(d, "Design Tracking Properties", "Material");
        }

        static string J(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"")
            .Replace("\r", "").Replace("\n", "\\n").Replace("\t", " ") + "\"";

        static string BuildJson(Document root, Dictionary<string, Document> parts)
        {
            var sb = new StringBuilder();
            sb.Append("{\"assembly\":{\"code\":").Append(J(PartNo(root))).Append(",\"file\":").Append(J(Key(root)))
              .Append(",\"name\":").Append(J(Prop(root, "Design Tracking Properties", "Description")))
              .Append(",\"designer\":").Append(J(Prop(root, "Design Tracking Properties", "Designer")))
              .Append(",\"date\":").Append(J(DateTime.Now.ToString("yyyy-MM-dd"))).Append("},\"parts\":[");
            sb.Append(string.Join(",", parts.Select(kv =>
            {
                Document d = kv.Value;
                var tol = new List<string>();
                string surf = "";
                try
                {
                    foreach (Property p in d.PropertySets["Inventor User Defined Properties"])
                    {
                        string n = p.Name, v = Convert.ToString(p.Value, CI) ?? "", ln = n.ToLowerInvariant();
                        if (ln.Contains("nhám") || ln.Contains("nham") || ln.Contains("roughness")) surf = v;
                        else if (ln.Contains("dung sai") || ln.Contains("tolerance") || ln.Contains("lắp ghép") || ln.Contains("lap ghep") || ln.Contains("gd&t"))
                            tol.Add("[" + J(n) + "," + J(v) + "," + J("") + "]");
                    }
                }
                catch { }
                string nm = Prop(d, "Design Tracking Properties", "Description");
                if (nm == "") nm = Prop(d, "Summary Information", "Title");
                if (nm == "") nm = Path.GetFileNameWithoutExtension(d.FullFileName);
                if (_bodyName.TryGetValue(kv.Key, out var bn)) nm = bn + " (" + nm + ")";
                return "{\"code\":" + J(kv.Key) + ",\"partNumber\":" + J(Prop(d, "Design Tracking Properties", "Part Number")) + ",\"name\":" + J(nm) + ",\"material\":" + J(Material(d)) +
                       ",\"mass\":" + J(Mass(d)) + ",\"designer\":" + J(Prop(d, "Design Tracking Properties", "Designer")) +
                       ",\"checker\":" + J(Prop(d, "Design Tracking Properties", "Checked By")) +
                       ",\"rev\":" + J(Prop(d, "Summary Information", "Revision Number")) +
                       ",\"surf\":" + J(surf) + ",\"note\":" + J(Prop(d, "Summary Information", "Comments")) +
                       ",\"file\":" + J(Path.GetFileName(d.FullFileName)) + ",\"tol\":[" + string.Join(",", tol) + "]}";
            })));
            sb.Append("]}");
            return sb.ToString();
        }
    }
}
