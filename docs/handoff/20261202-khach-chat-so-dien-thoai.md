# Handoff 02/12/2026 — Khách chỉ nhập số điện thoại là chat được (ADR-0027)

## Đã làm
- Backend: `POST /api/auth/guest { phone, name? }` → token khách `guest-<guid>` (`app=PFR`, `guest=1`) + cookie phiên như đăng nhập web.
  Cấu hình `GuestChat:Enabled` (mặc định true), `GuestChat:SessionDays` (30).
- Frontend: `startGuestChat()` (chat-core); `PtLoginPage` thêm bước "Số điện thoại → Chat ngay" (`allowGuest`, bật cho web chat, không bật cho admin).
- Nơi dùng: nút "Chat ngay" trên phongtot.com (repo `pt_www`) mở `https://chat.phongtot.com/?app=customer&room=<Id phòng>` trong khung nhúng.

## File thay đổi
- `backend/src/PhongTot.Chat.Api/Auth/GuestChat.cs` (mới), `Auth/WebLoginTokenIssuer.cs`, `Auth/AuthSetup.cs`, `Endpoints/AuthEndpoints.cs`, `appsettings.json`
- `backend/tests/PhongTot.Chat.UnitTests/Api/GuestIdentityTests.cs` (mới), `Api/WebLoginTokenIssuerTests.cs`
- `frontend/libs/chat-core/src/auth/web-login.ts`, `web-login.guest.spec.ts` (mới)
- `frontend/libs/chat-feature/src/login/PtLoginPage.vue`, `run-web-login.ts`
- `docs/adr/0027-khach-chat-chi-can-so-dien-thoai.md`, `docs/DECISIONS.md` (D-037)

## Lệnh đã chạy & kết quả
- `dotnet build backend/PhongTot.Chat.sln -warnaserror` ✅ · `dotnet format --verify-no-changes` ✅ · `dotnet test backend/tests/PhongTot.Chat.UnitTests` ✅ 298/298
- `npm run lint`, `typecheck`, `stylelint`, `test` (97 + 109), `build` ✅ · prettier ✅
- Chạy thật bằng curl (xem mục Kiểm chứng ADR-0027) ✅
- **Chưa chạy**: integration test (`dotnet test` toàn solution — cần Docker/SQL test), Playwright chụp màn hình (chưa có mockup cho màn này).

## Việc còn lại
- Integration test cho `/api/auth/guest` (Testcontainers).
- Admin / môi giới: có thể hiện nhãn "Khách (SĐT chưa xác minh)" cho participant `guest-…`.
- Production: kiểm tra `ForwardedHeaders` để rate limit theo IP thật của khách (sau proxy).

## Cần ai làm gì
- Tech Lead: xác nhận rủi ro SĐT chưa xác minh / spam (ADR-0027 "Hệ quả").
- dba-sqlserver: không cần migration.
