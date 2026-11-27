# Rà soát backend — 26/11/2026

- Người rà soát: reviewer backend (team rà soát repo). Chế độ **chỉ đọc**, không sửa code.
- Phạm vi: `backend/` (Api → Service → Repository, EF Core + Dapper, SignalR, Serilog, Result/ProblemDetails), `Directory.Build.props`, `Directory.Packages.props`, `global.json`.
- Căn cứ: `AGENTS.md`, `docs/ARCHITECTURE.md`, `docs/DECISIONS.md`, ADR-0005, 0013, 0014, 0019, 0020.

## Lệnh đã chạy

| Lệnh | Kết quả |
|---|---|
| `dotnet build backend/PhongTot.Chat.sln -warnaserror --artifacts-path %TEMP%/ptc-review-art` | **Xanh**, 0 cảnh báo |
| `dotnet format backend/PhongTot.Chat.sln --verify-no-changes --no-restore` | **Xanh** |
| `dotnet test backend/tests/PhongTot.Chat.UnitTests --no-build` (artifacts tạm) | 263/264 đạt. 1 lỗi là **test giòn**, không phải lỗi kiến trúc (xem T-3) |
| Integration test | **Chưa chạy** (máy không có Docker) |
| Gọi thử app đang chạy ở cổng 5080 (curl, chỉ GET và POST JSON sai vào `/read`) | Xác nhận 5 lỗ hổng đã biết + 3 lỗ hổng mới (mục 4) |

## Bảng điểm

| # | Mục | Điểm /10 | Nhận xét ngắn |
|---|---|---|---|
| 1 | Code thừa / chết | **7** | Ít code chết. Còn: 4 gói NuGet thừa, `StorageOptions` bị nhân đôi, vài thuộc tính option không ai đọc, `ErrorKind.Unavailable` không bao giờ được tạo |
| 2 | Kế thừa / tái sử dụng / mở rộng | **6.5** | `RepositoryBase`, `ValidationExtensions.CheckAsync`, `ResultHttp` dùng tốt. Nhưng endpoint nào cũng lặp `await user.GetActorAsync(ct)`, 4 use case bỏ qua `CheckAsync`, mã lỗi là chuỗi rải rác, chưa có chỗ chung để dựng ProblemDetails |
| 3 | Cấu trúc dự án | **7** | 3 tầng rõ ràng, ArchitectureTests chặn được các vi phạm chính. Lệch: DTO hợp đồng API nằm ở `Repository.Models` (lộ cả tên tầng ra OpenAPI), Service mang `FrameworkReference AspNetCore.App` và cấu hình Hangfire SQL, phần lớn use case ghi dữ liệu không dùng `ExecuteInTransactionAsync` như AGENTS quy định |
| 4 | Chuẩn hóa (response, log, exception) | **4.5** | Xác nhận đủ 5 lỗ hổng đã biết, thêm 403/405 body rỗng, lỗi 500 bị ghi log 3 lần, 429 thiếu `type`/`traceId`, lỗi validation không có tên trường |
| 5 | Test | **6** | 264 unit + 38 integration, bao được luồng chính (gửi tin, file, Hub, quyền). Thiếu unit test cho phần lớn use case admin/moderation/device, thiếu integration test cho ~15 endpoint admin, tus, định dạng lỗi và ADR-0020 |
| — | Đáp ứng "một app .NET 8" (ADR-0020) | **7.5** | `FrontendHosting` gọn, không có fallback toàn cục, cache đúng. Còn thiếu: nén response, test tự động cho `/` và `/admin`, 404 body rỗng cho SPA/asset |

---

## 1. Code thừa / chết

| ID | File:dòng | Phát hiện | Mức |
|---|---|---|---|
| D-1 | `Directory.Packages.props:13`, `:30`, `:31` | `PackageVersion` khai báo nhưng không project nào dùng: `Microsoft.Extensions.DependencyInjection.Abstractions`, `Microsoft.Extensions.Hosting.Abstractions`, `Microsoft.Extensions.Configuration.Binder` | Gợi ý |
| D-2 | `src/PhongTot.Chat.Api/PhongTot.Chat.Api.csproj:11` | `Microsoft.AspNetCore.OpenApi` không được dùng (không có `WithOpenApi()` nào). `DECISIONS.md` ghi lý do là "metadata WithOpenApi" nhưng thực tế không gọi | Gợi ý |
| D-3 | `src/PhongTot.Chat.Repository/PhongTot.Chat.Repository.csproj:12-17` | `EFCore.Relational`, `Microsoft.Data.SqlClient`, `Options`, `Logging.Abstractions` đã có sẵn qua `EFCore.SqlServer`. Tham chiếu trực tiếp chỉ cần khi muốn ghim phiên bản (khi đó nên ghi chú lý do) | Gợi ý |
| D-4 | `src/PhongTot.Chat.Api/Options/ApiStorageOptions.cs:7-23` và `src/PhongTot.Chat.Repository/Storage/StorageOptions.cs:6-29` | **Hai lớp option cùng bind section `Storage`**, mỗi bên có PostConfigure riêng (`Program.cs:57-66`, `Service/DependencyInjection.cs:143-156`). Đường dẫn mặc định của tus-temp tính ở 2 nơi theo 2 cách khác nhau (`DependencyInjection.cs:153-155` và `TusEndpoints.cs:64`). Ở `StorageOptions` thì `TusTempPath`, `UseXAccelRedirect`, `XAccelPrefix`, `MinFreeSpaceRatio` **không ai đọc**. Lý do tách ("Api chỉ tham chiếu Service") không còn đứng vững, vì Api đã dùng `Repository.Models/Enums/Exceptions/Storage` ở 12 chỗ | Nên sửa |
| D-5 | `src/PhongTot.Chat.Service/Common/Result.cs:10` | `ErrorKind.Unavailable` không có factory và không có chỗ nào tạo ra. Chỉ có `ResultHttp.cs:20` ánh xạ nó | Gợi ý |
| D-6 | `src/PhongTot.Chat.Service/Integrations/Jobs/ChatJobs.cs:26` | `HangfireOptions.DashboardEnabled` có doc "chỉ admin" nhưng `Program.cs:216-219` đọc thẳng config và chỉ cho phép local. `Program.cs:131`, `:216` cũng đọc `Hangfire:Enabled` thô thay vì dùng `HangfireOptions` | Gợi ý |
| D-7 | `backend/storage/files/` | Thư mục rỗng ở gốc `backend/` (đã gitignore). Có vẻ sinh ra khi chạy với ContentRoot sai. Nên xoá | Gợi ý |

## 2. Kế thừa / tái sử dụng / khả năng mở rộng

**Phần làm tốt:**
- `RepositoryBase` (`Repositories/RepositoryBase.cs:13-73`) gom Dapper, keyword LIKE escape và tham số keyset.
- `IUnitOfWork.ExecuteInTransactionAsync` xử lý retry đúng ADR-0013.
- `ResultHttp.ToHttp/ToNoContent/ToProblem` là chỗ chung để map Result sang HTTP.
- `ValidationExtensions.CheckAsync` cũng là helper dùng chung.
- Các service dạng `sealed partial` chia theo use case, dễ tìm code.
- `IRealtimeNotifier`, `IBackgroundJobs`, `IUserDirectory`, `IRoomCatalog` có bản fake/in-process, nên đổi hạ tầng không phải sửa nghiệp vụ.

| ID | File:dòng | Phát hiện | Đề xuất | Mức |
|---|---|---|---|---|
| R-1 | `Api/Endpoints/*.cs` (khoảng 30 lần), ví dụ `ConversationEndpoints.cs:38,44,50,56,64,80…` | Endpoint nào cũng viết `await user.GetActorAsync(ct)` và inject `ICurrentUser` | Cho `Actor` tự bind: thêm `static ValueTask<Actor?> BindAsync(HttpContext)` qua wrapper `CurrentActor` ở Api, hoặc dùng endpoint filter đặt Actor vào `HttpContext.Items`. Mỗi handler ngắn đi một nửa, thêm endpoint mới không quên auth | Nên sửa |
| R-2 | `Service/Conversations/GetMyConversations.cs:25-29`, `Conversations/StartConversation.cs:39-43`, `Messages/SendMessage.cs:33-36`, `Participants/EnsureParticipant.cs:25` | Tự viết lại logic validate thay vì gọi `CheckAsync` | Dùng `CheckAsync` ở cả 4 chỗ | Gợi ý |
| R-3 | `Common/ValidationExtensions.cs:11` | Chỉ trả lỗi đầu tiên, không có tên trường, mã luôn là `"validation"` | Trả `Error` có `Details` (trường → thông điệp), rồi `ToProblem` xuất thành `errors` theo chuẩn `ValidationProblemDetails` | Nên sửa |
| R-4 | `Common/Result.cs:13-23` + rải rác (`"validation"`, `"not_found"`, `"policy_denied"`, `"unauthenticated"`, `"file_too_large"`, `"unsupported_file_type"`…) | Mã lỗi là chuỗi lặp lại ở nhiều nơi. `ResultHttp.cs:100-105` và `ChatExceptionHandler.cs:21` so khớp theo chuỗi | Tạo lớp `ErrorCodes` chứa hằng số. Gắn status đặc biệt (413/415/401) vào `Error` hoặc `ErrorKind` (thêm `ErrorKind.PayloadTooLarge/UnsupportedMedia/Unauthorized`) thay vì switch theo chuỗi | Nên sửa |
| R-5 | `Endpoints/ResultHttp.cs:107-112`, `Middleware/ChatExceptionHandler.cs:39-47`, `Endpoints/RateLimitPolicies.cs:100-104` | **Có 3 cách dựng ProblemDetails khác nhau**: (a) Result có `type`+`code`, không có `traceId`; (b) exception có đủ; (c) 429 có `code`, không có `type`. Chuỗi `"https://chat.phongtot.com/errors/"` lặp lại 2 lần | Một hàm `ChatProblem.Create(HttpContext, status, code, title)` dùng chung, kèm `AddProblemDetails(o => o.CustomizeProblemDetails = …)` để luôn thêm `traceId` và `code` | **Cao** (gộp với C-4) |
| R-6 | Hợp đồng request không nhất quán: `ConversationEndpoints.cs:37`, `AccountEndpoints.cs:137`, `AdminEndpoints.cs:193`, `:278` bind thẳng `*Command` của Service làm body, còn chỗ khác dùng `*Request` ở `Endpoints/Contracts.cs` | Đổi tên hoặc đổi trường của command nội bộ sẽ làm hỏng hợp đồng API mà không ai để ý | Thống nhất: body luôn là `*Request` ở Api, endpoint map sang Command | Nên sửa |
| R-7 | `Service/Admin/AdminStartConversation.cs:73,81` | Xác định "tạo mới" bằng `conversation.CreatedAt >= startedAt`. Cách này dựa vào đồng hồ nên dễ sai | `ConversationOpener.OpenDirectAsync` trả `(Conversation, bool Created)` | Nên sửa |
| R-8 | `Endpoints/ConversationEndpoints.cs:22-27` so với `:30`, `AccountEndpoints.cs:152`, `AdminEndpoints.cs:261` | Query enum không hợp lệ được xử lý lệch nhau: `filter` sai trả 400, còn `role`/`appType`/`targetAppType` sai thì **lặng lẽ bỏ lọc** (`PhongTotApps.Parse` trả null) | Một helper parse query dùng chung, giá trị sai luôn trả 400 `invalid_<tên>` | Gợi ý |
| R-9 | `Repositories/Conversation/ConversationRepository.cs:67,88,92,103,109,135,…` | Giá trị enum viết cứng trong SQL (`AppType = 4`, `c.Type = 2`, `Status = 1`) và lặp lại ở nhiều repository | Thêm hằng `SqlEnum.AdminAppType = (byte)AppType.Admin` và chèn vào raw string như một hằng | Gợi ý |
| R-10 | `Api/Program.cs` (273 dòng) | Serilog, JSON, CORS, forwarded headers, health, metrics, swagger, dev banner đều nằm chung một file | Tách thành `AddChatObservability()`, `AddChatOpenApi()`, `UseChatPipeline()` trong `Hosting/` | Gợi ý |

## 3. Cấu trúc dự án và ranh giới tầng

| ID | File:dòng | Phát hiện | Mức |
|---|---|---|---|
| S-1 | `AGENTS.md` mục 1 so với `Service/Admin/LockConversation.cs:35-56`, `HideMessage.cs:59`, `ResolveConversation.cs:51`, `AssignConversation.cs:40`, `RestrictParticipant.cs:71`, `ResolveReport.cs:55`, `Moderation/BlockUser.cs:48,71`, `Messages/MarkRead.cs:32`, `Files/UploadFile.cs:55`… | AGENTS yêu cầu **"Mọi thay đổi aggregate nằm TRONG lambda `ExecuteInTransactionAsync`"**, nhưng chỉ `SendMessage.cs` và `Broadcast.cs` làm vậy. Hơn 25 chỗ gọi `SaveChangesAsync` trực tiếp. Từng lệnh SaveChanges vẫn atomic, nhưng có 2 vấn đề: (a) quy tắc và code không khớp nhau; (b) các luồng nhiều bước như `AdminStartConversation.cs:73-104` (opener SaveChanges, rồi audit SaveChanges, rồi SendAsync có tx riêng) và `ConversationOpener.cs:37/66` có thể dừng giữa chừng. Ngoài ra không có concurrency token (không có `RowVersion`), nên Lock/Assign/Resolve chạy đồng thời thì lần ghi sau đè lần ghi trước | **Cao** (quyết định: sửa code hoặc sửa quy tắc) |
| S-2 | `Repository/Models/*.cs` + `Program.cs:152` | DTO hợp đồng API nằm ở tầng Data. `CustomSchemaIds` dùng FullName nên OpenAPI lộ tên tầng: `Repository.Models.MessageDto`, `Service.Admin.BroadcastDto`, `Api.Endpoints.SendMessageRequest`. Chỉ cần chuyển DTO sang tầng khác là **tên kiểu TypeScript do NSwag sinh ra đổi theo** và frontend bị vỡ | Nên sửa: SchemaId chỉ lấy `t.Name` (thêm tiền tố khi trùng), về lâu dài chuyển DTO đọc sang `Service/Contracts` |
| S-3 | `Service/PhongTot.Chat.Service.csproj:11` | Service có `FrameworkReference Microsoft.AspNetCore.App` nên dùng được `HttpContext` mà ArchitectureTests không chặn (test chỉ chặn SignalR). Hiện chưa có file `.cs` nào của Service dùng `Microsoft.AspNetCore.*` | Nên sửa: bỏ FrameworkReference nếu Hangfire.AspNetCore cho phép (chuyển `AddHangfireServer` sang Api), và thêm rule NetArchTest "Service không phụ thuộc `Microsoft.AspNetCore.Http`" |
| S-4 | `Service/DependencyInjection.cs:243-269`, `:256` | Tầng Business cấu hình Hangfire **SqlServer storage** và đọc connection string. Đây là việc của hạ tầng (Repository hoặc Api) | Gợi ý |
| S-5 | `Service/DependencyInjection.cs:272-273`, `Api/Program.cs:19,127` | Api gọi `RepositoryServiceCollectionExtensions.ConnectionStringName`, còn Service bọc `DevSeeder` của Repository. Chấp nhận được, nhưng nên ghi rõ trong ADR-0019 rằng Api **được** dùng namespace Repository (Enums/Models/Exceptions). Comment ở `ArchitectureTests.cs:91` đã nói ý này | Gợi ý |
| S-6 | `Api/Endpoints/TusEndpoints.cs:312-338`, `:358-363`, `:268-274` | Logic quyền sở hữu upload tus (owner theo participant, cache 24h) và kho kết quả nằm ở **callback hạ tầng của Api**, trái với AGENTS mục 1 ("không viết logic quyền trong callback tus"). Kho này là `IMemoryCache` nên mất khi restart (một instance thì chấp nhận được) | Nên sửa: chuyển vào `IFileService.AuthorizeTusAccessAsync/RecordTusOwner/GetTusResult` |
| S-7 | `Repositories/RepositoryBase.cs:70-81` | Dapper mở `SqlConnection` riêng nên: (a) không tham gia transaction EF nếu được gọi trong lambda `ExecuteInTransactionAsync`; (b) không được retry như EF (`EnableRetryOnFailure`). Tài liệu chưa nói rõ đọc Dapper **không được** gọi trong transaction | Gợi ý: ghi chú lên `IUnitOfWork`, hoặc cho Dapper dùng `Db.Database.GetDbConnection()` + `CurrentTransaction` |
| S-8 | `Repositories/*` (0 lần `AsNoTracking`) | Các đường đọc quyền như GetMessages/GetConversation tải aggregate có tracking qua `GetByIdAsync` + `Include(Members)`. Với hội thoại 1-1 thì nhẹ, nhưng nên có `GetMembershipAsync` không tracking cho đường chỉ đọc | Gợi ý |
| S-9 | `ConversationOpener.cs:50-68` + `ConversationConfiguration.cs:84-85` | Hội thoại hỗ trợ không có unique index (chỉ PairKey có). Hai request "Nhắn hỗ trợ" gửi gần như cùng lúc sẽ tạo **2 hội thoại support** | Nên sửa: unique filtered index hoặc khóa ứng dụng, kèm xử lý `UniqueConstraintViolationException` như `OpenDirectAsync` |
| S-10 | `Repositories/Conversation/ConversationRepository.cs:122-124`, `Service/Conversations/GetMyConversations.cs:52-55` | Keyset có `OR q.LastMessageAt IS NULL`, nhưng `Encode` trả null khi phần tử cuối có `LastMessageAt = null`. Kết quả: khi số hội thoại **chưa có tin** lớn hơn `limit`, phần còn lại không bao giờ được trả về. `MonitorConversations.cs:48` cũng bị | Nên sửa: dùng `COALESCE(LastMessageAt, CreatedAt)` làm khóa sắp xếp, hoặc cursor mã hoá cả trạng thái null |
| S-11 | `ConversationEndpoints.cs:37-41` | `POST /api/conversations` luôn trả 200, trong khi AGENTS mục 2 ghi "tạo mới 201, dùng lại 200". Bản admin (`AdminEndpoints.cs:202-204`) đã làm đúng | Nên sửa (đổi hợp đồng nên phải chạy lại `gen:api`) |

## 4. Chuẩn hóa: response, logging, exception

Đã kiểm chứng trên app đang chạy (`localhost:5080`):

| ID | Lỗ hổng | Bằng chứng | Nguyên nhân (file:dòng) | Mức |
|---|---|---|---|---|
| C-1 | **CorrelationId không xuất hiện trong log** (đã biết, xác nhận) | Dòng log: `2026-11-26 06:19:23.683 -08:00 [ERR] HTTP POST /api/conversations/…/read → 500 (2 ms)` không có id | `Program.cs:41-46`: Console/File dùng template mặc định, không có `{CorrelationId}`/`{Properties}`. Middleware có push (`ChatExceptionHandler.cs:70`) nhưng không sink nào in ra. Log còn dùng giờ địa phương `-08:00` | **Cao** |
| C-2 | **JSON sai bị log 500 ERR hai lần, client lại nhận 400** (đã biết, xác nhận) | Client nhận `400 bad_request`. Log có `[ERR] … → 500` (dòng 138) và `[ERR] An unhandled exception has occurred…` (dòng 168) | (a) `UseSerilogRequestLogging` (`Program.cs:186`) nằm **trong** `UseExceptionHandler` (`:183`). Serilog thấy exception nên ghi 500 trước khi handler kịp đổi status. (b) `ExceptionHandlerMiddleware` của .NET 8 luôn log Error trước khi gọi `IExceptionHandler`. (c) Với lỗi 500 thật còn có thêm `LogUnhandled` (`ChatExceptionHandler.cs:33-36`), tức **một lỗi bị log 3 lần**. Thêm nữa, ở **Production** `ThrowOnBadRequest=false` nên JSON sai trả **400 body rỗng**, hành vi khác hẳn Development | **Cao** |
| C-3 | **Header `X-Correlation-Id` mất khi có exception** (đã biết, xác nhận) | Response 400 ở trên không có `X-Correlation-Id`, các response khác thì có | `CorrelationIdMiddleware` gán header trước (`ChatExceptionHandler.cs:69`), rồi `ExceptionHandlerMiddleware` gọi `ClearResponse()` xoá hết header | **Cao** |
| C-4 | **ProblemDetails từ Result không có `traceId`** (đã biết, xác nhận) | `GET /api/conversations/{guid lạ}` trả `{"type":…,"title":…,"status":404,"code":"not_found"}` | `ResultHttp.cs:107-112`: `TypedResults.Problem` của .NET 8 không đi qua `IProblemDetailsService`, và chưa có `CustomizeProblemDetails` | **Cao** |
| C-5 | **401 và 404 route lạ có body rỗng** (đã biết, xác nhận) | `GET /api/khongco` trả 404 `Content-Length: 0`. `GET /api/conversations` không token trả 401 `Content-Length: 0` | Không có `UseStatusCodePages()`, JwtBearer không có `OnChallenge` | **Cao** |
| C-6 | **Mới:** 403 (policy ChatAdmin) và 405 cũng có body rỗng | `GET /api/admin/counts` bằng token customer trả 403 `Content-Length: 0`. `DELETE /api/conversations` trả 405 rỗng | Cùng nguyên nhân với C-5 (thêm `OnForbidden`) | Cao (sửa chung với C-5) |
| C-7 | **Mới:** 429 thiếu `type` và `traceId` | — | `RateLimitPolicies.cs:100-104` | Trung bình |
| C-8 | **Mới:** CorrelationId không đi theo lời gọi Hub, job Hangfire/in-process và HttpClient gọi pfr-api | — | `ChatHub.cs` không push LogContext. `ChatJobs.cs` không mang id. `DependencyInjection.cs:224-240` không có handler gắn header `X-Correlation-Id` | Trung bình |
| C-9 | **Mới:** `ChatAuthException` dùng exception để điều khiển luồng (Result chuyển thành exception rồi lại thành ProblemDetails) và chọn 401 theo chuỗi mã | — | `Auth/ActorResolver.cs:99-102`, `ChatExceptionHandler.cs:20-23` | Gợi ý |
| C-10 | OpenAPI khai báo `Microsoft.AspNetCore.Mvc.ProblemDetails` không có `code`/`traceId`, nên client sinh ra không đọc được `code` theo kiểu có định danh | — | `ResultHttp.cs:115-118` | Gợi ý |

**Đề xuất sửa gộp cho C-1 đến C-7** (khoảng 0,5 đến 1 ngày):
1. Thêm `outputTemplate` có `{CorrelationId}` cho Console và File (hoặc dùng `CompactJsonFormatter` cho file). Đặt `UseUtcTimestamp` hoặc định dạng `{Timestamp:o}`.
2. `AddProblemDetails(o => o.CustomizeProblemDetails = c => { c.ProblemDetails.Extensions["traceId"] = c.HttpContext.TraceIdentifier; c.ProblemDetails.Extensions.TryAdd("code", …); c.HttpContext.Response.Headers[X-Correlation-Id] = … })`. `ChatProblem` (R-5) gọi `IProblemDetailsService.WriteAsync` nên Result, exception và 429 cùng chung một đường.
3. Thêm `app.UseStatusCodePages()`, chạy sau `UseExceptionHandler`. Với `/api`, `/hubs`, `/files` thì trả ProblemDetails `code` = `unauthenticated`/`forbidden`/`not_found`/`method_not_allowed`.
4. CorrelationId middleware: gán header qua `Response.OnStarting(...)`, hoặc set lại trong `ChatExceptionHandler`.
5. Log: đưa `UseSerilogRequestLogging` ra **trước** `UseExceptionHandler` (để thấy status cuối), hoặc trong `GetLevel` coi `BadHttpRequestException` là Warning. Lọc category `Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware` xuống `Fatal`, chỉ để `ChatExceptionHandler` log (1 lần, có id).
6. Bật `RouteHandlerOptions.ThrowOnBadRequest = true` cho mọi môi trường để Production cũng trả ProblemDetails 400 `bad_request`.
7. Thêm integration test cho định dạng lỗi (xem T-4).

## 5. Test

| ID | File:dòng | Phát hiện | Mức |
|---|---|---|---|
| T-1 | `tests/PhongTot.Chat.UnitTests/Application/*` | Unit test có cho ChatPolicy, AutoModerator, FileSignature, Cursor, SendMessage retry, entity, value object, signer, PfrRoomCatalog, ChatIdentity. **Chưa có** cho: StartConversation/ConversationOpener, MarkRead, Block/Unblock, ReportMessage, toàn bộ AdminService (Hide, Lock, Resolve, Assign, Restrict, ResolveReport, DismissFlag, Monitor, Watch), Template, Broadcast (RunAsync khi lỗi), RegisterDevice, EnsureParticipant/ParticipantResolver, UploadFile, CleanupOrphanFiles, SendMessagePush. Trái với AGENTS mục 5 ("Use case mới phải có unit test") | Trung bình |
| T-2 | `tests/PhongTot.Chat.IntegrationTests/*` (38 test) | Đã bao các endpoint conversations, messages, read, sync, unread, files, blocks, admin counts/conversations/restrict và Hub. **Chưa có**: `/api/admin/messages/{id}/hide`, `/dismiss-flag`, `/conversations/{id}/lock|resolve|assign|watch`, `/reports/{id}/resolve`, `/monitor/conversations`, `/templates` (GET/POST/PUT), `/broadcasts`, `/messages/{id}/report`, `/devices`, `/participants/search`, `/conversations/{id}/room`, tus `/api/files/tus` + `tus-result`, Hub `JoinConversation/Typing/MarkRead` | Trung bình |
| T-3 | `tests/PhongTot.Chat.UnitTests/ArchitectureTests.cs:93,208-222` | `FindFile` dò ngược từ `AppContext.BaseDirectory`, nên **lỗi khi build ra ngoài cây repo** (`--artifacts-path`, thư mục output riêng của CI): `FileNotFoundException`. Test giòn | Gợi ý: dò từ `[CallerFilePath]` hoặc dùng `MSBuild` property ghi vào `AssemblyMetadata` |
| T-4 | — | Không có test nào khoá **định dạng lỗi** (ProblemDetails `code`/`traceId`, header correlation, 401/404 có body), nên 5 lỗ hổng ở mục 4 lọt qua | Cao (đi cùng đợt sửa mục 4) |
| T-5 | — | Không có test cho ADR-0020: `/` trả HTML chat-web, `/admin/inbox/1` trả HTML admin, `/admin/x.js` trả 404, `/api/sai` trả 404. ADR mới kiểm thủ công và bằng E2E | Trung bình |
| T-6 | — | Không thấy test thừa hay test hỏng (ngoài T-3). Tên test tiếng Việt dạng `IT7_…` truy được về story, tốt | — |

## 6. Đáp ứng ràng buộc "một app .NET 8" (ADR-0020)

**Đã đáp ứng:**
- `Hosting/FrontendHosting.cs:31-69`: chat-web ở `/`, admin ở `/admin` với fallback `{*path:nonfile}`.
- Không có fallback toàn cục, nên `/api/sai` vẫn 404 (đã kiểm chứng).
- Cache `no-cache` cho html, `immutable` cho file có hash, có `nosniff`.
- Thiếu bản build thì vẫn khởi động và chỉ ghi cảnh báo.
- Target `PublishFrontend` (`Api.csproj:38-48`) đóng gói vào `wwwroot/` và `wwwroot/admin/`.

**Còn thiếu hoặc nên làm:**

| ID | File:dòng | Đề xuất | Mức |
|---|---|---|---|
| F-1 | `Program.cs:181-191` | Không có `UseResponseCompression`. Bản Angular khoảng 33 MB, khi deploy IIS/Kestrel trực tiếp không có nginx thì JS/CSS gửi đi không nén. Có thể dùng `AddResponseCompression` (Brotli/Gzip, `EnableForHttps`), hoặc build Angular sẵn bản `.br/.gz` rồi phục vụ bằng `StaticFileOptions` | Trung bình |
| F-2 | `FrontendHosting.cs:76-94` | Trang HTML chưa có `Content-Security-Policy`/`Referrer-Policy`. Cùng origin với API nên CSP càng có giá trị. Lưu ý `frame-ancestors` cho WebView | Gợi ý |
| F-3 | `Program.cs:96-102` | CORS vẫn bật cho dev tách riêng, hợp lý. Nên mặc định `Cors:AllowedOrigins = []` ở Production (cùng origin) và ghi rõ trong ADR | Gợi ý |
| F-4 | `Program.cs:128-134` | `/health/ready` không biết giao diện có được nạp hay không. Nên thêm check `frontend` (Degraded khi thiếu `index.html`) để deploy hỏng giao diện được phát hiện | Gợi ý |
| F-5 | — | 404 của asset hoặc route lạ ngoài `/api` hiện body rỗng (C-5). Với SPA thì chấp nhận được, nhưng `UseStatusCodePages` nên chỉ áp ProblemDetails cho `/api`, `/hubs`, `/files` để không trả JSON cho trình duyệt | (đi cùng C-5) |

---

## Đề xuất xếp theo ưu tiên

| Ưu tiên | Việc | ID liên quan | Công sức ước tính |
|---|---|---|---|
| **Cao** | Thống nhất pipeline lỗi: `ChatProblem` + `CustomizeProblemDetails` (traceId, code), `UseStatusCodePages` cho 401/403/404/405, header correlation qua `OnStarting`, `ThrowOnBadRequest` ở mọi môi trường | C-3, C-4, C-5, C-6, C-7, R-5 | 0,5 ngày |
| **Cao** | Log: template có `{CorrelationId}`, chuyển request logging ra trước exception handler, log mỗi lỗi đúng một lần, BadRequest ở mức Warning | C-1, C-2 | 0,25 ngày |
| **Cao** | Integration test khoá định dạng lỗi (401/403/404/405/400 JSON sai/429/Result) và header correlation | T-4 | 0,5 ngày |
| **Cao** | Chốt quy tắc transaction: hoặc bọc mọi use case ghi trong `ExecuteInTransactionAsync` (ưu tiên các luồng nhiều bước: AdminStartConversation, ConversationOpener, RestrictParticipant, ResolveReport+Hide), hoặc sửa AGENTS mục 1 cho đúng thực tế. Cân nhắc thêm `RowVersion` cho `Conversations` | S-1 | 1 đến 1,5 ngày (kèm test) |
| Trung bình | Sửa keyset khi `LastMessageAt` null (danh sách của tôi và giám sát) | S-10 | 0,5 ngày (cần dba nếu đổi index) |
| Trung bình | Chặn tạo trùng hội thoại support (unique filtered index + xử lý race) | S-9 | 0,5 ngày (có migration) |
| Trung bình | `POST /api/conversations` trả 201 khi tạo mới; opener trả cờ `Created` | S-11, R-7 | 0,25 ngày + `gen:api` |
| Trung bình | Gộp `ApiStorageOptions` vào `StorageOptions`, tính tus-temp ở một chỗ, xoá thuộc tính thừa | D-4 | 0,25 ngày |
| Trung bình | Chuyển logic owner/result của tus vào `IFileService` | S-6 | 0,5 ngày |
| Trung bình | Bind `Actor` tự động (bỏ khoảng 30 lần `GetActorAsync`), thống nhất `*Request` cho body | R-1, R-6 | 0,5 ngày |
| Trung bình | Validation trả `errors` theo trường, dùng `CheckAsync` mọi nơi, hằng `ErrorCodes` | R-2, R-3, R-4 | 0,5 ngày |
| Trung bình | OpenAPI SchemaId không lộ tên tầng (cần phối hợp frontend `gen:api`) | S-2 | 0,25 ngày + sửa import FE |
| Trung bình | CorrelationId cho Hub, job, HttpClient pfr-api | C-8 | 0,25 ngày |
| Trung bình | Bổ sung unit test cho use case admin/moderation/device/participant, integration test cho các endpoint admin còn thiếu, tus, ADR-0020 | T-1, T-2, T-5 | 2 đến 3 ngày |
| Trung bình | Nén response cho app gộp | F-1 | 0,25 ngày |
| Thấp | Bỏ gói thừa (3 PackageVersion, `Microsoft.AspNetCore.OpenApi`), dọn tham chiếu trùng ở Repository | D-1, D-2, D-3 | 0,1 ngày |
| Thấp | Bỏ `FrameworkReference AspNetCore.App` khỏi Service, thêm rule NetArchTest, chuyển cấu hình Hangfire storage ra khỏi Service | S-3, S-4 | 0,5 ngày |
| Thấp | Sửa `FindFile` trong ArchitectureTests | T-3 | 0,1 ngày |
| Thấp | Bỏ `ErrorKind.Unavailable` hoặc dùng nó, dùng `HangfireOptions` trong Program, xoá `backend/storage/` | D-5, D-6, D-7 | 0,1 ngày |
| Thấp | Tách `Program.cs`, hằng enum cho SQL, parse query enum thống nhất, CSP cho HTML, health check frontend | R-8, R-9, R-10, F-2, F-4 | 0,5 ngày |

**Kết luận: YÊU CẦU SỬA.** Kiến trúc và code nghiệp vụ ở mức tốt: build và format xanh, ranh giới tầng được kiểm bằng test. Nhưng tầng chuẩn hóa lỗi và log chưa đạt yêu cầu vận hành: không truy được lỗi theo CorrelationId, log sai mức và lặp lại, nhiều mã lỗi trả body rỗng. Quy tắc transaction trong AGENTS cũng chưa được tuân thủ thống nhất. Nên xử lý 4 việc mức Cao trước khi phát hành.
