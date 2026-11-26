# ADR-0020: Một app .NET 8 chứa cả backend và giao diện

- Trạng thái: **Chấp nhận** (25/11/2026). Người dùng chốt: "toàn bộ Phòng Tốt Chat chỉ là 1 app .NET 8, vừa có BE vừa có FE".
- Bổ sung ADR-0011 (Angular CLI workspace): mã nguồn giao diện vẫn là Angular trong `frontend/`, chỉ thay đổi **cách chạy và đóng gói**.

## Bối cảnh
- Trước đây phải chạy 3 tiến trình (API 5080, `ng serve` chat-web 4200, admin 4300). Khi bấm Run trong VS Code, các tiến trình cũ hay còn giữ cổng nên lần chạy sau hỏng.
- Phía deploy chưa có gì phục vụ file tĩnh của giao diện: nginx/IIS đều chuyển toàn bộ `chat.phongtot.com` sang API, Dockerfile chỉ đóng gói API.

## Quyết định
- `PhongTot.Chat.Api` phục vụ luôn giao diện (`Hosting/FrontendHosting.cs`, gọi `app.UseChatFrontend()`):

  | Đường dẫn | Nội dung |
  |---|---|
  | `/` | chat-web (HashLocation nên chỉ cần `index.html`; WebView mở `/?app=…&embed=1#/`) |
  | `/admin/` | admin, build với `--base-href /admin/`; đường dẫn không phải file → `index.html` (deep link `/admin/inbox/{id}`) |
  | `/api`, `/hubs/chat`, `/files`, `/health`, `/dev`… | như cũ. **Không** có fallback toàn cục: `/api/sai` vẫn 404. |

- Cache: `*.html` → `no-cache`; file có hash (`main-XXXXXXXX.js`) → `max-age=1 năm, immutable`; mọi file tĩnh có `nosniff`.
- Cấu hình `Frontend:Enabled`, `Frontend:ChatWebPath`, `Frontend:AdminPath` (tương đối với ContentRoot):
  - Production: `wwwroot` và `wwwroot/admin` của bản publish.
  - Development: `frontend/dist/chat-web/browser`, `frontend/dist/admin/browser` (bản build dev, có màn chọn người dùng mẫu).
  - Thiếu thư mục → API vẫn chạy, ghi cảnh báo.
- Đóng gói:
  - `dotnet publish` chạy `npm run build:host` (production, ra `frontend/dist/release/`) và chép vào `wwwroot/`. Bỏ qua bằng `/p:BuildFrontend=false`.
  - Dockerfile API có stage `node:22-alpine` build giao diện rồi chép vào `wwwroot/`.
- VS Code: cấu hình "▶ Phòng Tốt Chat" = build giao diện (dev) + build .NET + debug `coreclr` + tự mở trình duyệt ở `http://localhost:5080/`. Stop là tắt hẳn.
- Vẫn giữ cách "tách riêng" (`ng serve` 4200/4300 + proxy) cho lúc sửa giao diện cần hot reload.

## Hệ quả
- Một tiến trình, một cổng, một bản deploy; cùng origin nên không cần CORS cho web chat/admin (CORS giữ cho dev tách riêng).
- Mỗi lần sửa giao diện khi chạy kiểu một app phải build lại (Restart trong VS Code). Cần hot reload thì dùng cấu hình tách riêng.
- `dotnet publish` cần Node ≥ 22.12 trên máy build (trừ khi `/p:BuildFrontend=false`).
- nginx / IIS không phải đổi: vẫn chuyển mọi đường dẫn sang API.
- Bản web component (`dist/chat-web-element`) chưa được đóng gói vào app; khi cần nhúng vào website khác thì thêm vào `wwwroot/element/`.

## Kiểm chứng (25/11/2026)
- `/`, `/admin`, `/admin/`, `/admin/inbox/123` trả HTML đúng app; `/admin/khong-co.js` và `/api/khongco` trả 404; `/health/live`, `/dev/token` không đổi.
- Bộ E2E `tools/e2e-realtime/run.mjs` chạy trên app gộp (`WEB_URL=ADMIN_URL=API_URL=http://localhost:5082`): **21/21 đạt**. Báo cáo: `docs/test-reports/2026-11-25-mot-app-net8/`.
- `dotnet publish -c Release`: `wwwroot/` chứa chat-web, `wwwroot/admin/` chứa admin (`<base href="/admin/">`), tổng khoảng 33 MB.
