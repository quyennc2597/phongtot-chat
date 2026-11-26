# BACKLOG — Phòng Tốt Chat

> Chủ sở hữu: **product-analyst**. Nguồn: `PROMPT_PhongTot_Chat.md` (gọi tắt là PROMPT, tham chiếu theo "mục"), `docs/handoff/20261119-tech-lead-briefing.md` (quyết định của người dùng ghi đè PROMPT: **.NET 8**, Angular, liên thông pfr-api), 6 mockup trong `design/`.
> Thuật ngữ: xem `docs/GLOSSARY.md`. Điểm chưa rõ: xem `docs/OPEN_QUESTIONS.md` (mã `Q-xx`) — story nào phụ thuộc giả định sẽ ghi "**Giả định Q-xx**".
> Cập nhật: 19/11/2026.

## Cách đọc

- **ID**: `US-xxx`, không tái sử dụng ID đã xoá.
- **Vai trò**: Customer (khách thuê, app Phòng Tốt — PFR), Broker (môi giới, for Pro — PFP), Host (chủ nhà, for Host — PFH), Admin (nhân viên, for Work — PFW). Một số story kỹ thuật dùng vai "Hệ thống"/"Đội vận hành"/"Đội React Native".
- **Giai đoạn** (PROMPT không có mục "Lộ trình" → BA đề xuất, xem Q-01):
  - **P1 — Backend lõi**: xác thực & liên thông pfr-api, DB, use case, REST + SignalR, file, kiểm duyệt, admin API, push, 8 integration test bắt buộc.
  - **P2 — Màn hình & tích hợp client**: chat-web (mobile + web), admin, `pt-bridge`, offline, upload client, tài liệu mobile.
  - **P3 — Vận hành & phát hành**: health/log/metrics, CI, backup, deploy, kiểm thử giao diện, công cụ AI.
- **Ưu tiên**: Must / Should / Could.
- **Agent**: theo bảng sở hữu `docs/TEAM.md`. Agent chính đứng đầu; QA luôn viết test song song (không ghi lặp lại trừ story test).
- **Mockup**: `Main` · `MobileChat` · `MobileHost` · `WebChat` · `AdminChat` · `AdminNewMessage` (file `design/<tên>.png`); "—" nếu không có màn hình.

## Tổng quan epic

| Epic | Tên | Giai đoạn | Story |
|---|---|---|---|
| E1 | Xác thực & liên thông pfr-api | P1 | US-001 … US-010 |
| E2 | Hội thoại & ma trận quyền (mục 4) | P1 | US-011 … US-019 |
| E3 | Tin nhắn & realtime | P1 | US-020 … US-030 |
| E4 | File & media (backend) | P1 | US-031 … US-035 |
| E5 | Kiểm duyệt & an toàn (mục 13) | P1 (+P2 UI) | US-036 … US-040 |
| E6 | Admin — nghiệp vụ backend | P1 | US-041 … US-052 |
| E7 | Push & thông báo | P1 | US-053 … US-054 |
| E8 | Dữ liệu, migration & seed | P1 | US-055 … US-056 |
| E9 | Integration test bắt buộc (mục 15) | P1 | US-057 … US-065 |
| E10 | chat-web — màn hình người dùng | P2 | US-066 … US-078 |
| E11 | Admin app — màn hình | P2 | US-079 … US-085 |
| E12 | `pt-bridge` & tích hợp React Native | P2 | US-086 … US-094 |
| E13 | Vận hành, CI & chất lượng | P3 | US-095 … US-103 |

---

# GIAI ĐOẠN 1 — BACKEND LÕI

## E1. Xác thực & liên thông pfr-api

### US-001 — Dùng chung JWT do SSO Phòng Tốt cấp
**Là** người dùng của bất kỳ app Phòng Tốt nào, **tôi muốn** vào chat bằng chính phiên đăng nhập hiện có **để** không phải đăng nhập lại.
Ưu tiên: Must · Agent: backend-dotnet (+ security-reviewer duyệt) · Mockup: — · PROMPT mục 5, briefing "Sự thật về pfr-api"

- **Given** JWT HS256 do SSO cấp, ký bằng khóa `Jwt:Key` (đọc từ biến môi trường), `iss = aud = "https://phongtot.com"`, còn hạn **When** gọi bất kỳ `/api/*` **Then** request được xác thực (không có màn đăng nhập riêng của chat).
- **Given** token có chữ ký sai, sai issuer hoặc sai audience **When** gọi API **Then** trả 401.
- **Given** token đã quá `exp` (chat PHẢI kiểm tra lifetime, khác pfr-api) **When** gọi API **Then** trả 401 (độ lệch đồng hồ cho phép cấu hình được, mặc định ≤ 1 phút).
- **Given** `MapInboundClaims = false` **When** đọc danh tính **Then** `UserId = sub ?? nameid`; tên hiển thị `= name ?? given_name ?? unique_name`; avatar từ `avatar`; SĐT từ `phone_number ?? mobile` (chỉ lưu dạng che `090•••• 812`).
- **Given** token không có cả `sub` lẫn `nameid` **When** gọi API **Then** trả 401 với mã `invalid_token_subject`.

### US-002 — Xác định AppType (PFR/PFP/PFH/PFW) cho mỗi phiên
**Là** người dùng có nhiều vai trò (vd vừa là khách vừa là môi giới), **tôi muốn** chat theo đúng app tôi đang mở **để** hộp thư Khách và hộp thư Môi giới tách biệt.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: — · briefing mục AppType

- **Given** token có claim `app` **When** xác thực **Then** AppType lấy từ claim đó.
- **Given** token không có `app`, request REST có header `X-App-Type` (hoặc Hub có query `app`) với giá trị thuộc `PFR|PFP|PFH|PFW|customer|broker|host|admin` (không phân biệt hoa thường) **When** xác thực **Then** ánh xạ `PFR/customer→Customer(1)`, `PFP/broker→Broker(2)`, `PFH/host→Host(3)`, `PFW/admin→Admin(4)`.
- **Given** app yêu cầu là Broker/Host/Admin **When** tài khoản KHÔNG có role tương ứng (`Agent`→PFP; `Owner`→PFH; `Admin|Manager|Management|Salesman|Leader|Digman`→PFW) **Then** trả 403 mã `app_not_allowed`. Customer luôn được phép.
- **Given** không có claim `app` lẫn header/query **When** xác thực **Then** suy AppType theo role đúng thứ tự như `AppTypes.FromRoles` của pfr-api (claim `roles` là chuỗi JSON array, hoặc claim `role` lặp).
- **Given** giá trị app không hợp lệ (vd `xyz`) **When** xác thực **Then** trả 400 mã `invalid_app_type`.
- Giả định Q-04 (role nào thuộc PFW được làm Admin chat).

### US-003 — Hỗ trợ RS256/JWKS và nhiều issuer
**Là** đội vận hành, **tôi muốn** đổi thuật toán/nhà cấp token bằng cấu hình **để** không phải sửa code khi SSO thay đổi.
Ưu tiên: Should · Agent: backend-dotnet · Mockup: — · PROMPT mục 5

- **Given** `Jwt:Algorithm = RS256` và `Jwt:Authority` có JWKS **When** nhận token RS256 hợp lệ **Then** xác thực thành công; khóa lấy từ JWKS (có cache, tự làm mới).
- **Given** cấu hình `Jwt:Issuers[]` có 2 issuer **When** nhận token của issuer thứ 2 **Then** xác thực thành công — dùng **MỘT scheme JwtBearer** với `ValidIssuers` (quyết định Tech Lead #6, không làm nhiều scheme).
- **Given** cấu hình mặc định (HS256, 1 issuer) **When** khởi động **Then** hành vi giống US-001.

### US-004 — Xác thực kết nối SignalR & ngắt khi token hết hạn
**Là** hệ thống, **tôi muốn** kết nối realtime bị ngắt khi token hết hạn **để** không ai giữ phiên chat sau khi mất quyền.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: — · PROMPT mục 5

- **Given** client kết nối `/hubs/chat?access_token=<jwt>&app=PFP` **When** negotiate/connect **Then** token chỉ được đọc từ query cho đúng path `/hubs/chat`; path khác bỏ qua query `access_token`.
- **Given** log request **When** ghi log cho `/hubs/chat` **Then** KHÔNG ghi query string (không lộ token).
- **Given** kết nối đã mở, `exp` lưu trong `Context.Items` **When** client gọi bất kỳ phương thức Hub sau thời điểm `exp` **Then** server gửi `forceLogout { reason: "token_expired" }` cho Caller, ném `HubException("token_expired")`, rồi mới `Abort` kết nối (sau khi lỗi đã trả về client) — quyết định #25.
- **Given** hub cấu hình `CloseOnAuthenticationExpiration = true` **When** token hết hạn mà client không gọi gì **Then** server tự đóng kết nối (quyết định #29).
- **Given** client nhận `forceLogout(token_expired)` hoặc lỗi `token_expired` **When** xử lý **Then** xin token mới rồi kết nối lại + sync.
- **Given** client dùng `accessTokenFactory` **When** tự kết nối lại **Then** dùng token mới nhất (web: phiên Phòng Tốt; WebView: bridge `auth:token`).

### US-005 — Tự tạo/cập nhật Participant từ JWT
**Là** người dùng lần đầu mở chat, **tôi muốn** hồ sơ chat được tạo tự động **để** dùng ngay.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: — · PROMPT mục 3.1, 5

- **Given** cặp `(UserId, AppType)` chưa có trong `ChatParticipants` **When** gọi API/Hub lần đầu **Then** upsert 1 bản ghi (unique `UX_Participants_User_App`), không tạo trùng khi 2 request đồng thời.
- **Given** participant đã tồn tại với tên/avatar cũ **When** token mang tên/avatar mới **Then** cập nhật `DisplayName`, `AvatarUrl`, `PhoneMasked`, `LastSeenAt`.
- **Given** token thiếu tên **When** upsert **Then** gọi `IUserDirectory` (US-006); vẫn lỗi thì dùng `unique_name`, cuối cùng là "Người dùng Phòng Tốt".
- **Given** participant `Status = Banned` **When** kết nối **Then** trả 403 `participant_banned` (Hub: không cho kết nối).
- **Given** participant `Banned` **When** đọc tin, gửi tin hoặc tải file (`CanRead`/`CanSend`/ServeFile) **Then** 403 `participant_banned` (quyết định #27). `Restricted` vẫn đọc được nhưng không gửi.

### US-006 — Lấy hồ sơ từ pfr-api khi người nhận chưa từng vào chat
**Là** Customer, **tôi muốn** nhắn được cho môi giới kể cả khi môi giới chưa từng mở chat **để** không bị chặn bởi chuyện "người kia chưa cài/chưa mở".
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `MobileChat`, `AdminNewMessage` · briefing "Route MVC"

- **Given** `targetUserId + appType` không có participant **When** mở hội thoại **Then** gọi `IUserDirectory.GetProfileAsync(userId, userName?, ct)` — có `userName` → pfr-api `GET /User/GetProfile?userName=`; không có → tra `/User/Autocomplete`/`SearchUser` theo id (quyết định Tech Lead #5) — rồi tạo participant "snapshot" (tên, avatar, SĐT che, `UserName`) với `(UserId, AppType)` đó.
- **Given** người dùng đăng nhập chat **When** upsert participant (US-005) **Then** lưu `ChatParticipants.UserName` từ claim `unique_name` để lần sau tra hồ sơ theo userName.
- **Given** pfr-api trả `ReturnResult { IsSuccess, Message, Data }` **When** parse **Then** đọc lỏng bằng `JsonElement`, không phân biệt hoa thường; thiếu trường không làm lỗi.
- **Given** pfr-api lỗi, timeout hoặc `IsSuccess=false` **When** cần hồ sơ **Then** trả null; nếu đã có snapshot trong DB thì dùng snapshot; nếu chưa có → trả 404 `target_not_found` (không tạo participant rỗng).
- **Given** user tồn tại nhưng không có role cho `appType` yêu cầu (vd mở với "Broker" nhưng tài khoản không có role `Agent`) **When** mở hội thoại **Then** trả 404 `target_not_found`.
- **Given** gọi pfr-api **When** cấu hình **Then** dùng Typed HttpClient + Resilience (timeout, retry, circuit breaker), header service token `PhongTot:ServiceToken`, cache `IMemoryCache` 5 phút.
- **Given** `PhongTot:UseFake = true` **When** chạy dev **Then** dùng `FakeUserDirectory` trả dữ liệu seed (mục 14).
- Giả định Q-07 (tra hồ sơ theo UserId hay userName), Q-08 (service token).

### US-007 — Tìm người nhận cho admin (gộp chat + pfr-api)
**Là** Admin, **tôi muốn** tìm khách/môi giới/chủ nhà theo tên, SĐT, tòa nhà **để** nhắn tin chủ động.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `AdminNewMessage` · PROMPT mục 9 `GET /participants/search`

- **Given** Admin **When** `GET /api/participants/search?appType=3&q=lan` **Then** trả tối đa 20 kết quả: participant sẵn có + kết quả `IUserDirectory.SearchAsync` (pfr-api `/User/Autocomplete` hoặc `/User/SearchUser`), khử trùng theo `(UserId, AppType)`.
- **Given** mỗi kết quả **When** trả về **Then** có `displayName`, mô tả (vd "Suha Home Phú Mỹ · 3 tòa nhà"), `phoneMasked` (`090•••• 812`), `participantId` (null nếu chưa vào chat) và `userId`.
- **Given** người gọi không phải Admin **When** gọi endpoint **Then** 403.
- **Given** pfr-api lỗi **When** tìm **Then** vẫn trả kết quả từ participant nội bộ, kèm cờ `partial=true`.

### US-008 — Lấy dữ liệu phòng/tòa nhà/lịch hẹn/phiếu cọc qua gateway
**Là** hệ thống, **tôi muốn** đọc dữ liệu phòng và giao dịch từ Phòng Tốt có cache và chịu lỗi **để** chat không chết khi pfr-api chậm.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `MobileChat`, `WebChat`, `AdminChat` · PROMPT mục 3.1

- **Given** `IRoomCatalog.GetRoomAsync(id)` **When** gọi **Then** dùng pfr-api `GET /Building/Detail?id=` (hoặc endpoint phòng tương ứng), cache 5 phút; lỗi/timeout → null.
- **Given** `IAppointmentGateway`/`IDepositGateway` **When** pfr-api chưa có endpoint xác định **Then** dùng Fake trong dev và trả null ở prod (Giả định Q-09).
- **Given** `PhongTot:UseFake = true` **When** chạy **Then** `FakeRoomCatalog` trả 4 tòa nhà seed (Suha Home Phú Mỹ P.402 từ 3.500.000đ còn 1 phòng, …).

### US-009 — Policy ChatUser / ChatAdmin
**Là** hệ thống, **tôi muốn** tách quyền người dùng và quyền quản trị **để** endpoint admin không bị gọi bởi người thường.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: — · PROMPT mục 5

- **Given** người dùng đã xác thực **When** gọi `/api/*` không thuộc `/api/admin` **Then** policy `ChatUser` cho qua.
- **Given** AppType ≠ Admin **When** gọi `/api/admin/*` hoặc `/api/participants/search` **Then** 403.
- **Given** AppType = Admin **When** gọi `/api/admin/*` **Then** cho qua.
- **Given** tài khoản chọn app Admin (PFW) **When** xác thực **Then** chỉ chấp nhận nếu có role thuộc `Auth:AdminRoles` (mặc định **`Admin`, `Manager`**); các role PFW khác (`Management`, `Salesman`, `Leader`, `Digman`) bị 403 `app_not_allowed` (quyết định #28, chờ Q-04).

### US-010 — Endpoint token dev (khóa chặt)
**Là** lập trình viên/QA, **tôi muốn** sinh JWT test bằng khóa dev **để** chạy và kiểm thử không cần SSO thật — nhưng tuyệt đối không mở được ở môi trường thật.
Ưu tiên: Must · Agent: backend-dotnet, devops-engineer (compose/nginx) (+ security-reviewer) · Mockup: — · PROMPT mục 15, quyết định #26

- **Given** đồng thời: môi trường `Development` **và** `DevAuth:Enabled=true` **và** `PhongTot:UseFake=true` **và** khóa dev bắt đầu bằng `DEV-ONLY-` **When** `GET /dev/token?userId=u-tuan&app=PFP` **Then** trả JWT ký bằng khóa dev, issuer riêng `https://dev.chat.phongtot.local`, có `nameid`, `unique_name`, `given_name`, `roles` phù hợp app, `exp` cấu hình được (để test US-062).
- **Given** thiếu bất kỳ điều kiện nào ở trên **When** gọi `/dev/token` **Then** 404 (endpoint không được map) và issuer dev KHÔNG nằm trong `ValidIssuers`.
- **Given** token dev **When** gửi tới pfr-api **Then** bị từ chối (issuer khác `https://phongtot.com`).
- **Given** `docker-compose.yml` **When** chạy mặc định **Then** `ASPNETCORE_ENVIRONMENT=Production`, cổng bind `127.0.0.1`; nginx có `location /dev/ { return 404; }`.

## E2. Hội thoại & ma trận quyền (mục 4)

### US-011 — Ma trận quyền nhắn tin 1-1
**Là** Phòng Tốt, **tôi muốn** server cưỡng chế ai được nhắn cho ai **để** khách không vượt môi giới liên hệ thẳng chủ nhà.
Ưu tiên: Must · Agent: backend-dotnet (+ qa-test-engineer test đủ 16 ô) · Mockup: — · PROMPT mục 4

Bảng kỳ vọng khi `POST /api/conversations` (Direct). Mã cho phép: **201 Created** khi tạo mới, **200 OK** khi dùng lại hội thoại cũ (quyết định #23):

| Người gửi ↓ / Người nhận → | Customer | Broker | Host | Admin |
|---|---|---|---|---|
| Customer | 403 | 200/201 | **403 `policy_denied`** + thông điệp "liên hệ môi giới hoặc Phòng Tốt Hỗ trợ" | dùng hộp thư Hỗ trợ (US-013) |
| Broker | 200/201 | 403 | 200/201 | Hỗ trợ (US-013) |
| Host | 403 | 200/201 | 403 | Hỗ trợ (US-013) |
| Admin | 200/201 (qua US-041) | 200/201 | 200/201 | 403 |

- **Given** mỗi ô trong bảng **When** gửi yêu cầu **Then** kết quả đúng như bảng; kiểm tra ở SERVER (`ChatPolicy`), không dựa vào UI ẩn nút.
- **Given** người gửi nhắn cho chính mình (cùng participant) **When** mở hội thoại **Then** 400 `self_conversation`.
- **Given** cùng 1 người ở 2 app (Customer và Broker) **When** participant Customer của A mở với participant Broker của A **Then** cho phép vì là 2 participant khác nhau? → **Không**, chặn 400 `self_conversation` theo `UserId` (Giả định Q-05).
- **Given** người gửi `Status ≠ Active` **When** mở hội thoại **Then** 403 `participant_restricted`.
- **Given** người nhận `Status = Banned` **When** mở hội thoại **Then** 403 `target_unavailable` (quyết định Tech Lead #1).
- **Given** đã có hội thoại và người dùng gửi tin **When** gửi **Then** ma trận vẫn được kiểm lại theo thành viên + trạng thái (US-029).

### US-012 — Hội thoại 1-1 duy nhất theo PairKey + ngữ cảnh
**Là** người dùng, **tôi muốn** mở lại đúng cuộc trò chuyện cũ với cùng người, cùng phòng **để** không bị rải lịch sử nhiều nơi.
Ưu tiên: Must · Agent: backend-dotnet, dba-sqlserver (unique index có filter) · Mockup: `Main` · PROMPT mục 4, 6.1

- **Given** chưa có hội thoại giữa participant 5 và 9 về phòng P402 **When** mở **Then** tạo Direct với `PairKey = "5:9:1:P402"` (min:max:ContextType:ContextId), trả 201.
- **Given** đã có **When** mở lại (bất kể ai mở trước) **Then** trả 200 cùng `conversationId`.
- **Given** 2 request đồng thời **When** cùng mở **Then** chỉ 1 bản ghi (unique `UX_Conversations_PairKey`); request thua nhận lại hội thoại đã tạo, không 500.
- **Given** cùng cặp người nhưng ngữ cảnh khác (P402 vs không ngữ cảnh) **When** mở **Then** là 2 hội thoại khác nhau.

### US-013 — Hộp thư "Phòng Tốt Hỗ trợ"
**Là** Customer/Broker/Host, **tôi muốn** nhắn tới "Phòng Tốt Hỗ trợ" **để** được đội admin giúp mà không cần biết nhân viên cụ thể.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `Main` (dòng "Phòng Tốt Hỗ trợ", nhãn Hỗ trợ), `AdminChat` · PROMPT mục 4

- **Given** Customer/Broker/Host **When** `POST /api/conversations { support: true, contextType?, contextId? }` **Then** mở hội thoại `Type = Support` (tái sử dụng hội thoại Support đang Open của chính người đó với cùng ngữ cảnh; Giả định Q-02).
- **Given** Admin **When** cố mở Support **Then** 403.
- **Given** hội thoại Support **When** người dùng xem danh sách **Then** đối phương hiển thị tên "Phòng Tốt Hỗ trợ", avatar "PT", nhãn "Hỗ trợ".
- **Given** admin Thu Hà trả lời **When** người dùng nhận tin **Then** tên người gửi là "Phòng Tốt Hỗ trợ"; dòng phụ có tên nhân viên ("Thu Hà"); phía admin hiển thị "Bạn · Thu Hà (Phòng Tốt Hỗ trợ)".
- **Given** hội thoại Support mới **When** tạo **Then** `AssignedAdminParticipantId = null` (chưa phân công), xuất hiện trong "Hộp thư của tôi" của mọi admin cho tới khi được nhận (Giả định Q-27).

### US-014 — Danh sách hội thoại của tôi
**Là** người dùng, **tôi muốn** xem danh sách cuộc trò chuyện mới nhất trước, lọc chưa đọc/hỗ trợ **để** biết ai đang chờ tôi.
Ưu tiên: Must · Agent: backend-dotnet, dba-sqlserver (Dapper SQL + index) · Mockup: `Main`, `WebChat`, `AdminChat` · PROMPT mục 9 `GET /conversations`

- **Given** người dùng có 50 hội thoại **When** `GET /api/conversations?limit=20` **Then** trả 20 dòng sắp `LastMessageAt DESC, Id DESC` và `nextCursor`; trang sau dùng keyset, **không OFFSET**.
- **Given** mỗi dòng **When** trả về **Then** có: tên đối phương, avatar/chữ cái đầu, nhãn vai trò, online, `contextTitle` (vd "Suha Home Phú Mỹ - Nam Từ Liêm"), `lastMessagePreview` (tin của mình có tiền tố "Bạn: "; ảnh → "[Ảnh] 3 ảnh"), `lastMessageAt`, `unreadCount`.
- **Given** `filter=unread` **When** gọi **Then** chỉ dòng `UnreadCount > 0`; `filter=support` → chỉ `Type = Support`.
- **Given** `role=2` **When** gọi **Then** chỉ hội thoại có đối phương là Broker (dùng cho chip lọc admin).
- **Given** `q=suha` **When** gọi **Then** lọc theo tên đối phương hoặc `ContextTitle` (Giả định Q-20).
- **Given** tin bị admin ẩn là tin cuối **When** hiển thị preview **Then** là "Tin nhắn đã bị ẩn".
- **Given** truy vấn **When** đo hiệu năng với 10.000 hội thoại/người **Then** p95 < 200 ms trên DB dev (Dapper, không N+1).

### US-015 — Gắn hội thoại với ngữ cảnh và lưu ContextTitle
**Là** môi giới, **tôi muốn** cuộc trò chuyện gắn với phòng đang trao đổi **để** cả hai bên luôn thấy đang nói về phòng nào.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `MobileChat` (thẻ phòng ghim), `WebChat` (cột phải), `AdminChat` (banner "Liên quan") · PROMPT mục 3.1, 4

- **Given** mở hội thoại với `contextType=1 (Room), contextId=P402` **When** tạo mới **Then** gọi `IRoomCatalog`, lưu `ContextTitle = "Suha Home Phú Mỹ · P.402"` (snapshot).
- **Given** pfr-api lỗi khi tạo **When** tạo **Then** vẫn tạo hội thoại, `ContextTitle` = null hoặc tiêu đề client gửi kèm (đã cắt ≤ 200 ký tự).
- **Given** `contextType` ∉ {0,1,2,3,4} hoặc `contextType ≠ 0` mà thiếu `contextId` **When** gửi **Then** 400 (FluentValidation).
- **Given** `GET /api/conversations/{id}` **When** có ngữ cảnh Room **Then** trả kèm thông tin phòng mới nhất (ảnh, địa chỉ, giá từ, số phòng trống, tag) nếu gateway trả được; nếu không thì dùng snapshot.

### US-016 — "Nhắn môi giới" từ màn Chi tiết phòng (backend)
**Là** Customer đang xem một phòng trong app, **tôi muốn** bấm "Nhắn môi giới" và vào thẳng cuộc chat về phòng đó **để** hỏi ngay.
Ưu tiên: Must · Agent: backend-dotnet (phần bridge xem US-089) · Mockup: `MobileChat` · PROMPT mục 12.1

- **Given** Customer, `targetUserId` của môi giới phụ trách phòng, `roomId=P402` **When** `POST /api/conversations { targetUserId, appType: "PFP", contextType: 1, contextId: "P402" }` **Then** mở/tạo Direct Customer↔Broker gắn phòng P402, trả `conversationId` (201 khi tạo mới, 200 khi dùng lại).
- **Given** môi giới chưa từng vào chat **When** mở **Then** tạo participant qua US-006 rồi tạo hội thoại.
- **Given** không có `targetUserId` (native không biết môi giới) **When** chỉ có `roomId` **Then** server tra môi giới phụ trách phòng qua `IRoomCatalog`; không tìm được → 422 `room_has_no_broker` (Giả định Q-06).
- **Given** `targetUserId` thực ra là chủ nhà (Host) **When** Customer mở **Then** 403 `policy_denied` (ma trận).
- **Given** Customer chưa có participant (lần đầu mở chat từ màn phòng) **When** gọi **Then** US-005 tạo participant trước, mọi thứ trong 1 request.

### US-017 — Tổng số tin chưa đọc
**Là** app native, **tôi muốn** biết tổng số tin chưa đọc **để** hiện badge trên tab "Tin nhắn".
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `Main` (tab bar), `WebChat` (badge "Tin nhắn 3") · PROMPT mục 9

- **Given** người dùng có 2 hội thoại chưa đọc 2 và 1 tin **When** `GET /api/unread-count` **Then** trả `{ count: 3 }` (theo AppType hiện tại).
- **Given** hội thoại đang bị tắt thông báo (`MutedUntil` tương lai) hoặc lưu trữ **When** đếm **Then** vẫn tính (Giả định Q-21).

### US-018 — Xem chi tiết hội thoại
**Là** thành viên hội thoại, **tôi muốn** mở 1 hội thoại và thấy thông tin đối phương, ngữ cảnh, trạng thái **để** hiển thị header và cột phải.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `MobileChat`, `WebChat`, `AdminChat`

- **Given** thành viên **When** `GET /api/conversations/{id}` **Then** trả đối phương (tên, nhãn vai trò, online, "Môi giới Phòng Tốt · Đang hoạt động"), ngữ cảnh, `status`, `lastReadMessageId` của đối phương (để hiện "Đã xem").
- **Given** không phải thành viên và không phải Admin **When** gọi **Then** 404 (không tiết lộ sự tồn tại).
- **Given** Admin không phải thành viên **When** gọi **Then** 200 ở chế độ chỉ đọc (`canSend=false`).

### US-019 — Admin giám sát chỉ đọc hội thoại người dùng
**Là** Admin, **tôi muốn** đọc mọi hội thoại Customer↔Broker và Broker↔Host nhưng không chen vào **để** kiểm soát rủi ro mà không làm phiền giao dịch.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `AdminChat` (tab "Giám sát hội thoại") · PROMPT mục 4, 9 `JoinConversation`

- Phạm vi: hội thoại Direct **không có thành viên Admin** (Customer↔Broker, Broker↔Host). Hội thoại Direct có thành viên Admin là **của chung đội admin** (xem US-041), không thuộc chế độ chỉ đọc.
- **Given** Admin, hội thoại Direct không có admin **When** `GET /api/conversations/{id}/messages` **Then** 200.
- **Given** Admin **When** Hub `JoinConversation(id)` **Then** được thêm vào group `conv:{id}` để nhận realtime nhưng KHÔNG thành thành viên, KHÔNG làm thay đổi `UnreadCount`/"Đã xem" của người dùng.
- **Given** Admin **When** gửi tin vào hội thoại Direct mà mình không phải thành viên **Then** 403 `admin_read_only`.
- **Given** Admin (không phải thành viên) đọc tin của hội thoại **When** đọc **Then** ghi `AdminAuditLogs` action `monitor_read`, tối đa 1 bản ghi / admin / hội thoại / giờ (khử lặp bằng IMemoryCache) — quyết định #30.

## E3. Tin nhắn & realtime

### US-020 — Gửi tin văn bản (lưu trước, phát sau)
**Là** người dùng, **tôi muốn** gửi tin và đối phương nhận ngay **để** trao đổi realtime.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `MobileChat`, `WebChat`, `AdminChat` · PROMPT mục 3, 6.3, 9

- **Given** thành viên hội thoại Open **When** Hub `SendMessage({conversationId, clientMsgId, type:1, content})` (hoặc REST tương đương) **Then** trong 1 transaction: INSERT Messages → UPDATE Conversations (LastMessageId/At/Preview) → `UnreadCount += 1` cho thành viên khác → commit; SAU commit mới phát `message` tới `conv:{id}` và enqueue push.
- **Given** gửi thành công **When** server trả **Then** `{ messageId, clientMsgId, createdAt }`.
- **Given** `content` rỗng/chỉ khoảng trắng hoặc > 4000 ký tự **When** gửi **Then** 400.
- **Given** SignalR phát lỗi sau commit **When** gửi **Then** tin vẫn còn trong DB (client lấy lại qua `/sync`).
- **Given** nội dung tin **When** ghi log **Then** KHÔNG log nội dung.

### US-021 — Chống trùng tin bằng ClientMsgId
**Là** người dùng mạng chập chờn, **tôi muốn** bấm gửi lại không tạo tin trùng **để** cuộc chat không bị lặp.
Ưu tiên: Must · Agent: backend-dotnet, dba-sqlserver · Mockup: — · PROMPT mục 3 (2)

- **Given** tin đã lưu với `clientMsgId = X` **When** gửi lại cùng `(conversationId, X)` **Then** trả về tin đã có (cùng `messageId`), không INSERT, không tăng `UnreadCount`, không phát lại `message`.
- **Given** 2 request cùng X đồng thời **When** xử lý **Then** unique `UX_Messages_Conv_ClientMsg` đảm bảo 1 bản ghi; request thua nhận tin đã có.
- **Given** `clientMsgId` = Guid rỗng **When** gửi **Then** 400.

### US-022 — Tin thẻ phòng, lịch hẹn, phiếu cọc (Payload snapshot)
**Là** môi giới/admin, **tôi muốn** gửi thẻ phòng, lịch hẹn, phiếu cọc vào chat **để** khách thấy thông tin giao dịch rõ ràng.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `MobileChat` (lịch hẹn), `MobileHost` (yêu cầu xem phòng), `AdminChat` (phiếu cọc) · PROMPT mục 3.1, 6.2

- **Given** `type=6 RoomCard, payload { roomId }` **When** gửi **Then** server bổ sung từ `IRoomCatalog` và lưu snapshot `{ roomId, buildingName, address, priceFrom, availableRooms, thumbUrl }`.
- **Given** `type=7 Appointment` / `type=8 Deposit` **When** gửi **Then** lưu snapshot theo mục 6.2 (`time, place, status` / `roomTitle, amount, status, customerName`).
- **Given** pfr-api lỗi khi gửi **When** client đã gửi kèm snapshot hợp lệ **Then** dùng snapshot của client (đã chuẩn hoá, giới hạn độ dài); nếu không có gì → 422 `context_unavailable`.
- **Given** payload JSON sai schema của Type **When** gửi **Then** 400; DB luôn thoả `ISJSON(Payload)=1`.
- **Given** về sau pfr-api đổi giá **When** hiển thị tin cũ **Then** vẫn hiện giá đã lưu lúc gửi.
- **Given** Customer **When** gửi Deposit/Appointment card **Then** ai được gửi loại thẻ nào? → Giả định Q-10 (chỉ Broker/Admin gửi Deposit; Broker/Admin/Host gửi Appointment; mọi vai gửi RoomCard).

### US-023 — Tin vị trí
**Là** môi giới, **tôi muốn** gửi vị trí phòng/điểm hẹn **để** khách chỉ đường.
Ưu tiên: Should · Agent: backend-dotnet · Mockup: `MobileChat` (nút "Chỉ đường") · PROMPT mục 6.2

- **Given** `type=5, payload { lat, lng, accuracy, address, source }` **When** gửi **Then** kiểm `lat ∈ [-90,90]`, `lng ∈ [-180,180]`, `source ∈ room|gps|manual`, lưu.
- **Given** tọa độ sai **When** gửi **Then** 400.

### US-024 — Phân trang tin nhắn theo keyset
**Là** người dùng, **tôi muốn** cuộn lên xem tin cũ mượt **để** đọc lịch sử dài.
Ưu tiên: Must · Agent: backend-dotnet, dba-sqlserver · Mockup: `MobileChat`, `WebChat` · PROMPT mục 6.1, 9

- **Given** hội thoại 100 tin **When** `GET /api/conversations/{id}/messages?limit=30` **Then** trả 30 tin mới nhất (Id giảm dần), kèm `hasMore`.
- **Given** `before=71` **When** gọi **Then** trả tin `Id < 71` (`WHERE ConversationId=@c AND Id<@before ORDER BY Id DESC`), không OFFSET.
- **Given** `limit > 100` **When** gọi **Then** cắt về 100 (hoặc 400 — Giả định: cắt).
- **Given** tin `HiddenByAdmin` **When** người dùng xem **Then** chỉ trả khung "Tin nhắn đã bị ẩn" (không content/payload); Admin xem thì thấy nội dung gốc + nhãn đã ẩn.
- **Given** tin ảnh/video/file **When** trả **Then** URL đã ký (US-033), không lộ đường dẫn đĩa; mỗi lần ký tối đa 100 key và 20 hội thoại khác nhau (quyết định Tech Lead #7).

### US-025 — Đánh dấu đã đọc & "Đã xem"
**Là** người gửi, **tôi muốn** thấy "· Đã xem" khi đối phương đã đọc **để** biết tin đã tới người nhận.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `MobileChat`, `WebChat` ("16:41 · Đã xem") · PROMPT mục 9

- **Given** thành viên **When** `POST /api/conversations/{id}/read { lastMessageId }` hoặc Hub `MarkRead` **Then** `LastReadMessageId = max(cũ, mới)`, `UnreadCount` tính lại (=0 nếu đọc tới tin cuối), phát `read` tới `conv:{id}` và `conversationUpdated` tới `user:{me}`.
- **Given** `lastMessageId` nhỏ hơn giá trị đã lưu **When** gọi **Then** không lùi.
- **Given** `lastMessageId` không thuộc hội thoại **When** gọi **Then** 400.
- **Given** Admin giám sát (không thành viên) **When** đọc **Then** không phát `read`.

### US-026 — Đồng bộ tin bị lỡ khi kết nối lại
**Là** người dùng vừa mất mạng, **tôi muốn** có lại đủ tin khi có mạng **để** không bỏ sót.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: — · PROMPT mục 3 (3), 9

- **Given** client đã nhận tới `messageId = 120` **When** `GET /api/sync?sinceMessageId=120` **Then** trả mọi tin `Id > 120` thuộc mọi hội thoại người đó là thành viên, tăng dần, tối đa 500, kèm `hasMore` và cập nhật trạng thái tin đã thay đổi (ẩn/xoá) trong khoảng đó (Giả định Q-11).
- **Given** > 500 tin bị lỡ **When** gọi **Then** trả 500 tin đầu + `hasMore=true`; client gọi tiếp với Id cuối.
- **Given** tin thuộc hội thoại người đó KHÔNG là thành viên **When** sync **Then** không trả.

### US-027 — Typing & trạng thái online
**Là** người dùng, **tôi muốn** thấy "Tuấn đang nhập..." và "Đang hoạt động" **để** biết đối phương có mặt.
Ưu tiên: Should · Agent: backend-dotnet · Mockup: `WebChat` (typing), `Main`/`MobileChat` (chấm online) · PROMPT mục 1, 9

- **Given** thành viên **When** Hub `Typing(conversationId)` **Then** phát `typing { conversationId, participantId, displayName }` tới các thành viên khác; cùng người gọi nhiều lần trong 3 giây chỉ phát 1 lần.
- **Given** người dùng có ≥ 1 kết nối **When** kết nối/ngắt cuối cùng **Then** phát `presence { participantId, online, lastSeenAt }` tới người có hội thoại chung; trạng thái lưu in-memory (`ConcurrentDictionary`), ghi `LastSeenAt` khi offline.
- **Given** admin trả lời trong Support **When** phát presence/typing **Then** hiển thị dưới danh tính "Phòng Tốt Hỗ trợ".

### US-028 — Group SignalR & tự join khi kết nối
**Là** hệ thống, **tôi muốn** mỗi kết nối tự nhận sự kiện của mọi hội thoại người đó tham gia **để** không bỏ sót tin.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: — · PROMPT mục 9

- **Given** kết nối mới **When** `OnConnectedAsync` **Then** join `user:{participantId}` và `conv:{id}` cho mọi hội thoại thành viên.
- **Given** hội thoại mới tạo khi người nhận đang online **When** tạo **Then** server thêm kết nối của người nhận vào `conv:{id}` và phát `conversationUpdated`.
- **Given** thiết kế **When** sau này thêm Redis backplane/Azure SignalR **Then** không phải sửa handler (chỉ qua `IRealtimeNotifier`).

### US-029 — Chặn gửi khi hội thoại khóa / tài khoản bị hạn chế / bị chặn
**Là** Phòng Tốt, **tôi muốn** các trạng thái khóa/hạn chế/chặn có hiệu lực ngay **để** xử lý vi phạm.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `AdminChat` ("Hạn chế tài khoản") · PROMPT mục 4

- **Given** `Conversation.Status = Locked` **When** bất kỳ ai gửi tin **Then** 403 `conversation_locked` (Giả định Q-13: admin cũng không gửi được, trừ khi mở khoá).
- **Given** `Conversation.Status = Resolved` **When** người dùng gửi tin mới **Then** cho phép và tự chuyển về Open (Giả định Q-13).
- **Given** người gửi `Status = Restricted` **When** gửi tin/mở hội thoại **Then** 403 `participant_restricted`; vẫn đọc được (Giả định Q-12).
- **Given** B đã chặn A (US-037) **When** A gửi tin cho B **Then** 403 `blocked`; B vẫn gửi được cho A? → Giả định Q-14 (không: chặn 2 chiều với hội thoại Direct).

### US-030 — Giới hạn tốc độ gửi
**Là** Phòng Tốt, **tôi muốn** chặn spam **để** bảo vệ người dùng và hệ thống.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: — · PROMPT mục 9

- **Given** một người đã gửi 20 tin trong 10 giây **When** gửi tin thứ 21 (REST hoặc Hub) **Then** từ chối: REST 429, Hub `HubException("rate_limited")`; tin không được lưu.
- **Given** gửi lại cùng `clientMsgId` (idempotent) **When** đếm rate limit **Then** Giả định: vẫn tính.

## E4. File & media (backend)

### US-031 — Upload ảnh/file nhỏ (stream xuống đĩa)
**Là** người dùng, **tôi muốn** gửi ảnh phòng, hợp đồng PDF **để** trao đổi tài liệu.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `MobileChat` (lưới ảnh), `WebChat` · PROMPT mục 9, 10

- **Given** thành viên hội thoại **When** `POST /api/files` (multipart, kèm `conversationId`, thumbnail tuỳ chọn) **Then** stream thẳng xuống `Storage:RootPath` (ngoài wwwroot), `FileMode.CreateNew`, tính SHA-256 khi ghi, tên do server sinh, key `chat/{yyyy}/{MM}/{dd}/{conversationId:N}/{guid:N}_{epochMs}.{ext}` (UTC); trả `{ attachmentId, key, thumbKey }`; Attachment `Pending`.
- **Given** định dạng thật (magic bytes) ∉ {jpg, png, webp, heic, mp4, mov, pdf} (kể cả đổi đuôi) **When** upload **Then** 415 `unsupported_file_type`, không còn file trên đĩa.
- **Given** ảnh > 10MB / file > 20MB / video > 100MB (cấu hình được) **When** upload **Then** 413 `file_too_large`, ngắt sớm, không còn file dở.
- **Given** không phải thành viên **When** upload vào hội thoại **Then** 403.
- **Given** gửi tin Image/Video/File với `attachmentId` **When** gửi **Then** Attachment chuyển `Attached` và gắn `MessageId`; attachment của người khác hoặc hội thoại khác → 400.
- **Given** server **When** nhận ảnh **Then** KHÔNG xử lý ảnh/video (resize/thumbnail do client).

### US-032 — Upload video lớn tải tiếp được (tus)
**Là** chủ nhà, **tôi muốn** gửi video phòng dài và tải tiếp khi rớt mạng **để** không phải gửi lại từ đầu.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `MobileHost` (video 0:42, "Đang tải lên 68%") · PROMPT mục 1, 9

- **Given** upload tus tới `/api/files/tus` kèm metadata `conversationId, fileName, contentType` **When** mất mạng ở 68% **Then** client tiếp tục từ offset đã có.
- **Given** upload hoàn tất **When** finalize **Then** kiểm magic bytes + kích thước như US-031, tạo Attachment `Pending` có `DurationSec/Width/Height` (client gửi).
- **Given** upload dở dang > 24 giờ **When** job dọn chạy **Then** xoá phần dở.

### US-033 — Phát file có chữ ký & kiểm tra thành viên
**Là** người dùng, **tôi muốn** chỉ người trong cuộc chat xem được ảnh/file **để** bảo mật tài liệu.
Ưu tiên: Must · Agent: backend-dotnet (+ security-reviewer) · Mockup: — · PROMPT mục 9, briefing chữ ký URL

- **Given** URL `/files/{key}?p={participantId}&exp=&sig=&dl=` ký HMAC-SHA256 trên `key|p|exp|dl`, hạn 15 phút **When** GET hợp lệ và `p` vẫn là thành viên (hoặc Admin) **Then** stream file, hỗ trợ `Range` (206), `ETag`.
- **Given** sai chữ ký, sửa `dl`, hoặc quá `exp` **When** GET **Then** 403/410 (không tiết lộ file tồn tại).
- **Given** key chứa `..`, `\` hoặc ký tự ngoài whitelist **When** GET/lưu **Then** từ chối; `LocalDiskStorage` kiểm full path nằm trong `RootPath` (quyết định Tech Lead #7).
- **Given** `dl=1` **When** GET **Then** `Content-Disposition: attachment; filename*=UTF-8''<tên gốc>`.
- **Given** tin chứa file bị admin ẩn **When** người dùng (không phải admin) yêu cầu URL **Then** 403.

### US-034 — Lấy URL tải có chữ ký cho mobile
**Là** người dùng app, **tôi muốn** tải/lưu file về máy **để** xem offline.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: — · PROMPT mục 12.2

- **Given** thành viên **When** `GET /api/files/{attachmentId}/download-url` **Then** trả `{ url, fileName, mime, sizeBytes, expiresAt }`, URL `dl=1`, hạn 15 phút.
- **Given** không phải thành viên (hoặc attachment không tồn tại) **When** gọi **Then** **404** — không lộ sự tồn tại của file (quyết định #24).

### US-035 — Dọn file mồ côi
**Là** đội vận hành, **tôi muốn** tự xoá file upload nhưng không gửi **để** tiết kiệm ổ đĩa.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: — · PROMPT mục 10

- **Given** Attachment `Pending` tạo > 24 giờ **When** job Hangfire hằng ngày chạy **Then** xoá file + thumbnail trên đĩa, đặt `Status = Deleted`.
- **Given** Attachment `Attached` **When** job chạy **Then** không đụng tới.
- **Given** file trên đĩa đã mất **When** job chạy **Then** vẫn đánh dấu Deleted, không lỗi job.

## E5. Kiểm duyệt & an toàn (mục 13)

### US-036 — Báo cáo tin nhắn / cuộc trò chuyện
**Là** Customer/Broker/Host, **tôi muốn** báo cáo nội dung xấu hoặc lừa đảo **để** Phòng Tốt xử lý (bắt buộc theo App Store Guideline 1.2).
Ưu tiên: Must · Agent: backend-dotnet (API), frontend-angular (menu "…" — US-074) · Mockup: `WebChat` ("Báo cáo cuộc trò chuyện") · PROMPT mục 9, 13

- **Given** thành viên **When** `POST /api/messages/{id}/report { reason: Spam|Abusive|Scam|OffPlatformPayment|Other, note? }` **Then** tạo `MessageReports` Status Open; trả 201.
- **Given** báo cáo cấp hội thoại (link "Báo cáo cuộc trò chuyện") **When** gửi **Then** ghi báo cáo vào tin gần nhất của đối phương (Giả định Q-15).
- **Given** tin do chính người báo cáo gửi **When** báo cáo **Then** 400 `cannot_report_own_message` (`CanReport` — quyết định Tech Lead #3).
- **Given** cùng người báo cáo cùng tin lần 2 **When** gửi **Then** 200 trả báo cáo cũ (không tạo trùng).
- **Given** không phải thành viên **When** báo cáo **Then** 404.
- **Given** báo cáo mới **When** tạo **Then** badge "Bị gắn cờ" của admin tăng (US-047).

### US-037 — Chặn / bỏ chặn người dùng
**Là** người dùng, **tôi muốn** chặn người làm phiền **để** họ không nhắn được cho tôi nữa.
Ưu tiên: Must · Agent: backend-dotnet (API), frontend-angular (menu "Chặn người này" — US-074) · Mockup: — · PROMPT mục 4, 9, 13

- **Given** A **When** `POST /api/blocks/{participantIdB}` **Then** tạo `UserBlocks(A,B)` (idempotent); B không gửi được tin cho A (403 `blocked`) và không mở được hội thoại mới với A.
- **Given** A **When** `DELETE /api/blocks/{B}` **Then** xoá chặn, B gửi lại được.
- **Given** A chặn "Phòng Tốt Hỗ trợ"/Admin **When** gửi yêu cầu **Then** 400 `cannot_block_support` (`CanBlock` — quyết định Tech Lead #3).
- **Given** A và B KHÔNG cùng ở trong một hội thoại Direct nào **When** A chặn B **Then** 400/404 (chỉ chặn được người đã từng trò chuyện — `CanBlock`).
- **Given** B bị chặn gửi tin **When** UI hiển thị **Then** thông điệp trung tính "Bạn không thể gửi tin cho người này", không nói rõ "bị chặn" (Giả định).

### US-038 — Bộ lọc tự động gắn cờ khi lưu tin
**Là** Phòng Tốt, **tôi muốn** tự phát hiện giao dịch ngoài nền tảng và lời lẽ xúc phạm **để** admin can thiệp kịp thời.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `AdminChat` (giám sát: "Hệ thống phát hiện: có thể giao dịch ngoài nền tảng") · PROMPT mục 13

- **Given** nội dung chứa số điện thoại VN (kể cả có dấu cách/chấm: "090 123 4812"), số tài khoản 9–16 chữ số, hoặc từ khoá "chuyển khoản riêng", "cọc ngoài", "chuyển khoản tiền cọc trực tiếp" **When** lưu tin **Then** `Messages.FlagReason = off_platform_payment`, `Conversations.IsFlagged = 1`.
- **Given** nội dung chứa từ trong danh sách xúc phạm **When** lưu **Then** `FlagReason = abusive_language`.
- **Given** số tiền như "3.500.000đ" hoặc giờ "17h30" **When** lưu **Then** KHÔNG bị gắn cờ (không dương tính giả).
- **Given** tin bị gắn cờ **When** lưu **Then** vẫn gửi bình thường cho người nhận (chỉ gắn cờ, không chặn — Giả định Q-17).
- **Given** quy tắc (bật/tắt, từ khoá, regex) **When** đổi cấu hình **Then** có hiệu lực không cần build lại (Giả định Q-18: danh sách từ do nghiệp vụ cung cấp).
- **Given** tin của Admin **When** lưu **Then** không lọc.

### US-039 — Banner bảo vệ giao dịch
**Là** Phòng Tốt, **tôi muốn** nhắc người dùng đặt cọc và thanh toán qua app **để** giảm lừa đảo.
Ưu tiên: Should · Agent: frontend-angular · Mockup: `MobileHost` (banner icon khiên) · PROMPT mục 8.3

- **Given** hội thoại Broker↔Host hoặc Customer↔Broker có ngữ cảnh **When** mở **Then** hiển thị banner `#E3F7F7` "Đặt cọc và thanh toán qua Phòng Tốt để được bảo vệ quyền lợi." (Giả định Q-19: hiện ở mọi hội thoại Direct có ngữ cảnh).

### US-040 — Ghi nhật ký mọi thao tác admin
**Là** quản lý, **tôi muốn** truy vết mọi thao tác của nhân viên **để** kiểm soát nội bộ.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: — · PROMPT mục 4, 13

- **Given** bất kỳ thao tác admin có ghi (nhắn tin mới, ẩn tin, bỏ qua cờ, khóa, đã xử lý, phân công, hạn chế, xử lý báo cáo, CRUD mẫu tin, broadcast, xuất lịch sử) **When** thành công **Then** ghi `AdminAuditLogs { AdminParticipantId, Action, TargetType, TargetId, Data(JSON), CreatedAt }` trong CÙNG transaction.
- **Given** thao tác thất bại **When** rollback **Then** không có log rác.
- **Given** `Data` **When** ghi **Then** không chứa token; nội dung tin chỉ lưu khi là tin admin gửi (Giả định).

## E6. Admin — nghiệp vụ backend

### US-041 — Admin nhắn tin mới 1-1 với bất kỳ ai
**Là** Admin, **tôi muốn** chủ động mở cuộc trò chuyện 1-1 với khách, môi giới hoặc chủ nhà với tư cách "Phòng Tốt Hỗ trợ" **để** xử lý sự việc (vd khách đề nghị cọc ngoài).
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `AdminNewMessage`, `AdminChat` · PROMPT mục 4, 8.6, 9

- **Given** Admin, người nhận (`participantId` hoặc `userId + appType`), tuỳ chọn `roomId`, nội dung đầu tiên **When** `POST /api/admin/conversations` **Then** mở/tạo Direct Admin↔người nhận (gắn ngữ cảnh phòng nếu có), thêm tin hệ thống "Phòng Tốt Hỗ trợ bắt đầu cuộc trò chuyện · 16:55" (chỉ khi tạo mới), gửi tin đầu tiên, ghi audit, trả `conversationId`.
- **Given** tạo mới **When** thành công **Then** trả **201 Created**; dùng lại hội thoại cũ → **200 OK** (quyết định #23).
- **Given** đã có hội thoại 1-1 giữa đội hỗ trợ và người đó cùng ngữ cảnh **When** BẤT KỲ admin nào gọi lại **Then** dùng lại hội thoại, chỉ gửi thêm tin — PairKey dùng định danh chung đội hỗ trợ `"0:{targetId}:{ctxType}:{ctxId}"` (`PairKey.CreateForSupportTeam`, quyết định #13).
- **Given** hội thoại Direct do admin A mở (có 1 thành viên là Admin) **When** admin B gửi tin vào **Then** được phép (hội thoại **của chung đội admin** — quyết định Tech Lead #2); B KHÔNG được thêm làm thành viên (Direct giữ đúng 2 thành viên); tin đứng tên "Phòng Tốt Hỗ trợ" + tên nhân viên B; B nhận realtime qua `JoinConversation`.
- **Given** người nhận chưa từng vào chat **When** gọi **Then** tạo participant qua US-006.
- **Given** người nhận là Admin **When** gọi **Then** 403.
- **Given** gửi lại cùng `clientMsgId` **When** retry **Then** không tạo tin trùng.
- **Given** người nhận phía app **When** nhận tin **Then** thấy người gửi "Phòng Tốt Hỗ trợ" + push.

### US-042 — Hộp thư của tôi (admin)
**Là** Admin, **tôi muốn** thấy các cuộc hỗ trợ và cuộc tôi đã mở, lọc theo vai trò **để** xử lý hàng đợi.
Ưu tiên: Must · Agent: backend-dotnet, dba-sqlserver · Mockup: `AdminChat` ("Hộp thư của tôi · 12", chip Tất cả/Khách hàng/Môi giới/Chủ nhà) · PROMPT mục 8.5

- **Given** Admin **When** lấy hộp thư **Then** gồm: Support chưa phân công + Support phân công cho tôi + Direct mà tôi là thành viên (Giả định Q-27), keyset, kèm dòng ngữ cảnh ("Khách thuê · P.402", "Hỗ trợ · Ưu đãi tải app").
- **Given** chip Khách hàng/Môi giới/Chủ nhà **When** chọn **Then** lọc theo AppType đối phương.
- **Given** ô tìm "Tên, SĐT, mã tòa nhà..." **When** nhập **Then** lọc theo tên, SĐT (so khớp số đã chuẩn hoá), ContextTitle/ContextId.
- **Given** đếm **When** gọi `MonitorCountsDto` **Then** trả `MyInbox`, `MyInboxUnread`, `Monitored`, `Flagged`, `OpenReports` cho badge (Tin nhắn "4", Bị gắn cờ "3", "Giám sát hội thoại · 1.284").

### US-043 — Phân công / chuyển cho nhân viên khác
**Là** Admin, **tôi muốn** nhận hoặc chuyển cuộc hỗ trợ cho đồng nghiệp **để** chia việc.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `AdminChat` ("Chuyển cho nhân viên khác") · PROMPT mục 9 `/assign`

- **Given** Support **When** `POST /api/admin/conversations/{id}/assign { adminParticipantId }` **Then** cập nhật `AssignedAdminParticipantId`, thêm admin mới làm thành viên, phát `conversationUpdated`, ghi audit.
- **Given** admin trả lời Support chưa phân công **When** gửi tin **Then** tự phân công cho người đó (Giả định Q-27).
- **Given** đích không phải Admin **When** assign **Then** 400.
- **Given** hội thoại Direct **When** assign **Then** 400 `not_support_conversation` (Giả định).

### US-044 — Đánh dấu đã xử lý / khóa hội thoại
**Là** Admin, **tôi muốn** đóng cuộc đã xong hoặc khóa cuộc vi phạm **để** hộp thư gọn và ngăn vi phạm tiếp.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `AdminChat` ("Đánh dấu đã xử lý") · PROMPT mục 9

- **Given** Admin **When** `POST /api/admin/conversations/{id}/resolve` **Then** `Status = Resolved`, rời khỏi bộ lọc mặc định của hộp thư, ghi audit, phát `conversationUpdated`.
- **Given** Admin **When** `POST /api/admin/conversations/{id}/lock` **Then** `Status = Locked`, thêm tin hệ thống "Cuộc trò chuyện đã bị khóa bởi Phòng Tốt", mọi người không gửi được (US-029), ghi audit.
- **Given** cần mở khoá **When** gọi `.../unlock` **Then** Giả định Q-13 (cần thêm endpoint — solution-architect duyệt).

### US-045 — Giám sát hội thoại (danh sách)
**Là** Admin, **tôi muốn** duyệt mọi hội thoại Customer↔Broker và Broker↔Host, lọc bị gắn cờ, theo cặp vai **để** phát hiện rủi ro.
Ưu tiên: Must · Agent: backend-dotnet, dba-sqlserver · Mockup: `AdminChat` (tab "Giám sát hội thoại · 1.284") · PROMPT mục 9 `/admin/monitor/conversations`

- **Given** Admin **When** `GET /api/admin/monitor/conversations?flagged=true&pair=customer-broker&q=` **Then** trả danh sách Direct (không gồm Support) keyset theo `LastMessageAt`, có tên 2 bên, nhãn vai, ContextTitle, IsFlagged.
- **Given** `pair=broker-host` **When** lọc **Then** chỉ cặp Broker↔Host.
- **Given** người không phải Admin **When** gọi **Then** 403.

### US-046 — Ẩn tin nhắn / bỏ qua cảnh báo
**Là** Admin, **tôi muốn** ẩn tin vi phạm hoặc bỏ qua cảnh báo sai **để** xử lý cờ nhanh.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `AdminChat` (nút "Ẩn tin nhắn", "Bỏ qua") · PROMPT mục 8.5 (6), 9

- **Given** Admin **When** `POST /api/admin/messages/{id}/hide { reason }` **Then** `Status = HiddenByAdmin`, phát `messageUpdated` tới `conv:{id}`, người dùng thấy "Tin nhắn đã bị ẩn", ghi audit.
- **Given** tin bị ẩn là tin cuối **When** ẩn **Then** cập nhật `LastMessagePreview`.
- **Given** Admin bấm "Bỏ qua" **When** `POST /api/admin/messages/{id}/unflag` **Then** xoá `FlagReason`; nếu hội thoại không còn tin bị gắn cờ → `IsFlagged = 0`; ghi audit (Giả định Q-16: endpoint mới).

### US-047 — Xử lý báo cáo & danh sách bị gắn cờ
**Là** Admin, **tôi muốn** xem hàng đợi báo cáo + tin bị gắn cờ và đóng từng mục **để** không bỏ sót.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `AdminChat` (menu "Bị gắn cờ" badge đỏ "3") · PROMPT mục 4, 11 `/flags`

- **Given** Admin **When** `GET /api/admin/flags` **Then** trả gộp báo cáo Open + tin bị gắn cờ tự động chưa xử lý, mới nhất trước (Giả định Q-16: endpoint mới).
- **Given** Admin **When** `POST /api/admin/reports/{id}/resolve|reject { note }` **Then** cập nhật `Status`, `HandledByParticipantId`, `HandledAt`, ghi audit.
- **Given** đã xử lý **When** đếm badge **Then** giảm tương ứng.

### US-048 — Hạn chế tài khoản
**Là** Admin, **tôi muốn** hạn chế một tài khoản vi phạm **để** họ không nhắn tiếp.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: `AdminChat` ("Hạn chế tài khoản" viền đỏ) · PROMPT mục 9 `/admin/participants/{id}/restrict`

- **Given** Admin **When** `POST /api/admin/participants/{id}/restrict { reason }` (có xác nhận ở UI) **Then** `Status = Restricted`, người đó không gửi tin/mở hội thoại (US-029), ghi audit.
- **Given** cần cấm hẳn **When** `{ level: "ban" }` **Then** `Status = Banned`, phát `forceLogout` tới `user:{id}`, server ngắt mọi kết nối Hub của người đó; từ đó không đọc/gửi/tải file được (quyết định #27).
- **Given** bỏ hạn chế **When** `.../unrestrict` **Then** về Active (Giả định Q-12).
- **Given** đích là Admin **When** restrict **Then** 403.
- **Given** hạn chế **When** áp dụng **Then** chỉ trên participant của app đó hay mọi app của UserId? → Giả định Q-12: mọi participant cùng UserId.

### US-049 — Mẫu tin nhắn (templates)
**Là** Admin, **tôi muốn** chèn nhanh mẫu tin theo loại người nhận **để** trả lời nhất quán.
Ưu tiên: Must · Agent: backend-dotnet, dba-sqlserver (seed) · Mockup: `AdminChat` ("Mẫu tin:"), `AdminNewMessage` (chip mẫu) · PROMPT mục 6.1, 9

- **Given** seed **When** khởi tạo DB **Then** có 3 mẫu: "Nhắc đặt cọc qua app", "Yêu cầu xác minh giấy tờ", "Cập nhật chính sách".
- **Given** `GET /api/admin/templates?appType=3` **When** gọi **Then** trả mẫu `IsActive` có `TargetAppType = 3` hoặc null, theo `SortOrder`.
- **Given** Admin **When** `POST`/`PUT /api/admin/templates` **Then** tạo/sửa (Title ≤ 100, Body ≤ 4000), ghi audit.
- **Given** mẫu có biến `{ten}`, `{phong}` **When** chèn **Then** Giả định: thay thế ở client theo người nhận + phòng đã chọn.

### US-050 — Thông báo hàng loạt
**Là** Admin, **tôi muốn** gửi thông báo tới toàn bộ khách/môi giới/chủ nhà **để** công bố chính sách, ưu đãi.
Ưu tiên: Should · Agent: backend-dotnet · Mockup: `AdminChat` (nút "Thông báo hàng loạt"), `Main` (tin "Mã ưu đãi 500.000đ…" từ Phòng Tốt Hỗ trợ) · PROMPT mục 9, 1 (Hangfire)

- **Given** Admin **When** `POST /api/admin/broadcasts { title, body, targetAppTypes:[1,2], scheduledAt? }` **Then** lưu Broadcast, enqueue/schedule job Hangfire, ghi audit.
- **Given** job chạy **When** gửi **Then** với mỗi participant thuộc AppType đích: thêm tin vào hội thoại Support của người đó (tạo nếu chưa có, ngữ cảnh "Thông báo") + push; xử lý theo lô, cập nhật `SentCount`; chạy lại không gửi trùng (dùng `clientMsgId` tất định theo `broadcastId+participantId`) — Giả định Q-22.
- **Given** đặt lịch tương lai **When** tới giờ **Then** gửi; trước giờ có thể huỷ (Could).

### US-051 — Xuất lịch sử hội thoại
**Là** Admin, **tôi muốn** xuất lịch sử một hội thoại **để** làm bằng chứng khi tranh chấp.
Ưu tiên: Should · Agent: backend-dotnet · Mockup: `AdminChat` (giám sát: nút "Xuất lịch sử") · PROMPT mục 8.5 (6)

- **Given** Admin **When** `GET /api/admin/conversations/{id}/export` **Then** trả file CSV UTF-8 (có BOM) gồm thời gian (giờ VN), người gửi, vai trò, loại tin, nội dung (kể cả tin đã ẩn, có cột trạng thái), FlagReason (Giả định Q-23).
- **Given** xuất **When** thành công **Then** ghi audit `export_history`.

### US-052 — Nhắn riêng cho người liên quan
**Là** Admin đang xem một vụ việc, **tôi muốn** bấm "Nhắn" cạnh khách/môi giới liên quan **để** mở ngay cuộc 1-1 với họ.
Ưu tiên: Should · Agent: backend-dotnet · Mockup: `AdminChat` (cột phải "Nhắn riêng cho người liên quan": Hoàng Anh, Nguyễn Minh Tuấn) · PROMPT mục 8.5 (5)

- **Given** hội thoại có ngữ cảnh phòng P402 **When** `GET /api/admin/conversations/{id}/related` **Then** trả những người có hội thoại cùng ngữ cảnh (khách thuê, môi giới phụ trách) trừ người đang nhắn, kèm nhãn app ("Khách thuê · app Phòng tốt", "Môi giới · Phòng tốt for Pro") (Giả định Q-24: nguồn "người liên quan").
- **Given** bấm "Nhắn" **When** gọi US-041 với cùng ngữ cảnh **Then** mở/tạo 1-1 và chuyển sang hội thoại đó (không gửi tin tự động).

## E7. Push & thông báo

### US-053 — Đăng ký thiết bị nhận push
**Là** người dùng app, **tôi muốn** đăng ký thiết bị **để** nhận thông báo khi app ở nền.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: — · PROMPT mục 6.1, 9

- **Given** **When** `POST /api/devices { platform: iOS|Android|Web, token, appVersion }` **Then** upsert theo `Token` (unique); token đã thuộc participant khác thì chuyển sang participant hiện tại.
- **Given** đăng xuất **When** `DELETE /api/devices/{token}` **Then** xoá (Giả định: thêm endpoint).

### US-054 — Gửi push FCM cho người offline
**Là** người nhận đang không mở chat, **tôi muốn** nhận thông báo có tên người gửi và đoạn tin **để** không lỡ.
Ưu tiên: Must · Agent: backend-dotnet · Mockup: — · PROMPT mục 1, 6.3, 12.2

- **Given** tin mới, người nhận không có kết nối SignalR **When** sau commit **Then** enqueue job Hangfire gửi FCM tới mọi token của người đó, `data = { conversationId, messageId }` để app gọi `chat:open`.
- **Given** người nhận đang online **When** gửi **Then** không push (Giả định: kể cả khi đang mở hội thoại khác).
- **Given** hội thoại `MutedUntil` > hiện tại **When** gửi **Then** không push.
- **Given** FCM báo token không hợp lệ **When** gửi **Then** xoá token.
- **Given** nội dung push **When** tạo **Then** tiêu đề là tên người gửi (Support → "Phòng Tốt Hỗ trợ"); thân là preview ≤ 100 ký tự; tin ảnh → "[Ảnh]".

## E8. Dữ liệu, migration & seed

### US-055 — Lược đồ CSDL & migration InitialCreate
**Là** đội phát triển, **tôi muốn** schema `chat` đúng mục 6 **để** mọi use case chạy trên SQL Server.
Ưu tiên: Must · Agent: dba-sqlserver · Mockup: — · PROMPT mục 6

- **Given** migration `InitialCreate` **When** áp lên DB trống **Then** tạo đủ 11 bảng mục 6.1, collation `Vietnamese_100_CI_AS_SC_UTF8`, `DATETIME2(3)` UTC, enum `TINYINT`, cột JSON có `CHECK (ISJSON(col)=1)`.
- **Given** bảng Messages **When** kiểm index **Then** PK NONCLUSTERED, `CIX_Messages_Conv_Id` CLUSTERED, `UX_Messages_Conv_ClientMsg` UNIQUE, Full-Text trên `Content` (script trong migration).
- **Given** các index khác **When** kiểm **Then** đúng tên/thứ tự/filter như mục 6.1.
- **Given** CI **When** `dotnet ef migrations has-pending-model-changes` **Then** không có thay đổi chưa tạo migration.

### US-056 — Dữ liệu seed theo mockup
**Là** QA/designer, **tôi muốn** dữ liệu dev giống hệt mockup **để** so sánh giao diện.
Ưu tiên: Must · Agent: dba-sqlserver (+ backend-dotnet cho Fake gateway) · Mockup: cả 6 · PROMPT mục 14

- **Given** môi trường Development **When** API khởi động **Then** tự migrate + seed: 9 participant mục 14 (thêm Vũ Thanh Thu — Host, và "Anh Quốc Bảo"/"Phạm Quốc Bảo" theo mockup — Giả định Q-25), 4 tòa nhà, các hội thoại và tin như 6 mockup, gồm tin bị gắn cờ "Vậy em chuyển khoản tiền cọc trực tiếp cho chị nhé…".
- **Given** seed chạy lần 2 **When** khởi động lại **Then** không nhân đôi dữ liệu.
- **Given** môi trường khác Development **When** khởi động **Then** không seed dữ liệu mẫu (chỉ 3 mẫu tin).

## E9. Integration test bắt buộc (mục 15)

> Tất cả: Agent **qa-test-engineer** (backend-dotnet hỗ trợ fixture), dự án `PhongTot.Chat.IntegrationTests`, Testcontainers MsSql + SignalR test client, token sinh bằng khóa dev. Phải chạy được trong CI (US-097). Mockup: —.

### US-057 — IT1: Gửi trùng ClientMsgId chỉ tạo 1 tin
- **Given** hội thoại Customer↔Broker **When** gửi 2 lần (tuần tự) và 5 lần song song cùng `clientMsgId` **Then** DB có đúng 1 tin; mọi lần trả cùng `messageId`; `UnreadCount` của người nhận = 1.

### US-058 — IT2: Customer không tạo được hội thoại với Host
- **Given** token Customer (PFR) và participant Host **When** `POST /api/conversations` **Then** 403 `policy_denied`, không có bản ghi Conversations mới. Thêm case: Host → Customer cũng 403.

### US-059 — IT3: Admin tạo được hội thoại với cả 3 vai trò
- **Given** token Admin (PFW) **When** `POST /api/admin/conversations` lần lượt tới Customer, Broker, Host **Then** cả 3 trả **201**, có tin đầu tiên, có `AdminAuditLogs`; gọi lại lần 2 trả **200** cùng `conversationId` (quyết định #23 — test cả hai nhánh).

### US-060 — IT4: Bị chặn thì không gửi được
- **Given** A chặn B **When** B gửi tin vào hội thoại chung (REST và Hub) **Then** bị từ chối `blocked`, không lưu tin; sau khi A bỏ chặn, B gửi được.

### US-061 — IT5: `/sync` trả đủ tin bị lỡ
- **Given** client nhận tới Id N, sau đó có 3 tin mới ở 2 hội thoại và 1 tin ở hội thoại không phải thành viên **When** `GET /api/sync?sinceMessageId=N` **Then** trả đúng 3 tin, tăng dần; với 501 tin lỡ thì trả 500 + `hasMore=true`.

### US-062 — IT6: Token hết hạn thì Hub ngắt kết nối
- **Given** kết nối Hub bằng token còn hạn vài giây **When** gọi `SendMessage` sau `exp` **Then** client nhận `forceLogout(token_expired)` và `HubException("token_expired")`, sau đó kết nối bị đóng; tin không được lưu (quyết định #25).

### US-063 — IT7: Upload sai định dạng hoặc quá kích thước bị từ chối
- **Given** file `.exe` đổi đuôi `.jpg`, và ảnh hợp lệ 10MB + 1 byte **When** `POST /api/files` **Then** lần lượt **415** (sai định dạng) và **413** (quá cỡ) — quyết định #24; thư mục storage không còn file; không có Attachment.

### US-064 — IT8: Người ngoài hội thoại không tải được file
- **Given** file trong hội thoại A↔B, người C (đã xác thực) **When** C gọi `GET /api/files/{attachmentId}/download-url` và GET URL đã ký cho A nhưng đổi `p` thành C **Then** download-url trả **404** (không lộ sự tồn tại của file — quyết định #24); URL đã ký bị sửa `p` trả 403 (chữ ký sai); A tải được (200, hỗ trợ Range 206).

### US-065 — Test kiến trúc (NetArchTest, mục 15 #9 & 16.3)
Agent: qa-test-engineer (+ solution-architect duyệt quy tắc).
- (Quyết định Tech Lead #8b: qa-test-engineer viết, luật lấy từ `AGENTS.md`.)
- **Given** `UnitTests/ArchitectureTests.cs` **When** `dotnet test` **Then** pass: Domain không phụ thuộc project/thư viện hạ tầng; Application không tham chiếu Infrastructure, EF Core, SignalR; handler kết thúc bằng `Handler`; Endpoint không gọi trực tiếp `DbContext`.

---

# GIAI ĐOẠN 2 — MÀN HÌNH & TÍCH HỢP CLIENT

## E10. chat-web — màn hình người dùng

### US-066 — Design tokens, icon & khung chat-web
**Là** designer, **tôi muốn** mọi màu/cỡ chữ/bo góc lấy từ token **để** giao diện đồng nhất với mockup.
Ưu tiên: Must · Agent: frontend-angular (+ ui-fidelity-reviewer) · Mockup: cả 6 · PROMPT mục 7

- **Given** `libs/design-tokens` **When** build **Then** có `_tokens.scss` (CSS custom properties `--pt-*` đúng bảng mục 7) và `tokens.ts`.
- **Given** SCSS ngoài `libs/design-tokens` **When** chạy stylelint **Then** không có mã hex.
- **Given** `pt-icon` **When** hiển thị **Then** SVG nét (stroke 2, round), không emoji; nút chỉ có icon có `aria-label`; vùng chạm ≥ 44px.
- **Given** font **When** tải **Then** Montserrat cho tiêu đề/logo, Helvetica Neue/Arial cho nội dung.

### US-067 — Danh sách hội thoại mobile (app Khách)
**Là** Customer, **tôi muốn** thấy danh sách tin nhắn như mockup **để** chọn cuộc trò chuyện.
Ưu tiên: Must · Agent: frontend-angular · Mockup: `Main` · PROMPT mục 8.1

- **Given** 390×844 **When** mở `/inbox?app=customer` **Then** đúng bố cục mục 8.1: H1 "Tin nhắn", nút soạn tin 44px, ô tìm "Tìm theo tên, tòa nhà...", chip "Tất cả"/"Chưa đọc · 3"/"Hỗ trợ", dòng hội thoại (avatar 52px + chấm online 12px, tên 15/600 + nhãn vai trò, thời gian, icon nhà + tòa nhà, tin cuối đậm nếu chưa đọc, badge teal 20px).
- **Given** danh sách dài **When** cuộn **Then** dùng virtual scroll (`@angular/cdk`), tải thêm theo cursor.
- **Given** chọn chip "Chưa đọc" **When** bấm **Then** gọi API `filter=unread`; số trên chip = số hội thoại chưa đọc.
- **Given** tin mới đến (realtime) **When** đang ở danh sách **Then** dòng nhảy lên đầu, badge tăng, không tải lại trang.
- **Given** `?embed=1` **When** mở **Then** ẩn tab bar dưới; không embed → hiện tab bar 5 mục, "Tin nhắn" đang chọn.
- **Given** thời gian **When** hiển thị **Then** "16:40", "Hôm qua", "T5", "28/10" (giờ Việt Nam).
- **Given** nút soạn tin **When** bấm **Then** Giả định Q-26 (mở danh sách "Nhắn Phòng Tốt Hỗ trợ"/môi giới đã từng nhắn).
- Áp dụng tương tự cho app Pro (`?app=broker`) và Host (`?app=host`) với nhãn vai trò tương ứng.

### US-068 — Màn chat mobile Customer↔Broker
**Là** Customer, **tôi muốn** chat với môi giới, thấy thẻ phòng ghim và lịch hẹn **để** chốt lịch xem phòng.
Ưu tiên: Must · Agent: frontend-angular · Mockup: `MobileChat` · PROMPT mục 8.2

- **Given** mở hội thoại **When** hiển thị **Then** đúng mục 8.2: header trắng (back 44px, avatar 40px, tên 16/600, "Môi giới Phòng Tốt · Đang hoạt động" + chấm xanh, icon gọi teal), thẻ phòng ghim (ảnh 64px, tên, địa chỉ, "từ 3.500.000đ · Còn 1 phòng", "Xem"), nhãn ngày "Hôm nay", bong bóng 2 phía đúng màu/bo góc, giờ 11px, "· Đã xem", lưới ảnh 2 cột với ô "+3" phủ tối 55%, thẻ lịch hẹn, hàng câu hỏi nhanh, composer.
- **Given** bấm back **When** trong WebView **Then** gửi `nav:back`; web độc lập → quay lại danh sách.
- **Given** bấm gọi **When** **Then** gửi `nav:call { phone }` (Giả định Q-28 về số điện thoại).
- **Given** bấm "Xem" trên thẻ phòng **When** **Then** `pt.openRoom(roomId)` (US-088).
- **Given** bấm chip câu hỏi nhanh ("Giá điện nước?", "Có chỗ để xe không?", "Đặt cọc") **When** **Then** điền vào ô nhập và gửi ngay (Giả định: gửi ngay; "Đặt cọc" → Giả định Q-09).
- **Given** cuộn lên đầu **When** còn tin cũ **Then** tải thêm 30 tin, giữ vị trí cuộn.
- **Given** mở hội thoại **When** tin hiển thị **Then** gọi MarkRead tới tin cuối thấy được.
- **Given** "Đổi giờ"/"Chỉ đường" trên thẻ lịch hẹn **When** bấm **Then** Giả định Q-09 ("Chỉ đường" mở bản đồ theo vị trí phòng; "Đổi giờ" gửi bridge mở màn lịch hẹn native).

### US-069 — Màn chat mobile Broker↔Host (1-1)
**Là** Broker/Host, **tôi muốn** trao đổi lịch xem phòng và gửi video **để** phối hợp dẫn khách.
Ưu tiên: Must · Agent: frontend-angular · Mockup: `MobileHost` · PROMPT mục 8.3

- **Given** hội thoại Broker↔Host **When** hiển thị **Then** dùng chung component 8.2, là **1-1** (không hiển thị dạng nhóm 3 người dù mockup có), có banner bảo vệ (US-039).
- **Given** thẻ "Yêu cầu xem phòng P.402 · Hôm nay, 17:30 · 1 khách" **When** Host xem **Then** có nút "Đề xuất giờ khác" (viền) và "Xác nhận" (teal); kết quả bấm → Giả định Q-09.
- **Given** tin video **When** đang tải lên **Then** có nút play, thời lượng "0:42", thanh tiến trình cạnh dưới, nhãn "Đang tải lên 68%".
- **Given** composer **When** hiển thị **Then** icon ảnh, icon nhà (gửi thẻ phòng), ô nhập, nút gửi teal (placeholder "Nhập tin nhắn..." thay vì "Nhắn cho nhóm..." — Giả định Q-19).

### US-070 — Web khách 3 cột
**Là** Customer trên máy tính, **tôi muốn** thấy danh sách, khung chat và thông tin phòng cùng lúc **để** vừa chat vừa xem phòng.
Ưu tiên: Must · Agent: frontend-angular · Mockup: `WebChat` · PROMPT mục 8.4

- **Given** 1440px **When** mở **Then** đúng mục 8.4: header 64px (logo "Phòng tốt" `#1FA9A8`, menu 4 mục, "Phòng đã lưu", "Tin nhắn" teal + badge, avatar 36px); 3 cột gap 16px max 1360px (360px | co giãn | 320px).
- **Given** cột giữa **When** hiển thị **Then** header có "Gọi" (viền) và "Đặt lịch xem" (teal), lưới ảnh 3 cột, thẻ lịch hẹn có "Chỉ đường", dòng typing "Tuấn đang nhập..." (3 chấm), composer (đính kèm, ảnh, "Nhập tin nhắn, Enter để gửi", nút "Gửi").
- **Given** Enter **When** gõ **Then** gửi; Shift+Enter xuống dòng.
- **Given** cột phải **When** hội thoại có ngữ cảnh phòng **Then** ảnh 170px, tên 17/700, địa chỉ, 3 tag (tag "Chỉ còn 1 phòng trống" nhấn mạnh), giá 20/700 teal "/tháng", "Xem chi tiết" (viền) + "Đặt cọc" (teal, chữ trắng 700), lưới "Ảnh và tệp đã gửi" 4 cột (ô "+5"), link "Báo cáo cuộc trò chuyện".
- **Given** màn < 768px **When** mở **Then** 1 cột (danh sách → chat), cột phải thành drawer.
- **Given** "Đặt lịch xem"/"Đặt cọc" **When** bấm **Then** điều hướng sang trang tương ứng của phongtot.com (Giả định Q-09).

### US-071 — Realtime client & tự kết nối lại
**Là** người dùng, **tôi muốn** tin đến ngay và tự đồng bộ khi mạng quay lại **để** không phải tải lại trang.
Ưu tiên: Must · Agent: frontend-angular · Mockup: — · PROMPT mục 11

- **Given** `ChatHubService.connect()` **When** mất kết nối **Then** thử lại theo `[0, 2000, 5000, 10000, 30000]`; `onreconnected` gọi `/sync?sinceMessageId=lastId`.
- **Given** sự kiện `message`, `messageUpdated`, `read`, `typing`, `conversationUpdated`, `presence` **When** nhận **Then** cập nhật Store (signals) một chiều; component không gọi API trực tiếp.
- **Given** `forceLogout` hoặc 401 **When** nhận **Then** web: chuyển về đăng nhập Phòng Tốt; WebView: gửi `auth:expired`.
- **Given** `connectionState` **When** đang kết nối lại **Then** hiển thị chỉ báo nhẹ (Giả định: dải "Đang kết nối lại…").

### US-072 — Gửi tin lạc quan & hàng đợi offline
**Là** người dùng mạng yếu, **tôi muốn** tin hiện ngay khi bấm gửi và tự gửi khi có mạng **để** chat không bị gián đoạn.
Ưu tiên: Must · Agent: frontend-angular · Mockup: — · PROMPT mục 11

- **Given** bấm gửi **When** chưa có phản hồi **Then** tin hiện ngay trạng thái "Đang gửi…" với `clientMsgId` sinh ở client.
- **Given** server trả **When** khớp `clientMsgId` **Then** thay bằng tin thật (không nhân đôi kể cả khi sự kiện `message` đến trước phản hồi).
- **Given** mất mạng **When** gửi **Then** lưu vào Dexie (IndexedDB); có mạng lại gửi theo đúng thứ tự; đóng/mở lại app vẫn còn hàng đợi.
- **Given** gửi lỗi không tạm thời (403/400) **When** **Then** hiển thị "Gửi lỗi – Thử lại", không tự thử lại vô hạn.

### US-073 — Upload ảnh/video phía client
**Là** người dùng, **tôi muốn** gửi ảnh nhanh, nhẹ và không lộ vị trí **để** tiết kiệm dữ liệu và bảo mật.
Ưu tiên: Must · Agent: frontend-angular · Mockup: `MobileChat`, `MobileHost`, `WebChat` · PROMPT mục 11

- **Given** chọn ảnh **When** gửi **Then** resize cạnh dài 1600px chất lượng 0.8, tạo thumbnail 320px, xoá EXIF/GPS, upload có thanh tiến trình, gửi tin Image với `attachmentId`.
- **Given** chọn nhiều ảnh **When** gửi **Then** hiển thị lưới (2 cột mobile, 3 cột web), quá 4 ảnh thì ô cuối "+N".
- **Given** video **When** gửi **Then** dùng `tus-js-client`, tải tiếp khi rớt mạng; hiển thị % trên bong bóng.
- **Given** file sai định dạng/quá cỡ **When** chọn **Then** báo lỗi ngay ở client trước khi upload (vẫn có kiểm tra server).

### US-074 — Menu "…" Báo cáo & Chặn người này
**Là** người dùng của cả 3 app, **tôi muốn** menu "…" có "Báo cáo" và "Chặn người này" **để** tự bảo vệ (App Store Guideline 1.2).
Ưu tiên: Must · Agent: frontend-angular · Mockup: `MobileHost` (icon ⓘ góc phải), `WebChat` (link "Báo cáo cuộc trò chuyện") · PROMPT mục 13

- **Given** màn chat ở mọi app **When** bấm "…" **Then** có "Báo cáo" (chọn lý do: Spam, Xúc phạm, Lừa đảo, Giao dịch ngoài nền tảng, Khác + ghi chú) và "Chặn người này" (có hộp xác nhận).
- **Given** nhấn giữ một tin **When** chọn "Báo cáo tin này" **Then** báo cáo đúng tin đó (Should).
- **Given** đã chặn **When** quay lại hội thoại **Then** composer bị khoá, hiện "Bạn đã chặn người này · Bỏ chặn".
- **Given** hội thoại Support **When** mở menu **Then** không có "Chặn" (US-037).

### US-075 — Xem ảnh toàn màn hình & tải file
**Là** người dùng, **tôi muốn** phóng to ảnh và tải file **để** xem chi tiết phòng, hợp đồng.
Ưu tiên: Must · Agent: frontend-angular (+ mobile-integration cho nhánh native) · Mockup: `MobileChat`, `WebChat` · PROMPT mục 12.2

- **Given** bấm ảnh **When** **Then** mở trình xem toàn màn hình trên web (vuốt qua lại, đóng bằng nút/Back).
- **Given** bấm "Tải về" trên web độc lập **When** **Then** lấy download-url và tải bằng `<a download>`.
- **Given** trong WebView **When** "Tải về"/"Lưu ảnh" **Then** đi qua bridge (US-090).

### US-076 — Thẻ tin đặc biệt (phòng, lịch hẹn, phiếu cọc, vị trí, hệ thống)
**Là** người dùng, **tôi muốn** thẻ giao dịch hiển thị rõ ràng **để** không phải hỏi lại.
Ưu tiên: Must · Agent: frontend-angular · Mockup: `MobileChat`, `MobileHost`, `WebChat`, `AdminChat` · PROMPT mục 6.2, 8

- **Given** tin RoomCard/Appointment/Deposit/Location/System **When** hiển thị **Then** dùng component `room-card`, `appointment-card`, `deposit-card`, `date-chip` từ snapshot Payload (không gọi API mới để vẽ).
- **Given** Deposit `waiting_host` **When** hiển thị **Then** "Chờ chủ nhà xác nhận" nền vàng `#FEF3C7`/`#92400E`, "Số tiền cọc 3.500.000đ", nút "Xem phiếu" → `pt.openDeposit(depositId)`.
- **Given** tin System **When** hiển thị **Then** nhãn giữa nền `#E9EBEF` (vd "Phòng Tốt Hỗ trợ bắt đầu cuộc trò chuyện · 16:55").
- **Given** tin bị ẩn **When** hiển thị **Then** "Tin nhắn đã bị ẩn" chữ nghiêng xám.
- **Given** tiền **When** hiển thị **Then** định dạng `3.500.000đ` (vi-VN).

### US-077 — chat-web chạy 3 chế độ
**Là** đội web/mobile, **tôi muốn** một bản chat-web dùng được độc lập, nhúng `<pt-chat>` và trong WebView **để** không phải viết 3 lần.
Ưu tiên: Must · Agent: frontend-angular · Mockup: `Main`, `WebChat` · PROMPT mục 11

- **Given** build WebView **When** `--base-href ./` + `HashLocationStrategy` **Then** chạy được từ file/đường dẫn tương đối.
- **Given** Angular Elements **When** trang phongtot.com đặt `<pt-chat app="customer">` **Then** chat hoạt động, token lấy từ phiên Phòng Tốt.
- **Given** trong WebView **When** khởi động **Then** token lấy qua `auth:token` (không đọc từ URL, không lưu localStorage); `?app=customer|broker|host` quyết định AppType/nhãn.

### US-078 — Hỗ trợ tiếp cận (a11y)
**Là** người dùng dùng trình đọc màn hình, **tôi muốn** điều khiển được chat **để** sử dụng bình thường.
Ưu tiên: Should · Agent: frontend-angular · Mockup: cả 6 · PROMPT mục 7

- **Given** mọi màn **When** kiểm bằng axe/Playwright **Then** không lỗi mức nghiêm trọng; tương phản chữ thường đạt WCAG AA; dùng `<button>`, `<a>`, `<input>`+`<label>` đúng; radiogroup có điều hướng phím.

## E11. Admin app — màn hình

### US-079 — Khung admin & hộp thư
**Là** Admin, **tôi muốn** giao diện "Phòng Tốt for Work" như mockup **để** làm việc hằng ngày.
Ưu tiên: Must · Agent: frontend-angular · Mockup: `AdminChat` · PROMPT mục 8.5

- **Given** 1440px **When** mở `/inbox` **Then** sidebar navy 220–240px (logo trắng, "for Work · Quản trị" `#9FE3E2`, menu Tổng quan / **Tin nhắn** badge teal "4" / Bị gắn cờ badge đỏ "3" / Thông báo / Người dùng / Quản lý phòng), thanh trên (H1 "Tin nhắn", segmented "Hộp thư của tôi · 12" | "Giám sát hội thoại · 1.284", "Thông báo hàng loạt", "+ Nhắn tin mới").
- **Given** cột danh sách **When** hiển thị **Then** ô tìm "Tên, SĐT, mã tòa nhà...", chip Tất cả (navy) | Khách hàng | Môi giới | Chủ nhà, dòng (avatar 40px, tên, nhãn — Môi giới admin dùng nền vàng `#FEF3C7`, giờ, dòng ngữ cảnh, tin cuối, badge).
- **Given** khung chat **When** hiển thị **Then** header (avatar, tên, nhãn, "Phòng tốt for Host · Đang hoạt động", "Gọi", "Đánh dấu đã xử lý"), banner ngữ cảnh `#EEFAFA` "Liên quan: …" + "Xem phòng", tin admin căn phải với dòng "Bạn · Thu Hà (Phòng Tốt Hỗ trợ)", thẻ phiếu cọc, composer ("Mẫu tin:" chip viền teal, đính kèm, thẻ phòng, placeholder "Nhắn cho Chị Lan với tư cách Phòng Tốt Hỗ trợ...", "Gửi").
- **Given** cột phải **When** hiển thị **Then** hồ sơ (avatar 56px, "Chủ nhà · 3 tòa nhà · 18 phòng", "Xem hồ sơ"), "Nhắn riêng cho người liên quan" (US-052), "Thao tác" (Chuyển cho nhân viên khác — US-043; Hạn chế tài khoản viền đỏ có xác nhận — US-048), "Phòng liên quan" + "Mở trong quản lý phòng".
- **Given** chip mẫu tin **When** bấm **Then** chèn nội dung mẫu vào ô nhập (không gửi ngay).
- **Given** "Đánh dấu đã xử lý" **When** bấm **Then** gọi US-044 resolve.
- Mục menu chưa thuộc phạm vi chat (Tổng quan, Người dùng, Quản lý phòng) → Giả định Q-29: liên kết sang hệ thống admin hiện có.

### US-080 — Modal "Nhắn tin mới"
**Là** Admin, **tôi muốn** chọn loại người nhận, người nhận, phòng, nội dung trong 1 modal **để** mở cuộc 1-1 nhanh.
Ưu tiên: Must · Agent: frontend-angular · Mockup: `AdminNewMessage` · PROMPT mục 8.6

- **Given** bấm "+ Nhắn tin mới" **When** mở **Then** modal 640px nền tối 45%, tiêu đề "Nhắn tin mới", phụ đề "Nhắn riêng 1-1 với tư cách Phòng Tốt Hỗ trợ", nút đóng.
- **Given** "1. Gửi tới" **When** chọn 1 trong 3 thẻ (Khách hàng · App Phòng tốt / Môi giới · Phòng tốt for Pro / Chủ nhà · Phòng tốt for Host) **Then** thẻ chọn viền 2px teal nền `#EEFAFA`; placeholder tìm kiếm đổi ("Tìm chủ nhà theo tên, tòa nhà..."); chip mẫu tin đổi theo loại.
- **Given** "2. Chọn người nhận" **When** gõ **Then** gọi US-007 (debounce 300ms), danh sách radio (avatar, tên, mô tả, SĐT che); chỉ chọn 1.
- **Given** "3. Gắn với phòng (không bắt buộc)" **When** mở dropdown **Then** liệt kê phòng liên quan người nhận (Giả định Q-24).
- **Given** "4. Nội dung" **When** chọn chip mẫu **Then** điền textarea (có thể sửa).
- **Given** footer **When** đã chọn **Then** "Gửi tới: **Nguyễn Thị Lan (Chủ nhà)**"; nút "Bắt đầu trò chuyện" chỉ bật khi có người nhận và nội dung.
- **Given** bấm "Bắt đầu trò chuyện" **When** thành công **Then** gọi `POST /api/admin/conversations`, đóng modal, điều hướng tới hội thoại (dùng lại nếu đã có).
- **Given** Esc/"Hủy" **When** bấm **Then** đóng, focus trả về nút mở; có focus trap.

### US-081 — Tab giám sát hội thoại (chỉ đọc)
**Là** Admin, **tôi muốn** đọc hội thoại người dùng và xử lý tin bị gắn cờ **để** ngăn giao dịch ngoài nền tảng.
Ưu tiên: Must · Agent: frontend-angular · Mockup: `AdminChat` (biến thể giám sát) · PROMPT mục 8.5 (6), 11 `/monitor`

- **Given** tab "Giám sát hội thoại" **When** mở `/monitor` **Then** cùng bố cục nhưng không có composer (chỉ đọc), có bộ lọc "Bị gắn cờ" và cặp vai.
- **Given** tin bị gắn cờ **When** hiển thị **Then** khung đỏ (`#FEF2F2`, viền `#FCA5A5`, chữ `#991B1B`), dòng "Hệ thống phát hiện: có thể giao dịch ngoài nền tảng", nút "Ẩn tin nhắn" (US-046) và "Bỏ qua".
- **Given** nút "Xuất lịch sử" **When** bấm **Then** tải file (US-051).
- **Given** mở hội thoại giám sát **When** **Then** Hub `JoinConversation` để nhận realtime.

### US-082 — Trang "Bị gắn cờ"
**Là** Admin, **tôi muốn** một hàng đợi báo cáo + cờ tự động **để** xử lý theo thứ tự.
Ưu tiên: Must · Agent: frontend-angular · Mockup: `AdminChat` (menu "Bị gắn cờ") · PROMPT mục 11 `/flags`

- **Given** `/flags` **When** mở **Then** danh sách mục (lý do, người báo cáo/hệ thống, đoạn tin, hội thoại, thời gian); bấm mở hội thoại ở chế độ giám sát; nút "Ẩn tin", "Bỏ qua", "Đóng báo cáo"/"Từ chối" (US-046, US-047).
- Thiết kế chi tiết không có mockup → Giả định Q-30: tái dùng bố cục danh sách của AdminChat.

### US-083 — Trang mẫu tin
**Là** Admin, **tôi muốn** quản lý mẫu tin **để** cả đội dùng chung.
Ưu tiên: Should · Agent: frontend-angular · Mockup: — (Giả định Q-30) · PROMPT mục 11 `/templates`

- **Given** `/templates` **When** mở **Then** bảng mẫu (Tiêu đề, Đối tượng, Bật/Tắt, Thứ tự), thêm/sửa trong form, kéo thả hoặc nhập thứ tự.

### US-084 — Trang thông báo hàng loạt
**Là** Admin, **tôi muốn** soạn và theo dõi thông báo hàng loạt **để** biết đã gửi cho bao nhiêu người.
Ưu tiên: Should · Agent: frontend-angular · Mockup: — (Giả định Q-30) · PROMPT mục 11 `/broadcasts`

- **Given** `/broadcasts` **When** tạo **Then** form tiêu đề, nội dung, chọn đối tượng (Khách/Môi giới/Chủ nhà), hẹn giờ; xác nhận trước khi gửi; danh sách hiển thị `Status`, `SentCount`.

### US-085 — Realtime & badge cho admin
**Là** Admin, **tôi muốn** badge và hộp thư cập nhật ngay **để** phản hồi kịp.
Ưu tiên: Must · Agent: frontend-angular · Mockup: `AdminChat` · PROMPT mục 8.5

- **Given** tin Support mới hoặc tin bị gắn cờ mới **When** xảy ra **Then** badge "Tin nhắn"/"Bị gắn cờ" và số "Hộp thư của tôi"/"Giám sát" cập nhật không cần tải lại.
- **Given** đồng nghiệp đã nhận (assign) hội thoại **When** **Then** dòng cập nhật người phụ trách.

## E12. `pt-bridge` & tích hợp React Native

### US-086 — Package `pt-bridge` (hợp đồng 2 chiều)
**Là** đội web & React Native, **tôi muốn** một hợp đồng sự kiện có kiểu **để** hai bên không lệch nhau.
Ưu tiên: Must · Agent: mobile-integration · Mockup: — · PROMPT mục 12

- **Given** `libs/pt-bridge` **When** build **Then** export type `NativeToWeb`, `WebToNative` đúng mục 12 và hàm `pt.getToken()`, `pt.chooseImage()`, `pt.getLocation()`, `pt.openRoom()`, `pt.openDeposit()`, `pt.downloadFile()`, `pt.openFile()`, `pt.setUnreadBadge()`.
- **Given** không chạy trong WebView **When** gọi hàm **Then** fallback web: input file, geolocation, mở `/phong/{id}` trên phongtot.com, `<a download>`.
- **Given** thông điệp lạ/sai kiểu **When** nhận **Then** bỏ qua an toàn, không ném lỗi; chỉ chấp nhận từ origin hợp lệ.

### US-087 — Token qua bridge & hết hạn token
**Là** người dùng app, **tôi muốn** chat dùng phiên đăng nhập của app **để** không đăng nhập lại.
Ưu tiên: Must · Agent: mobile-integration, frontend-angular · Mockup: — · PROMPT mục 5, 12

- **Given** WebView khởi động **When** native gửi `auth:token { token, appType }` **Then** chat kết nối Hub/API bằng token đó; không đọc token từ URL, không lưu localStorage.
- **Given** 401/`token_expired` **When** xảy ra **Then** web gửi `auth:expired`; native làm mới token và gửi lại `auth:token`; chat tự kết nối lại + sync.

### US-088 — Mở màn Chi tiết phòng native từ chat
**Là** Customer, **tôi muốn** bấm "Xem" trên thẻ phòng để mở màn phòng của app và bấm Back quay về đúng chỗ **để** không mất mạch chat.
Ưu tiên: Must · Agent: mobile-integration (tài liệu/sample), frontend-angular (gọi bridge) · Mockup: `MobileChat` ("Xem"), `WebChat` ("Xem chi tiết") · PROMPT mục 12.1

- **Given** thẻ phòng ghim, thẻ phòng trong tin, nút "Xem" **When** bấm **Then** `pt.openRoom(roomId)` → `nav:room { roomId, buildingId? }`.
- **Given** native nhận `nav:room` **When** điều hướng (deep link `phongtot://room/{id}` hoặc React Navigation) **Then** WebView chat KHÔNG bị huỷ; Back quay lại đúng hội thoại và vị trí cuộn.
- **Given** web độc lập **When** bấm **Then** mở `/phong/{id}` trên phongtot.com.
- **Given** "Xem phiếu" **When** bấm **Then** `pt.openDeposit(depositId)` → `nav:deposit` mở màn phiếu cọc/thanh toán native.

### US-089 — "Nhắn môi giới" từ màn phòng native (bridge)
**Là** Customer ở màn Chi tiết phòng native, **tôi muốn** bấm "Nhắn môi giới" và vào ngay cuộc chat gắn phòng đó **để** hỏi nhanh.
Ưu tiên: Must · Agent: mobile-integration, frontend-angular (backend: US-016) · Mockup: `MobileChat` · PROMPT mục 12.1

- **Given** native mở ChatScreen **When** gửi `chat:open { roomId, targetUserId }` **Then** web gọi `POST /api/conversations` (US-016) và điều hướng tới hội thoại, thẻ phòng được ghim.
- **Given** `chat:open { conversationId }` (từ push) **When** nhận **Then** mở đúng hội thoại.
- **Given** WebView chưa sẵn sàng/chưa có token **When** nhận `chat:open` **Then** xếp hàng và xử lý sau khi có `auth:token`.
- **Given** lỗi `policy_denied`/`target_not_found` **When** mở **Then** hiển thị thông báo thân thiện + lối tắt "Nhắn Phòng Tốt Hỗ trợ".

### US-090 — Tải, mở, chia sẻ file qua bridge
**Là** người dùng app, **tôi muốn** lưu ảnh/video vào thư viện và mở/chia sẻ tài liệu **để** dùng ngoài chat.
Ưu tiên: Must · Agent: mobile-integration, frontend-angular · Mockup: — · PROMPT mục 12.2

- **Given** bấm "Tải về"/"Lưu ảnh" **When** trong WebView **Then** web lấy download-url (US-034), gọi `pt.downloadFile({ id, url, fileName, mime, kind, sizeBytes })` → `file:download`.
- **Given** native gửi `file:progress { id, percent }` **When** nhận **Then** hiện tiến trình trên bong bóng tin.
- **Given** `file:done { localPath, savedTo }` **When** nhận **Then** hiện nút "Mở" (`file:open`) và "Chia sẻ" (`file:share`).
- **Given** `file:error` **When** `reason = expired_url` **Then** tự xin URL mới và tải lại (tối đa 1 lần); lý do khác → thông báo tương ứng (không có quyền / mạng / bộ nhớ đầy / lỗi khác).
- **Given** `MOBILE_INTEGRATION.md` **When** đọc **Then** có hướng dẫn `react-native-blob-util` (tiến trình, tải tiếp), camera-roll (xin quyền), file-viewer, share.

### US-091 — Chọn ảnh/video & vị trí từ native
**Là** người dùng app, **tôi muốn** chọn ảnh/video bằng trình chọn của máy và gửi vị trí **để** trải nghiệm tự nhiên.
Ưu tiên: Should · Agent: mobile-integration, frontend-angular · Mockup: `MobileChat` (nút "+", ảnh) · PROMPT mục 12

- **Given** bấm nút ảnh **When** trong WebView **Then** `media:pick { kind, max }`; native upload và trả `media:picked { attachmentId, key, kind, thumbKey }`; web gửi tin với `attachmentId` (Giả định Q-32: native tự upload qua `/api/files`/tus).
- **Given** "Gửi vị trí" **When** **Then** `location:request` → `location:result` → gửi tin Location (US-023).

### US-092 — Badge chưa đọc & điều hướng cơ bản
**Là** app native, **tôi muốn** cập nhật badge và xử lý back/gọi/đóng **để** tích hợp liền mạch.
Ưu tiên: Must · Agent: mobile-integration, frontend-angular · Mockup: `Main`, `MobileChat` · PROMPT mục 1, 12

- **Given** tổng chưa đọc đổi **When** web biết **Then** gửi `unread:count { count }`; native khi WebView chưa mở dùng `GET /api/unread-count`.
- **Given** `nav:back`/`nav:close`/`nav:call { phone }` **When** web gửi **Then** native xử lý (back stack, đóng màn, mở trình gọi).
- **Given** `app:foreground` **When** nhận **Then** web kiểm kết nối, gọi sync.
- **Given** giai đoạn 1 **When** chạy **Then** chỉ WebView giữ 1 kết nối SignalR/thiết bị; React Native KHÔNG kết nối SignalR.

### US-093 — Push FCM mở đúng hội thoại
**Là** người dùng app, **tôi muốn** chạm vào thông báo và vào thẳng cuộc chat **để** trả lời ngay.
Ưu tiên: Must · Agent: mobile-integration · Mockup: — · PROMPT mục 12.2

- **Given** push có `conversationId` **When** người dùng chạm (app tắt/nền) **Then** native mở ChatScreen và gửi `chat:open { conversationId }`.
- **Given** app khởi động **When** có FCM token **Then** gọi `POST /api/devices`.

### US-094 — Tài liệu tích hợp React Native
**Là** đội React Native, **tôi muốn** hướng dẫn đầy đủ **để** tích hợp không cần hỏi lại.
Ưu tiên: Must · Agent: mobile-integration · Mockup: — · PROMPT mục 1, 12.2

- **Given** `docs/MOBILE_INTEGRATION.md` **When** đọc **Then** có: `originWhitelist` (chỉ domain chat), `injectedJavaScriptBeforeContentLoaded`, `allowsInlineMediaPlayback`, nút back Android, preload WebView, push FCM → `chat:open`, quyền camera/ảnh/vị trí, tải file, giữ WebView khi mở màn phòng, `?embed=1`, `?app=`, và lộ trình chuyển SignalR sang native (1 kết nối/thiết bị, `skipNegotiation` + WebSockets).
- **Given** `samples/react-native/**` **When** đọc **Then** có ChatScreen mẫu xử lý đủ sự kiện bridge.

---

# GIAI ĐOẠN 3 — VẬN HÀNH, CI & CHẤT LƯỢNG

## E13. Vận hành, CI & chất lượng

### US-095 — Health check, log, metrics
**Là** đội vận hành, **tôi muốn** biết hệ thống còn sống và vì sao lỗi **để** xử lý sự cố nhanh.
Ưu tiên: Must · Agent: backend-dotnet, devops-engineer · Mockup: — · PROMPT mục 3.2

- **Given** `/health/live` **When** gọi **Then** 200 khi process chạy; `/health/ready` kiểm SQL Server, ổ file (cảnh báo < 20% trống), Hangfire.
- **Given** Serilog **When** ghi **Then** file theo ngày giữ 30 ngày, tuỳ chọn Seq, mỗi request có `CorrelationId`; KHÔNG log nội dung tin, token, query `/hubs/chat`.
- **Given** `/metrics` (OpenTelemetry, tắt được) **When** scrape **Then** có số kết nối SignalR, số tin/phút, lỗi 5xx.

### US-096 — Chạy local bằng docker compose
**Là** lập trình viên, **tôi muốn** `docker compose up` là có SQL Server + API **để** bắt đầu nhanh.
Ưu tiên: Must · Agent: devops-engineer · Mockup: — · PROMPT mục 15
- **Given** `docker-compose.yml` **When** `docker compose up` **Then** chạy SQL Server 2022 + API (+ Hangfire dashboard), API tự migrate + seed ở Development. (Máy hiện tại không có docker → ghi "chưa chạy".)

### US-097 — CI cho mọi Pull Request
**Là** team, **tôi muốn** CI chặn code chưa đạt **để** giữ chất lượng.
Ưu tiên: Must · Agent: devops-engineer · Mockup: — · PROMPT mục 16.4
- **Given** PR **When** CI chạy **Then** backend (`restore`, `build -warnaserror`, `format --verify-no-changes`, `test` có Testcontainers + kiến trúc, `list package --vulnerable`), kiểm NSwag client không lệch, frontend (`npm ci`, `nx affected -t lint test build`, stylelint, `npm audit --audit-level=high`), `ef migrations has-pending-model-changes`; bất kỳ bước nào đỏ → không merge.

### US-098 — Sinh API client TypeScript bằng NSwag
**Là** frontend, **tôi muốn** client sinh tự động từ OpenAPI **để** không lệch hợp đồng.
Ưu tiên: Must · Agent: devops-engineer (script), backend-dotnet (OpenAPI đúng) · Mockup: — · PROMPT mục 1, 15
- **Given** `npm run gen:api` **When** chạy **Then** sinh `libs/api-client` (không sửa tay); OpenAPI có Scalar/Swagger ở dev.

### US-099 — Sao lưu & triển khai
**Là** đội vận hành, **tôi muốn** quy trình backup và cấu hình proxy chuẩn **để** không mất dữ liệu và WebSocket ổn định.
Ưu tiên: Must · Agent: devops-engineer · Mockup: — · PROMPT mục 3.2
- **Given** `docs/OPERATIONS.md` **When** đọc **Then** có script backup SQL (full hằng ngày + log) và thư mục file ra máy khác, cấu hình nginx/IIS (WebSocket timeout ≥ 100 giây, `Upgrade`, giới hạn upload, `X-Accel-Redirect`), CORS chỉ domain web/admin Phòng Tốt, quy trình deploy giờ vắng.
- **Given** `docs/MIGRATE_TO_MINIO.md` **When** đọc **Then** có `mc mirror` giữ nguyên key.

### US-100 — Kiểm thử giao diện so với mockup
**Là** designer, **tôi muốn** 6 màn hình được chụp và so tự động **để** giữ đúng thiết kế.
Ưu tiên: Should · Agent: qa-test-engineer, ui-fidelity-reviewer · Mockup: cả 6 · PROMPT mục 15, 16.4 (5)
- **Given** dữ liệu seed **When** Playwright chụp 6 màn hình (390×844 cho mobile, 1440×900 cho web/admin) **Then** sai lệch ≤ 1% so với ảnh chuẩn `tests/visual/`.

### US-101 — Demo realtime 2 tab (tiêu chí hoàn thành)
**Là** người dùng nghiệm thu, **tôi muốn** thấy gửi–nhận realtime **để** xác nhận sản phẩm chạy.
Ưu tiên: Must · Agent: qa-test-engineer · Mockup: `WebChat`, `AdminChat` · PROMPT mục 15
- **Given** 2 tab trình duyệt (Customer ↔ Broker; Admin ↔ Host) **When** gửi tin **Then** bên kia nhận < 1 giây, "Đã xem" cập nhật, typing hiển thị.

### US-102 — Quy tắc & công cụ cho AI agent
**Là** team, **tôi muốn** quy tắc code được máy kiểm tra **để** AI không viết sai chuẩn.
Ưu tiên: Should · Agent: solution-architect (AGENTS.md, CLAUDE.md, rules), devops-engineer (`.mcp.json`, hook, husky, commitlint, `docs/AI_TOOLING.md`) · Mockup: — · PROMPT mục 16
- **Given** repo **When** kiểm **Then** có `AGENTS.md` (nguồn duy nhất), `.mcp.json` + bản Cursor/VS Code, `sql-dev` chỉ quyền đọc DB dev, hook PostToolUse format, husky + lint-staged + commitlint, analyzer/ESLint/stylelint như mục 16.3.

### US-103 — Ghi nhận rủi ro .NET 8 hết hỗ trợ
**Là** người dùng/chủ dự án, **tôi muốn** rủi ro .NET 8 (hết hỗ trợ 10/11/2026) được ghi và có đường nâng cấp **để** chủ động lên .NET 10.
Ưu tiên: Must · Agent: solution-architect · Mockup: — · briefing quyết định 1
- **Given** `docs/adr/*` + `docs/DECISIONS.md` **When** đọc **Then** ghi rõ quyết định dùng `net8.0` theo yêu cầu người dùng, rủi ro bảo mật sau EOL, cách nâng: đổi 1 dòng `TargetFramework` trong `Directory.Build.props` + cập nhật gói trong `Directory.Packages.props`.

---

## Truy vết nhanh

| Yêu cầu | Story |
|---|---|
| Ma trận quyền mục 4 | US-011, US-013, US-019, US-029, US-041, US-058, US-059 |
| Kiểm duyệt mục 13 | US-036, US-037, US-038, US-040, US-046, US-047, US-074, US-081, US-082 |
| 8 integration test mục 15 (+ kiến trúc) | US-057 … US-064 (+ US-065) |
| Liên thông pfr-api | US-001, US-002, US-005, US-006, US-007, US-008, US-016, US-089 |
| Đồng bộ khi mất mạng | US-021, US-026, US-071, US-072 |
| Upload/tải file qua bridge | US-031 … US-034, US-073, US-090, US-091 |
| Mở màn phòng native | US-088, US-089 |
| Admin nhắn tin mới | US-041, US-080 |
