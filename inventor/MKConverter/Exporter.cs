// MK Converter — phân giải mô hình Inventor theo từng mặt (mịn, có pháp tuyến) và đóng gói cho MK Model Viewer
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using Inventor;
using Path = System.IO.Path;
using File = System.IO.File;

namespace MKConverter
{
    public class ExportResult { public string Zip; public string Name; public int Parts; public int Bodies; public int Failed; public long Triangles; public int Drawings; }

    public static class Exporter
    {
        static readonly CultureInfo CI = CultureInfo.InvariantCulture;
        public static Action<string> Log = Console.WriteLine;

        // Dung sai (mm): mặt phẳng dùng TolPlane; mặt cong dùng 0.3% bán kính, kẹp trong [TolMin, TolPlane]
        public static double TolPlane = 0.05, TolMin = 0.001, CurveRatio = 0.0006, TolCurveMax = 0.02;

        public static ExportResult Export(Inventor.Application app, Document doc, string outDir)
        {
            var r = new ExportResult();
            var obj = new StringBuilder("# MK Converter - don vi mm\n");
            var parts = new Dictionary<string, Document>();
            var bodyName = new Dictionary<string, string>();
            var cyl = new Dictionary<string, Dictionary<double, int>>();   // part -> Ø(mm) -> số mặt
            int vOff = 0;

            if (doc is AssemblyDocument asm)
            {
                var count = new Dictionary<string, int>();
                foreach (ComponentOccurrence occ in asm.ComponentDefinition.Occurrences.AllLeafOccurrences)
                {
                    try
                    {
                        if (occ.Suppressed || !occ.Visible) continue;
                        if (!(occ.Definition is PartComponentDefinition pdef)) continue;
                        Document pdoc = (Document)occ.Definition.Document;
                        string code = Key(pdoc);
                        bool first = !parts.ContainsKey(code);
                        if (first) parts[code] = pdoc;
                        count[code] = count.TryGetValue(code, out int n) ? n + 1 : 1;
                        double[] m = Mat(occ.Transformation);
                        foreach (SurfaceBody b in pdef.SurfaceBodies)
                            vOff = WriteBody(obj, b, code + ":" + count[code], vOff, m, r, first ? Cyl(cyl, code) : null);
                    }
                    catch (Exception e) { r.Failed++; Log("   ! " + occ.Name + ": " + e.Message); }
                }
            }
            else if (doc is PartDocument prt)
            {
                string file = Key(doc); int i = 0;
                foreach (SurfaceBody b in prt.ComponentDefinition.SurfaceBodies)
                {
                    i++;
                    string bn = string.IsNullOrWhiteSpace(b.Name) ? "Body" + i : b.Name;
                    string code = file + "/" + bn.Replace(' ', '_');
                    parts[code] = doc; bodyName[code] = bn;
                    vOff = WriteBody(obj, b, code + ":1", vOff, null, r, Cyl(cyl, code));
                }
            }
            else throw new Exception("Chỉ hỗ trợ .iam và .ipt");
            if (r.Bodies == 0) throw new Exception("Không phân giải được khối nào (" + r.Failed + " lỗi).");

            string baseName = Key(doc);
            string tmp = Path.Combine(Path.GetTempPath(), "MKConv_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            var enc = new UTF8Encoding(false);
            File.WriteAllText(Path.Combine(tmp, baseName + ".obj"), obj.ToString(), enc);
            File.WriteAllText(Path.Combine(tmp, baseName + ".json"), BuildJson(doc, parts, bodyName, cyl), enc);

            // bản vẽ .idw/.dwg -> PDF
            string rootDir = Path.GetDirectoryName(doc.FullFileName);
            var targets = new List<(string key, Document d)> { (Key(doc), doc) };
            foreach (var kv in parts) { string k = kv.Key.Split('/')[0]; if (!targets.Any(t => t.key.Equals(k, StringComparison.OrdinalIgnoreCase))) targets.Add((k, kv.Value)); }
            foreach (var (key, d) in targets)
            {
                string src = FindDrawing(Path.GetFileNameWithoutExtension(d.FullFileName), new[] { Path.GetDirectoryName(d.FullFileName), rootDir }, rootDir);
                if (src != null && DrawingToPdf(app, src, Path.Combine(tmp, key + "_banve.pdf"))) r.Drawings++;
            }

            Directory.CreateDirectory(outDir);
            r.Zip = Path.Combine(outDir, baseName + "_MKViewer.zip");
            if (File.Exists(r.Zip)) File.Delete(r.Zip);
            ZipFile.CreateFromDirectory(tmp, r.Zip, CompressionLevel.Optimal, false);
            try { Directory.Delete(tmp, true); } catch { }
            string pn = Prop(doc, "Design Tracking Properties", "Part Number");
            r.Name = string.IsNullOrWhiteSpace(pn) ? Path.GetFileNameWithoutExtension(doc.FullFileName) : pn;
            r.Parts = parts.Count;
            return r;
        }

        static Dictionary<double, int> Cyl(Dictionary<string, Dictionary<double, int>> all, string code) { if (!all.TryGetValue(code, out var d)) all[code] = d = new Dictionary<double, int>(); return d; }

        static int WriteBody(StringBuilder sb, SurfaceBody body, string name, int vOff, double[] m, ExportResult r, Dictionary<double, int> cyl)
        {
            var vs = new StringBuilder(); var fs = new StringBuilder(); int vc0 = 0;
            try
            {
                foreach (Face f in body.Faces)
                {
                    SurfaceTypeEnum st = SurfaceTypeEnum.kUnknownSurface; try { st = f.SurfaceType; } catch { }
                    double rad = -1;
                    try
                    {
                        if (st == SurfaceTypeEnum.kCylinderSurface) rad = ((Cylinder)f.Geometry).Radius * 10;
                        else if (st == SurfaceTypeEnum.kSphereSurface) rad = ((Sphere)f.Geometry).Radius * 10;
                        else if (st == SurfaceTypeEnum.kTorusSurface) rad = ((Torus)f.Geometry).MinorRadius * 10;
                        else if (st == SurfaceTypeEnum.kConeSurface) rad = ((Cone)f.Geometry).Radius * 10;
                    }
                    catch { }
                    if (cyl != null && st == SurfaceTypeEnum.kCylinderSurface && rad > 0) { double d = Math.Round(2 * rad, 2); cyl[d] = cyl.TryGetValue(d, out int c) ? c + 1 : 1; }
                    double tol = st == SurfaceTypeEnum.kPlaneSurface ? TolPlane
                        : rad > 0 ? Math.Min(TolCurveMax, Math.Max(TolMin, rad * CurveRatio)) : Math.Min(TolCurveMax, Math.Max(TolMin, TolCurveMax * 0.5));
                    Facets(f, tol / 10, out int vc, out int fc, out double[] xyz, out double[] nrm, out int[] idx);
                    bool hasN = nrm.Length >= 3 * vc;
                    for (int i = 0; i < vc; i++)
                    {
                        double x = xyz[3 * i] * 10, y = xyz[3 * i + 1] * 10, z = xyz[3 * i + 2] * 10;
                        double nx = hasN ? nrm[3 * i] : 0, ny = hasN ? nrm[3 * i + 1] : 0, nz = hasN ? nrm[3 * i + 2] : 1;
                        if (m != null)
                        {
                            double X = m[0] * x + m[1] * y + m[2] * z + m[3] * 10, Y = m[4] * x + m[5] * y + m[6] * z + m[7] * 10, Z = m[8] * x + m[9] * y + m[10] * z + m[11] * 10;
                            double NX = m[0] * nx + m[1] * ny + m[2] * nz, NY = m[4] * nx + m[5] * ny + m[6] * nz, NZ = m[8] * nx + m[9] * ny + m[10] * nz;
                            x = X; y = Y; z = Z; nx = NX; ny = NY; nz = NZ;
                        }
                        vs.Append("v ").Append(F(x)).Append(' ').Append(F(y)).Append(' ').Append(F(z)).Append('\n');
                        vs.Append("vn ").Append(F(nx)).Append(' ').Append(F(ny)).Append(' ').Append(F(nz)).Append('\n');
                    }
                    for (int i = 0; i < fc; i++)
                    {
                        int A = idx[3 * i] + vOff + vc0, B = idx[3 * i + 1] + vOff + vc0, C = idx[3 * i + 2] + vOff + vc0;
                        fs.Append("f ").Append(A).Append("//").Append(A).Append(' ').Append(B).Append("//").Append(B).Append(' ').Append(C).Append("//").Append(C).Append('\n');
                    }
                    vc0 += vc; r.Triangles += fc;
                }
            }
            catch (Exception e) { r.Failed++; Log("   ! " + name + ": " + e.Message); return vOff; }
            if (vc0 == 0) return vOff;
            r.Bodies++;
            sb.Append("o ").Append(name.Replace(' ', '_')).Append('\n').Append(vs).Append(fs);
            return vOff + vc0;
        }

        static void Facets(object face, double tolCm, out int vc, out int fc, out double[] xyz, out double[] nrm, out int[] idx)
        {
            object[] args = { tolCm, 0, 0, new double[] { }, new double[] { }, new int[] { } };
            var mod = new ParameterModifier(6); for (int i = 1; i < 6; i++) mod[i] = true;
            face.GetType().InvokeMember("CalculateFacets", BindingFlags.InvokeMethod, null, face, args, new[] { mod }, null, null);
            vc = Convert.ToInt32(args[1]); fc = Convert.ToInt32(args[2]); xyz = D(args[3]); nrm = D(args[4]); idx = I(args[5]);
        }

        // ---------- bản vẽ ----------
        const string PdfAddinId = "{0AC6FD96-2F4D-42CE-8BE0-8AEA580399E4}";
        static string FindDrawing(string name, IEnumerable<string> dirs, string rootDir)
        {
            foreach (var dir in dirs.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
                foreach (var ext in new[] { ".idw", ".dwg" }) { string f = Path.Combine(dir, name + ext); if (File.Exists(f)) return f; }
            try { foreach (var ext in new[] { ".idw", ".dwg" }) { var f = Directory.EnumerateFiles(rootDir, name + ext, SearchOption.AllDirectories).FirstOrDefault(); if (f != null) return f; } } catch { }
            return null;
        }
        static bool DrawingToPdf(Inventor.Application app, string src, string pdf)
        {
            Document drw = null; bool opened = false;
            try
            {
                foreach (Document d in app.Documents) if (string.Equals(d.FullFileName, src, StringComparison.OrdinalIgnoreCase)) { drw = d; break; }
                if (drw == null) { drw = app.Documents.Open(src, false); opened = true; }
                if (drw.DocumentType != DocumentTypeEnum.kDrawingDocumentObject) return false;
                var addin = (TranslatorAddIn)app.ApplicationAddIns.get_ItemById(PdfAddinId);
                if (!addin.Activated) addin.Activate();
                var ctx = app.TransientObjects.CreateTranslationContext(); ctx.Type = IOMechanismEnum.kFileBrowseIOMechanism;
                var opts = app.TransientObjects.CreateNameValueMap();
                if (addin.get_HasSaveCopyAsOptions(drw, ctx, opts)) { try { opts.set_Value("All_Color_AS_Black", 1); } catch { } try { opts.set_Value("Sheet_Range", PrintRangeEnum.kPrintAllSheets); } catch { } }
                var data = app.TransientObjects.CreateDataMedium(); data.FileName = pdf;
                addin.SaveCopyAs(drw, ctx, opts, data);
                Log("   Bản vẽ: " + Path.GetFileName(src) + " → PDF");
                return File.Exists(pdf);
            }
            catch (Exception ex) { Log("   ! Bản vẽ " + Path.GetFileName(src) + ": " + ex.Message); return false; }
            finally { if (opened && drw != null) try { drw.Close(true); } catch { } }
        }

        // ---------- JSON ----------
        static string Prop(Document d, string set, string name) { try { return Convert.ToString(d.PropertySets[set][name].Value, CI)?.Trim() ?? ""; } catch { return ""; } }
        public static string Key(Document d) => Path.GetFileNameWithoutExtension(d.FullFileName).Replace(' ', '_');
        static string PartNo(Document d) { string p = Prop(d, "Design Tracking Properties", "Part Number"); if (p == "") p = Path.GetFileNameWithoutExtension(d.FullFileName); return p.Replace(' ', '_'); }
        static string Mass(Document d)
        {
            try { double m = d is PartDocument p ? p.ComponentDefinition.MassProperties.Mass : ((AssemblyDocument)d).ComponentDefinition.MassProperties.Mass; return m > 0 ? m.ToString("0.###", CI) + " kg" : ""; }
            catch { return ""; }
        }
        static string Material(Document d) { try { if (d is PartDocument p) return p.ActiveMaterial.DisplayName; } catch { } return Prop(d, "Design Tracking Properties", "Material"); }
        static string J(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n").Replace("\t", " ") + "\"";

        static string BuildJson(Document root, Dictionary<string, Document> parts, Dictionary<string, string> bodyName, Dictionary<string, Dictionary<double, int>> cyl)
        {
            var sb = new StringBuilder();
            sb.Append("{\"generator\":\"MK Converter 1.0\",\"assembly\":{\"code\":").Append(J(PartNo(root))).Append(",\"file\":").Append(J(Key(root)))
              .Append(",\"name\":").Append(J(Prop(root, "Design Tracking Properties", "Description")))
              .Append(",\"designer\":").Append(J(Prop(root, "Design Tracking Properties", "Designer")))
              .Append(",\"date\":").Append(J(DateTime.Now.ToString("yyyy-MM-dd"))).Append("},\"parts\":[");
            sb.Append(string.Join(",", parts.Select(kv =>
            {
                Document d = kv.Value; var tol = new List<string>(); string surf = "";
                try
                {
                    foreach (Property p in d.PropertySets["Inventor User Defined Properties"])
                    {
                        string n = p.Name, v = Convert.ToString(p.Value, CI) ?? "", ln = n.ToLowerInvariant();
                        if (ln.Contains("nhám") || ln.Contains("nham") || ln.Contains("roughness")) surf = v;
                        else if (ln.Contains("dung sai") || ln.Contains("tolerance") || ln.Contains("lắp ghép") || ln.Contains("lap ghep") || ln.Contains("gd&t")) tol.Add("[" + J(n) + "," + J(v) + "," + J("") + "]");
                    }
                }
                catch { }
                string nm = Prop(d, "Design Tracking Properties", "Description");
                if (nm == "") nm = Prop(d, "Summary Information", "Title");
                if (nm == "") nm = Path.GetFileNameWithoutExtension(d.FullFileName);
                if (bodyName.TryGetValue(kv.Key, out var bn)) nm = bn + " (" + nm + ")";
                string cy = cyl.TryGetValue(kv.Key, out var cd) ? string.Join(",", cd.OrderBy(x => x.Key).Select(x => "[" + x.Key.ToString("0.##", CI) + "," + x.Value + "]")) : "";
                return "{\"code\":" + J(kv.Key) + ",\"partNumber\":" + J(Prop(d, "Design Tracking Properties", "Part Number")) + ",\"name\":" + J(nm) + ",\"material\":" + J(Material(d)) +
                       ",\"mass\":" + J(Mass(d)) + ",\"designer\":" + J(Prop(d, "Design Tracking Properties", "Designer")) +
                       ",\"checker\":" + J(Prop(d, "Design Tracking Properties", "Checked By")) + ",\"rev\":" + J(Prop(d, "Summary Information", "Revision Number")) +
                       ",\"surf\":" + J(surf) + ",\"note\":" + J(Prop(d, "Summary Information", "Comments")) +
                       ",\"file\":" + J(Path.GetFileName(d.FullFileName)) + ",\"tol\":[" + string.Join(",", tol) + "],\"cyl\":[" + cy + "]}";
            })));
            sb.Append("]}");
            return sb.ToString();
        }

        static double[] Mat(Matrix M) { var r = new double[12]; for (int i = 0; i < 3; i++) for (int j = 0; j < 4; j++) r[i * 4 + j] = M.get_Cell(i + 1, j + 1); return r; }
        static double[] D(object o) { if (o is double[] d) return d; var a = (Array)o; var r = new double[a.Length]; int k = 0; foreach (var v in a) r[k++] = Convert.ToDouble(v); return r; }
        static int[] I(object o) { if (o is int[] d) return d; var a = (Array)o; var r = new int[a.Length]; int k = 0; foreach (var v in a) r[k++] = Convert.ToInt32(v); return r; }
        static string F(double v) => v.ToString("0.####", CI);
    }
}
