# Shop: ví dụ dùng Strictly.CQRS

Web API nhỏ quản lý đơn hàng, dùng package [Strictly.CQRS](https://www.nuget.org/packages/Strictly.CQRS) bản `0.3.0-preview` từ nuget.org.
Thư mục này độc lập, có thể copy ra làm repo riêng.

## Cấu trúc

```
src/Shop.Application/      chỉ tham chiếu Strictly.CQRS.Abstractions
  Orders/CreateOrder.cs    command + validator + handler (cùng 1 file)
  Orders/CancelOrder.cs    command không trả về gì
  Orders/GetOrder.cs       query
  Orders/ListOrders.cs     query
  Orders/OrderPlaced.cs    notification + 2 handler
  AuditBehavior.cs         behavior chỉ chạy cho command (where TRequest : IBaseCommand)
src/Shop.Api/              Strictly.CQRS + Strictly.CQRS.FluentValidation
  Program.cs               đăng ký AddStrictlyCqrs, các endpoint
  Shop.http                các request để bấm thử
tests/Shop.Tests/          test handler trực tiếp + test API
```

## Chạy

Cần .NET SDK 8 trở lên.

```bash
dotnet run --project src/Shop.Api
```

Mở `src/Shop.Api/Shop.http` trong Visual Studio, Rider hoặc VS Code (cài REST Client), bấm **Send Request** từng cái.
Xem console để thấy thứ tự chạy: Logging → Validation → Audit (chỉ command) → handler → các notification handler.

```bash
dotnet test
```

## Thử "Go to Definition"

1. Mở solution, build một lần (để IDE nạp source generator).
2. Trong `src/Shop.Api/Program.cs`, đặt con trỏ vào chữ `Send` ở dòng `sender.Send(command, ct)` và bấm **F12**:
   mở ra overload được sinh. Ngay trên `Send` có `[HandledBy(typeof(CreateOrderHandler))]`: Ctrl+Click (hoặc F12) vào `CreateOrderHandler` là tới handler.
3. Rê chuột lên `Send`: tooltip hiện tên handler, bấm được.
4. F12 vào `CreateOrder`: handler nằm ngay dưới trong cùng file.

## Thử analyzer

- Chuyển `CancelOrderHandler` sang file khác: cảnh báo **STRICT001**.
- Thêm `, IQuery<int>` vào `record CancelOrder`: lỗi **STRICT002**.
- Copy `GetOrderHandler` thành class thứ hai cũng xử lý `GetOrder`: lỗi **STRICT003** khi build.
