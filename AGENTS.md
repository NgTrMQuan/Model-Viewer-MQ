# AGENTS.md — MK Model Viewer (v1.4)

Đọc **PROJECT.md** trước: mục tiêu, tính năng, định dạng dữ liệu, cài đặt, bài học kỹ thuật, lộ trình.

## Bản đồ mã
- `public/offline.html` — viewer chính (một file). Sau mỗi lần sửa: chép sang `docs/index.html`
  (đổi `<title>` thành "MK Model Viewer", link APS → link repo) và tăng nhãn `#ver`.
- `inventor/MKKit/*.cs` — add-in Inventor (net8.0). Build kiểm tra cần `Autodesk.Inventor.Interop.dll` thật:
  `dotnet build MKKit.csproj -c Release -p:TargetFramework=net8.0 -p:InventorDir=<dir có Bin/Public Assemblies>`.
  Sau khi build, chép `MKKit.dll` vào `inventor/MKKit/prebuilt/`.
- `server.js` + `public/index.html` — chế độ APS (tuỳ chọn).

## Quy tắc bắt buộc
- Không tạo WebGLRenderer mới theo thao tác người dùng (dùng `snapRenderer()` dùng chung).
- Biến dùng trong vòng render phải khai báo trước IIFE `loop`.
- `using Inventor;` → ghi đầy đủ `System.Environment`, `System.IO.Path/File`.
- `CalculateFacets` gọi qua `InvokeMember` (xem `Facets()`), không gọi trực tiếp với `out`.
- Dữ liệu người dùng luôn qua `esc()`; giao diện tiếng Việt, đơn vị mm/kg, góc chiếu thứ nhất (TCVN).
- Kiểm thử trình duyệt: Playwright + swiftshader, route CDN → thư viện npm cục bộ (three@0.128.0, jspdf@2.5.1, jszip@3.10.1).
