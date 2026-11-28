# EQX WMX I/O read-only test

Console test này kết nối WMX3 và theo dõi toàn bộ 352 logical I/O (theo định nghĩa `EInput` của dự án).

Project được khóa ở nền tảng `x64`; chương trình sẽ dừng ngay nếu process đang chạy không phải 64-bit.

- Input được đọc bằng `Io.GetInBit`.
- Output chỉ được đọc bằng `Io.GetOutBit`.
- Chương trình không gọi `Io.SetOutBit`.

## Chạy

```powershell
dotnet run --project .\EQX.InOut.WmxIo.ConsoleTest.csproj -c Debug
```

Chạy với cờ ẩn các pin SPARE không hoạt động ở lần quét đầu (chỉ in khi có tín hiệu thay đổi):

```powershell
dotnet run --project .\EQX.InOut.WmxIo.ConsoleTest.csproj -c Debug -- --hide-spares
```

Nếu WMX3 được cài ở thư mục khác:

```powershell
dotnet run --project .\EQX.InOut.WmxIo.ConsoleTest.csproj -c Debug -- --runtime="D:\Path\To\WMX3"
```

Nhấn `Ctrl+C` để dừng. Lần quét đầu tiên in toàn bộ I/O; các lần sau chỉ in những tín hiệu thay đổi.

Project build ở chế độ x64 và cần ba file:

- `WMX3Api_CLRLib.dll`
- `IOApi_CLRLib.dll`
- `IMDll.dll`

Mặc định, `WmxLibDir` được cấu hình ở `Directory.Build.props` của AZS và trỏ tới
`EQX.Motion\EQX.Motion\ByVendor\WMX\Dll`. Khi build riêng submodule, có thể chỉ
định thư mục bằng tham số:

```powershell
dotnet build .\EQX.InOut.WmxIo.ConsoleTest.csproj -c Debug -p:Platform=x64 -p:WmxLibDir="D:\Path\To\WmxLib"
```

Khi build trong AZS, project luôn lấy DLL từ bộ chuẩn trong `EQX.Motion` và copy
vào output. Trước khi gọi
`CreateDevice`, chương trình hiển thị kiến trúc process, phiên bản và SHA-256 của
từng DLL. Nếu DLL output không khớp WMX Runtime, chương trình dừng với mã thoát 4.

## Nếu gặp WMX error 257

Mã 257 là `ImNullPointerError` và xuất hiện tại `CreateDevice`, trước bước đọc I/O.

1. Đóng EquipmentStacker, các sample WMX và mọi chương trình khác đang dùng WMX.
2. Trên WMX3 Agent, chuyển cả Engine và Communication về OFF.
3. Không bật Engine thủ công; chỉ chạy một bản test x64 để ứng dụng tự gọi
   `CreateDevice` rồi `StartCommunication`.
4. Chọn `Rebuild` cấu hình x64 để ba DLL trong output được thay bằng đúng bản của
   WMX Runtime trên máy.
5. Nếu vẫn lỗi, chạy sample x64 `01_CreateDevice` hoặc `02_StartCommunication`
   đi kèm đúng bộ WMX đang cài. Nếu sample chính hãng cũng lỗi 257 thì cần xử lý
   trạng thái/cấu hình WMX Runtime trước, chưa liên quan đến `GetInBit`/`GetOutBit`.

## Trình tự kết nối

`WmxIoRuntime.Connect()` giữ cùng trình tự với sample chính hãng
`02_StartCommunication.cs` đi kèm WMX SDK:

1. `CreateDevice(path, DeviceTypeNormal, 0xFFFFFFFF)`.
2. `SetDeviceName(...)`.
3. Tối đa 100 lần gọi `StartCommunication(0xFFFFFFFF)` rồi đọc
   `GetEngineStatus`.
4. Khi trạng thái là `Communicating`, tạo module `Io` để đọc input/output.

Khi ngắt kết nối, runtime gọi `StopCommunication(0xFFFFFFFF)`, `CloseDevice()`
và `Dispose()` theo đúng sample.
