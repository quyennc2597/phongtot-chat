# Release notes — Phòng Tốt Chat 0.1.0 (20/11/2026, bản dựng đầu tiên)

## Trạng thái kiểm chứng
| Hạng mục | Kết quả |
|---|---|
| `dotnet build -warnaserror` | 0 lỗi, 0 cảnh báo |
| `dotnet format --verify-no-changes` | sạch |
| `dotnet test` | **300/300** (Unit 255, Integration 45 — SQL Express cục bộ) |
| `dotnet list package --vulnerable --include-transitive` | không có gói lỗi |
| Review cuối (code + bảo mật) | **Duyệt** — `docs/reviews/final-20261120.md` (0 Chặn/Cao, 4 Thấp) |
| Smoke test API (SQL Express) | health, danh sách, gửi/chống trùng, read, sync, admin: đạt |
| Frontend (`npm install/lint/test/build`) | **CHƯA CHẠY** — máy dựng không có Node |
| Docker, Testcontainers, CI thật, so sánh Playwright với mockup | **CHƯA CHẠY** — máy dựng không có Docker/Node |
| SignalR với client thật, upload tus/ảnh thật, push FCM thật | chưa thử thủ công (Hub có integration test) |

## Có trong bản này
- Backend .NET 8, **3 lớp kiểu pfr-api** (ADR-0019): REST mục 9 + SignalR `/hubs/chat`, ChatPolicy (ma trận mục 4), chống trùng ClientMsgId, /sync, file ký URL theo người xem, tus, kiểm duyệt tự động, admin (hộp thư chung, giám sát chỉ đọc, ẩn tin, khóa, hạn chế, báo cáo, mẫu tin, thông báo hàng loạt, audit), push FCM, Hangfire, health/metrics.
- Liên thông pfr-api: dùng chung JWT HS256, ánh xạ claim/role → AppType, lấy hồ sơ tài khoản & phòng (có cache + Fake cho dev).
- SQL Server: migration `InitialCreate` + `AddConversationsAdminSharedIndex`, seed theo 6 mockup.
- Frontend Angular 20: `chat-web` (web 3 cột, mobile, WebView, `<pt-chat>`), `admin` (5 route, Nhắn tin mới), `chat-core`, `chat-ui`, `design-tokens`.
- `pt-bridge` + hướng dẫn React Native; docker-compose, CI, nginx/IIS, sao lưu, MCP cho AI.

## Việc còn mở trước khi lên production
1. **Câu hỏi chặn phát hành** (`docs/OPEN_QUESTIONS.md`): Q-04 role nào là admin chat (tạm: Admin, Manager); Q-07 endpoint pfr-api tra hồ sơ theo UserId; Q-08 token dịch vụ gọi pfr-api.
2. Chạy `npm install` + lint/test/build frontend, chụp Playwright so với 6 mockup; quyết định tương phản màu nút teal (#22).
3. Chạy CI (Testcontainers, docker compose), smoke test Hub/tus/FCM thật.
4. pfr-api chưa có API lịch hẹn / phiếu cọc → hai gateway trả null; thẻ phòng cần `tags` (cột phải web).
5. 4 mục Thấp trong review cuối (F-01..F-04); cập nhật sơ đồ `docs/ARCHITECTURE.md` theo 3 lớp.
6. .NET 8 đã hết hỗ trợ (10/11/2026) — lên lịch nâng .NET 10.
