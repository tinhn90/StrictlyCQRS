# Shop.Net9: ví dụ Strictly.CQRS trên .NET 9

Web API quản lý đơn hàng dùng [Strictly.CQRS](https://www.nuget.org/packages/Strictly.CQRS) `0.3.0-preview` từ nuget.org,
dựng theo cách tổ chức một solution .NET 9 thật. Thư mục này độc lập: copy ra làm repo riêng được.

## Cấu hình solution

| File | Tác dụng |
|---|---|
| `global.json` | Dùng .NET SDK 9 |
| `Directory.Build.props` | `net9.0`, nullable, analyzer `latest-recommended`, áp dụng `.editorconfig` khi build, warning = error |
| `Directory.Packages.props` | **Central Package Management**: version mọi package khai báo một chỗ, `.csproj` không ghi version |
| `.editorconfig` | Code style + naming (`_camelCase` field, file-scoped namespace, bỏ using thừa...) và **STRICT001 = error** |
| `nuget.config` | Chỉ lấy package từ nuget.org |

Vì `EnforceCodeStyleInBuild` + `TreatWarningsAsErrors`, vi phạm style là **build lỗi**, không chỉ gạch chân trong IDE.

## Cấu trúc

```
src/Shop.Application/            chỉ tham chiếu Strictly.CQRS.Abstractions
  Features/Orders/CreateOrder.cs command + validator + handler (cùng 1 file), xóa cache, publish event
  Features/Orders/CancelOrder.cs command không trả về gì
  Features/Orders/GetOrder.cs    query có cache (ICacheableQuery)
  Features/Orders/ListOrders.cs  query có cache
  Features/Orders/OrderPlaced.cs notification + 2 handler
  Behaviors/AuditBehavior.cs     chỉ chạy cho command     (where TRequest : IBaseCommand)
  Behaviors/CachingBehavior.cs   chỉ chạy cho query cache (where TRequest : IBaseQuery, ICacheableQuery) dùng HybridCache
src/Shop.Api/
  Program.cs                     AddStrictlyCqrs, HybridCache, OpenAPI, ProblemDetails
  Endpoints/OrderEndpoints.cs    Minimal API với TypedResults
  Infrastructure/...Handler.cs   IExceptionHandler: ValidationException → 400, NotFoundException → 404
  Shop.http                      các request để bấm thử
tests/Shop.Tests/                test handler trực tiếp + test API (WebApplicationFactory)
```

Pipeline cho mỗi request: `Logging → Validation → Audit (command) → Caching (query có cache) → handler`.

## Chạy

```bash
dotnet run --project src/Shop.Api
```

- Mở `src/Shop.Api/Shop.http` trong Visual Studio / Rider / VS Code (REST Client) và bấm **Send Request**.
- OpenAPI: http://localhost:5090/openapi/v1.json
- Console: gọi `GET /orders/{id}` hai lần, lần hai `Handled GetOrder in 0.1 ms` là lấy từ cache.

```bash
dotnet test
```

## Thử "Go to Definition"

1. Build một lần để IDE nạp source generator.
2. Trong `Endpoints/OrderEndpoints.cs`, đặt con trỏ vào `Send` trong `sender.Send(command, ct)` và bấm **F12**:
   mở overload được sinh. Ngay trên `Send` có `[HandledBy(typeof(CreateOrderHandler))]`: Ctrl+Click (hoặc F12) vào `CreateOrderHandler` là tới handler.
3. Rê chuột lên `Send`: tooltip hiện tên handler.

## Thử analyzer và .editorconfig

- Chuyển `CancelOrderHandler` sang file khác → **STRICT001** (ở đây là error).
- Thêm handler thứ hai cho `GetOrder` → **STRICT003**.
- Đổi `_orders` trong `OrderStore` thành `orders` → **IDE1006** (naming).
- Thêm một `using` không dùng → **IDE0005**.
