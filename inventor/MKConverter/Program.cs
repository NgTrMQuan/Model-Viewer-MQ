// MK Converter 1.2 — chuyển .ipt/.iam/thư mục Pack and Go thành gói MK Model Viewer và tải lên Thư viện
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace MKConverter
{
    static class Program
    {
        [DllImport("ole32.dll")] static extern int CLSIDFromProgID([MarshalAs(UnmanagedType.LPWStr)] string p, out Guid g);
        [DllImport("oleaut32.dll", PreserveSig = false)] static extern void GetActiveObject(ref Guid g, IntPtr r, [MarshalAs(UnmanagedType.IUnknown)] out object o);

        internal static Inventor.Application inv; static bool ownInv;
        static bool upload = true, worker = false;
        static readonly StringBuilder LOG = new StringBuilder();
        static void L(string s) { Console.WriteLine(s); LOG.AppendLine(s); }

        [STAThread]
        static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8; Console.InputEncoding = Encoding.UTF8;
            Exporter.Log = L;
            L("MK Converter 1.2 — chuyển mô hình Inventor cho MK Model Viewer\n");
            var inputs = new List<string>();
            foreach (var a in args)
            {
                if (a == "--no-upload") upload = false;
                else if (a == "--worker") worker = true;
                else if (a == "--logout") { Cloud.Logout(); L("Đã đăng xuất."); }
                else if (a.StartsWith("--quality="))
                {
                    var q = a.Substring(10);
                    if (q == "std") { Exporter.CurveRatio = 0.003; Exporter.TolCurveMax = 0.1; Exporter.TolPlane = 0.1; Exporter.TolMin = 0.002; }
                    else if (q == "ultra") { Exporter.CurveRatio = 0.00025; Exporter.TolCurveMax = 0.008; Exporter.TolPlane = 0.02; Exporter.TolMin = 0.0005; }
                }
                else if (a.StartsWith("--tol=")) Exporter.TolPlane = double.Parse(a.Substring(6), System.Globalization.CultureInfo.InvariantCulture);
                else inputs.Add(a.Trim('"'));
            }
            try
            {
                if (worker) return Done(Worker.Run(StartInventor, () => inv, L));
                if (upload)
                {
                    if (Cloud.EnsureLogin(true).GetAwaiter().GetResult()) L($"Tài khoản: {Cloud.Email}  (tải lên Thư viện: BẬT)\n");
                    else { upload = false; L("Không đăng nhập được → chỉ xuất file zip, không tải lên.\n"); }
                }
                else L("Tải lên Thư viện: TẮT (--no-upload)\n");

                if (inputs.Count == 0)
                {
                    Console.Write("Kéo thả file .ipt / .iam hoặc thư mục Pack and Go vào đây rồi Enter: ");
                    foreach (var p in SplitPaths(Console.ReadLine() ?? "")) inputs.Add(p);
                }
                var files = Collect(inputs);
                if (files.Count == 0) { L("Không tìm thấy file .iam/.ipt nào."); return Done(1); }
                L($"Sẽ chuyển {files.Count} file:"); files.ForEach(f => L("  • " + f));

                StartInventor();
                int ok = 0;
                foreach (var f in files) if (ConvertOne(f)) ok++;
                L($"\nHOÀN TẤT: {ok}/{files.Count} file thành công.");
                return Done(ok == files.Count ? 0 : 1);
            }
            catch (Exception e) { L("\n[LỖI] " + e.Message); return Done(1); }
            finally { if (ownInv && inv != null) { try { inv.Quit(); } catch { } } }
        }

        static bool ConvertOne(string path)
        {
            L($"\n▶ {Path.GetFileName(path)}");
            var sw = Stopwatch.StartNew(); Inventor.Document doc = null; bool opened = false;
            try
            {
                foreach (Inventor.Document d in inv.Documents) if (string.Equals(d.FullFileName, path, StringComparison.OrdinalIgnoreCase)) { doc = d; break; }
                if (doc == null) { doc = inv.Documents.Open(path, false); opened = true; }
                L($"   Mở: {sw.ElapsedMilliseconds / 1000.0:0.0} s"); sw.Restart();
                string outDir = Path.Combine(Path.GetDirectoryName(path), "MKViewer");
                var r = Exporter.Export(inv, doc, outDir);
                L($"   Phân giải: {r.Parts} chi tiết, {r.Bodies} khối, {r.Triangles:N0} tam giác, {r.Drawings} bản vẽ — {sw.ElapsedMilliseconds / 1000.0:0.0} s" + (r.Failed > 0 ? $" ({r.Failed} lỗi)" : ""));
                L($"   Gói: {r.Zip} ({new FileInfo(r.Zip).Length / 1024:N0} KB)");
                if (upload)
                {
                    sw.Restart();
                    try { Cloud.Upload(r.Zip, r.Name, r.Parts).GetAwaiter().GetResult(); L($"   ☁ Đã tải lên Thư viện: \"{r.Name}\" — {sw.ElapsedMilliseconds / 1000.0:0.0} s"); }
                    catch (Exception e)
                    {
                        if (e.Message.Contains("401") || e.Message.Contains("JWT") || e.Message.Contains("exp")) { if (Cloud.EnsureLogin(false).GetAwaiter().GetResult()) { Cloud.Upload(r.Zip, r.Name, r.Parts).GetAwaiter().GetResult(); L("   ☁ Đã tải lên Thư viện (sau khi làm mới phiên)"); return true; } }
                        L("   ! Tải lên lỗi: " + e.Message);
                    }
                }
                return true;
            }
            catch (Exception e) { L("   ✗ Lỗi: " + e.GetBaseException().Message); return false; }
            finally { if (opened && doc != null) try { doc.Close(true); } catch { } }
        }

        static void StartInventor()
        {
            var sw = Stopwatch.StartNew();
            if (!worker) try { if (CLSIDFromProgID("Inventor.Application", out var g) == 0) { GetActiveObject(ref g, IntPtr.Zero, out object o); inv = (Inventor.Application)o; L("\nDùng Inventor đang mở sẵn."); return; } } catch { }
            L("\nĐang khởi động Inventor ở chế độ ẩn (lần đầu khoảng 1 phút)…");
            var t = Type.GetTypeFromProgID("Inventor.Application") ?? throw new Exception("Không tìm thấy Inventor trên máy");
            inv = (Inventor.Application)Activator.CreateInstance(t); ownInv = true;
            try { inv.Visible = false; inv.SilentOperation = true; } catch { }
            L($"Inventor {inv.SoftwareVersion.DisplayVersion} sẵn sàng sau {sw.ElapsedMilliseconds / 1000.0:0} s.");
        }

        // Thư mục: lấy các .iam ở cấp gốc (Pack and Go đặt cụm tổng ở gốc); không có thì lấy .ipt ở gốc
        static List<string> Collect(List<string> inputs)
        {
            var r = new List<string>();
            foreach (var p in inputs)
            {
                if (File.Exists(p) && Regex(p)) r.Add(Path.GetFullPath(p));
                else if (Directory.Exists(p))
                {
                    var iam = Directory.GetFiles(p, "*.iam").Where(f => !Path.GetFileName(f).StartsWith("~")).ToList();
                    r.AddRange(iam.Count > 0 ? iam : Directory.GetFiles(p, "*.ipt").ToList());
                }
            }
            return r.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
        static bool Regex(string p) { var e = Path.GetExtension(p).ToLowerInvariant(); return e == ".ipt" || e == ".iam"; }
        static IEnumerable<string> SplitPaths(string s)
        {
            s = s.Trim(); var r = new List<string>(); int i = 0;
            while (i < s.Length)
            {
                if (s[i] == '"') { int j = s.IndexOf('"', i + 1); if (j < 0) j = s.Length; r.Add(s.Substring(i + 1, j - i - 1)); i = j + 1; }
                else if (s[i] == ' ') i++;
                else { int j = s.IndexOf(" ", i); if (j < 0) j = s.Length; var tok = s.Substring(i, j - i); if (File.Exists(s) || Directory.Exists(s)) { r.Add(s); break; } r.Add(tok); i = j; }
            }
            return r;
        }
        static int Done(int code)
        {
            try { var f = Path.Combine(Path.GetTempPath(), "MKConverter.log"); File.WriteAllText(f, LOG.ToString(), Encoding.UTF8); Console.WriteLine("\nNhật ký: " + f); } catch { }
            Console.WriteLine("Nhấn Enter để đóng."); try { Console.ReadLine(); } catch { }
            return code;
        }
    }
}
