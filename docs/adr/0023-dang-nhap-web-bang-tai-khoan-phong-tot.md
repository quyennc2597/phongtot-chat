# ADR-0023: Đăng nhập web bằng tài khoản Phòng Tốt + chọn vai trò

- Trạng thái: **Chấp nhận** (26/11/2026). Người dùng yêu cầu:
  - "dùng api đăng nhập của phòng tốt để làm thông tin đăng nhập của admin… có quyền admin là vào được";
  - "2 trường hợp: 1 là đăng nhập, 2 là mở webview — webview truyền token và vai trò. Đăng nhập thì dùng api đăng nhập của pfr. Nếu có nhiều vai trò thì cho lựa chọn vai trò để chat";
  - "tất cả các loại tài khoản khách hàng, admin, môi giới đều đăng nhập được… và đều nên có màn đăng nhập".

## Hai cách vào chat
| Cách | Token | Vai trò |
|---|---|---|
| **WebView** (app Phòng Tốt) | native gửi `auth:token` qua pt-bridge (không đổi) | app native quyết định (`?app=`), backend kiểm role |
| **Web** — `/` (web chat) và `/admin/` đều có màn đăng nhập | pfr-api `/User/Login` → cookie phiên HttpOnly | **mọi loại tài khoản** đăng nhập được ở cả hai trang; nhiều vai trò → chọn |

Trang host đã có phiên (Phòng Tốt for Work nhúng admin, web Phòng Tốt nhúng chat) vẫn cung cấp `window.PhongTotSession` như cũ → bỏ qua màn đăng nhập.

## Quy tắc vai trò (web)
- Vai trò tài khoản được dùng = `GET /api/auth/session` `apps`: khách thuê luôn có; `Agent` → môi giới; `Owner` → chủ nhà;
  **admin chỉ khi có role thuộc `Auth:AdminRoles`** (mặc định Admin, Manager). Claim `app` của SSO → chỉ app đó.
- Không cần hỏi khi: đang ở `/admin/` và có quyền admin; vai trò đã chọn lần trước (server nhớ); `?app=` khi được chuyển từ admin sang;
  hoặc tài khoản chỉ có 1 vai trò. Ngược lại → màn "Chọn vai trò" (gồm "Quản trị" nếu có quyền).
- Chọn vai trò thuộc app kia → chuyển trang, KHÔNG đăng nhập lại: chọn "Quản trị" ở `/` → `/admin/`; tài khoản không có quyền
  quản trị đăng nhập ở `/admin/` → sang `/` với vai trò của mình (không vào được giao diện quản trị).

## Quyết định kỹ thuật
- Backend (`Endpoints/AuthEndpoints.cs`):
  - `POST /api/auth/login { userName, password }` (ẩn danh, **10 lần / 5 phút / IP**) → pfr-api `POST /User/Login` (không gửi `Firebase`
    → pfr-api không đăng ký thiết bị; không retry). Thành công: đặt cookie `pt_chat_session` = token. Sai → 401 `invalid_credentials`
    kèm thông báo Phòng Tốt; pfr-api lỗi → 503 `login_unavailable`.
  - Cookie: **HttpOnly, SameSite=Strict, Secure khi HTTPS, Path=/api/auth**, hết hạn cùng token → JS không đọc được, chỉ gửi tới
    `/api/auth/*`; các API chat khác vẫn xác thực bằng header Bearer (không mở đường CSRF).
  - `GET /api/auth/token` (header bắt buộc `X-PT-Chat`) → `{ token, expiresAt, app }` để trang giữ token trong bộ nhớ.
    `POST /api/auth/app { app }` nhớ vai trò đã chọn (cookie `pt_chat_app`, HttpOnly). `POST /api/auth/logout` xoá cả hai.
  - `GET /api/auth/session` (Bearer, qua đúng bước kiểm tra JWT của chat) → `{ userId, userName, displayName, apps[], expiresAt }`.
  - Development (`DevAuth` bật): `DevPhongTotLogin` thay pfr-api — tài khoản seed, mật khẩu bất kỳ.
- Frontend (dùng chung, ADR-0021): `libs/chat-core/src/auth/web-login.ts` (gọi API, `installWebSession` — token trong bộ nhớ) +
  `libs/chat-feature/src/login/` (`<pt-login-page>`, `startWebSession()` chạy TRƯỚC khi khởi động app). `main.ts` của chat-web và admin:
  WebView / có phiên host → khởi động luôn; dev + `?as=<userId>` → vào nhanh (test E2E); còn lại → `startWebSession`.
  Nút "Đăng xuất" (sidebar admin, đầu danh sách tin web chat).

## Hệ quả
- Tải lại trang / chuyển web chat ↔ admin không phải đăng nhập lại cho tới khi token SSO hết hạn.
- Production: `Jwt:Issuer(s)`, `Jwt:Audience`, `Jwt:SigningKey` (hoặc RS256 `Jwt:Authority`) phải khớp SSO Phòng Tốt — nếu không,
  đăng nhập ở pfr-api thành công nhưng `/api/auth/session` trả 401. Bắt buộc HTTPS để cookie có cờ Secure.
- `ng serve` tách cổng (4200 / 4300): chuyển trang web chat ↔ admin dùng `/` và `/admin/` nên cần chạy app .NET gộp (ADR-0020).
- Kiểm chứng 26/11/2026 — `tools/e2e-realtime/login.mjs` **13/13**: sai tài khoản; khách vào thẳng; tải lại vẫn đăng nhập, cookie
  HttpOnly/Strict/Path=/api/auth, JS không đọc được token; đăng xuất xoá cookie; "quocbao" chọn Môi giới → `X-App-Type: broker`, tải lại
  giữ vai trò; admin đăng nhập ở `/` chọn "Quản trị" → `/admin/` không đăng nhập lại; khách đăng nhập ở `/admin/` → sang web chat;
  admin đăng nhập thẳng `/admin/`; 375px không tràn. Unit test `PfrLoginClientTests` 6/6; E2E realtime 26/26; responsive 32/32.

## Bổ sung 26/11/2026 — đăng nhập pfr thật (https://pfr.phongtot.com) + đổi token
- `PhongTot:LoginBaseUrl` (Development: `https://pfr.phongtot.com`) — gốc pfr-api cho `/User/Login`, dùng được cả khi `UseFake=true`.
  Rỗng → production dùng `ApiBaseUrl`; dev dùng tài khoản seed (test E2E chạy với `--PhongTot:LoginBaseUrl=`). Bắt buộc https.
- **Đổi token** (`Auth/WebLoginTokenIssuer.cs`): token SSO chat nhận TRỰC TIẾP từ pfr-api (server ↔ server, HTTPS) nên đáng tin
  không cần kiểm chữ ký → chat cấp token riêng: giữ claim người dùng / role, issuer `Jwt:WebLoginIssuer`
  (`https://chat.phongtot.com/web-login`; dev: issuer DevAuth), ký `Jwt:SigningKey`, hạn = min(hạn SSO, 12 giờ).
  → Máy dev KHÔNG cần khóa SSO thật (giữ quy tắc khóa `DEV-ONLY-`). RS256 → dùng nguyên token SSO.
- Đã thử: `POST /api/auth/login` với tài khoản không tồn tại → pfr trả "Không tìm thấy tài khoản trên hệ thống" (401, ~1,1 s);
  chưa đăng nhập tài khoản thật (pfr-api ghi dữ liệu khi đăng nhập thành công). Unit test `WebLoginTokenIssuerTests` 2/2.

## Bổ sung 26/11/2026 — menu tài khoản + đăng xuất dễ thấy
- `<pt-account-menu>` (chat-ui, điểm vào nhẹ `@phongtot/chat-ui/shell` cho khung app): avatar chữ + tên; bấm → tên, "Vai trò · tên đăng nhập",
  **Đăng xuất** (Esc / bấm ra ngoài để đóng). Dữ liệu: `webAccountView()` (chat-core) — chỉ có khi đăng nhập bằng màn đăng nhập web.
- Vị trí: web chat máy tính → góc phải header (thay icon "Tài khoản"); điện thoại → đầu danh sách "Tin nhắn"; admin → đáy sidebar
  (768–1279px chỉ avatar; điện thoại trong menu ☰).
- Kiểm chứng: `login.mjs` 13/13 (đăng xuất qua menu ở header web, sidebar admin, điện thoại 375px); realtime 26/26; responsive 32/32.
