// Chế độ máy trạm: nhận việc từ hàng đợi Supabase, chuyển đổi bằng Inventor, trả kết quả vào Thư viện của người gửi
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;

namespace MKConverter
{
    static class Worker
    {
        public static int Run(Action startInventor, Func<Inventor.Application> getInv, Action<string> L)
        {
            L("CHẾ ĐỘ MÁY TRẠM — xử lý hàng đợi chuyển đổi của MK Model Viewer\n");
            if (!Cloud.EnsureLogin(true).GetAwaiter().GetResult()) { L("Không đăng nhập được."); return 1; }
            bool isW = Cloud.Rest(HttpMethod.Post, "/rest/v1/rpc/is_worker", "{}").GetAwaiter().GetResult().Trim() == "true";
            if (!isW)
            {
                L($"Tài khoản {Cloud.Email} CHƯA được đăng ký làm máy trạm.\nChạy trong Supabase › SQL Editor:\n  insert into public.workers(user_id, note) select id, 'May tram' from auth.users where email = '{Cloud.Email}' on conflict do nothing;");
                return 1;
            }
            L($"Tài khoản máy trạm: {Cloud.Email}");
            startInventor();
            var inv = getInv();
            string name = Environment.MachineName;
            L($"\nĐang chờ việc… (máy trạm \"{name}\", kiểm tra mỗi 5 giây — đóng cửa sổ để dừng)\n");
            var idle = Stopwatch.StartNew(); int done = 0;
            while (true)
            {
                JsonElement job;
                try
                {
                    Cloud.Keep().GetAwaiter().GetResult();
                    var arr = Cloud.Rest(HttpMethod.Post, "/rest/v1/rpc/claim_job", JsonSerializer.Serialize(new { worker_name = name })).GetAwaiter().GetResult();
                    using var d = JsonDocument.Parse(arr);
                    if (d.RootElement.GetArrayLength() == 0)
                    {
                        if (idle.Elapsed.TotalMinutes >= 10) { L($"[{DateTime.Now:HH:mm}] vẫn đang chờ… (đã xử lý {done} việc)"); idle.Restart(); }
                        Thread.Sleep(5000); continue;
                    }
                    job = d.RootElement[0].Clone();
                }
                catch (Exception e) { L("! Lỗi kết nối hàng đợi: " + e.Message); Thread.Sleep(15000); continue; }

                string id = job.GetProperty("id").GetString(), owner = job.GetProperty("user_id").GetString(), jn = job.GetProperty("name").GetString();
                string src = job.GetProperty("src_path").GetString(), main = job.TryGetProperty("main", out var mm) && mm.ValueKind == JsonValueKind.String ? mm.GetString() : null;
                L($"\n▶ [{DateTime.Now:HH:mm:ss}] Việc mới: {jn}");
                string tmp = Path.Combine(Path.GetTempPath(), "MKJob_" + id.Substring(0, 8));
                var sw = Stopwatch.StartNew(); Inventor.Document doc = null;
                try
                {
                    if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                    Directory.CreateDirectory(tmp);
                    string zip = Path.Combine(tmp, "src.zip");
                    Cloud.Download("uploads", src, zip).GetAwaiter().GetResult();
                    string dir = Path.Combine(tmp, "src"); ZipFile.ExtractToDirectory(zip, dir);
                    string path = main != null ? Path.Combine(dir, main.Replace('/', Path.DirectorySeparatorChar)) : null;
                    if (path == null || !File.Exists(path))
                        path = Directory.GetFiles(dir, "*.iam", SearchOption.AllDirectories).Where(f => !f.Contains("OldVersions")).OrderBy(f => f.Count(c => c == Path.DirectorySeparatorChar)).FirstOrDefault()
                            ?? Directory.GetFiles(dir, "*.ipt", SearchOption.AllDirectories).FirstOrDefault()
                            ?? throw new Exception("Gói không có file .iam/.ipt");
                    L($"   File chính: {Path.GetRelativePath(dir, path)}");
                    doc = inv.Documents.Open(path, false);
                    var r = Exporter.Export(inv, doc, Path.Combine(tmp, "out"));
                    L($"   Phân giải: {r.Parts} chi tiết, {r.Triangles:N0} tam giác, {r.Drawings} bản vẽ" + (r.Failed > 0 ? $", {r.Failed} lỗi" : ""));
                    string mid = Cloud.Upload(r.Zip, string.IsNullOrWhiteSpace(r.Name) ? jn : r.Name, r.Parts, owner).GetAwaiter().GetResult();
                    string msg = r.Failed > 0 ? $"{r.Failed} khối không phân giải được" : null;
                    Cloud.Rest(new HttpMethod("PATCH"), "/rest/v1/jobs?id=eq." + id, JsonSerializer.Serialize(new { status = "done", model_id = mid, message = msg, updated_at = DateTime.UtcNow })).GetAwaiter().GetResult();
                    try { Cloud.Remove("uploads", src).GetAwaiter().GetResult(); } catch { }
                    done++; L($"   ✅ Xong sau {sw.Elapsed.TotalSeconds:0.0} s — đã đưa vào Thư viện của người gửi");
                }
                catch (Exception e)
                {
                    string m = e.GetBaseException().Message; L("   ❌ Lỗi: " + m);
                    try { Cloud.Rest(new HttpMethod("PATCH"), "/rest/v1/jobs?id=eq." + id, JsonSerializer.Serialize(new { status = "error", message = m.Length > 300 ? m.Substring(0, 300) : m, updated_at = DateTime.UtcNow })).GetAwaiter().GetResult(); } catch { }
                }
                finally
                {
                    try { inv.Documents.CloseAll(false); } catch { try { doc?.Close(true); } catch { } }
                    try { Directory.Delete(tmp, true); } catch { }
                    idle.Restart();
                }
            }
        }
    }
}
