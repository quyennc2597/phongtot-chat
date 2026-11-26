# TEST PLAN — Phòng Tốt Chat

Chủ sở hữu: `qa-test-engineer`. Cập nhật: 20/11/2026 (vòng 3 lớp, ADR-0019).

> Kết quả 20/11/2026: `dotnet test backend/PhongTot.Chat.sln` → Unit 255/255, Integration 45/45 (SQL Express cục bộ). BUG-001…006 đã sửa/đóng.

## 1. Cấp độ test & công cụ

| Cấp | Project / thư mục | Công cụ | Chạy |
|---|---|---|---|
| Unit + kiến trúc | `backend/tests/PhongTot.Chat.UnitTests` | xUnit, FluentAssertions, NetArchTest | `dotnet test backend/tests/PhongTot.Chat.UnitTests` |
| Integration | `backend/tests/PhongTot.Chat.IntegrationTests` | WebApplicationFactory, SQL Server thật, SignalR .NET client | `dotnet test backend/tests/PhongTot.Chat.IntegrationTests` |
| E2E | `frontend/e2e` | Playwright | (chưa viết — đợt sau) |
| Hồi quy giao diện | `tests/visual` | Playwright screenshot, ngưỡng ≤1% | (chưa viết — đợt sau) |

### Fixture integration (`Infrastructure/`)
- `TestDatabase`: chọn SQL Server theo thứ tự **`CHAT_TEST_SQL`** (connection string, cần quyền CREATE DATABASE) → **`.\SQLEXPRESS`** (Windows auth, nếu kết nối được) → **Testcontainers MsSql** (CI, cần Docker). Tạo DB tên ngẫu nhiên `PhongTotChat_IT_<guid>`, EF migrate, `DROP DATABASE` khi xong.
- `ChatApiFactory`: môi trường Development, `PhongTot:UseFake=true`, `Hangfire:Enabled=false`, storage ở `%TEMP%/phongtot-chat-it/<guid>`, khóa JWT/khóa ký file ngẫu nhiên mỗi lần chạy. Cấu hình đặt qua biến môi trường + `UseSetting` (Program.cs đọc cấu hình trước `Build()`).
- `TestTokens`: JWT HS256 giống pfr-api (`nameid`, `unique_name`, `given_name`, `roles` JSON, `role`), không có claim `app`.
- `ChatUser`: mỗi test tự tạo người dùng ngẫu nhiên (HttpClient có `Authorization` + `X-App-Type`), Hub qua TestServer (long polling, `?app=`).
- Kiểm tra dữ liệu: SQL tham số hoá trực tiếp vào DB tạm (`ScalarAsync`).

## 2. Ánh xạ yêu cầu → test

### PROMPT mục 15 — 9 test bắt buộc
| # | Story | Test | Trạng thái |
|---|---|---|---|
| 1 | US-057 trùng ClientMsgId | `MessagingTests.IT1_*` (tuần tự, 5 song song, Hub+REST, Guid rỗng → 400) | ✅ |
| 2 | US-058 Customer ✗ Host | `ConversationPolicyTests.IT2_*` (C→H, H→C, cùng vai trò) | ✅ |
| 3 | US-059 Admin ↔ 3 vai trò | `ConversationPolicyTests.IT3_*` (tin đầu, audit, mở lại cùng id, 2 admin dùng chung — #13, 201 tạo mới / 200 dùng lại — #23) | ✅ |
| 4 | US-060 bị chặn | `MessagingTests.IT4_*` (REST + Hub, 2 chiều, bỏ chặn gửi lại được) | ✅ |
| 5 | US-061 /sync | `MessagingTests.IT5_*` (3 tin/2 hội thoại, không lộ hội thoại khác, 501 → 500 + hasMore) | ✅ |
| 6 | US-062 token hết hạn | `HubTests.IT6_*` (#34: `forceLogout{reason:token_expired}` hoặc kết nối bị đóng, tin không lưu; token hết hạn từ trước → 401) | ✅ |
| 7 | US-063 upload sai | `FileTests.IT7_*` (exe đổi đuôi → 415, 10MB+1 → 413, 10MB đúng, người ngoài) | ✅ |
| 8 | US-064 người ngoài tải file | `FileTests.IT8_*` (download-url người ngoài → 404 theo #24, đổi p, chữ ký của participant khác, chữ ký hợp lệ của người ngoài → not_member, sign API, hết hạn/sửa dl, Range 206) | ✅ |
| 9 | US-065 kiến trúc | `UnitTests/ArchitectureTests` — luật ADR-0019 (xem mục 2b) | ✅ |

### 2b. Luật kiến trúc ADR-0019 (`ArchitectureTests.cs`)
1. Repository không tham chiếu Service/Api/AspNetCore (type + assembly).
2. Service không tham chiếu Api, `Microsoft.AspNetCore.SignalR`, EF Core, Dapper, SqlClient; không dùng `Repository.Context` (trừ composition root `ChatServiceCollectionExtensions`).
3. Api không dùng `Repository.Context`, `Repository.Repositories` (I*Repository, IUnitOfWork), EF Core, Dapper, SqlClient; csproj Api chỉ tham chiếu Service.
4. Class trong `Repositories` triển khai interface (trừ `UnitOfWork`, `RepositoryBase`) tên `*RepositoryImpl`; mỗi `I<X>Repository` có đúng `<X>RepositoryImpl`.
5. Class triển khai `I*Service` tên `*Service`; mỗi `I<X>Service` có đúng `<X>Service`; không còn class `*Handler` trong Service.
6. Method use case `(Actor, TCommand, CancellationToken)` trả `Task<Result<T>>`; entity không có setter public.

### Hồi quy sau refactor (`RegressionTests.cs`)
- `GET /api/admin/counts` → 200 và đếm đúng (trước đây SQL `ANDNOT EXISTS` → 503).
- Migration `AddConversationsAdminSharedIndex` có trong `__EFMigrationsHistory`, index `IX_Conversations_AdminShared` tồn tại, không còn migration chờ, model khớp snapshot (tương đương `has-pending-model-changes`).
- #27 Banned/Restricted (`ChatPolicyTests.Banned_*`, IT `Bi_cam_thi_403_participant_banned…`), #28 AdminRoles (`ChatIdentityReaderTests.Role_Work_*`, `AdminRoles_cau_hinh_duoc`).

### Quyết định Tech Lead (decisions-1)
| # | Test |
|---|---|
| 1 CheckSend locked/restricted, target Banned | `ChatPolicyTests.CheckSend_*`, `CheckStartDirect_*`; `SendMessageRetryTests.Hoi_thoai_bi_khoa_giua_hai_lan_chay…` |
| 2 Direct admin của chung đội | `ConversationTests.AddMessage_admin_khac…`, `ChatPolicyTests.CheckSend_admin_gui_duoc…`, IT `IT3_Quyet_dinh_13…` (2 thành viên) |
| 3 CanReport/CanBlock/CanModerate/CanMonitor | `ChatPolicyTests.CanReport_*`, `CanBlock_*`, `CanModerate_CanMonitor_*`; IT `IT4_khong_chan_duoc…` |
| 4 trùng ClientMsgId sau CanRead | IT `Nguoi_ngoai_khong_doc_duoc_hoi_thoai`, IT1 |
| 5 UserName | `ChatParticipantTests.UserName_*`, `ChatIdentityReaderTests` |
| 7 traversal / giới hạn ký | `StorageKeyTests.TryParse_*`, IT `IT8_chu_ky_het_han…` |
| 13 PairKey.CreateForSupportTeam | `PairKeyTests.CreateForSupportTeam_*`, IT `IT3_Quyet_dinh_13…` |
| 17 retry không cộng UnreadCount 2 lần | `SendMessageRetryTests` (`MessageService` + repository/`IUnitOfWork` giả lập execution strategy chạy lại lambda) + IT `Unread_count_tang_dung_1…` |
| 6, 8a, 9–12, 14–16, 18–19 | không thuộc phạm vi test backend đợt này (cấu hình/hạ tầng/frontend/vòng sửa) |

### Unit test khác
- Domain: `PairKey`, `StorageKey`/`FileKeyParser`, `ConversationContext`, `Conversation` (unread, OnMessagePersisted, locked, restricted, non-member, resolved→open, flag, EnsureMember), `Message` (Hide, Delete, Create, Preview), `ChatParticipant` (MaskPhone, UserName).
- Application: `ChatPolicy` ma trận 16 ô + CanStartSupport, `AutoModerator` (có/không dấu, SĐT, STK, xúc phạm, không dương tính giả), `FileSignature` magic bytes (9 định dạng cho phép, 9 bị từ chối), `PrefixedReadStream`, `ConversationCursor`.
- Api: `PhongTotApps`, `ChatIdentityReader` (nameid/sub, given_name/name/unique_name, roles JSON, header X-App-Type có kiểm tra role, query `app`, claim `app`).
- Infrastructure: `HmacFileUrlSigner` (đổi p/dl/exp/key, hết hạn, khóa ngắn).

## 3. Chưa có (đợt sau)
- Story US-001…056 ngoài các mục trên: mỗi endpoint admin (lock/hide/restrict/report/template/broadcast), tus, push FCM, presence/typing, cleanup file mồ côi.
- E2E Playwright (Customer↔Broker 2 tab, Admin → Host, mất mạng gửi lại không trùng) và visual 6 màn — chờ frontend chạy được (máy hiện không có node).
