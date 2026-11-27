# Test E2E realtime nhiều vai trò

Mỗi "agent" là một phiên Chrome riêng, đóng một vai trò, và chat với nhau qua giao diện thật:

| Agent | Vai trò | Chạy ở |
|---|---|---|
| Khách Hoàng Anh | customer | chat-web (web) |
| Môi giới Tuấn | broker | chat-web (web) |
| Admin Thu Hà | admin | admin (Phòng Tốt for Work) |
| MG Lê Văn Nam | broker | **WebView giả lập** app Pro |
| Chủ nhà Lan | host | **WebView giả lập** app Host |
| Khách Đức Huy | customer | **WebView giả lập** app Khách |

WebView được giả lập đúng hợp đồng pt-bridge giống `samples/react-native/ChatScreen.tsx`: `injectedJavaScriptBeforeContentLoaded`, `window.ReactNativeWebView.postMessage`, và native trả `auth:token` khi web gửi `auth:expired`. Native cũng gửi `chat:open` và đọc `unread:count` / `nav:back`.

## Chạy

Cần backend Development (port 5080), chat-web và admin đang chạy (Run ▶ trong VS Code), cùng Google Chrome đã cài.

```powershell
cd tools/e2e-realtime
npm.cmd install
npm.cmd test                       # mặc định web 4200, admin 4300
# hoặc chỉ định cổng khác / xem trực tiếp:
$env:WEB_URL='http://localhost:4201'; $env:ADMIN_URL='http://localhost:4301'; $env:HEADED='1'; npm.cmd test
```

Báo cáo nằm ở `docs/test-reports/<ngày>-realtime/report.html`, gồm ảnh chụp từng bước và `results.json`.

Lưu ý: test **gửi tin thật** vào database dev, mỗi tin có mã ngẫu nhiên `#xxxx` và giờ gửi.

## Đăng nhập web bằng tài khoản Phòng Tốt (`login.mjs`)

Mở web chat / admin KHÔNG có `?as=` → màn đăng nhập (ADR-0023). Mọi loại tài khoản đăng nhập được ở cả `/` và `/admin/`.
Backend Development nhận tài khoản seed, mật khẩu bất kỳ (`hoanganh`, `tuan.broker`, `lan.host`, `quocbao` = môi giới + chủ nhà, `thuha.admin`).

```powershell
$env:BASE_URL='http://localhost:5080'; node login.mjs
```

`POST /api/auth/login` giới hạn 10 lần / 5 phút / IP — bộ test dùng 7 lần. Báo cáo: `docs/test-reports/<ngày>-dang-nhap/report.html`.

## Khách hàng mới bắt đầu chat (`customer-start.mjs`)

Khách chưa có hội thoại: nút "Nhắn Phòng Tốt Hỗ trợ", link `?room=` nhắn môi giới phụ trách, phòng chưa có môi giới → Phòng Tốt Hỗ trợ
(ADR-0024).

```powershell
$env:BASE_URL='http://localhost:5080'; node customer-start.mjs
```

## Tin soạn sẵn: câu hỏi gợi ý, lời chào, mẫu tin môi giới (`templates.mjs`)

ADR-0025. Test tạo câu hỏi / mẫu tin / lời chào thử rồi tự dọn (tắt câu hỏi, xoá mẫu, bỏ lời chào riêng).

```powershell
$env:BASE_URL='http://localhost:5080'; node templates.mjs
```

## Kiểm tra responsive (`responsive.mjs`)

Chụp 8 màn (web chat + admin) ở 4 cỡ màn hình (375, 768, 1024, 1366), báo tràn ngang / phần tử bị cắt / lỗi JS, và chạy thử
thao tác trên màn nhỏ (menu ☰, danh sách ↔ hội thoại, ngăn thông tin ⓘ, gửi tin trên điện thoại).

```powershell
$env:BASE_URL='http://localhost:5080'; node responsive.mjs   # app .NET gộp: web ở /, admin ở /admin/
```

Báo cáo: `docs/test-reports/<ngày>-responsive/report.html`.

## Test "xem thông tin phòng pfr-api trên chat" (`run-room.mjs`)

Bộ test này chạy cạnh môi trường dev, không đụng API 5080 và web 4200:

```powershell
# 1) pfr-api giả lập, trả JSON đúng định dạng pfr-api thật (hoặc trỏ PFR_URL vào pfr-api dev thật)
node pfr-stub.mjs 5090
# 2) chat API test ở 5081: người dùng giả + phòng thật từ pfr
$env:ASPNETCORE_ENVIRONMENT='Development'; $env:ASPNETCORE_URLS='http://localhost:5081'
$env:ConnectionStrings__ChatDb='Server=.\SQLEXPRESS;Database=PhongTotChat;Trusted_Connection=True;TrustServerCertificate=True'
$env:PhongTot__UseRealRoomCatalog='true'; $env:PhongTot__ApiBaseUrl='http://localhost:5090'
dotnet run --project ../../backend/src/PhongTot.Chat.Api --no-launch-profile
# 3) chat-web ở 4201 proxy tới 5081
cd ../../frontend; npx.cmd ng serve chat-web --port 4201 --proxy-config ../tools/e2e-realtime/proxy.test.json
# 4) chạy test
node run-room.mjs
```

Báo cáo nằm ở `docs/test-reports/<ngày>-pfr-room/report.html`.

**Không** trỏ test vào pfr-api production. `/Building/Detail` của pfr-api **ghi lượt xem** mỗi lần gọi, và `appsettings.json` của pfr-api đang trỏ vào database production.
