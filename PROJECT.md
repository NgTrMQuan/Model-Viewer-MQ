# MK Model Viewer — Mô tả dự án

> Web viewer chuyên dụng cho mô hình **Autodesk Inventor**: xem 3D, click từng chi tiết để xem thông tin kỹ thuật (vật liệu, khối lượng, người thiết kế, dung sai, bản vẽ), đo kích thước có bắt điểm, mặt cắt, mô phỏng lắp ráp, bảng kê vật tư và bản vẽ A3 tự sinh. Định hướng: "Autodesk Viewer + BIM tương tác" dành riêng cho ngành **cơ khí chế tạo máy**.

| Mục | Giá trị |
|---|---|
| Chủ dự án | MinKuan (NgTrMQuan) |
| Phiên bản hiện tại | **v1.6** (07/12/2026) |
| Mã nguồn | https://github.com/NgTrMQuan/Model-Viewer-MQ (nhánh `main`) |
| Trang dùng ngay | https://ngtrmquan.github.io/Model-Viewer-MQ/ |
| Nền tảng | Trình duyệt (Three.js r128) + add-in Inventor (C# .NET 8) + máy chủ Node.js tuỳ chọn (APS) |
| Inventor đã kiểm thử | Inventor 2027 |

---

## 1. Bài toán và hướng giải

Trình duyệt **không đọc được** file gốc `.ipt / .iam / .idw` (định dạng đóng của Autodesk). Dự án giải bằng 2 đường:

1. **Chế độ ngoại tuyến (chính, đang dùng):** add-in **MK Kit** trong Inventor tự chia lưới mô hình, đọc iProperties, xuất PDF bản vẽ, đóng gói thành `…_MKViewer.zip`. Trang web (tĩnh, GitHub Pages) đọc gói này hoàn toàn trên máy người xem — không gửi dữ liệu lên máy chủ.
2. **Chế độ APS (tuỳ chọn):** máy chủ Node.js gửi file gốc lên Autodesk Platform Services (Model Derivative) để chuyển đổi, xem bằng Autodesk Viewer SDK. Cần Client ID/Secret và hạn mức APS (hub công ty từng báo `capacity exceeded`).

```
Inventor (.iam/.ipt/.idw, Pack and Go)
   │  MK Kit › Xuất cho Viewer
   ▼
<Tên>.obj  +  <Tên>.json  +  <khóa>_banve.pdf …  ──►  <Tên>_MKViewer.zip
                                                            │ kéo thả
                                                            ▼
                                   MK Model Viewer (trình duyệt, GitHub Pages)
```

---

## 2. Tính năng hiện có (v1.4)

### Xem mô hình
- Tải `…_MKViewer.zip`, hoặc `.obj + .json`, `.glb/.gltf`, `.stl`; kéo thả nhiều file cùng lúc.
- Cây lắp ráp: tìm kiếm (tên/mã/vật liệu), ẩn/hiện từng chi tiết, nhãn "Bản vẽ" cho chi tiết có PDF.
- **ViewCube** (mặt/cạnh/góc, kéo để xoay), nút Home, tự đặt mô hình thẳng giữa lưới, chọn trục đứng Y/Z.
- Studio rendering: vật liệu PBR, phản chiếu môi trường, bóng đổ mềm, tone mapping; **nền sáng/tối**.
- Màu theo **chi tiết** hoặc theo **vật liệu** (thép, inox, nhôm, gang, đồng, cao su, nhựa…).

### Công cụ
- Bấm chi tiết trong cây → chỉ hiện chi tiết đó và phóng tới; bấm lại → hiện toàn bộ. **Esc** huỷ từng bước (modal → ghi chú → đo: xoá phép đo rồi thoát → mô phỏng → trình diễn → mặt cắt → tách rời → hiện toàn bộ).
- **Tách rời** bằng thanh trượt (xa/gần), **Cô lập**, **Khung dây**, **Phóng tới**, **Cùng vật liệu**.
- **Đo có bắt điểm:** đỉnh □, trung điểm △, tâm lỗ/cung ◎ (kèm Ø/R), điểm trên cạnh ✕; Alt để bỏ bắt; hiện khoảng cách + ΔX/ΔY/ΔZ.
- **Mặt cắt** theo X/Y/Z, tô đỏ vùng cắt, hiển thị cao độ cắt (mm).
- **Ghi chú (markup)**: ghim đánh số lên chi tiết, lưu theo cụm trong trình duyệt, xuất `.json`.
- **Mô phỏng lắp ráp có logic** (assembly-by-disassembly: tháo dần chi tiết nhỏ còn đường rút thông thoáng, giữ liên kết với chi tiết nền; hướng lắp = hướng rút: từ trên xuống / dọc trục / trái–phải–trước–sau), **Trình diễn** (xoay tự động), **Chụp ảnh PNG**.
- **Thuyết minh giọng nói** tiếng Việt khi chọn chi tiết; bộ đếm **Khám phá x/N**.

### Tài khoản & thư viện (v1.6, cần cấu hình Supabase)
- Đăng ký / đăng nhập bằng email + mật khẩu, quên mật khẩu, đăng xuất (Supabase Auth).
- **Thư viện mô hình**: gói tải lên được tự lưu (tuỳ chọn) vào kho riêng của từng tài khoản; mở lại, tải về, xoá; hiện dung lượng đã dùng / 1 GB.
- Bảo mật bằng Row Level Security: mỗi người chỉ thấy file của mình (`supabase/setup.sql`). Giới hạn gói Free: 50 MB/file, 1 GB tổng.
- Cấu hình: `window.MKV_CLOUD={url,anonKey}` trong `public/offline.html` và `docs/index.html`.

### Thông tin & tài liệu
- Thẻ chi tiết: mã (Part Number), Rev, vật liệu, khối lượng, người thiết kế/kiểm tra, số lượng, nhám, bảng dung sai & lắp ghép.
- Thẻ cụm: tổng khối lượng, số loại chi tiết, danh sách vật liệu, kích thước bao, BOM, ghi chú.
- **BOM đầy đủ** (modal) + tổng KL theo vật liệu + **CSV cho Excel**.
- **Bản vẽ vector A3 tự sinh** cho từng chi tiết: 3 hình chiếu góc chiếu thứ nhất (TCVN/ISO E), cạnh sắc + đường bao, kích thước bao, tỷ lệ chuẩn, khung tên → In A3 / tải SVG.
- **Bản vẽ gốc từ Inventor** (PDF từ `.idw/.dwg`) hiển thị trong thẻ chi tiết; bản vẽ tổng A3 (PDF) và bản vẽ PDF từng chi tiết (jsPDF).

### Add-in MK Kit (Inventor)
- Tab ribbon **MK Kit › Viewer › Xuất cho Viewer** (môi trường Part và Assembly).
- Tách chi tiết theo **file thành phần**; chi tiết nhiều khối → mỗi Solid Body một mục (kể cả khối ẩn).
- Tìm bản vẽ `.idw/.dwg` cùng tên của cụm và **từng chi tiết** (cả thư mục con Pack and Go) → xuất PDF.
- Đóng gói `<Tên>_MKViewer.zip`; ghi log lỗi `%TEMP%\MKKit.log`.

---

## 3. Cấu trúc mã nguồn

```
Model-Viewer-MQ/
├─ docs/index.html            # Trang GitHub Pages (bản sao offline.html, link APS → link repo)
├─ public/
│  ├─ offline.html            # VIEWER CHÍNH (một file: HTML + CSS + JS)
│  └─ index.html              # Viewer chế độ APS (Autodesk Viewer SDK v7)
├─ server.js                  # Máy chủ Express cho APS: token, OSS signed S3 upload, Model Derivative
├─ package.json  .env.example  CHAY_VIEWER.bat
├─ inventor/
│  ├─ MKKit/                  # Add-in C#
│  │  ├─ StandardAddInServer.cs   # Ribbon, kích hoạt, log
│  │  ├─ ViewerExporter.cs        # Chia lưới → OBJ, iProperties → JSON, bản vẽ → PDF, zip
│  │  ├─ Dialog.cs                # Hộp thoại user32 (không dùng WinForms)
│  │  ├─ MKKit.csproj  MKKit.addin.template
│  │  ├─ prebuilt/MKKit.dll       # Bản build sẵn (net8.0, interop Inventor 2027)
│  │  ├─ CAI_DAT_NHANH.bat        # Cài bản build sẵn (khuyên dùng)
│  │  ├─ CAI_DAT.bat              # Tự build từ mã nguồn (cần .NET 8 SDK)
│  │  └─ GO_CAI_DAT.bat
│  ├─ XuatChoViewer.iLogic.vb # Rule iLogic tương đương (chưa có tách theo file/khối và zip)
│  └─ HUONG_DAN.md
├─ AGENTS.md                  # Ghi chú kỹ thuật cho AI agent (Codex / Claude Code)
├─ PROJECT.md                 # Tài liệu này
└─ README.md
```

---

## 4. Định dạng dữ liệu

### 4.1 OBJ
- Đơn vị **mm**, toạ độ đã đặt theo vị trí lắp trong cụm.
- Mỗi khối: `o <khóa>:<n>` — `<khóa>` = tên file chi tiết (không đuôi, dấu cách → `_`); chi tiết nhiều khối: `<tên file>/<tên Solid>`.
- Viewer bỏ hậu tố `:<n>` để gom các bản lặp (`qty`).

### 4.2 JSON (iProperties)
```json
{
  "assembly": { "code": "P-DM01-000000", "file": "P-DM01-000000", "name": "Alternator Assembly",
                "designer": "...", "date": "2026-12-07" },
  "parts": [
    { "code": "P-DM01-000004", "partNumber": "P-DM01-000004", "name": "Alternator Shaft",
      "material": "Stainless Steel, 440C", "mass": "0.372 kg", "designer": "Hi-Tech", "checker": "",
      "rev": "1", "surf": "Ra 1.6", "note": "", "file": "P-DM01-000004.ipt",
      "tol": [["Dung sai lỗ Ø25", "H7", ""]] }
  ]
}
```
| Trường | Nguồn trong Inventor |
|---|---|
| `partNumber` | Project › Part Number |
| `name` | Project › Description (trống → Title → tên file) |
| `material` | Vật liệu chi tiết (ActiveMaterial) |
| `mass` | Physical › Mass (kg) |
| `designer` / `checker` | Project › Designer / Status › Checked By |
| `rev`, `note` | Summary › Revision Number / Comments |
| `tol` | Custom có tên chứa "Dung sai", "Tolerance", "Lắp ghép", "GD&T" |
| `surf` | Custom có tên chứa "Nhám" / "Roughness" |

### 4.3 Gói `<Tên>_MKViewer.zip`
`<Tên>.obj`, `<Tên>.json`, và `<khóa>_banve.pdf` cho cụm và từng chi tiết có bản vẽ. Viewer ghép PDF với chi tiết theo `<khóa>` (bỏ hậu tố `_banve`, không phân biệt hoa/thường).

### 4.4 Lưu trong trình duyệt (localStorage)
`mkv:<mã cụm>` (thông tin đã sửa), `mkv:notes:<mã cụm>` (ghi chú), `mkv:theme`, `mkv:cmode`, `mkv:up`, `mkv:voice`.

---

## 5. Cài đặt & sử dụng

### Add-in MK Kit
1. Đóng Inventor → chạy `inventor/MKKit/CAI_DAT_NHANH.bat` (chép DLL build sẵn vào `%APPDATA%\Autodesk\Inventor <năm>\Addins`).
2. Mở Inventor → Tools › Add-Ins › **MK Kit**: tích *Loaded* và *Load Automatically*.
3. Mở `.iam`/`.ipt` (nên mở từ thư mục Pack and Go có kèm `.idw`) → **MK Kit › Xuất cho Viewer**.

Tự build: cài **.NET 8 SDK** → `CAI_DAT.bat`. Build trên Linux/CI cần interop thật: `dotnet build -p:TargetFramework=net8.0 -p:InventorDir=<thư mục chứa Bin\Public Assemblies>`.

### Viewer
- Online: https://ngtrmquan.github.io/Model-Viewer-MQ/ → kéo `…_MKViewer.zip` vào.
- Trên máy: `CHAY_VIEWER.bat` → http://localhost:8080/offline.html.
- Kiểm tra phiên bản: góc dưới-trái vùng 3D (vd **v1.4**). GitHub Pages cache tới 10 phút → dùng `?v=<commit>` hoặc Ctrl+Shift+R.

### Đăng nhập & thư viện (Supabase, làm 1 lần)
1. Tạo dự án miễn phí tại https://supabase.com.
2. **SQL Editor** › dán và chạy `supabase/setup.sql` (tạo bảng `models`, kho `models`, chính sách RLS).
3. **Authentication › URL Configuration**: Site URL = `https://ngtrmquan.github.io/Model-Viewer-MQ/` (thêm vào Redirect URLs).
4. **Settings › API**: chép *Project URL* và *anon public key* vào `window.MKV_CLOUD` (offline.html + docs/index.html). Không bao giờ dùng `service_role` key trong trang.
5. Dự án Free bị tạm dừng sau 1 tuần không hoạt động — vào dashboard bấm *Restore* nếu cần.

### Chế độ APS (tuỳ chọn)
`.env`: `APS_CLIENT_ID`, `APS_CLIENT_SECRET`, `APS_BUCKET` (chữ thường/số/`-_.`, duy nhất) → `CHAY_VIEWER.bat` → http://localhost:8080. **Không commit `.env`**; nên dùng hub APS riêng (gói Free) thay vì hub công ty.

---

## 6. Ghi chú kỹ thuật quan trọng (bài học đã gặp)

- **Inventor 2025+ dùng .NET 8:** add-in target `net8.0` (không cần `-windows`); bỏ WinForms, dùng `MessageBoxW` (user32).
- `using Inventor;` gây trùng tên với `System.Environment`, `System.IO.Path/File` → luôn ghi đầy đủ namespace.
- `SurfaceBody.CalculateFacets` gọi trực tiếp từ C#/.NET 8 với `out` bị **DISP_E_TYPEMISMATCH** → gọi qua IDispatch (`InvokeMember`) với mảng khởi tạo sẵn, truyền ByRef.
- Lấy khối gốc trong file chi tiết (`PartComponentDefinition.SurfaceBodies`) rồi nhân `occ.Transformation`; chia lưới trên proxy dễ lỗi.
- Đơn vị nội bộ Inventor là **cm** → nhân 10 ra mm.
- Mọi độ dài nội bộ là **mm**; chỉ đổi đơn vị khi hiển thị qua `fmt()/len()` (ô `#unit` = đơn vị hiển thị). Đơn vị file: glTF = m, OBJ/STL = mm.
- Viewer: **không tạo WebGLRenderer mới** cho mỗi lần chụp hình chiếu (vượt ~16 context → mất khung nhìn). Dùng một renderer chụp dùng chung + cache.
- Màu vật liệu với `outputEncoding = sRGB` phải `convertSRGBToLinear()`, nếu không màu bị nhạt.
- Vòng render (IIFE) chạy ngay khi khai báo → mọi biến dùng trong vòng lặp phải khai báo trước (cờ `cubeOn`).
- Bản vẽ vector: cạnh sắc lấy từ `EdgesGeometry(25°)`; **đường bao mặt cong** tính theo từng hướng chiếu từ kề cạnh tam giác (đổi dấu pháp tuyến).

---

## 7. Lịch sử phiên bản

| Bản | Nội dung chính |
|---|---|
| v0.1–v0.2 | Prototype Three.js, giao diện trắng đen, tải mô hình người dùng |
| v0.3 | Kiến trúc APS (Node + Autodesk Viewer SDK); chế độ ngoại tuyến |
| v0.4–v0.5 | Rule iLogic, add-in MK Kit (ribbon), build/cài tự động |
| v1.0 | Tách chi tiết theo file/khối, ViewCube, mặt cắt, đo, BOM, bản vẽ A3, PDF bản vẽ gốc, gói zip, thiết kế studio |
| v1.1 | Sửa mất mô hình khi chuyển chi tiết (WebGL context), nhãn phiên bản |
| v1.2 | Tính năng kiểu BIM cho cơ khí: bản vẽ vector A3, mô phỏng lắp ráp, BOM + CSV, thuyết minh, khám phá |
| v1.3 | Mặt cắt tô màu + cao độ, ghi chú markup, nền tối |
| v1.4 | Đo có bắt điểm (đỉnh, trung điểm, tâm Ø/R, cạnh) |
| v1.6 | Đăng nhập (Supabase Auth: email + mật khẩu, quên mật khẩu) và Thư viện mô hình (Supabase Storage, tự lưu khi tải lên, mở / tải về / xoá) |
| v1.5.1–v1.5.3 | Nhãn đo chỉ hiện giá trị + dung sai (iProperties hoặc ISO 2768-m); Xoá ghi chú trên ghim/thẻ chi tiết/xoá tất cả; ô Đơn vị = đơn vị hiển thị (mm/cm/m/inch) cho mọi số đo, đơn vị file tự nhận |
| v1.5 | Bấm chi tiết = chỉ hiện chi tiết, bấm lại = hiện toàn bộ; Esc huỷ từng bước; lắp ráp logic (tháo rời ngược + kiểm tra va chạm + liên kết với nền) |

---

## 8. Hạn chế hiện tại

- Không đọc trực tiếp `.ipt/.iam/.idw` trên web (cần MK Kit hoặc APS); `.dwg` chỉ tải về, không hiển thị.
- Bản vẽ tự sinh chỉ có **kích thước bao**; kích thước chi tiết/dung sai lấy từ bản vẽ gốc.
- PDF tạo bằng jsPDF (bản vẽ tổng/từng chi tiết) chưa có font tiếng Việt → bỏ dấu.
- Ghi chú và thông tin sửa tay lưu trong trình duyệt từng máy (chưa đồng bộ nhiều người).
- Rule iLogic chưa cập nhật bằng add-in (tách theo file/khối, zip, PDF từng chi tiết).
- Phần xuất PDF bản vẽ trong Inventor và dự án Pack and Go thật cần kiểm thử thêm.

## 9. Hướng phát triển đề xuất

1. Kích thước chi tiết trên bản vẽ tự sinh (đường kính lỗ từ dữ liệu bắt điểm, khoảng cách tâm lỗ).
2. Nhúng font Việt (Roboto/Noto) vào jsPDF.
3. Đồng bộ ghi chú / chia sẻ dự án qua máy chủ (Node + cơ sở dữ liệu) hoặc GitHub.
4. So sánh 2 phiên bản mô hình (khác biệt hình học, BOM).
5. Gom dock công cụ ("Thêm ▾") cho màn hình hẹp; phím tắt.
6. Đưa các công cụ iLogic khác của bộ MK Kit (tắt Origin…) vào tab ribbon.
7. Tách `offline.html` thành module (Vite + TypeScript) khi mã đủ lớn.

## 10. Quy ước

- Giao diện tiếng Việt, thuật ngữ kỹ thuật kèm tiếng Anh trong ngoặc.
- Đơn vị SI (mm, kg); dung sai ISO 286 / TCVN 2244–2245; GD&T ISO 1101; góc chiếu thứ nhất (TCVN).
- Dữ liệu từ file người dùng luôn escape (không chèn HTML thô).
- Mỗi lần sửa `public/offline.html` phải chép sang `docs/index.html` (đổi `<title>` và link APS → link repo) và tăng nhãn phiên bản `#ver`.
- Commit kèm dòng `Co-Authored-By` khi do AI tạo.
