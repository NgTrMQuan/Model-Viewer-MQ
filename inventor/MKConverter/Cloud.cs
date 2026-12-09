// Đăng nhập (OAuth PKCE qua trình duyệt) và tải gói lên Thư viện MK Model Viewer (Supabase)
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace MKConverter
{
    public static class Cloud
    {
        public const string Url = "https://pmywdnhotyixaxspmnjr.supabase.co";
        public const string AnonKey = "sb_publishable_viZTJNiuKwBKXJQvWT8SsA_6j3-thpf";   // khoá công khai (publishable)
        public const int Port = 53682;
        public static readonly string Callback = $"http://127.0.0.1:{Port}/cb";
        static readonly HttpClient H = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        static string Store => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MKConverter", "session.bin");

        public static string AccessToken, UserId, Email;

        // ---------- phiên đăng nhập ----------
        public static async Task<bool> EnsureLogin(bool interactive)
        {
            var rt = LoadRefresh();
            if (rt != null && await Refresh(rt)) return true;
            if (!interactive) return false;
            return await Login();
        }

        public static void Logout() { try { File.Delete(Store); } catch { } AccessToken = null; }

        public static async Task<bool> Login()
        {
            Console.WriteLine("\nChọn cách đăng nhập (dùng cùng tài khoản với MK Model Viewer):");
            Console.WriteLine("  1. Google (Gmail)\n  2. GitHub\n  3. Microsoft (Outlook)");
            Console.Write("Nhập số [1-3]: ");
            string k = (Console.ReadLine() ?? "").Trim();
            string provider = k == "1" ? "google" : k == "3" ? "azure" : "github";
            string verifier = B64(RandomNumberGenerator.GetBytes(48));
            string challenge = B64(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
            string url = $"{Url}/auth/v1/authorize?provider={provider}&redirect_to={Uri.EscapeDataString(Callback)}&code_challenge={challenge}&code_challenge_method=s256"
                         + (provider == "azure" ? "&scopes=" + Uri.EscapeDataString("email openid profile") : "");
            using var lis = new HttpListener();
            lis.Prefixes.Add($"http://127.0.0.1:{Port}/");
            try { lis.Start(); } catch (Exception e) { Console.WriteLine("Không mở được cổng " + Port + ": " + e.Message); return false; }
            Console.WriteLine("Đang mở trình duyệt để đăng nhập… (chờ tối đa 3 phút)");
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            var ctxTask = lis.GetContextAsync();
            if (await Task.WhenAny(ctxTask, Task.Delay(TimeSpan.FromMinutes(3))) != ctxTask) { Console.WriteLine("Hết thời gian chờ đăng nhập."); return false; }
            var ctx = ctxTask.Result;
            string code = ctx.Request.QueryString["code"], err = ctx.Request.QueryString["error_description"] ?? ctx.Request.QueryString["error"];
            bool ok = false;
            if (code != null)
            {
                var res = await Post($"{Url}/auth/v1/token?grant_type=pkce", JsonSerializer.Serialize(new { auth_code = code, code_verifier = verifier }), null);
                ok = Accept(res, out string msg); if (!ok) err = msg;
            }
            string html = ok ? "<h2>✅ MK Converter đã đăng nhập</h2><p>Bạn có thể đóng tab này và quay lại cửa sổ MK Converter.</p>"
                             : "<h2>❌ Đăng nhập không thành công</h2><p>" + WebUtility.HtmlEncode(err ?? "Không nhận được mã") + "</p>";
            var buf = Encoding.UTF8.GetBytes("<!doctype html><meta charset=utf-8><body style='font:16px system-ui;padding:40px'>" + html);
            ctx.Response.ContentType = "text/html; charset=utf-8"; ctx.Response.OutputStream.Write(buf); ctx.Response.Close();
            lis.Stop();
            Console.WriteLine(ok ? $"Đã đăng nhập: {Email}" : "Đăng nhập lỗi: " + err);
            if (!ok && (err ?? "").Contains("redirect", StringComparison.OrdinalIgnoreCase))
                Console.WriteLine($"→ Thêm {Callback.Replace("/cb", "/**")} vào Supabase › Authentication › URL Configuration › Redirect URLs.");
            return ok;
        }

        static async Task<bool> Refresh(string rt)
        {
            var res = await Post($"{Url}/auth/v1/token?grant_type=refresh_token", JsonSerializer.Serialize(new { refresh_token = rt }), null);
            return Accept(res, out _);
        }

        static bool Accept((int code, string body) res, out string msg)
        {
            msg = res.body;
            if (res.code != 200) { try { using var e = JsonDocument.Parse(res.body); msg = e.RootElement.TryGetProperty("error_description", out var d) ? d.GetString() : e.RootElement.TryGetProperty("msg", out var m) ? m.GetString() : res.body; } catch { } return false; }
            using var j = JsonDocument.Parse(res.body); var r = j.RootElement;
            AccessToken = r.GetProperty("access_token").GetString();
            var u = r.GetProperty("user"); UserId = u.GetProperty("id").GetString(); Email = u.TryGetProperty("email", out var em) ? em.GetString() : "";
            SaveRefresh(r.GetProperty("refresh_token").GetString()); TokenAt = DateTime.UtcNow;
            return true;
        }

        // ---------- tải lên ----------
        public static async Task<string> Upload(string zipPath, string name, int parts, string ownerId = null)
        {
            if (AccessToken == null) throw new Exception("Chưa đăng nhập");
            var fi = new FileInfo(zipPath);
            if (fi.Length > 50L * 1024 * 1024) throw new Exception("Gói lớn hơn 50 MB — vượt giới hạn bucket");
            string safe = Ascii(Path.GetFileName(zipPath));
            string path = $"{ownerId ?? UserId}/{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}_{safe}";
            using (var req = new HttpRequestMessage(HttpMethod.Post, $"{Url}/storage/v1/object/models/{path}"))
            {
                Auth(req); req.Content = new StreamContent(File.OpenRead(zipPath));
                req.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/zip");
                req.Headers.Add("x-upsert", "false");
                var r = await H.SendAsync(req); if (!r.IsSuccessStatusCode) throw new Exception("Storage " + (int)r.StatusCode + ": " + await r.Content.ReadAsStringAsync());
            }
            using (var req = new HttpRequestMessage(HttpMethod.Post, $"{Url}/rest/v1/models"))
            {
                Auth(req); req.Headers.Add("Prefer", "return=representation");
                object row = ownerId == null ? new { name, path, size = fi.Length, parts } : (object)new { name, path, size = fi.Length, parts, user_id = ownerId };
                req.Content = new StringContent(JsonSerializer.Serialize(row), Encoding.UTF8, "application/json");
                var r = await H.SendAsync(req); string body = await r.Content.ReadAsStringAsync();
                if (!r.IsSuccessStatusCode) throw new Exception("Database " + (int)r.StatusCode + ": " + body);
                using var j = JsonDocument.Parse(body); return j.RootElement[0].GetProperty("id").GetString();
            }
        }

        // ---------- REST chung (hàng đợi) ----------
        public static DateTime TokenAt = DateTime.MinValue;
        public static async Task Keep() { if ((DateTime.UtcNow - TokenAt).TotalMinutes > 45) { var rt = LoadRefresh(); if (rt == null || !await Refresh(rt)) throw new Exception("Phiên đăng nhập hết hạn — chạy lại để đăng nhập"); } }
        public static async Task<string> Rest(HttpMethod m, string path, string json = null, string prefer = null)
        {
            using var req = new HttpRequestMessage(m, Url + path); Auth(req);
            if (prefer != null) req.Headers.Add("Prefer", prefer);
            if (json != null) req.Content = new StringContent(json, Encoding.UTF8, "application/json");
            var r = await H.SendAsync(req); string b = await r.Content.ReadAsStringAsync();
            if (!r.IsSuccessStatusCode) throw new Exception((int)r.StatusCode + ": " + b); return b;
        }
        public static async Task Download(string bucket, string objPath, string file)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"{Url}/storage/v1/object/{bucket}/{objPath}"); Auth(req);
            var r = await H.SendAsync(req); if (!r.IsSuccessStatusCode) throw new Exception("Tải file gốc " + (int)r.StatusCode + ": " + await r.Content.ReadAsStringAsync());
            using var fs = File.Create(file); await r.Content.CopyToAsync(fs);
        }
        public static async Task Remove(string bucket, string objPath)
        {
            using var req = new HttpRequestMessage(HttpMethod.Delete, $"{Url}/storage/v1/object/{bucket}/{objPath}"); Auth(req); await H.SendAsync(req);
        }

        static void Auth(HttpRequestMessage r) { r.Headers.Add("apikey", AnonKey); r.Headers.Add("Authorization", "Bearer " + AccessToken); }
        static async Task<(int, string)> Post(string url, string json, string bearer)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
            req.Headers.Add("apikey", AnonKey); if (bearer != null) req.Headers.Add("Authorization", "Bearer " + bearer);
            var r = await H.SendAsync(req); return ((int)r.StatusCode, await r.Content.ReadAsStringAsync());
        }
        static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        static string Ascii(string s)
        {
            var n = s.Normalize(NormalizationForm.FormD); var sb = new StringBuilder();
            foreach (var c in n) { if (CharUnicodeInfoIsMark(c)) continue; char x = c == 'đ' ? 'd' : c == 'Đ' ? 'D' : c; sb.Append(char.IsLetterOrDigit(x) && x < 128 || x == '.' || x == '-' ? x : '_'); }
            return sb.ToString();
        }
        static bool CharUnicodeInfoIsMark(char c) => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark;

        // ---------- lưu refresh token, mã hoá theo tài khoản Windows (DPAPI) ----------
        static void SaveRefresh(string rt) { try { Directory.CreateDirectory(Path.GetDirectoryName(Store)); File.WriteAllBytes(Store, Dpapi(Encoding.UTF8.GetBytes(rt), true)); } catch { } }
        static string LoadRefresh() { try { return File.Exists(Store) ? Encoding.UTF8.GetString(Dpapi(File.ReadAllBytes(Store), false)) : null; } catch { return null; } }

        [StructLayout(LayoutKind.Sequential)] struct BLOB { public int cb; public IntPtr pb; }
        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool CryptProtectData(ref BLOB i, string d, IntPtr e, IntPtr r, IntPtr p, int f, ref BLOB o);
        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool CryptUnprotectData(ref BLOB i, IntPtr d, IntPtr e, IntPtr r, IntPtr p, int f, ref BLOB o);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr h);
        static byte[] Dpapi(byte[] data, bool protect)
        {
            var i = new BLOB { cb = data.Length, pb = Marshal.AllocHGlobal(data.Length) }; Marshal.Copy(data, 0, i.pb, data.Length);
            var o = new BLOB();
            try
            {
                bool ok = protect ? CryptProtectData(ref i, "MKConverter", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, ref o) : CryptUnprotectData(ref i, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, ref o);
                if (!ok) throw new Exception("DPAPI");
                var r = new byte[o.cb]; Marshal.Copy(o.pb, r, 0, o.cb); return r;
            }
            finally { Marshal.FreeHGlobal(i.pb); if (o.pb != IntPtr.Zero) LocalFree(o.pb); }
        }
    }
}
