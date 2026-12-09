# MKProbe — thử phân giải mô hình Inventor bằng Apprentice Server

Chương trình mở file `.ipt` / `.iam` **không cần mở giao diện Inventor**, phân giải hình học thành lưới tam giác, đọc loại mặt (phẳng/trụ…) kèm đường kính, lấy cạnh CAD thật, rồi ghi báo cáo.

## Chạy
1. Giải nén thư mục `MKProbe` (ví dụ vào `D:\MKProbe`).
2. **Đóng Inventor** (khuyến nghị, tránh khoá file).
3. Kéo thả một file `.ipt` hoặc `.iam` lên **CHAY_MKPROBE.bat**.
   - Hoặc mở CMD: `CHAY_MKPROBE.bat "D:\Mau\Alternator.iam" 0.05` (số cuối là dung sai phân giải, mm — bỏ trống để tự tính).
4. Kết quả nằm trong thư mục `MKProbe_<tên file>` cạnh file gốc:
   - `probe_report.txt` — báo cáo (gửi file này cho Claude)
   - `mesh.obj` — lưới tam giác (mở thử bằng Windows 3D Viewer hoặc kéo vào MK Model Viewer)
   - `faces.json` — các mặt trụ và đường kính
   - `edges_*.obj` — cạnh CAD của khối đầu tiên

## Tự build lại (nếu prebuilt lỗi phiên bản)
```
dotnet build MKProbe.csproj -c Release -p:InventorDir="C:\Program Files\Autodesk\Inventor 2027" -o prebuilt
```
