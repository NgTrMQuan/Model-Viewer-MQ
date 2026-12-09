# MK Converter 1.1

Chuyển `.ipt` / `.iam` / thư mục Pack and Go thành gói `_MKViewer.zip` (lưới mịn theo từng mặt, có pháp tuyến, Ø mặt trụ, iProperties, bản vẽ PDF) và **tự tải lên Thư viện MK Model Viewer**.

## Cài 1 lần
1. Supabase › Authentication › URL Configuration › **Redirect URLs** › Add URL: `http://127.0.0.1:53682/**` › Save.
2. Giải nén thư mục `MKConverter` (ví dụ `D:\MKConverter`). Cần .NET 8 (đã có nếu chạy được MKProbe).

## Dùng
- Kéo thả **file .ipt/.iam** hoặc **thư mục Pack and Go** (có thể nhiều mục cùng lúc) lên **CHAY_MKCONVERTER.bat**.
- Lần đầu: chọn Google / GitHub / Microsoft → trình duyệt mở → đăng nhập cùng tài khoản MK Model Viewer → quay lại cửa sổ. Lần sau tự đăng nhập.
- Gói zip nằm trong thư mục `MKViewer` cạnh file gốc; mô hình xuất hiện trong **Thư viện** trên web.
- Nếu Inventor đang mở, MK Converter dùng luôn phiên đó (nhanh). Nếu không, tự mở Inventor ẩn (~1 phút) rồi đóng khi xong.

| File | Tác dụng |
|---|---|
| CHAY_MKCONVERTER.bat | Chuyển + tải lên Thư viện |
| CHI_XUAT_ZIP.bat | Chỉ xuất zip, không tải lên |
| DANG_XUAT.bat | Xoá phiên đăng nhập đã lưu |

Thư mục Pack and Go: lấy các `.iam` ở cấp gốc (cụm tổng); nếu không có `.iam` thì lấy các `.ipt` ở cấp gốc.
Phiên đăng nhập lưu ở `%APPDATA%\MKConverter\session.bin`, mã hoá theo tài khoản Windows (DPAPI). Nhật ký: `%TEMP%\MKConverter.log`.

## Chế độ máy trạm (hàng đợi chuyển đổi cho web)
Người dùng kéo file `.ipt` / `.iam`, **thư mục** hoặc **zip Pack and Go** vào MK Model Viewer → file vào hàng đợi → máy trạm xử lý → mô hình tự mở trên web.

Cài 1 lần:
1. Supabase › SQL Editor: chạy `supabase/jobs.sql`.
2. Đăng ký tài khoản máy trạm (thay email):
   `insert into public.workers(user_id, note) select id, 'May tram' from auth.users where email = 'email-cua-ban@gmail.com' on conflict do nothing;`
3. Chạy **MAY_TRAM.bat** và để cửa sổ mở. Máy trạm dùng một Inventor ẩn riêng (không đụng tới Inventor bạn đang làm việc).

| File | Tác dụng |
|---|---|
| MAY_TRAM.bat | Chạy máy trạm: nhận việc từ web, chuyển đổi, trả kết quả vào Thư viện của người gửi |
