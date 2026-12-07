# Add-in MK Kit cho Inventor

Sau khi cài, mỗi lần mở Inventor sẽ có tab **MK Kit** trên ribbon của môi trường Part và Assembly,
trong đó có nút **Xuất cho Viewer** (tạo `<Tên>.obj` + `<Tên>.json` cạnh file đang mở).

## Cần có
- Autodesk Inventor (2025+ build .NET 8; 2024 trở xuống build .NET Framework 4.8 — tự nhận).
- **.NET 8 SDK x64**: https://dotnet.microsoft.com/download (chọn ".NET 8.0 SDK", Windows x64).

## Cài
1. Đóng Inventor.
2. Nhấp đúp `CAI_DAT.bat` trong thư mục này.
3. Mở Inventor, mở file .ipt/.iam → tab **MK Kit** → **Xuất cho Viewer**.

Nếu không thấy tab: Tools > Add-Ins, tìm "MK Kit", tích **Loaded/Unloaded** và **Load Automatically**.

## Gỡ
Đóng Inventor, nhấp đúp `GO_CAI_DAT.bat`.

## Thêm công cụ mới vào MK Kit
Thêm ButtonDefinition trong `StandardAddInServer.cs` và đặt vào panel mới của tab "MK Kit".
