# AGENTS.md — MK Model Viewer

## Mục tiêu
Web viewer (giống Autodesk Viewer) chuyên xem mô hình từ Autodesk Inventor:
1. Xem mô hình 3D của cụm lắp (assembly): xoay, dịch, zoom, tách rời (explode), cô lập chi tiết.
2. Click vào từng chi tiết → hiện thông tin: mã, tên, vật liệu, khối lượng, người thiết kế/kiểm tra, revision, dung sai & lắp ghép, nhám bề mặt, bản vẽ 2D.
3. Xuất bản vẽ ra PDF (từng chi tiết hoặc cả bộ).

## v1.2 — tính năng kiểu BIM cho cơ khí (tham khảo brasserie-hon-thom-project)
- Bản vẽ vector A3 tự sinh cho từng chi tiết: 3 hình chiếu góc chiếu thứ nhất (TCVN/ISO E), cạnh sắc + đường bao (silhouette) theo hướng chiếu, kích thước bao, tỷ lệ chuẩn, khung tên; In A3 / tải SVG / phóng to.
- Mô phỏng lắp ráp (thứ tự BOM), Trình diễn (auto-rotate), BOM đầy đủ + tổng KL theo vật liệu + CSV, thuyết minh giọng nói (speechSynthesis vi-VN), Phóng tới, Cùng vật liệu, bộ đếm Khám phá x/N.

## GitHub Pages
- `docs/index.html` = bản sao của `public/offline.html` (link APS thay bằng link repo). Sửa offline.html thì chép sang docs/.

## Hiện trạng (v0.5)
- `inventor/MKKit/`: add-in C# (SDK-style, net8.0-windows cho Inventor 2025+, net48 cho bản cũ). Tab ribbon "MK Kit" > panel Viewer > nút "Xuất cho Viewer" (ViewerExporter.cs = port của rule iLogic). `CAI_DAT.bat` tự dò phiên bản, build, chép vào %APPDATA%\Autodesk\Inventor <năm>\Addins.
- Chưa build thử trên máy có Inventor.

## v0.4
- `inventor/XuatChoViewer.iLogic.vb`: tessellate leaf occurrences (CalculateFacets) → OBJ (mm, object = PartNumber:n) + JSON iProperties (code/name/material/mass/designer/checker/rev/surf/note/tol từ Custom).
- offline.html nhận nhiều file cùng lúc; JSON đến trước mô hình được giữ (pending) rồi áp sau khi tải.

## v0.3.1
- Thêm `public/offline.html`: viewer Three.js (GLB/OBJ/STL), sửa thông tin chi tiết, tự sinh hình chiếu, PDF — chạy khi không có APS.
- Server khởi động được khi thiếu .env (chỉ phục vụ chế độ ngoại tuyến); lỗi capacity exceeded có gợi ý xử lý.

## Chi tiết v0.3
- Kiến trúc mới: Node.js/Express (`server.js`) + Autodesk Viewer SDK v7 (`public/index.html`).
- Luồng: upload .ipt/.idw/.zip(.iam) → OSS bucket (signed S3) → Model Derivative (SVF2, 2D+3D) → Viewer.
- Click chi tiết → đọc iProperties qua `viewer.getProperties`; thuộc tính Custom chứa "Dung sai" được gom riêng.
- PDF: ảnh khung nhìn hiện tại (3D hoặc sheet .idw) + khung tên, jsPDF.

## Lịch sử v0.1 (prototype Three.js, đã thay thế)
- `index.html` một file duy nhất: Three.js r128 + OrbitControls + GLTFLoader, jsPDF 2.5.1 (CDN).
- Dữ liệu mẫu: cụm trục TD-01 (tấm đế, 2 gối đỡ, trục, puly, ổ 6205), hình học dựng bằng code.
- Có thể nạp `.glb/.gltf` thật; tên mesh phải trùng `code` chi tiết để ghép metadata.
- Nạp metadata `.json` dạng `{ "parts": [ {code, name, material, mass, designer, checker, rev, qty, tol:[[yếu tố, dung sai, tiêu chuẩn]], surf, note} ] }`.
- Bản vẽ 2D hiện là hình chiếu đơn giản sinh từ kích thước, chưa phải bản vẽ .idw thật.
- PDF dùng font Helvetica nên tạm bỏ dấu tiếng Việt.

## Luồng dữ liệu đích (từ Inventor)
- Hình học: Inventor → xuất glTF/GLB (Inventor 2024+ hoặc qua OBJ/STEP → Blender/FreeCAD → GLB).
- Metadata: script iLogic duyệt `AllReferencedDocuments`, đọc iProperties (Part Number, Description, Material, Mass, Designer, Checked By, Revision) → JSON.
- Bản vẽ: xuất `.idw/.dwg` sang PDF ngay trong Inventor (iLogic `TranslatorAddIn` PDF) và gắn đường dẫn vào JSON → viewer nhúng PDF thật.
- Phương án nâng cao: Autodesk Platform Services (APS) Model Derivative + Viewer SDK để đọc trực tiếp .iam/.ipt (cần server + key).

## Lộ trình
- [ ] v0.2: tách thành Vite + TypeScript (src/viewer, src/panel, src/pdf); nhúng font Việt (Roboto/Noto) vào jsPDF.
- [ ] v0.3: script iLogic xuất JSON + PDF bản vẽ; viewer hiển thị PDF thật bằng pdf.js.
- [ ] v0.4: đo kích thước (measure), mặt cắt (section plane), ghi chú/markup.
- [ ] v0.5: backend (Node/FastAPI) lưu dự án, phân quyền; tuỳ chọn tích hợp APS.

## Quy ước
- Giao diện tiếng Việt, thuật ngữ kỹ thuật kèm tiếng Anh trong ngoặc.
- Đơn vị SI (mm, kg). Dung sai theo ISO 286 / TCVN 2244-2245, GD&T theo ISO 1101.
- Mọi dữ liệu từ file người dùng hiển thị bằng escape/textContent, không chèn HTML thô.
