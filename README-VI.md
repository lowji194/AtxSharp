# AtxSharp v2 — Thư viện Android Automation C#

[![Core CI](https://github.com/lowji194/AtxSharp/actions/workflows/core-ci.yml/badge.svg)](https://github.com/lowji194/AtxSharp/actions/workflows/core-ci.yml)
[English](README.md) · [Tài liệu API](docs/V2.md) · [Phiên bản cũ](https://github.com/lowji194/AtxSharp/tree/legacy/v1)

AtxSharp là thư viện C# điều khiển thiết bị và kiểm thử giao diện Android được cấp quyền thông qua ADB.

**Phiên bản 2.0.0-preview.2**, sử dụng API bất đồng bộ, không yêu cầu Appium Server, Python, root hay atx-agent cũ.

## Quản lý đa thiết bị

Dùng một DeviceManager chung, giới hạn số workflow song song và khóa theo serial. Xem [hướng dẫn đa thiết bị](docs/MultiDevice.md).

## Chức năng

- Liệt kê thiết bị, kiểm tra online, định tuyến lệnh theo serial.
- Đọc cây XML giao diện, tìm element qua ID, text, class, description và XPath.
- Kiểm tra Bounds, touch, long tap, swipe, Back, Home.
- Tìm đúng một element khả dụng rồi touch theo tọa độ trong cùng thao tác driver.
- Mở liên kết HTTP(S), chụp màn hình PNG.
- Kích thước màn hình được cấu hình, timeout, cancellation.
- Kiểm thử hồi quy và CI Windows/Linux.

## Cài đặt và chạy kiểm thử

Yêu cầu .NET 8 SDK trở lên, Android SDK Platform Tools và kết nối ADB đã xác thực.

```sh
dotnet build src/AtxSharp.Core/AtxSharp.Core.csproj -c Release
dotnet run --project tests/AtxSharp.Core.SmokeTests -c Release
```

Thêm project reference đến AtxSharp.Core rồi sử dụng:

```csharp
using AtxSharp.Core;

var manager = new DeviceManager(new AdbTransport());
var driver = manager.Open("YOUR_AUTHORIZED_DEVICE_SERIAL");
await driver.TapAsync(By.Id("com.example:id/confirm"));
await File.WriteAllBytesAsync("screen.png", await driver.ScreenshotAsync());
```

Thay serial và resource ID bằng dữ liệu của ứng dụng kiểm thử của bạn. Dùng một driver cho mỗi thiết bị. Kiểm tra trạng thái giao diện sau mỗi thao tác.

## Chuyển từ v1 sang v2

Bản cũ được giữ tại branch [legacy/v1](https://github.com/lowji194/AtxSharp/tree/legacy/v1). API v2 thay thế AtxAgentDriver bằng AndroidDriver; không tương thích trực tiếp với code v1. XPath dùng cấu trúc XML Android gốc. Xem [hướng dẫn chi tiết](docs/V2.md).

## Giới hạn

Đây là bản preview, chưa nghiệm thu điện thoại thật. Cơ chế dump XML bằng ADB có thể chậm hoặc lỗi trên màn hình bận. Chưa có backend UIAutomator2 thường trực, nhập Unicode, live view, backup manager hoặc giao diện desktop. Không bảo đảm tương thích với mọi ứng dụng.

Giấy phép MIT.

---

## Ủng hộ phát triển

<div align="center">

<a href="https://theloi.io.vn/pay/"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/header-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/header-light.svg?lang=vi" alt="Ủng hộ phát triển mã nguồn mở" width="100%"></picture></a>

<a href="https://theloi.io.vn/pay/?tier=banh-mi"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/banh-mi-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/banh-mi-light.svg?lang=vi" alt="Mời cái bánh mì – 10.000đ" width="48%"></picture></a>
<a href="https://theloi.io.vn/pay/?tier=ca-phe"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/ca-phe-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/ca-phe-light.svg?lang=vi" alt="Mời cốc cà phê – 25.000đ" width="48%"></picture></a>

<a href="https://theloi.io.vn/pay/?tier=pho"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/pho-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/pho-light.svg?lang=vi" alt="Mời bát phở – 50.000đ" width="48%"></picture></a>
<a href="https://theloi.io.vn/pay/?tier=bua-an"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/bua-an-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/bua-an-light.svg?lang=vi" alt="Mời bữa ăn ngon – 100.000đ" width="48%"></picture></a>

<a href="https://theloi.io.vn/pay/?tier=tuy-tam"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/tuy-tam-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/tuy-tam-light.svg?lang=vi" alt="Ủng hộ tùy tâm" width="48%"></picture></a>

<a href="https://theloi.io.vn/pay/"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/footer-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/footer-light.svg?lang=vi" alt="VietQR, PayPal và USDT" width="100%"></picture></a>

</div>
