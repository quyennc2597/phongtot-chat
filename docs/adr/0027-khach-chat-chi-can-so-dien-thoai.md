# ADR-0027: Khách chưa có tài khoản chỉ nhập số điện thoại là chat được

- Trạng thái: **Chấp nhận** (02/12/2026). Người dùng yêu cầu: "tôi muốn chỉ cần nhập sđt là có thể chat được luôn không cần thêm bước tiếp theo"
  (nút "Chat ngay" trên phongtot.com mở web chat trong khung nhúng; khách chưa đăng nhập).

## Bối cảnh
- ADR-0023: web chat chỉ vào được bằng tài khoản Phòng Tốt (tên đăng nhập + mật khẩu) → khách chưa có tài khoản bị kẹt.
- Không có OTP (người dùng không muốn thêm bước) → **không xác minh được** số điện thoại là của người nhập.

## Quyết định
- `POST /api/auth/guest { phone, name? }` (ẩn danh, chung rate limit `login` 10 lần / 5 phút / IP):
  - SĐT di động VN, chuẩn hoá `+84 / 84 / dấu cách . - ( )` → `0xxxxxxxxx` (`0[35789]` + 8 số). Tên tuỳ chọn, ≤ 60 ký tự.
  - Cấp token chat (`WebLoginTokenIssuer.IssueGuest`, cùng issuer / khóa với đăng nhập web): `sub = guest-<guid>` **mới mỗi lần**,
    `app = PFR` (chỉ vai trò khách thuê — header `X-App-Type` không đổi được), `guest = 1`, `name`, `phone_number`. Hạn `GuestChat:SessionDays` (mặc định 30).
  - Đặt cookie `pt_chat_session` (+ `pt_chat_app=customer`) như đăng nhập web → quay lại trên cùng trình duyệt thấy hội thoại cũ.
- **Không** đăng nhập vào tài khoản Phòng Tốt của số đó và **không** gộp theo số: nhập số của người khác chỉ tạo một khách mới, không đọc được tin của ai.
- Phần còn lại không đổi: khách là participant `Customer` bình thường → `?room=` mở hội thoại với môi giới của phòng, không có môi giới → Phòng Tốt Hỗ trợ (ADR-0024).
  Môi giới / hỗ trợ thấy tên + SĐT (participant.Phone) để gọi lại.
- Màn đăng nhập web chat (`PtLoginPage`, `allowGuest`): bước đầu "Số điện thoại + Tên (không bắt buộc) → Chat ngay", link "Đăng nhập" cho người có tài khoản.
  Admin không có bước này.
- Tắt: `GuestChat:Enabled=false` → 403 `guest_disabled`. JWT RS256 (chat không có khóa riêng) → không hỗ trợ (403).

## Hệ quả / rủi ro
- SĐT **chưa xác minh** — có thể bị nhập sai hoặc nhập số người khác; môi giới nên coi là "số khách để lại". Cần OTP thì thêm sau (pfr-api có `SendOTP`/`ConfirmOTP`).
- Spam: chỉ có rate limit theo IP. Nếu bị lạm dụng: giảm hạn mức, thêm captcha, hoặc tắt `GuestChat:Enabled`.
- Khách đổi trình duyệt / xoá cookie → mất hội thoại cũ (danh tính mới).

## Kiểm chứng (02/12/2026, máy dev, `UseFake=true`)
Unit test: `GuestIdentityTests` 19 + `WebLoginTokenIssuerTests` +2 (298/298); frontend `web-login.guest.spec.ts` 3/3 (97 + 109).
Chạy thật qua HTTP: SĐT sai → 400 `invalid_phone`; SĐT đúng → token + cookie, `/api/auth/token` khôi phục phiên; `/session` → `apps=[customer]`;
`room=suha-phu-my-p402` → môi giới Nguyễn Minh Tuấn, `room=cau-giay-p101` → Phòng Tốt Hỗ trợ; gửi tin 200; khách thứ 2 nhập cùng số → danh sách trống,
đọc hội thoại khách 1 → 404; `X-App-Type: admin|broker` vào API admin → 403; lần thứ 11 trong 5 phút → 429.
