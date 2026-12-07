# MK Model Viewer

**Dùng ngay trên web:** https://ngtrmquan.github.io/Model-Viewer-MQ/ — kéo file .obj + .json xuất từ add-in MK Kit vào trang.


## 1. Tạo tài khoản APS (một lần)
1. Vào https://aps.autodesk.com → Sign in bằng tài khoản Autodesk.
2. Developer Hub → Create app → chọn loại Server-to-Server (hoặc Traditional Web App).
3. Bật API: Data Management (OSS) và Model Derivative.
4. Chép Client ID và Client Secret.

## 2. Chạy trên máy (Windows: nhấp đúp CHAY_VIEWER.bat là xong)
Cần Node.js 18 trở lên (https://nodejs.org).
    copy .env.example .env      (Windows)  |  cp .env.example .env  (macOS/Linux)
    → mở .env, điền APS_CLIENT_ID, APS_CLIENT_SECRET, đặt APS_BUCKET duy nhất
    npm install
    npm start
Mở http://localhost:8080

## 3. Tải file lên
- .ipt, .idw, .dwg, .step: tải thẳng.
- .iam: trong Inventor dùng File > Save As > Pack and Go, nén thư mục thành .zip,
  tải .zip lên và nhập tên file .iam chính khi được hỏi.
- Dung sai: thêm vào iProperties > Custom, tên có chữ "Dung sai" / "Tolerance" / "Lắp ghép" / "Nhám"
  → viewer tự gom vào mục "Dung sai & yêu cầu kỹ thuật".

## Lưu ý
- Không chia sẻ file .env (chứa Client Secret).
- Model Derivative API có hạn mức miễn phí hằng tháng; vượt hạn mức phải trả phí (Flex token).

## Chế độ ngoại tuyến (không cần APS)
Mở http://localhost:8080/offline.html (hoặc bấm nút trên thanh tiêu đề).
Dùng rule iLogic `inventor/XuatChoViewer.iLogic.vb` (xem inventor/HUONG_DAN.md) để xuất .obj + .json có iProperties,
rồi kéo cả hai file vào trang. Hoặc File > Export > CAD Format > OBJ nếu không cần thông tin.
Nhập thông tin chi tiết bằng nút "Sửa thông tin", lưu/nạp bằng file .json.

## Lỗi "API request capacity exceeded" (403)
Hub APS đã hết hạn mức Model Derivative hoặc chưa chọn gói. Xem Hub analytics / Hub settings,
hoặc tạo hub riêng gói Free rồi thay Client ID/Secret trong .env.
