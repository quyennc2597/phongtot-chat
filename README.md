# Phòng Tốt Chat

Tính năng nhắn tin dùng chung cho hệ sinh thái Phòng Tốt — nhúng vào web Phòng Tốt, 3 app mobile (Khách, Pro, Host — qua WebView) và app quản trị Phòng Tốt for Work. Dùng chung tài khoản / JWT với **pfr-api**.

| Phần | Công nghệ | Thư mục |
|---|---|---|
| Backend | ASP.NET Core **.NET 8**, SignalR, EF Core + Dapper, SQL Server, Hangfire, tusdotnet, FCM | `Core/`, `Business/`, `Presentations/Chat` |
| Frontend | Vue 3 + Vite (ADR-0026) — `chat-web`, `admin`, lib dùng chung `chat-core` / `chat-ui` / `chat-feature` | `Presentations/Chat/wwwroot/apps/` |
| Cầu nối mobile | `@phongtot/pt-bridge` (WebView ↔ React Native) | `Presentations/Chat/wwwroot/apps/libs/pt-bridge`, `docs/MOBILE_INTEGRATION.md` |

## Cấu trúc — giống cp-pt ([ADR-0028](docs/adr/0028-cau-truc-kieu-cp-pt.md), D-039)

```
Chat.sln
├─ 1.Core
│  ├─ Core/Hdy.Core.Common       Hdy.Common      enum, hằng số, DbTime, AuditUser
│  ├─ Core/Hdy.Core.Domain       Hdy.Domain      Entities (AuditableEntity), ValueObjects, Exceptions, EntityMaps, Context/ChatDbContext, Seed
│  ├─ Core/Hdy.Core.Dto          Hdy.Dto         Models (DTO đọc, báo cáo)
│  └─ Core/Hdy.Core.Repository   Hdy.Repository  Repositories/<Nghiệp vụ>/I*Repository + *RepositoryImpl ← MỌI câu SQL ở đây, IUnitOfWork, Storage
├─ 2.Business
│  └─ Business/Hdy.Service       Hdy.Service     ConversationService, MessageService, … + ChatPolicy, Validators, tích hợp pfr-api/FCM/Hangfire
├─ 3.Presentations
│  └─ Presentations/Chat         Chat            Endpoints (Minimal API), ChatHub (/hubs/chat), Auth, Middleware
│                                                + wwwroot/apps: mã nguồn Vue (npm workspace chat-web, admin, libs/*)
└─ 4.Tests                       tests/Chat.UnitTests, tests/Chat.IntegrationTests
dbchanglog/                      script SQL thay đổi DB (không dùng EF migrations) — docs/database/README.md
```
Quy tắc được kiểm tra tự động bởi `ArchitectureTests`. Quy tắc code cho người và AI: [AGENTS.md](AGENTS.md).

## Chạy bằng Visual Studio (1 app .NET 8: backend + giao diện)

1. Mở **`Chat.sln`** ở thư mục gốc (Visual Studio 2022 17.8+, có workload ASP.NET).
2. Project chạy: **Chat** (thư mục 3.Presentations), profile **"Phòng Tốt Chat"** (SQL Server `.\SQLEXPRESS`, cổng 5080).
   Mọi cấu hình (chuỗi kết nối DB, khoá dev…) lấy từ `appsettings.Development.json`; production từ `appsettings.Production.json` cạnh file .exe.
   Đổi DB (vd SQL trong Docker) thì sửa `ConnectionStrings:ChatDb` trong `appsettings.Development.json`.
3. Bấm **▶ / F5**. Lần build đầu tự build giao diện (cần Node.js ở `C:\Program Files\nodejs`); các lần sau chỉ build lại khi mã giao diện đổi.
   Trình duyệt mở `http://localhost:5080/` (web chat) — admin ở `http://localhost:5080/admin/`.
4. Đăng nhập bằng tài khoản Phòng Tốt thật (gọi `https://pfr.phongtot.com/User/Login` — `PhongTot:LoginBaseUrl`, ADR-0023).
   Muốn dùng tài khoản thử (`hoanganh`, `quocbao`, `thuha.admin`…, mật khẩu bất kỳ): đặt `PhongTot:LoginBaseUrl` rỗng.

VS Code: dùng cấu hình "▶ Phòng Tốt Chat" trong `.vscode/launch.json`.

## Chạy backend (máy dev)

Yêu cầu: .NET SDK 8+ (có runtime 8), SQL Server (Express/Developer hoặc Docker).

```powershell
dotnet tool restore
dotnet run --project Presentations/Chat      # http://localhost:5080 — DB trống thì tự tạo schema + seed (Development)
```
Chuỗi kết nối dev lấy từ `Presentations/Chat/appsettings.Development.json` (SQL Express cục bộ).
Hoặc dùng `scripts/dev.ps1` / `scripts/dev.sh`, hoặc Docker: `docker compose -f docker-compose.yml -f docker-compose.dev.yml up --build` (xem [OPERATIONS.md](docs/OPERATIONS.md)).

- Swagger/Scalar (Development): `http://localhost:5080/swagger`.
- **Token dev**: `GET /dev/token?userId=seed-customer-hoanganh&app=customer` — chỉ bật khi Development **và** `DevAuth:Enabled=true` **và** `PhongTot:UseFake=true` **và** khóa ký bắt đầu `DEV-ONLY-` (ADR-0015). Danh sách người dùng mẫu: [DATA_MODEL.md](docs/DATA_MODEL.md#seed) (vd. `seed-broker-tuan`/broker, `seed-host-lan`/host, `seed-admin-thuha`/admin).
- Thay đổi DB: viết script SQL mới trong `dbchanglog/` + sửa entity / EntityMaps — xem [docs/database/README.md](docs/database/README.md).

### Kiểm tra trước khi báo xong
```bash
dotnet build Chat.sln -warnaserror
dotnet format Chat.sln --verify-no-changes
dotnet test Chat.sln     # integration test dùng SQL Express cục bộ (CHAT_TEST_SQL) hoặc Testcontainers
```

## Chạy frontend
Yêu cầu Node.js 20+.
```bash
cd Presentations/Chat/wwwroot/apps
npm install
npm run gen:api            # sinh libs/api-client bằng NSwag từ OPENAPI_URL (mặc định http://localhost:5080/swagger/v1/swagger.json)
npm run start:chat-web     # http://localhost:4200  (?app=customer|broker|host, ?embed=1 để ẩn tab bar khi nhúng WebView)
npm run start:admin        # http://localhost:4300
npm run lint && npm run typecheck && npm run test && npm run stylelint && npm run build
```
Workspace Vue 3 + Vite nhiều app/lib (không Nx — ADR-0026), nên lệnh là `npm run ...` thay cho `nx serve`.

## Liên thông pfr-api (tài khoản Phòng Tốt)
Chat **không có màn đăng nhập riêng** — kiểm tra JWT do SSO Phòng Tốt cấp (cùng khóa với pfr-api).
| Cấu hình (biến môi trường) | Giá trị |
|---|---|
| `Jwt__Algorithm` | `HS256` (như pfr-api) hoặc `RS256` + `Jwt__Authority` (JWKS) |
| `Jwt__Issuer`, `Jwt__Audience` | `https://phongtot.com` (thêm issuer khác qua `Jwt__Issuers__0`, …) |
| `Jwt__SigningKey` | = `Jwt:Key` của pfr-api (≥ 32 byte) |
| `PhongTot__ApiBaseUrl`, `PhongTot__ServiceToken` | URL pfr-api + token máy-với-máy để lấy hồ sơ tài khoản, phòng |
| `PhongTot__UseFake` | `false` ở môi trường thật |

Claim dùng: `sub`/`nameid` → UserId, `given_name`/`name` → tên, `unique_name` → UserName, `roles` → vai trò. App (Khách/Pro/Host/Work) lấy từ claim `app`, hoặc header `X-App-Type` (`PFR|PFP|PFH|PFW`) có kiểm tra role. Chi tiết: [ADR-0003](docs/adr/), [ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Mở rộng sau này
- **Redis / nhiều máy chủ**: presence & typing đang trong bộ nhớ (`IPresenceTracker`) → thay cài đặt, và `AddSignalR().AddStackExchangeRedis(...)`.
- **Azure SignalR**: `AddSignalR().AddAzureSignalR(...)` — không đổi nghiệp vụ.
- **MinIO**: cài `MinioStorage : IFileStorage` ở tầng Repository, chép file bằng `mc mirror` giữ nguyên key — [MIGRATE_TO_MINIO.md](docs/MIGRATE_TO_MINIO.md).
- **.NET 10**: đổi `TargetFramework` trong `Directory.Build.props` + nâng gói trong `Directory.Packages.props` (.NET 8 đã hết hỗ trợ 10/11/2026 — ADR-0002).

## Tài liệu
[ARCHITECTURE](docs/ARCHITECTURE.md) · [DECISIONS](docs/DECISIONS.md) & [ADR](docs/adr/) · [DATA_MODEL](docs/DATA_MODEL.md) · [BACKLOG](docs/BACKLOG.md) · [OPEN_QUESTIONS](docs/OPEN_QUESTIONS.md) · [TEST_PLAN](docs/TEST_PLAN.md) · [OPERATIONS](docs/OPERATIONS.md) · [MOBILE_INTEGRATION](docs/MOBILE_INTEGRATION.md) · [AI_TOOLING](docs/AI_TOOLING.md) · [TEAM](docs/TEAM.md) · [RELEASE_NOTES](docs/RELEASE_NOTES.md)
"# pt-chat" 
