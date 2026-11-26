# Briefing của Tech Lead — 19/11/2026 (đọc trước khi làm)

Repo: `D:\app\phongtot-chat` (git đã init, CHƯA commit — không agent nào được commit).
Đặc tả gốc: `PROMPT_PhongTot_Chat.md`. Team & vùng sở hữu: `docs/TEAM.md`. Vai trò của bạn: `.claude/agents/<tên-agent>.md`.
Mockup: `design/*.png` (dùng Read để xem ảnh).

## Quyết định của người dùng (ghi đè PROMPT)
1. **Backend dùng .NET 8** (`net8.0`) — người dùng yêu cầu rõ, để đồng bộ với pfr-api (ASP.NET Core 8). PROMPT ghi .NET 10 → BỎ QUA điểm đó.
   TargetFramework đặt tập trung ở `Directory.Build.props` (đổi 1 dòng là lên net10.0). Ghi chú rủi ro: .NET 8 hết hỗ trợ 10/11/2026 → ADR + DECISIONS.
   Package NuGet phải chọn bản tương thích net8 (đã khai báo trong `Directory.Packages.props` — Central Package Management, thêm gói mới phải thêm ở đó + ghi lý do vào `docs/DECISIONS.md`).
2. **Frontend Angular** (CLI multi-project workspace hoặc Nx — frontend-angular chọn và ghi ADR).
3. **Liên thông pfr-api** (`D:\app\pfr-api`, CHỈ ĐỌC, không sửa repo đó) để lấy thông tin tài khoản.

## Sự thật về pfr-api (đã khảo sát)
- JWT do SSO Phòng Tốt cấp (`HdyConfig.UrlSSO + /User/Login`), **HS256**, khóa `Jwt:Key`, `Issuer = Audience = "https://phongtot.com"`. pfr-api KHÔNG validate lifetime (chat thì PHẢI validate `exp`).
- Claim thật: `nameid` (UserId), `unique_name` (UserName), `given_name` (họ tên), `roles` (chuỗi JSON array, vd `["Agent"]`), `role`, `avatar`, `phone_number`/`mobile`, `email`. Có thể không có `sub`, không có `app`.
  → Chat: UserId = `sub` ?? `nameid`; tên = `name` ?? `given_name` ?? `unique_name`.
- AppType của pfr-api là chuỗi: `PFR` (khách thuê = Customer 1), `PFP` (Pro/môi giới = Broker 2), `PFH` (Host = 3), `PFW` (Work/admin = 4).
  Suy từ role (`Hdy.Core.Common.AppTypes.FromRoles`): `Agent`→PFP, `Owner`→PFH, `Admin|Manager|Management|Salesman|Leader|Digman`→PFW, còn lại→PFR.
  → Chat: app lấy từ claim `app` nếu có; nếu không, client gửi header `X-App-Type` (hoặc query `app` cho Hub) = PFR|PFP|PFH|PFW|customer|broker|host|admin; server KIỂM TRA tài khoản có role cho app đó (Customer luôn được). Không có gì → suy theo role như pfr-api.
- Route MVC kiểu `/{controller}/{action}`: `GET /User/GetProfile?userName=`, `GET /User/Autocomplete?...`, `GET /User/SearchUser`, `GET /Building/Detail?id=`, `GET /Building/SearchBuilding`.
  Response dạng `ReturnResult { IsSuccess, Message, Data }` (PascalCase, `Data` dynamic) → parse lỏng bằng `JsonElement`, không phân biệt hoa thường; lỗi/timeout → trả null (đã có snapshot trong DB).
- Cấu hình chat: `PhongTot:ApiBaseUrl`, `PhongTot:ServiceToken` (env). Dev: `PhongTot:UseFake=true` → Fake*.

## Môi trường máy này
- `dotnet` KHÔNG có trong PATH: dùng `export PATH="/c/Program Files/dotnet:$PATH"` (bash) — SDK 11.0.100, có runtime .NET 8.0.34 và 10 (đính chính: CÓ runtime 8).
  → build `net8.0` được; để CHẠY app/test đặt `DOTNET_ROLL_FORWARD=Major`.
- NuGet online OK. **KHÔNG có node/npm, KHÔNG có docker** → frontend/devops viết file cẩn thận, không chạy được `npm`/`ng`/`docker`; ghi rõ "chưa chạy" trong handoff.
- `TreatWarningsAsErrors=true` + SonarAnalyzer + Meziantou + `AnalysisLevel=latest-recommended`. Tắt rule chỉ bằng `.editorconfig` theo path, kèm comment lý do (không `#pragma` vô cớ).
- Heredoc bash đôi khi làm hỏng `\\` → ưu tiên tool Write/Edit cho file mã nguồn.

## Đã có (Tech Lead đã viết — hợp đồng, KHÔNG đổi chữ ký nếu không báo Tech Lead)
- `backend/src/PhongTot.Chat.Domain/**` — entity, enum, value object (build sạch).
- `backend/src/PhongTot.Chat.Application/`:
  - `Abstractions/IChatDbContext.cs` (phía ghi), `IReadDb.cs` (phía đọc Dapper), `Ports.cs` (IClock, ICurrentUser, IFileStorage, IFileUrlSigner, IPushSender, IRealtimeNotifier, IPresenceTracker, IBackgroundJobs, IRoomCatalog, IAppointmentGateway, IDepositGateway, IUserDirectory).
  - `Common/` (Result<T>, Error, Actor, SupportIdentity), `Policies/ChatPolicy.cs`.
  - Use case xong: Participants (EnsureParticipant, ParticipantResolver), Conversations (Start, GetMy, Get, ConversationOpener), Messages (Send, MarkRead, GetMessages, Sync, UnreadCount, PayloadNormalizer), Files (Upload, GetDownloadUrl, SignFileUrls, ServeFile, CleanupOrphanFiles, FileSignature), Moderation/AutoModerator.
  - `Admin/AdminDtos.cs`.
- Khung csproj: Infrastructure, Api, UnitTests, IntegrationTests (đã thêm vào `backend/PhongTot.Chat.sln`).

## Quy ước chung
- Handler: class thường tên `*Handler`, method `HandleAsync(Actor actor, TCommand cmd, CancellationToken ct)` trả `Result<T>`. Không MediatR. Đăng ký DI bằng quét assembly class kết thúc `Handler` + validators FluentValidation.
- Chữ ký URL file: `/files/{key}?p={participantId}&exp=&sig=&dl=` (HMAC-SHA256 trên `key|p|exp|dl`), hạn 15 phút.
- SignalR group `conv:{conversationId}` và `user:{participantId}`. Sự kiện server→client: `message`, `messageUpdated`, `read`, `typing`, `conversationUpdated`, `presence`, `forceLogout`.
- Kết thúc: ghi `docs/handoff/20261119-<agent>.md` (Đã làm · File thay đổi · Lệnh đã chạy & kết quả · Việc còn lại · Cần ai làm gì).
