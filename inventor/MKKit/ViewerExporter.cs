using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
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
            { MessageBox.Show("Hãy mở một file .iam hoặc .ipt.", "MK Kit"); return; }
            if (string.IsNullOrEmpty(doc.FullFileName))
            { MessageBox.Show("Hãy lưu file trước khi xuất.", "MK Kit"); return; }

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
                    string code = PartNo(pdoc);
                    if (!parts.ContainsKey(code)) parts[code] = pdoc;
                    count[code] = count.TryGetValue(code, out int n) ? n + 1 : 1;
                    foreach (SurfaceBody body in occ.SurfaceBodies)
                        vOffset = WriteBody(obj, body, code + ":" + count[code], vOffset);
                }
            }
            else if (doc is PartDocument prt)
            {
                string code = PartNo(doc);
                parts[code] = doc;
                int i = 0;
                foreach (SurfaceBody body in prt.ComponentDefinition.SurfaceBodies)
                {
                    if (!body.Visible) continue;
                    vOffset = WriteBody(obj, body, code + ":" + (++i), vOffset);
                }
            }

            var enc = new UTF8Encoding(false);
            File.WriteAllText(baseName + ".obj", obj.ToString(), enc);
            File.WriteAllText(baseName + ".json", BuildJson(doc, parts), enc);

            var r = MessageBox.Show($"Đã xuất {parts.Count} chi tiết:\n{baseName}.obj\n{baseName}.json\n\nMở thư mục chứa file?",
                "MK Kit", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (r == DialogResult.Yes)
                System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + baseName + ".obj\"");
        }

        static int WriteBody(StringBuilder sb, SurfaceBody body, string name, int vOffset)
        {
            int vc, fc;
            double[] coords = new double[] { }, norms = new double[] { };
            int[] idx = new int[] { };
            try { body.CalculateFacets(Tolerance, out vc, out fc, ref coords, ref norms, ref idx); }
            catch { return vOffset; }
            if (vc == 0) return vOffset;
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
            sb.Append("{\"assembly\":{\"code\":").Append(J(PartNo(root)))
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
                return "{\"code\":" + J(kv.Key) + ",\"name\":" + J(nm) + ",\"material\":" + J(Material(d)) +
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
