# @phongtot/pt-bridge

Hợp đồng bridge **WebView (chat-web) ↔ React Native** của Phòng Tốt Chat — TypeScript thuần, không phụ thuộc Angular hay React Native.
Đặc tả gốc: `PROMPT_PhongTot_Chat.md` mục 12. Hướng dẫn đội RN: `docs/MOBILE_INTEGRATION.md`.

| Entry                                          | Dùng ở                    | Nội dung                                                                                                                     |
| ---------------------------------------------- | ------------------------- | ---------------------------------------------------------------------------------------------------------------------------- |
| `@phongtot/pt-bridge` (`src/index.ts`)         | chat-web, admin (Angular) | kiểu, type guard, `pt`, `onNativeMessage`, `postToNative`                                                                    |
| `@phongtot/pt-bridge/native` (`src/native.ts`) | app React Native          | kiểu, type guard, `decodeWebToNative`, `encodeNativeToWeb`, `buildInjectedJavaScriptBeforeContentLoaded`, `isAllowedChatUrl` |

## Cấu trúc

```
src/
  types.ts    NativeToWeb, WebToNative, AppType ('customer'|'broker'|'host'), hằng số, PFR_APP_CODE
  guards.ts   isNativeToWeb / isWebToNative / parseMessage (message lạ → null, không ném lỗi)
  bridge.ts   phát hiện window.ReactNativeWebView, postToNative, onNativeMessage (trả hàm huỷ), kiểm tra origin
  pt.ts       API tiện ích `pt` + fallback web
  native.ts   helper phía React Native
  index.ts    entry web
```

## Dùng trên web (Angular)

```ts
import { pt } from '@phongtot/pt-bridge';

// Token: trong WebView lấy qua auth:token (bộ nhớ), ngoài WebView qua webTokenProvider (phiên Phòng Tốt).
pt.configure({ webTokenProvider: () => session.getAccessToken() });
const hub = new HubConnectionBuilder()
  .withUrl('/hubs/chat?app=' + pt.getAppCode(), { accessTokenFactory: () => pt.getToken() })
  .build();

pt.on('chat:open', (m) => router.navigate(...));          // native yêu cầu mở hội thoại
pt.openRoom(roomId, buildingId);                           // "Xem" trên thẻ phòng
pt.openDeposit(depositId);                                 // "Xem phiếu"
pt.setUnreadBadge(total);                                  // badge tab Tin nhắn của app
const res = await pt.downloadFile({ id, url, fileName, mime, kind }, {
  onProgress: (p) => bubble.progress.set(p),
  refreshUrl: () => api.getDownloadUrl(attachmentId),      // tự xử lý expired_url
});
if (res.source === 'native') { pt.openFile({ id, localPath: res.localPath, mime }); }
```

| Hàm                                      | Trong WebView                                                                   | Fallback web                                    |
| ---------------------------------------- | ------------------------------------------------------------------------------- | ----------------------------------------------- |
| `getToken({forceRefresh?})`              | gửi `auth:expired` nếu chưa có/sắp hết hạn, chờ `auth:token` (timeout 10s)      | `webTokenProvider()`                            |
| `authHeaders()`                          | `Authorization` + `X-App-Type: PFR\|PFP\|PFH`                                   | như trên                                        |
| `chooseImage({kind,max,conversationId})` | `media:pick` (kèm `conversationId`, v2) → gom `media:picked` (native đã upload) | `<input type=file>` → `File[]`                  |
| `getLocation()`                          | `location:request` → `location:result` (timeout 20s)                            | `navigator.geolocation`                         |
| `openRoom(roomId, buildingId?)`          | `nav:room`                                                                      | mở `https://phongtot.com/phong/{id}`            |
| `openBuilding(buildingId)`               | `nav:building`                                                                  | `false` (container tự mở trang web)             |
| `openDeposit(depositId)`                 | `nav:deposit`                                                                   | `depositWebUrl` nếu cấu hình, không thì `false` |
| `downloadFile(req, opts)`                | `file:download` → `file:progress`/`file:done`/`file:error`                      | `<a download>`                                  |
| `openFile(ref)` / `shareFile(ref)`       | `file:open` / `file:share`                                                      | `window.open` / Web Share API                   |
| `setUnreadBadge(n)`                      | `unread:count` (bỏ qua nếu trùng giá trị trước)                                 | Badging API nếu có                              |
| `back()` / `close()` / `call(phone)`     | `nav:back` / `nav:close` / `nav:call`                                           | `history.back()` / `false` / `tel:`             |

Quy tắc:

- **Không** đọc token từ URL, **không** lưu token vào localStorage/sessionStorage.
- Hợp đồng không có sự kiện "xin token": Tech Lead chốt dùng `auth:expired` làm yêu cầu xin token ("web chưa có/không còn token dùng được — native gửi `auth:token`").
- `media:pick.conversationId?` thêm ở `BRIDGE_VERSION = 2` (tuỳ chọn, tương thích ngược) — web NÊN luôn truyền `conversationId` cho `chooseImage`.
- Chế độ **trang cha** (D-056, không đổi `BRIDGE_VERSION`): chat-web trong iframe website khác (`?auth=parent`) gọi `enableParentHost()`; `pt.getToken()` gửi `auth:expired` ra `window.parent` và chờ `auth:token`. Chỉ nhận `auth:token` / `chat:open` từ đúng `window.parent`; chỉ gửi ra `auth:expired`. Hướng dẫn trang cha: `docs/WEB_INTEGRATION.md` mục 4.1.
- `BRIDGE_VERSION = 7` (16/12/2026, tương thích ngược): `chat:open` thêm `buildingId` — mở chat từ màn tòa nhà (ngữ cảnh tòa nhà); có `roomId` thì `roomId` được ưu tiên. Web cũ (v6) bỏ qua.
- `BRIDGE_VERSION = 6` (15/12/2026, tương thích ngược): `chat:open` thêm `targetAppType` (`broker` | `host`) — app chỉ định nhắn môi giới hay chủ nhà theo `targetUserName`; không gửi → mặc định theo app. Web cũ (v5) bỏ qua.
- `BRIDGE_VERSION = 5` (09/12/2026, tương thích ngược): `chat:open` thêm `targetPhone` — số điện thoại môi giới do app gửi; server tra pfr-api ra đúng một tài khoản môi giới, không thấy → Phòng Tốt Hỗ trợ. `targetUserName` / `targetUserId` vẫn được ưu tiên. Web cũ (v4) bỏ qua trường này → mở với môi giới của phòng.
- `BRIDGE_VERSION = 4` (08/12/2026, tương thích ngược): native → web `media:cancel { kind?, reason?, message? }` kết thúc ngay lượt `chooseImage` (kết quả có `cancel`, vẫn giữ ảnh đã upload); web → native `nav:building { buildingId }` (`openBuilding`). Native cũ không gửi `media:cancel` → web vẫn kết thúc theo `mediaTimeoutMs` như trước.
- Message đến trước khi có handler quan tâm được đệm (≤ 50, 60 giây) và giao 1 lần cho handler đầu tiên đăng ký loại đó.
- Message không qua type guard hoặc `MessageEvent` từ origin lạ / iframe bị bỏ qua.

## Lệnh

```bash
npm i          # trong frontend/ (workspace) hoặc thư mục này
npm test       # vitest run (jsdom)
npm run typecheck
npm run build  # tsc → dist/
```

> Trạng thái 19/11/2026: máy dev không có node — test **chưa chạy**. Xem `docs/handoff/20261119-mobile-integration.md`.
