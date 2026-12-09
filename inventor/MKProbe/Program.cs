// MKProbe — thử phân giải mô hình Inventor bằng Apprentice Server (không mở giao diện Inventor)
// Cách dùng: kéo thả file .ipt/.iam vào MKProbe.exe, hoặc:  MKProbe.exe "D:\Mau\Cum.iam" [dungSai_mm]
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

static class P
{
    static StringBuilder LOG = new StringBuilder();
    static void L(string s) { Console.WriteLine(s); LOG.AppendLine(s); }
    static readonly CultureInfo IC = CultureInfo.InvariantCulture;

    [STAThread]
    static int Main(string[] a)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string path = a.Length > 0 ? a[0] : null;
        if (path == null) { Console.Write("Kéo thả file .ipt/.iam vào đây rồi Enter: "); path = (Console.ReadLine() ?? "").Trim().Trim('"'); }
        double tolMm = a.Length > 1 && double.TryParse(a[1], NumberStyles.Float, IC, out var t) ? t : 0;
        string outDir = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".", "MKProbe_" + Path.GetFileNameWithoutExtension(path));
        Directory.CreateDirectory(outDir);
        int code = 0;
        try { Run(path, tolMm, outDir); }
        catch (Exception e) { L("\n[LỖI] " + e); code = 1; }
        File.WriteAllText(Path.Combine(outDir, "probe_report.txt"), LOG.ToString(), Encoding.UTF8);
        Console.WriteLine("\nĐã ghi kết quả vào: " + outDir + "\nGửi thư mục này (hoặc file probe_report.txt) cho Claude.\nNhấn Enter để đóng.");
        try { Console.ReadLine(); } catch { }
        return code;
    }

    static void Run(string path, double tolMm, string outDir)
    {
        L("MKProbe 1.2 — " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        L("File: " + path + "  (" + new FileInfo(path).Length / 1024 + " KB)");
        var sw = Stopwatch.StartNew();
        dynamic app = null, doc = null; bool viaInv = false;
        try { app = new Inventor.ApprenticeServerComponent(); L($"[1] Khởi động Apprentice: {sw.ElapsedMilliseconds} ms"); }
        catch (Exception e)
        {
            L("[1] Apprentice KHÔNG khởi động được: " + e.Message.Split('.')[0]);
            foreach (var root in new[] { @"C:\Program Files\Autodesk", @"C:\Program Files\Common Files\Autodesk Shared" })
                try { foreach (var f in Directory.GetFiles(root, "*Apprentice*.dll", SearchOption.AllDirectories)) L("    tìm thấy: " + f); } catch { }
            L("    → Chuyển sang dùng Inventor chạy ẩn (Inventor.Application, Visible = false)");
            sw.Restart();
            var it = Type.GetTypeFromProgID("Inventor.Application") ?? throw new Exception("Không tìm thấy Inventor trên máy.");
            app = Activator.CreateInstance(it); try { app.Visible = false; app.SilentOperation = true; } catch { }
            viaInv = true; L($"    Khởi động Inventor ẩn: {sw.ElapsedMilliseconds} ms");
        }
        try { L("    Phiên bản: " + app.SoftwareVersion.DisplayVersion); } catch { }

        sw.Restart();
        doc = viaInv ? app.Documents.Open(path, false) : app.Open(path);
        L($"[2] Mở tài liệu: {sw.ElapsedMilliseconds} ms — loại {(int)doc.DocumentType} ({TypeName((int)doc.DocumentType)})");

        // iProperties
        L("[3] iProperties:");
        try
        {
            foreach (dynamic ps in doc.PropertySets)
                foreach (dynamic p in ps)
                {
                    string n = p.Name; object v = null; try { v = p.Value; } catch { }
                    if (v == null || v.ToString() == "") continue;
                    if (n is "Part Number" or "Description" or "Designer" or "Material" or "Mass" or "Revision Number" or "Title" or "Author" or "Checked By" or "Project" || ps.Name == "Inventor User Defined Properties")
                        L($"    {ps.Name} / {n} = {v}");
                }
        }
        catch (Exception e) { L("    (không đọc được: " + e.Message + ")"); }

        var items = new List<(string name, dynamic body, double[] m)>();
        int type = (int)doc.DocumentType;
        if (type == (int)Inventor.DocumentTypeEnum.kPartDocumentObject) // part
        {
            foreach (dynamic b in doc.ComponentDefinition.SurfaceBodies) items.Add((Path.GetFileNameWithoutExtension(path) + "/" + Safe(b.Name), b, null));
        }
        else if (type == (int)Inventor.DocumentTypeEnum.kAssemblyDocumentObject) // assembly
        {
            sw.Restart(); int n = 0;
            foreach (dynamic occ in doc.ComponentDefinition.Occurrences.AllLeafOccurrences)
            {
                n++;
                try
                {
                    if (occ.Suppressed) continue; bool vis = true; try { vis = occ.Visible; } catch { } if (!vis) continue;
                    dynamic def = occ.Definition; double[] m = Mat(occ.Transformation);
                    foreach (dynamic b in def.SurfaceBodies) items.Add((Safe(occ.Name) + "/" + Safe(b.Name), b, m));
                }
                catch (Exception e) { L("    occurrence lỗi: " + e.Message); }
            }
            L($"[4] Duyệt cây lắp ráp: {n} chi tiết lá, {items.Count} khối (body) — {sw.ElapsedMilliseconds} ms");
        }
        else throw new Exception("Chỉ hỗ trợ .ipt và .iam");

        // dung sai: mặc định 0.2% đường chéo khối bao
        if (tolMm <= 0)
        {
            double diag = 0;
            try { dynamic box = doc.ComponentDefinition.RangeBox; diag = Dist(box.MinPoint, box.MaxPoint) * 10; } catch { }
            tolMm = diag > 0 ? Math.Max(0.005, diag * 0.002) : 0.05;
            L($"    Đường chéo khối bao ≈ {diag:0.##} mm → dung sai phân giải {tolMm:0.###} mm");
        }
        double tolCm = tolMm / 10;

        // [5] phân giải từng body
        var obj = new StringBuilder("# MKProbe — đơn vị mm\n"); int vbase = 1, okB = 0, failB = 0; long tri = 0;
        var feat = new StringBuilder("[\n"); bool firstF = true;
        sw.Restart();
        foreach (var (name, body, m) in items)
        {
            try
            {
                // Phân giải TỪNG MẶT: dung sai riêng theo bán kính (mặt cong mịn), kèm pháp tuyến (bóng mượt)
                obj.Append("o ").Append(name).Append('\n');
                int nf = 0, cyl = 0, pl = 0, vcB = 0, fcB = 0;
                foreach (dynamic f in body.Faces)
                {
                    nf++; int st = 0; try { st = (int)f.SurfaceType; } catch { }
                    string kind = SurfName(st); double r = -1;
                    try { if (kind == "Cylinder" || kind == "Sphere" || kind == "Torus") r = (double)(kind == "Torus" ? f.Geometry.MinorRadius : f.Geometry.Radius) * 10; } catch { }
                    if (kind == "Cylinder") cyl++; if (kind == "Plane") pl++;
                    // độ lệch dây cung ~0.3% bán kính (~9°/đoạn), kẹp trong [0.002, tol] mm
                    double tf = kind == "Plane" ? tolMm : r > 0 ? Math.Min(tolMm, Math.Max(0.002, r * 0.003)) : Math.Min(tolMm, Math.Max(0.002, tolMm * 0.25));
                    Facets(f, tf / 10, out int vc, out int fc, out double[] xyz, out int[] idx, "CalculateFacets", 6, out double[] nrm);
                    for (int i = 0; i < vc; i++)
                    {
                        double x = xyz[3 * i] * 10, y = xyz[3 * i + 1] * 10, z = xyz[3 * i + 2] * 10;
                        double nx = nrm.Length >= 3 * vc ? nrm[3 * i] : 0, ny = nrm.Length >= 3 * vc ? nrm[3 * i + 1] : 0, nz = nrm.Length >= 3 * vc ? nrm[3 * i + 2] : 1;
                        if (m != null)
                        {
                            double X = m[0] * x + m[1] * y + m[2] * z + m[3] * 10, Y = m[4] * x + m[5] * y + m[6] * z + m[7] * 10, Z = m[8] * x + m[9] * y + m[10] * z + m[11] * 10; x = X; y = Y; z = Z;
                            double NX = m[0] * nx + m[1] * ny + m[2] * nz, NY = m[4] * nx + m[5] * ny + m[6] * nz, NZ = m[8] * nx + m[9] * ny + m[10] * nz; nx = NX; ny = NY; nz = NZ;
                        }
                        obj.Append("v ").Append(F(x)).Append(' ').Append(F(y)).Append(' ').Append(F(z)).Append('\n');
                        obj.Append("vn ").Append(F(nx)).Append(' ').Append(F(ny)).Append(' ').Append(F(nz)).Append('\n');
                    }
                    for (int i = 0; i < fc; i++)
                    {
                        int A = idx[3 * i] + vbase - 1, B = idx[3 * i + 1] + vbase - 1, C = idx[3 * i + 2] + vbase - 1;
                        obj.Append($"f {A}//{A} {B}//{B} {C}//{C}\n");
                    }
                    vbase += vc; vcB += vc; fcB += fc;
                    if (r > 0 && kind == "Cylinder") { feat.Append(firstF ? "" : ",\n").Append($"  {{\"body\":\"{Esc(name)}\",\"face\":{nf},\"type\":\"{kind}\",\"d_mm\":{F(2 * r)}}}"); firstF = false; }
                }
                tri += fcB; okB++;
                L($"    {name}: {vcB} đỉnh, {fcB} tam giác, {nf} mặt ({pl} phẳng, {cyl} trụ) — phân giải theo từng mặt");
            }
            catch (Exception e) { failB++; L($"    {name}: LỖI {e.GetBaseException().Message}"); }
        }
        L($"[5] Phân giải: {okB} khối OK, {failB} lỗi, {tri} tam giác — {sw.ElapsedMilliseconds} ms");
        File.WriteAllText(Path.Combine(outDir, "mesh.obj"), obj.ToString());
        File.WriteAllText(Path.Combine(outDir, "faces.json"), feat.Append("\n]\n").ToString(), Encoding.UTF8);

        // [6] cạnh CAD thật bằng CalculateStrokes (body đầu tiên)
        if (items.Count > 0)
        {
            sw.Restart(); var eo = new StringBuilder("# canh CAD (mm)\n"); int vb = 1, ne = 0, segs = 0;
            var (en, eb, em) = items[0];
            try
            {
                foreach (dynamic ed in eb.Edges)
                {
                    object[] args = { tolCm, 0, 0, new double[] { }, new int[] { } };
                    var mod = new ParameterModifier(5); for (int i = 1; i < 5; i++) mod[i] = true;
                    ((object)ed).GetType().InvokeMember("CalculateStrokes", BindingFlags.InvokeMethod, null, ed, args, new[] { mod }, null, null);
                    int vc = Convert.ToInt32(args[1]), sc = Convert.ToInt32(args[2]); var c = D(args[3]); var si = I(args[4]);
                    if (ne == 0) L($"    (chẩn đoán strokes: vc={vc}, sc={sc}, coords={c.Length}, idx={si.Length})");
                    int nv = Math.Min(vc, c.Length / 3);
                    for (int i = 0; i < nv; i++) eo.Append($"v {F(c[3 * i] * 10)} {F(c[3 * i + 1] * 10)} {F(c[3 * i + 2] * 10)}\n");
                    if (si.Length >= 2 * sc && sc > 0) { for (int i = 0; i < sc; i++) eo.Append($"l {si[2 * i] + vb - 1} {si[2 * i + 1] + vb - 1}\n"); }
                    else { var sb2 = new StringBuilder("l"); for (int i = 0; i < nv; i++) sb2.Append(' ').Append(vb + i); eo.Append(sb2).Append('\n'); }
                    vc = nv;
                    vb += vc; ne++; segs += sc;
                }
                File.WriteAllText(Path.Combine(outDir, "edges_" + Safe(en).Replace('/', '_') + ".obj"), eo.ToString());
                L($"[6] Cạnh CAD ({en}): {ne} cạnh, {segs} đoạn — {sw.ElapsedMilliseconds} ms");
            }
            catch (Exception e) { L("[6] CalculateStrokes LỖI: " + e.GetBaseException().Message); }
        }

        // [7] ảnh thu nhỏ
        try { dynamic th = doc.Thumbnail; L("[7] Thumbnail: " + (th == null ? "không có" : "có")); } catch (Exception e) { L("[7] Thumbnail lỗi: " + e.Message); }
        try { if (viaInv) { doc.Close(true); app.Quit(); } else { doc.Close(); app.Close(); } } catch { }
        L("\nKẾT LUẬN: " + (okB == 0 ? "KHÔNG phân giải được mô hình." : viaInv ? "Phân giải ĐƯỢC bằng Inventor chạy ẩn (Apprentice chưa đăng ký trên máy)." : "Apprentice PHÂN GIẢI ĐƯỢC — MK Converter không cần mở Inventor."));
    }

    static void Facets(dynamic body, double tol, out int vc, out int fc, out double[] xyz, out int[] idx, string method, int n)
    { Facets(body, tol, out vc, out fc, out xyz, out idx, method, n, out double[] _n); }
    static void Facets(dynamic body, double tol, out int vc, out int fc, out double[] xyz, out int[] idx, string method, int n, out double[] nrm)
    {
        object[] args = { tol, 0, 0, new double[] { }, new double[] { }, new int[] { } };
        var mod = new ParameterModifier(6); for (int i = 1; i < 6; i++) mod[i] = true;
        ((object)body).GetType().InvokeMember(method, BindingFlags.InvokeMethod, null, body, args, new[] { mod }, null, null);
        vc = Convert.ToInt32(args[1]); fc = Convert.ToInt32(args[2]); xyz = D(args[3]); nrm = D(args[4]); idx = I(args[5]);
    }
    static double[] Mat(dynamic M) { var r = new double[12]; for (int i = 0; i < 3; i++) for (int j = 0; j < 4; j++) r[i * 4 + j] = (double)M.Cell[i + 1, j + 1]; return r; }
    static double Dist(dynamic a, dynamic b) { double dx = a.X - b.X, dy = a.Y - b.Y, dz = a.Z - b.Z; return Math.Sqrt(dx * dx + dy * dy + dz * dz); }
    static double[] D(object o) { if (o is double[] d) return d; var a = (Array)o; var r = new double[a.Length]; int k = 0; foreach (var v in a) r[k++] = Convert.ToDouble(v); return r; }
    static int[] I(object o) { if (o is int[] d) return d; var a = (Array)o; var r = new int[a.Length]; int k = 0; foreach (var v in a) r[k++] = Convert.ToInt32(v); return r; }
    static string F(double v) => v.ToString("0.####", IC);
    static string Safe(object s) => (s?.ToString() ?? "").Replace(' ', '_');
    static string Esc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");
    static string TypeName(int t) => t == (int)Inventor.DocumentTypeEnum.kPartDocumentObject ? "Part" : t == (int)Inventor.DocumentTypeEnum.kAssemblyDocumentObject ? "Assembly" : t == (int)Inventor.DocumentTypeEnum.kDrawingDocumentObject ? "Drawing" : "?";
    static string SurfName(int t) { var n = Enum.GetName(typeof(Inventor.SurfaceTypeEnum), t) ?? ("Other" + t); n = n.StartsWith("k") ? n.Substring(1) : n; return n.Replace("Surface", ""); }
}
