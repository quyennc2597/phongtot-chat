# Handoff — solution-architect — 19/11/2026 (giai đoạn 0)

## Đã làm
- `AGENTS.md` (nguồn quy tắc duy nhất, đủ 7 mục PROMPT 16.2 + bối cảnh .NET 8/Angular/pfr-api + mục Giao tiếp). "Định nghĩa XONG" ghi rõ PATH `C:\Program Files\dotnet`, `DOTNET_ROLL_FORWARD=Major`, cách xử lý khi thiếu Docker/node.
- `CLAUDE.md` (trỏ AGENTS.md, lệnh build/test, cách gọi `/build-phongtot-chat`), `.cursor/rules/{00-agents,10-backend,20-frontend}.mdc` (chỉ tham chiếu AGENTS.md).
- `docs/ARCHITECTURE.md`: Mermaid tổng thể (vẽ lại `design/Architecture.png`, .NET 8 + pfr-api), sơ đồ lớp + bảng port→hiện thực, luồng auth JWT pfr-api, luồng gửi tin, luồng file ký URL theo participant, realtime/sync, bảng sẵn sàng Redis/Azure SignalR/MinIO/.NET 10.
- `docs/DECISIONS.md` (D-001…D-011 + bảng thư viện ngoài danh sách PROMPT) và ADR 0001–0010.
- Rà soát hợp đồng `Application/Abstractions/*`, `Policies/ChatPolicy.cs` (và các handler gọi chúng) — KHÔNG sửa mã, kết quả ở mục "Cần Tech Lead quyết".

## File thay đổi (tạo mới)
- `AGENTS.md`, `CLAUDE.md`, `.cursor/rules/00-agents.mdc`, `.cursor/rules/10-backend.mdc`, `.cursor/rules/20-frontend.mdc`
- `docs/ARCHITECTURE.md`, `docs/DECISIONS.md`
- `docs/adr/0001-modular-monolith-clean-architecture.md`, `0002-dotnet8-thay-dotnet10.md`, `0003-lien-thong-pfr-api.md`, `0004-ichatdbcontext-khong-lo-dbset.md`, `0005-signalrnotifier-o-api.md`, `0006-url-file-ky-theo-participant.md`, `0007-conversation-id-sequentialguid.md`, `0008-api-client-nswag.md`, `0009-signalr-khong-redis.md`, `0010-file-o-dia-may-chu.md`

## Lệnh đã chạy & kết quả
- Chỉ đọc file (ls/grep/cat). Không build/test — không sửa mã nguồn. MCP microsoft-learn/angular-cli không có trong phiên này → các khẳng định API .NET 8 (OpenApi không sinh document trên net8, cần Swashbuckle) dựa trên kiến thức, cần backend xác nhận khi dựng Program.cs.

## Việc còn lại
- ADR-0011 chọn workspace Nx/Angular CLI → **frontend-angular** viết, Architect duyệt; cập nhật lệnh frontend trong AGENTS.md nếu chọn Angular CLI.
- ADR webview-bridge (theo vai trò cũ "0004-webview-bridge") → làm cùng **mobile-integration** ở giai đoạn 5 (số kế tiếp).
- `ArchitectureTests.cs`: vai trò Architect ghi "viết", nhưng `docs/TEAM.md` giao `backend/tests/**` cho QA → Tech Lead chỉ định (đề xuất: QA viết theo AGENTS.md mục 1 + ADR-0005: chỉ Api được tham chiếu SignalR; Endpoint không gọi `DbContext`; handler hậu tố `Handler`).
- **devops**: thêm dotnet tool `swashbuckle.aspnetcore.cli` (`.config/dotnet-tools.json`) + bước CI so sánh api-client (ADR-0008); CI dùng SDK/runtime 8 thật (`global.json` hiện `8.0.400` + `rollForward: latestMajor` → máy này chạy SDK 11).
- **backend-dotnet**: Program.cs phải khởi động được khi chạy `dotnet swagger tofile` (không DB/Hangfire); sửa comment sai trong `SequentialGuid.cs` ("1/300 giây" → thực tế ms).

## Cần Tech Lead quyết (rà soát hợp đồng — chưa sửa mã)
1. **ChatPolicy.CanSend không xét trạng thái**: hội thoại `Locked`/participant `Restricted` hiện chỉ chặn bằng `DomainException` ném từ `Conversation.AddMessage`/`EnsureCanSend` (exception thay vì `Result`). Đề xuất thêm `ChatPolicy.CheckSend(actor, sender, conversation) → Error?` (locked, restricted/banned) để handler trả 403 có `code`; nếu giữ exception thì middleware phải map `DomainException` → ProblemDetails 403/409.
2. **CheckStartDirect thiếu**: (a) không kiểm tra trạng thái người nhận (Banned); (b) không kiểm tra chặn — `ConversationOpener` mở được hội thoại với người đã chặn mình (chỉ chặn khi gửi). Quyết: cho mở nhưng không gửi, hay từ chối ngay (`blocked`)?
3. **Hội thoại Direct do admin mở**: `CanSend` chỉ cho admin không-thành-viên gửi vào `Support`. Admin B không trả lời được hội thoại Direct do admin A mở với khách, dù phía khách thấy "Phòng Tốt Hỗ trợ". Quyết: hội thoại admin↔user là của chung đội admin (cho phép mọi admin gửi + tự join) hay của riêng admin tạo?
4. **ChatPolicy thiếu các quyết định cho use case giai đoạn sau**: `CanReport` (chỉ thành viên, không báo cáo tin của mình/tin hệ thống), `CanBlock` (có cho chặn "Phòng Tốt Hỗ trợ"/admin không?), `CanModerate` (admin + ghi AdminAuditLogs), `CanMonitor/JoinConversation`. `MarkRead` hiện kiểm tra thành viên trực tiếp (tương đương, chấp nhận được) — đề xuất gom vào ChatPolicy để test ma trận một chỗ.
5. **SendMessage tra trùng `ClientMsgId` TRƯỚC `CanRead`** → người không phải thành viên đoán được (conversationId, clientMsgId) sẽ nhận lại messageId/createdAt. Rủi ro thấp (GUID), nhưng trái "mọi thao tác qua ChatPolicy" — đề xuất kiểm tra sau CanRead hoặc so `duplicate.SenderParticipantId == actor.ParticipantId`.
6. **`IUserDirectory.GetProfileAsync(userId)` vs pfr-api `/User/GetProfile?userName=`**: pfr-api tra theo **userName**, còn `ChatParticipant` không lưu `UserName` (claim `unique_name`). Cần: (a) xác nhận pfr-api có endpoint theo Id, hoặc (b) thêm cột `UserName` vào `ChatParticipants` (DBA) + đổi chữ ký thành `GetProfileAsync(string userId, string? userName, ct)`.
7. **JWT RS256 + nhiều Issuer (PROMPT 5)**: pfr-api chỉ HS256 một issuer. Đề xuất: giữ cấu trúc config, hiện thực HS256 + nhánh RS256 (`Authority`) đơn giản, **không** làm multi-scheme `Issuers[]` cho tới khi có nhu cầu (ghi DECISIONS). Tech Lead xác nhận.
8. **`SignFileUrlsHandler`**: gọi `GetConversationAsync` trong vòng lặp theo từng hội thoại khác nhau (tối đa 100 key) — N+1 có giới hạn; đề xuất thêm `IReadDb`/`IChatDbContext` method kiểm tra thành viên theo lô. Đồng thời `FileKeyParser`/`LocalDiskStorage` phải chặn `..`/đường dẫn tuyệt đối (giao security-reviewer kiểm tra).
9. **.NET 8 đã EOL (10/11/2026, trước hôm nay)**: cần người dùng xác nhận mốc nâng cấp .NET 10 (cùng pfr-api) để ghi vào ADR-0002; CI `dotnet list package --vulnerable` có thể đỏ mà không vá được.
10. `IRealtimeNotifier` không có `Typing`/`Presence` (Hub phát trực tiếp — chấp nhận, vì đều ở Api); `IFileStorage.TryGetPhysicalPath` hơi lộ khái niệm đĩa — chấp nhận theo ADR-0010. Không cần đổi, chỉ ghi nhận.

## Cần ai làm gì
- **Tech Lead**: quyết mục 1–9 ở trên; chỉ định người viết ArchitectureTests.
- **backend-dotnet**: đọc ADR-0003/0005/0006/0008 trước khi làm Api (Auth, SignalRNotifier ở `Api/Realtime`, file endpoint, Swashbuckle).
- **dba-sqlserver**: ADR-0007 (`ValueGeneratedNever` cho `Conversation.Id`), ADR-0004 (map unique violation 2601/2627 → `UniqueConstraintViolationException`), mục 6 nếu thêm `UserName`.
- **frontend-angular**: ADR-0011 (workspace), ADR-0008 (interface tạm `// TODO(gen:api)`).
- **devops-engineer**: tool Swashbuckle CLI + CI api-client diff; CI SDK 8.

---

## Vòng 2 — đồng bộ quyết định Tech Lead #9–#31 (`20261119-tech-lead-decisions-1.md`)

### Đã làm
- ADR mới: `0011-frontend-angular-cli-workspace` (ghi nhận ADR-FE-001), `0012-pairkey-chung-doi-admin` (#2, #13), `0013-transaction-an-toan-khi-retry` (#17), `0014-enum-json-dang-so` (#20), `0015-dev-token-cung-hoa` (#26), `0016-quyen-theo-trang-thai-participant` (#1, #3, #25, #27, #29, #30), `0017-admin-roles` (#28), `0018-xuong-dong-lf-va-tooling-commit` (#10 + tooling npm gốc).
- `docs/DECISIONS.md`: D-011 chốt Angular CLI; D-012…D-018 (trỏ ADR); bảng mới D-019…D-033 cho các quyết định vận hành/hợp đồng #4–#7, #9, #11, #12, #15, #16, #18, #19, #21–#25, #31; bảng thư viện thêm npm gốc, đánh dấu OpenTelemetry phải nâng.
- Sửa ADR cũ: 0002 (máy có runtime 8.0.34, bỏ roll-forward), 0003 (mục "Sửa đổi sau": ValidIssuers, UserName, AdminRoles), 0006 (`Files:UrlSigningKey`, Banned, 404, giới hạn ký), 0008 (`gen:api` đọc `OPENAPI_URL`, bỏ phương án `dotnet swagger tofile`).
- `AGENTS.md`: bỏ `DOTNET_ROLL_FORWARD`; lệnh frontend chuyển sang npm scripts Angular CLI; thêm quy tắc: không logic quyền trong Hub/Endpoint/**tus callbacks**/job; transaction an toàn khi retry; enum số; backend là nguồn sự thật hợp đồng; ChatPolicy trước tra trùng ClientMsgId; Banned/Restricted; PairKey đội admin; JWT ValidIssuers + AdminRoles; Hub CloseOnAuthenticationExpiration; `/dev/token` 4 điều kiện; mã HTTP 404/413/415/201; StorageKey + RootPath; tus `/api/files/tus`; LF + hook commit. `CLAUDE.md`, `.cursor/rules/*.mdc`, `ARCHITECTURE.md` cập nhật tương ứng.

### Cần Tech Lead xác nhận
- #5 vs #18: #5 ghi `GetProfileAsync(string userId, string? userName, ct)` nhưng #18 gọi `GetProfileAsync(null, userName)` → `userId` phải là `string?`. DECISIONS D-022 ghi `string? userId`; backend-dotnet làm theo chữ ký nullable.
- PROMPT 16.2 ghi lệnh `npx nx run-many`; AGENTS.md đã thay bằng npm scripts theo ADR-0011 — reviewer không coi là lệch.
