# Tech Lead — quyết định vòng 1 (trả lời handoff solution-architect)

| # | Vấn đề | Quyết định | Giao cho |
|---|---|---|---|
| 1 | ChatPolicy.CanSend không xét Locked/Restricted; CheckStartDirect không xét người nhận Banned | Thêm `ChatPolicy.CheckSend(actor, sender, conversation, counterparts)` trả `Error?` (locked → `conversation_locked`, sender không Active → `participant_restricted`). `CheckStartDirect` từ chối người nhận `Banned` (`target_unavailable`). Chặn (block) vẫn kiểm tra ở handler vì cần DB. | backend-dotnet |
| 2 | Hội thoại Direct admin A mở, admin B không gửi được | **Của chung đội admin** (người dùng chỉ thấy "Phòng Tốt Hỗ trợ"). Admin được gửi vào hội thoại nếu là Support HOẶC Direct có một thành viên là Admin; admin chưa là thành viên Direct thì gửi được nhưng KHÔNG thêm làm thành viên (Direct giữ đúng 2 thành viên) — tin vẫn đứng tên "Phòng Tốt Hỗ trợ" + tên nhân viên. Việc nhận realtime của admin B: JoinConversation (giám sát). | backend-dotnet |
| 3 | Thiếu CanReport/CanBlock/CanModerate/CanMonitor | Thêm: `CanReport` = thành viên & tin không phải của mình; `CanBlock` = cả hai cùng trong một hội thoại Direct, không chặn được admin/Hỗ trợ; `CanModerate`/`CanMonitor` = admin. | backend-dotnet |
| 4 | SendMessage tra trùng ClientMsgId trước CanRead | Chuyển kiểm tra trùng xuống SAU `CanRead`/`CanSend`. | backend-dotnet |
| 5 | GetProfile của pfr-api theo userName, ChatParticipant không có UserName | Thêm cột `ChatParticipants.UserName NVARCHAR(100) NULL` (lấy từ claim `unique_name`). Đổi chữ ký `IUserDirectory.GetProfileAsync(string userId, string? userName, CancellationToken)`: có userName → `/User/GetProfile?userName=`; không có → tra qua `/User/Autocomplete`/`SearchUser` theo id, lỗi → null. Domain: `ChatParticipant.Create/UpdateProfile` nhận thêm `userName`. | backend-dotnet (Domain/Application/Infra), dba-sqlserver (cấu hình cột + migration + seed) |
| 6 | RS256 + nhiều Issuer | Giữ theo PROMPT nhưng tối giản: MỘT scheme JwtBearer; `Jwt:Issuers[]` → `ValidIssuers`; `Algorithm=HS256` dùng `SigningKey`, `RS256` dùng `Authority` (JWKS). Không làm nhiều scheme. | backend-dotnet |
| 7 | SignFileUrls N+1, path traversal | Chấp nhận N+1 có giới hạn: tối đa 100 key và **tối đa 20 hội thoại khác nhau** mỗi lần. Path traversal đã chặn bởi `StorageKey.TryParse` (whitelist ký tự, cấm `..` và `\`) — LocalDiskStorage phải kiểm tra thêm full path nằm trong RootPath. | backend-dotnet |
| 8a | .NET 8 EOL | Giữ .NET 8 theo người dùng; Tech Lead hỏi người dùng mốc nâng cấp khi tổng kết. | Tech Lead |
| 8b | Ai viết ArchitectureTests | **qa-test-engineer** (TEAM.md giao `backend/tests/**` cho QA); architect cung cấp danh sách luật (đã có trong AGENTS.md). | qa-test-engineer (Đợt 2) |

## Bổ sung sau handoff devops-engineer
| # | Vấn đề | Quyết định | Giao cho |
|---|---|---|---|
| 9 | tus: nginx/compose dùng `/api/uploads`, PROMPT ghi `/files/tus` | Giữ **`/api/files/tus`** (theo PROMPT). devops sửa nginx/compose ở vòng sửa. | devops-engineer (vòng sửa) |
| 10 | `.cs` đổi CRLF → LF trong `.editorconfig` + `.gitattributes` | Chấp nhận (file thực tế là LF, tránh CI đỏ). Architect ghi vào DECISIONS. | solution-architect (vòng sửa) |
| 11 | Briefing ghi "không có runtime .NET 8" | SAI — máy có runtime 8.0.34. Không cần `DOTNET_ROLL_FORWARD`. | mọi agent |
| 12 | Tên cấu hình | `ConnectionStrings:ChatDb`, `Storage:RootPath`, `Storage:UseXAccelRedirect`, `Files:UrlSigningKey`, Swagger `/swagger/v1/swagger.json`, `gen:api` đọc `OPENAPI_URL`. | backend-dotnet, frontend-angular |
| 13 | Q-03: "Nhắn tin mới" của admin khác nhau tạo hội thoại trùng | PairKey cho hội thoại admin mở dùng định danh chung đội hỗ trợ: `"0:{targetId}:{ctxType}:{ctxId}"` (`PairKey.CreateForSupportTeam`). Mọi admin mở lại đúng hội thoại đó. | backend-dotnet |
| 14 | Q-04, Q-07, Q-08 (chặn phát hành) | Hỏi người dùng khi tổng kết; P1 tiếp tục với Fake + giả định trong OPEN_QUESTIONS. | Tech Lead |
| 15 | pt-bridge: web xin token thế nào (mục 12 không có sự kiện xin token) | Dùng `auth:expired` làm yêu cầu token; native trả `auth:token`; 2 lần liên tiếp → native làm mới qua SSO. Không đổi hợp đồng. | mobile-integration, frontend-angular |
| 16 | `media:pick` thiếu conversationId cho upload | Thêm trường tuỳ chọn `conversationId?: string` (tương thích ngược). | mobile-integration, frontend-angular |
| 17 | Rủi ro retry execution strategy giữa transaction (UnreadCount cộng 2 lần) | Mọi thay đổi aggregate phải nằm trong lambda của `ExecuteInTransactionAsync`; lambda bắt đầu bằng `ClearTracking()` + tải lại aggregate + kiểm tra lại policy. QA viết test hồi quy. | backend-dotnet, qa-test-engineer |
| 18 | pfr-api `/Building/Detail` chỉ trả UserName của môi giới/chủ nhà, chat định danh bằng `nameid` | `RoomInfo` thêm `BrokerUserName`/`HostUserName`; `ParticipantRef` cho phép chỉ có `UserName`; `ParticipantResolver` gọi `GetProfileAsync(null, userName)` để lấy `UserId` (nameid) rồi mới tạo participant. Làm ở vòng sửa sau review. Liên quan Q-06/Q-07 (hỏi người dùng). | backend-dotnet (vòng sửa) |
| 19 | Khi admin ẩn tin, LastMessagePreview giữ nội dung cũ | Ẩn tin cuối → preview đổi thành "Tin nhắn đã bị ẩn". Vòng sửa. | backend-dotnet (vòng sửa) |

## Sau review vòng 1 (code + UI)
| # | Vấn đề | Quyết định | Giao cho |
|---|---|---|---|
| 20 | C-01: enum JSON — backend chuỗi camelCase, frontend số | **JSON body dùng SỐ** (khớp TINYINT, PROMPT, briefing). Bỏ `JsonStringEnumConverter` khỏi output. Query string (`filter`, `role`, `appType`…) nhận cả số lẫn chuỗi KHÔNG phân biệt hoa thường (sửa C-02). | backend-dotnet |
| 21 | Hợp đồng lệch (C-03, C-04, H-01, H-02, H-04, H-05, H-07, H-08) | Backend là nguồn sự thật đã có test → frontend sửa theo backend; riêng H-06 (`dismiss-flag`) và H-03 (admin nhận realtime) backend làm thêm. Presence: backend đổi field thành `isOnline` (khớp DTO). Hub Typing / tus OnBeforeCreate: chuyển logic quyền vào handler Application. | frontend-angular, backend-dotnet, dba (inbox admin chung) |
| 22 | Tương phản WCAG vs mockup | CHỜ người dùng chọn; tạm giữ mockup. | Tech Lead |
| 23 | BUG-004: admin tạo hội thoại trả 200 | Sửa CODE: `201 Created` khi tạo mới, `200` khi dùng lại hội thoại cũ. QA giữ test cho cả hai nhánh. | backend-dotnet |
| 24 | BUG-005: mã HTTP upload/download | Sửa CODE: sai định dạng → `415`, quá cỡ → `413`. Download-url của người ngoài: sửa STORY/TEST thành `404` (không lộ sự tồn tại của file — đúng hướng bảo mật). | backend-dotnet, qa-test-engineer, product-analyst |
| 25 | BUG-006: Hub Abort trước khi ném lỗi | Gửi `forceLogout` với lý do `token_expired` cho Caller, ném `HubException("token_expired")`, rồi mới Abort (sau khi lỗi đã trả về). Client xử lý cả `forceLogout` lẫn lỗi `token_expired` → xin token mới. | backend-dotnet, frontend-angular |

## Sau security review
| # | Vấn đề | Quyết định | Giao cho |
|---|---|---|---|
| 26 | S-01 `/dev/token` (Cao) | Bật CHỈ khi: Development **và** `DevAuth:Enabled=true` **và** `PhongTot:UseFake=true` **và** khóa dev bắt đầu `DEV-ONLY-`. Token dev dùng issuer riêng `https://dev.chat.phongtot.local` (cấu hình thêm vào ValidIssuers chỉ khi DevAuth bật) → pfr-api không chấp nhận. Compose: mặc định `Production`, cổng bind `127.0.0.1`. Nginx: `location /dev/ { return 404; }`. | backend-dotnet, devops-engineer |
| 27 | S-02 Banned vẫn đọc được | `CanRead`/`CanSend`/ServeFile từ chối participant `Banned` (403 `participant_banned`); Restricted vẫn đọc được nhưng không gửi. Ban → forceLogout + ngắt mọi kết nối Hub của người đó phía server. | backend-dotnet |
| 28 | S-03 role nào là admin chat | Tạm thời CHỈ `Admin`, `Manager` (cấu hình `Auth:AdminRoles`), các role PFW khác bị từ chối app Admin. Chờ người dùng trả lời Q-04. | backend-dotnet |
| 29 | S-04 Hub sau khi token hết hạn | Bật `CloseOnAuthenticationExpiration = true` cho hub. | backend-dotnet |
| 30 | S-05 admin đọc hội thoại không audit | Ghi AdminAuditLogs `monitor_read` khi admin (không phải thành viên) đọc tin của hội thoại — tối đa 1 bản ghi / admin / hội thoại / giờ (IMemoryCache). | backend-dotnet |
| 31 | S-06 OpenTelemetry 1.9.0 có lỗ hổng | Nâng các gói OpenTelemetry lên bản vá tương thích net8; nâng gói test bị High nếu có bản vá. Chạy lại `dotnet list package --vulnerable --include-transitive`. | backend-dotnet (Directory.Packages.props) |
| 32 | Chữ ký GetProfileAsync (architect D-022) | Xác nhận `GetProfileAsync(string? userId, string? userName, ct)`. | backend-dotnet |
| 33 | AGENTS.md dùng npm scripts thay `npx nx run-many` | Xác nhận — theo ADR-0011 (Angular CLI, không Nx). Reviewer không tính là lệch PROMPT. | mọi reviewer |
| 34 | #25 vs #29 (IT6 token hết hạn) | Giữ #29 `CloseOnAuthenticationExpiration`; test kiểm tra `forceLogout`/kết nối bị đóng thay vì HubException. | qa-test-engineer |
| 35 | Kiến trúc backend | **3 lớp kiểu pfr-api + RepositoryImpl** — ADR-0019 (người dùng chốt 20/11). Tech Lead tự refactor; dba/architect/BA/mobile/devops dừng. | Tech Lead |
