# Tích hợp Phòng Tốt Chat vào app React Native

Dành cho đội React Native của 3 app: **Khách** (PFR), **Pro / môi giới** (PFP), **Host / chủ nhà** (PFH).
Chat được viết một lần bằng Angular (`chat-web`, domain `https://chat.phongtot.com`) và nhúng vào app qua `react-native-webview`.
Hai bên nói chuyện qua hợp đồng **pt-bridge** (`Presentations/Chat/wwwroot/apps/libs/pt-bridge`, PROMPT mục 12).
Mẫu code copy được: [`samples/react-native/`](../samples/react-native/README.md).

---

## 1. Kiến trúc giai đoạn 1

```
┌──────────────── App RN (Khách / Pro / Host) ─────────────────┐
│ Tab "Tin nhắn" ──► ChatScreen (WebView chat.phongtot.com)    │
│                       ▲  WebToNative   │ NativeToWeb         │
│                       │ (postMessage)  ▼ (injectJavaScript)  │
│ RoomDetail / Deposit ◄┘ nav:room / nav:deposit               │
│ FCM push ─► mở ChatScreen ─► chat:open                       │
│ Badge ◄── unread:count (từ web) | GET /api/unread-count      │
└──────────────────────────────────────────────────────────────┘
              WebView giữ 1 kết nối SignalR /hubs/chat
```

Quy tắc:
- **Native KHÔNG kết nối SignalR** ở giai đoạn 1. Chỉ WebView giữ kết nối.
- Native biết số chưa đọc qua bridge `unread:count` (khi WebView đang sống) hoặc `GET /api/unread-count` (khi mở app, vào foreground, WebView chưa tải).
- Khi app ở nền, tin mới đến qua **push FCM**.
- **Luôn chỉ có 1 kết nối SignalR trên mỗi thiết bị** (xem mục 12 khi chuyển sang native).

---

## 2. Hợp đồng sự kiện (tóm tắt — nguồn chuẩn: `Presentations/Chat/wwwroot/apps/libs/pt-bridge/src/types.ts`)

**Native → Web** (native gửi bằng `webViewRef.current.injectJavaScript(encodeNativeToWeb(msg))`)

| type | Trường | Khi nào |
|---|---|---|
| `auth:token` | `token`, `appType: 'customer'\|'broker'\|'host'` | sau `onLoadEnd`, và mỗi lần web gửi `auth:expired` |
| `chat:open` | `conversationId?`, `roomId?`, `targetUserName?` (UserName môi giới, ưu tiên), `targetUserId?` | bấm push, "Nhắn môi giới" ở màn phòng. Khách không có môi giới hợp lệ / gửi rỗng → Phòng Tốt Hỗ trợ (ADR-0029) |
| `media:picked` | `attachmentId`, `key`, `kind`, `thumbKey?` | mỗi ảnh/video đã upload xong sau `media:pick` |
| `location:result` | `lat`, `lng`, `accuracy` | trả lời `location:request` |
| `file:progress` | `id`, `percent` | đang tải file |
| `file:done` | `id`, `localPath`, `savedTo: 'gallery'\|'files'` | tải xong |
| `file:error` | `id`, `reason: permission_denied\|network\|expired_url\|storage_full\|unknown` | tải lỗi |
| `app:foreground` / `app:background` | — | theo `AppState` |

**Web → Native** (web gửi bằng `window.ReactNativeWebView.postMessage(JSON)`; native nhận ở `onMessage`)

| type | Trường | Native làm gì |
|---|---|---|
| `auth:expired` | — | **cũng là yêu cầu xin token** (Tech Lead chốt): gửi `auth:token` — xem mục 4 |
| `media:pick` | `kind`, `max?`, `conversationId?` (từ v2) | mở thư viện ảnh, upload vào `conversationId`, gửi `media:picked` |
| `location:request` | — | lấy vị trí, gửi `location:result` |
| `unread:count` | `count` | cập nhật badge tab "Tin nhắn" + icon app |
| `nav:room` | `roomId`, `buildingId?` | mở màn **Chi tiết phòng native** |
| `nav:deposit` | `depositId` | mở màn **phiếu cọc / thanh toán native** |
| `nav:call` | `phone` | `Linking.openURL('tel:…')` |
| `nav:back` / `nav:close` | — | rời màn chat |
| `file:download` | `id`, `url`, `fileName`, `mime`, `kind`, `sizeBytes?` | tải file — mục 8 |
| `file:open` | `id`, `localPath`, `mime` | mở bằng trình xem của máy |
| `file:share` | `id`, `localPath`, `mime` | bảng Chia sẻ của hệ điều hành |

Bắt buộc ở native:
- Luôn parse bằng `decodeWebToNative(e.nativeEvent.data)` từ `@phongtot/pt-bridge/native`. Kết quả `null` (message lạ, sai kiểu) thì **bỏ qua**, không làm gì.
- Kiểm tra `e.nativeEvent.url` thuộc `https://chat.phongtot.com/` trước khi xử lý.
- Gửi vào web chỉ qua `encodeNativeToWeb(msg)`: hàm này kiểm tra hợp đồng và escape chuỗi an toàn. **Không** tự ghép chuỗi JS.

---

## 3. Cấu hình WebView

```tsx
<WebView
  ref={webViewRef}
  source={{ uri: 'https://chat.phongtot.com/?app=broker&embed=1#/' }}   // KHÔNG có token trong URL
  originWhitelist={['https://chat.phongtot.com']}                         // chỉ domain chat
  onShouldStartLoadWithRequest={(r) => isAllowedChatUrl(r.url, ['https://chat.phongtot.com'])}
  injectedJavaScriptBeforeContentLoaded={buildInjectedJavaScriptBeforeContentLoaded({ platform: Platform.OS })}
  onMessage={onMessage}
  onLoadEnd={onLoadEnd}                      // → gửi auth:token
  onNavigationStateChange={onNavChange}      // canGoBack (back Android) + conversationId hiện tại
  allowsInlineMediaPlayback                  // video phát ngay trong bong bóng (iOS)
  mediaPlaybackRequiresUserAction
  allowsFullscreenVideo
  domStorageEnabled                          // IndexedDB cho hàng đợi gửi offline (KHÔNG chứa token)
  setSupportMultipleWindows={false}
  allowFileAccess={false}
  mixedContentMode="never"
  textZoom={100}
  onContentProcessDidTerminate={() => webViewRef.current?.reload()}   // iOS bị kill do thiếu RAM
  onRenderProcessGone={() => webViewRef.current?.reload()}            // Android renderer crash
/>
```

| Tham số | Lý do |
|---|---|
| `originWhitelist` + `onShouldStartLoadWithRequest` | WebView chỉ được mở domain chat (PROMPT 3.2). Link ngoài (`tel:`, website khác) mở bằng `Linking.openURL`, **không** tải trong WebView. |
| `injectedJavaScriptBeforeContentLoaded` | Tạo `window.__ptBridgeQueue` và `__PT_EMBED__` trước khi Angular chạy, để message đến sớm (`chat:open`, `auth:token`) không bị mất. Thêm class `pt-embed` cho `<html>`. **Không chứa token.** |
| `?app=` | `customer` / `broker` / `host`. chat-web dùng để chọn giao diện và gửi header `X-App-Type`. |
| `?embed=1` | Ẩn tab bar của web, vì app đã có tab bar riêng. |
| `allowsInlineMediaPlayback` | Nếu không bật, iOS tự bật toàn màn hình khi phát video trong tin nhắn. |

### 3.1 Nút back Android
`BackHandler`: nếu `navState.canGoBack` thì gọi `webViewRef.current.goBack()` (về danh sách hội thoại trong web). Nếu không thì để React Navigation rời màn chat. Web cũng có nút back ở header và gửi `nav:back`. Xem `ChatScreen.tsx`.

### 3.2 Preload WebView
Chat là tab dùng nhiều, nên tải trước để mở tức thì:
- Mount `ChatScreen` sớm, ngay sau khi đăng nhập: đặt tab "Tin nhắn" `lazy: false` trong Bottom Tabs, hoặc render WebView ẩn (`opacity: 0`, `pointerEvents="none"`) ở root rồi "chuyển" vào tab.
- Gọi `refreshUnreadCount()` (`GET /api/unread-count`) khi app khởi động, để badge có số ngay cả khi WebView chưa tải.
- Bật `cacheEnabled`. chat-web có hash trong tên file nên cache lâu dài an toàn.

### 3.3 Giữ WebView khi sang màn native
- `nav:room` / `nav:deposit` dùng `navigation.navigate('RoomDetail', …)` để **đẩy màn mới lên trên** ChatScreen. **Không** dùng `replace` / `reset`.
- ChatScreen phải nằm trong Stack (hoặc Tab có `unmountOnBlur: false`, `detachInactiveScreens` mặc định). Khi bấm Back từ màn phòng, người dùng quay về **đúng hội thoại và đúng vị trí cuộn**, vì WebView không bị unmount.
- Không đặt `key` thay đổi trên `<WebView>` (đổi key sẽ làm tải lại trang).

---

## 4. Token (JWT pfr-api) và AppType

Chat **không có đăng nhập riêng**. Chat dùng đúng JWT mà app đang có, do SSO Phòng Tốt cấp (HS256, `Issuer = Audience = https://phongtot.com`). Chat server **có kiểm tra `exp`**, nên token hết hạn sẽ bị từ chối.

| App | `appType` gửi qua bridge | Header `X-App-Type` | Role tương ứng ở pfr-api |
|---|---|---|---|
| App Khách | `customer` | `PFR` | (mặc định) |
| App Pro (môi giới) | `broker` | `PFP` | `Agent` |
| App Host (chủ nhà) | `host` | `PFH` | `Owner` |

Luồng:
1. `onLoadEnd`: native lấy JWT hiện tại (làm mới qua SSO nếu còn dưới 2 phút) rồi gửi `{ type:'auth:token', token, appType }`.
2. Web giữ token **chỉ trong bộ nhớ**. Không đọc từ URL, không lưu localStorage. Token dùng cho `accessTokenFactory` của SignalR (query `access_token` + `app`) và header `Authorization` / `X-App-Type` cho REST.
3. Hợp đồng **không có** sự kiện "xin token" riêng. Tech Lead đã chốt (19/11/2026): `auth:expired` vừa báo token hết hạn, vừa là **yêu cầu xin token**. Mỗi khi web cần token (chưa có, sắp hết hạn, hoặc server trả 401 / `token_expired`), web gửi `auth:expired`. Native luôn phải trả lời bằng `auth:token`:
   - **Lần 1** sau khi gửi token: gửi token hiện tại, có làm mới nếu sắp hết hạn.
   - **Lần 2 trở đi liên tiếp**: **bắt buộc** làm mới qua SSO (token cũ đã bị server từ chối).
   - Không làm mới được: đưa người dùng về màn đăng nhập của app.
4. Web chờ `auth:token` tối đa **10 giây**, quá thời gian thì báo lỗi kết nối.
5. Server kiểm tra tài khoản có role phù hợp với app (ví dụ app Pro mà không có role `Agent` thì bị từ chối). Riêng Customer luôn được phép.
6. Khi native tự gọi API chat (upload, `/unread-count`, `/devices`), dùng header `Authorization: Bearer <jwt>` và `X-App-Type: PFR|PFP|PFH` (`toPfrAppCode(appType)`).

> Đăng xuất: `webViewRef.current.clearCache?.(true)` hoặc unmount ChatScreen, gọi `cancelAllDownloads()`, và huỷ FCM token ở server (nếu API có).

---

## 5. Mở màn phòng native từ chat (`nav:room`) và chiều ngược lại

- Thẻ phòng ghim, thẻ phòng trong tin nhắn và nút "Xem" đều gọi `pt.openRoom(roomId, buildingId?)`, tức là web gửi `nav:room`.
- Native mở **màn Chi tiết phòng có sẵn của app**, bằng một trong hai cách:
  - `navigation.navigate('RoomDetail', { roomId, buildingId })`, hoặc
  - deep link `phongtot://room/{roomId}` (`ROOM_DEEP_LINK(roomId)` trong pt-bridge).
- **Chiều ngược "Nhắn môi giới"** (ở màn Chi tiết phòng native):
  ```ts
  navigation.navigate('Chat', { roomId, targetUserId: brokerUserId, nonce: Date.now() });
  // ChatScreen gửi { type:'chat:open', roomId, targetUserId } → web mở hoặc tạo hội thoại 1-1 gắn ngữ cảnh phòng.
  ```
  Nếu WebView chưa tải xong, `sendToWeb` tự đệm và gửi sau `onLoadEnd`.
- Khách hàng **không** được nhắn trực tiếp cho chủ nhà (ma trận quyền ở server). App Khách chỉ truyền `targetUserId` của môi giới.

## 6. Phiếu cọc (`nav:deposit`)
Thẻ phiếu cọc và nút "Xem phiếu" gửi `nav:deposit { depositId }`. Native mở màn phiếu cọc / thanh toán có sẵn. **Thanh toán chỉ làm ở native.**

## 7. Gọi điện (`nav:call`)
Web gửi số đã được làm sạch (chỉ còn chữ số và dấu `+`). Native gọi `Linking.openURL('tel:' + phone)`.

---

## 8. Tải file (`file:download` → `file:progress` / `file:done` / `file:error`)

Lý do phải làm ở native: WebView Android bỏ qua link tải, còn iOS mở file đè lên màn chat. Xem ảnh toàn màn hình vẫn làm trên web, chỉ **tải và lưu** mới chuyển sang native.

Luồng:
1. Web gọi `GET /api/files/{attachmentId}/download-url`, nhận URL `/files/{key}?p=&exp=&sig=&dl=1` có hạn 15 phút.
2. Web gửi `file:download { id, url, fileName, mime, kind, sizeBytes? }`.
3. Native:
   - **Chỉ tải URL thuộc `https://chat.phongtot.com/`**.
   - Tải bằng `react-native-blob-util` (`config({ path, overwrite:true, IOSBackgroundTask:true }).fetch('GET', url)`), dùng `.progress({count:20})` để gửi `file:progress`.
   - **Ảnh / video**: xin quyền lưu ảnh, tải vào cache, rồi `CameraRoll.saveAsset(...)` (`@react-native-camera-roll/camera-roll`). Gửi `file:done { savedTo:'gallery' }` và xoá file tạm.
   - **Tài liệu** (pdf…): lưu vào thư mục của app (`DocumentDir/PhongTot`). Gửi `file:done { savedTo:'files' }`. Trên iOS, bật `UIFileSharingEnabled` + `LSSupportsOpeningDocumentsInPlace` để file hiện trong app Tệp.
   - Đặt tên file: `{id}_{tên đã làm sạch}`. Bỏ `/ \ : * ? " < > |` và dấu `.` ở đầu để chống path traversal.
4. Xử lý lỗi:

   | Tình huống | `reason` |
   |---|---|
   | HTTP 403/410 (chữ ký hết hạn, server trả `invalid_signature`) | `expired_url`. Web **tự xin URL mới và gửi lại `file:download`** (1 lần). |
   | Bị từ chối quyền lưu ảnh | `permission_denied` |
   | Mất mạng, timeout, HTTP 5xx | `network` |
   | Hết dung lượng (ENOSPC) | `storage_full` |
   | Khác | `unknown` |

5. Sau `file:done`, web hiện hai nút "Mở" và "Chia sẻ":
   - `file:open`: `FileViewer.open(localPath, { showOpenWithDialog: true })` (`react-native-file-viewer`).
   - `file:share`: `Share.open({ url: 'file://' + localPath, type: mime, failOnCancel: false })` (`react-native-share`).
   - Native **chỉ mở hoặc chia sẻ file mà chính nó đã tải** (đối chiếu map `id → localPath`). Không mở đường dẫn tuỳ ý do web gửi.

Tham khảo `samples/react-native/download/downloadFile.ts`.

---

## 9. Chọn ảnh / video (`media:pick` → `media:picked`)

1. Web gửi `media:pick { kind, max, conversationId }` (`pt.chooseImage({ kind, max, conversationId })`).
2. Native mở thư viện ảnh (`react-native-image-picker`). Ảnh được resize về cạnh dài 1600px, chất lượng 0.8, tạo thumbnail 320px và **bỏ EXIF/GPS** (`@bam.tech/react-native-image-resizer`).
3. Native upload `POST /api/files` (multipart, stream từ file bằng `ReactNativeBlobUtil.wrap(path)`) với các trường `conversationId`, `file`, `thumbnail`, `width`, `height`, `durationSec`. **Tên trường phải đối chiếu `docs/API.md`.** Video trên 20MB dùng tus (`/api/files/tus`, ví dụ `react-native-tus-client`).
4. Mỗi file upload xong, native gửi một `media:picked { attachmentId, key, kind, thumbKey? }`. Web gom lại rồi gửi tin.
5. Người dùng huỷ: không gửi gì. Web tự kết thúc sau 5 phút, hoặc sau 1,5 giây kể từ ảnh cuối.

> `conversationId?` là trường **tuỳ chọn**, được thêm vào `media:pick` ngày 19/11/2026 (Tech Lead duyệt, tương thích ngược, `BRIDGE_VERSION = 2`). Native **ưu tiên `msg.conversationId`**. Nếu thiếu (bản web cũ), native fallback bằng cách đọc URL WebView `#/c/{conversationId}` (`CONVERSATION_ROUTE` trong `samples/react-native/config.ts`). Nếu cả hai đều không có thì không upload và không gửi `media:picked`.

Ngoài WebView (web thường), `pt.chooseImage()` dùng `<input type=file>` và web tự upload.

## 10. Vị trí (`location:request` → `location:result`)
Native xin quyền vị trí "khi dùng app", gọi `Geolocation.getCurrentPosition` (độ chính xác cao, timeout 15 giây) rồi gửi `location:result`. Bị từ chối hoặc lỗi thì **không gửi gì**: web tự timeout sau 20 giây và hiện thông báo.

---

## 11. Push FCM và badge

- Sau khi đăng nhập: `messaging().requestPermission()` (Android 13+ thêm `POST_NOTIFICATIONS`), `getToken()`, rồi `POST /api/devices` (`{ token, platform, appType }`). Gắn `onTokenRefresh` để đăng ký lại khi token đổi.
- Payload chat: `data: { kind:'chat', conversationId, unread? }`.
- Bấm thông báo → mở ChatScreen với `{ conversationId }` → ChatScreen gửi `chat:open { conversationId }`:
  - App bị kill: `messaging().getInitialNotification()`.
  - App ở nền: `onNotificationOpenedApp`.
  - App đang mở: `onMessage`. Chỉ cập nhật badge, không mở chat (WebView đã nhận realtime). Có thể hiện banner bằng notifee nếu người dùng không ở ChatScreen.
- Badge:
  - Nguồn 1: `unread:count` từ web (web chỉ gửi khi số thay đổi).
  - Nguồn 2: `GET /api/unread-count` khi app khởi động, khi vào foreground, hoặc khi focus tab chat.
  - Nguồn 3: `data.unread` trong push.
  - Hiển thị: `notifee.setBadgeCount(n)` + badge trên tab "Tin nhắn".
- `setBackgroundMessageHandler` đăng ký trong `index.js`, ngoài component.

Tham khảo `samples/react-native/push/`.

---

## 12. Quyền hệ điều hành

| Quyền | iOS (Info.plist) | Android (Manifest) | Dùng cho |
|---|---|---|---|
| Camera | `NSCameraUsageDescription` | `CAMERA` | chụp ảnh gửi |
| Đọc ảnh | `NSPhotoLibraryUsageDescription` | `READ_MEDIA_IMAGES`, `READ_MEDIA_VIDEO` (33+), `READ_EXTERNAL_STORAGE` maxSdk 32 | chọn ảnh/video |
| Lưu ảnh | `NSPhotoLibraryAddUsageDescription` | `WRITE_EXTERNAL_STORAGE` maxSdk 28 | lưu ảnh/video tải về |
| Vị trí | `NSLocationWhenInUseUsageDescription` | `ACCESS_FINE_LOCATION`, `ACCESS_COARSE_LOCATION` | chia sẻ vị trí, chỉ đường |
| Thông báo | (APNs capability) | `POST_NOTIFICATIONS` (33+) | push chat |
| Micro | `NSMicrophoneUsageDescription` | `RECORD_AUDIO` | quay video có tiếng |

Chuỗi mô tả viết bằng tiếng Việt, nói rõ mục đích (App Review đọc kỹ). Chỉ xin quyền **khi người dùng thao tác**, không xin lúc mở app.

## 13. Yêu cầu store (PROMPT mục 13)
Màn chat của cả 3 app phải có menu "…" gồm **Báo cáo** và **Chặn người này** (App Store Guideline 1.2). Menu này đã làm trên chat-web, native không cần làm thêm, nhưng QA phải kiểm tra trên bản build store.

---

## 14. Tương lai: chuyển SignalR sang native

Khi có màn chat native, hoặc cần realtime ngoài WebView:
1. Native kết nối `@microsoft/signalr`:
   ```ts
   new HubConnectionBuilder()
     .withUrl(`${CHAT_ORIGIN}/hubs/chat?app=PFP`, {
       accessTokenFactory: () => getFreshToken(),   // luôn lấy token mới nhất
       skipNegotiation: true,
       transport: HttpTransportType.WebSockets,
     })
     .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
     .build();
   ```
2. **Tắt kết nối trong WebView**: thêm cờ (ví dụ `__PT_EMBED__.realtime = 'native'`). chat-web sẽ không gọi `connect()`, và native chuyển tiếp sự kiện `message`, `read`, `typing`… vào WebView qua bridge (cần thêm sự kiện mới vào hợp đồng và tăng `BRIDGE_VERSION`).
3. **Luôn chỉ có 1 kết nối SignalR trên mỗi thiết bị.** Hai kết nối cùng lúc sẽ gây nhân đôi presence, nhân đôi push và tốn pin.
4. Khi reconnect, gọi `GET /api/sync?sinceMessageId=` để lấy tin bị lỡ.
5. Ở giai đoạn này, đóng kết nối khi app vào nền. Push FCM vẫn là kênh khi app ở nền.

---

## 15. Checklist kiểm thử thiết bị

Thiết bị: **Samsung** (One UI, Android 13/14), **Xiaomi** (MIUI/HyperOS, chế độ tiết kiệm pin bật), **Oppo** (ColorOS), **iPhone** (iOS 16, 17, 18; một máy RAM thấp).

| # | Kịch bản | Kỳ vọng |
|---|---|---|
| 1 | Mở tab Tin nhắn lần đầu sau đăng nhập | Danh sách hiện < 2 giây (đã preload), không có tab bar web |
| 2 | Token sắp hết hạn, để app 1 giờ rồi gửi tin | Web gửi `auth:expired`, native làm mới, tin gửi thành công |
| 3 | Đăng xuất trên app khác hoặc token bị thu hồi | `auth:expired` 2 lần → về màn đăng nhập |
| 4 | Bấm "Xem" trên thẻ phòng → Back | Mở màn phòng native; Back về đúng hội thoại, đúng vị trí cuộn |
| 5 | "Nhắn môi giới" ở màn phòng | Mở chat, tạo hoặc mở hội thoại 1-1 gắn phòng |
| 6 | Bấm push khi app bị kill / ở nền / đang mở | Mở đúng hội thoại / đúng hội thoại / chỉ cập nhật badge |
| 7 | Xiaomi/Oppo tiết kiệm pin, khoá máy 30 phút | Vẫn nhận push (hướng dẫn bật autostart nếu cần) |
| 8 | Tải ảnh, video, PDF | Có tiến trình; ảnh/video vào Thư viện; PDF mở được bằng trình xem; Chia sẻ hoạt động |
| 9 | Tải sau 15 phút (URL hết hạn) | `expired_url` → web tự xin URL mới và tải lại |
| 10 | Từ chối quyền ảnh / vị trí | Thông báo rõ ràng, app không crash |
| 11 | Bộ nhớ đầy | `storage_full` → thông báo |
| 12 | Chọn 5 ảnh, mất mạng giữa chừng | Ảnh lỗi không gửi; ảnh đã upload vẫn gửi |
| 13 | Video trong tin nhắn (iOS) | Phát inline, không tự bật toàn màn hình |
| 14 | Nút back Android trong hội thoại | Về danh sách; back thêm lần nữa thì rời màn chat |
| 15 | Bàn phím mở trên Samsung/Xiaomi | Composer không bị che (`adjustResize`) |
| 16 | Cỡ chữ hệ thống lớn | Layout không vỡ (`textZoom=100`) |
| 17 | App ở nền 10 phút rồi quay lại | `app:foreground` → web reconnect + `/sync`, không mất tin |
| 18 | iOS hết RAM (mở camera nặng) | WebView bị kill thì tự `reload()`, phiên vẫn còn |
| 19 | Link ngoài trong tin nhắn | Mở trình duyệt hệ thống, WebView không rời domain chat |
| 20 | Menu "…" → Báo cáo, Chặn người này | Hoạt động trên cả 3 app |
| 21 | Badge icon app + tab | Đúng số sau khi đọc trên web/thiết bị khác (`GET /api/unread-count` khi foreground) |
