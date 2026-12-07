# Xuất mô hình Inventor cho MK Model Viewer (chế độ ngoại tuyến)

## Cài rule (một lần)
1. Inventor > tab **Manage** > nhóm iLogic > **iLogic Browser**.
2. Thẻ **External Rules** > chuột phải > **Add External Rule** > chọn file `XuatChoViewer.iLogic.vb`.
   (Hoặc: thẻ **Rules** > chuột phải > **Add Rule**, đặt tên `XuatChoViewer`, dán toàn bộ code vào > **Save & Run**.)

## Dùng
1. Mở file .iam hoặc .ipt đã lưu.
2. Trong iLogic Browser, chuột phải `XuatChoViewer` > **Run Rule**.
3. Cạnh file Inventor sẽ có `<Tên>.obj` (mô hình, mm) và `<Tên>.json` (iProperties).
4. Mở MK Model Viewer > Chế độ ngoại tuyến > kéo **cả 2 file** vào trang.

## Dữ liệu được lấy
| Viewer | iProperties Inventor |
|---|---|
| Mã | Project > Part Number |
| Tên | Project > Description (trống thì dùng Title / tên file) |
| Vật liệu | Material của chi tiết |
| Khối lượng | Physical > Mass (kg) |
| Người thiết kế / kiểm tra | Project > Designer / Status > Checked By |
| Revision | Summary > Revision Number |
| Ghi chú | Summary > Comments |
| Dung sai | Custom: tên chứa "Dung sai", "Tolerance", "Lắp ghép" (vd `Dung sai lỗ Ø25` = `H7`) |
| Nhám bề mặt | Custom: tên chứa "Nhám" hoặc "Roughness" (vd `Nhám` = `Ra 1.6`) |

## Mẹo
- Mô hình quá nặng: tăng `tol` trong code (0.01 → 0.05). Cần mịn hơn: giảm xuống 0.005.
- Chi tiết bị ẩn hoặc Suppress sẽ không được xuất.
