# Handoff — mobile-integration — 19/11/2026

## Đã làm
1. **`frontend/libs/pt-bridge`**: package TypeScript thuần, không phụ thuộc Angular hay React Native.
   - `types.ts`: định nghĩa `NativeToWeb` và `WebToNative` **đúng chữ PROMPT mục 12**. Có thêm hằng số `PFR_APP_CODE` (customer→PFR, broker→PFP, host→PFH), `APP_TYPE_HEADER`, `ROOM_WEB_URL`, `ROOM_DEEP_LINK`.
   - `guards.ts`: các hàm `isNativeToWeb`, `isWebToNative`, `parseMessage`. Message lạ hoặc sai kiểu thì trả `null`; giới hạn kích thước 64KB.
   - `bridge.ts`:
     - Phát hiện `window.ReactNativeWebView`, có `postToNative` (validate trước khi gửi) và `onNativeMessage(handler, types?)` trả về hàm huỷ.
     - Kênh nhận chính là `window.__ptBridgeReceive`, do native gọi qua `injectJavaScript`.
     - Kênh phụ là `MessageEvent`, có kiểm tra origin (chấp nhận origin rỗng, origin của trang, `allowedOrigins`) và chặn message từ iframe.
     - Message đến khi chưa có handler quan tâm loại đó được đệm (tối đa 50 message, giữ 60 giây).
   - `pt.ts`: `pt` và `createPt()` cung cấp `getToken` (Promise, có timeout 10s, chỉ giữ trong bộ nhớ, không đọc URL hay localStorage), `authHeaders`, `onToken`, `on`, `chooseImage`, `getLocation`, `openRoom`, `openDeposit`, `downloadFile` (có `onProgress`, tự `refreshUrl` khi gặp `expired_url`, hỗ trợ `AbortSignal`), `openFile`, `shareFile`, `setUnreadBadge`, `back`, `close`, `call`. Ngoài WebView thì dùng fallback web.
   - `native.ts` (entry `@phongtot/pt-bridge/native`, không dùng kiểu DOM): `decodeWebToNative`, `encodeNativeToWeb` (escape `</script>` và U+2028), `buildInjectedJavaScriptBeforeContentLoaded` (không chứa token), `toPfrAppCode`, `fromPfrAppCode`, `isAllowedChatUrl`.
   - Có `package.json` (exports `.` và `./native`), `tsconfig.json`, `tsconfig.lib.json`, `vitest.config.ts` (jsdom), README.
   - Test: 4 file `*.spec.ts` gồm guards, bridge, pt (cả fallback web lẫn trong WebView), native.
2. **`docs/MOBILE_INTEGRATION.md`**: hướng dẫn đầy đủ cho đội RN, gồm 15 mục và checklist thiết bị Samsung/Xiaomi/Oppo/iOS.
3. **`samples/react-native/`**: `ChatScreen.tsx`, `config.ts`, `auth/chatAuth.ts`, `bridge/{useChatBridge,bridgeHandler,location}.ts`, `media/{pickAndUpload,permissions}.ts`, `download/downloadFile.ts`, `push/{chatPush,badge}.ts`, README.

## File thay đổi (tất cả đều mới)
- `frontend/libs/pt-bridge/{package.json,tsconfig.json,tsconfig.lib.json,vitest.config.ts,README.md}`
- `frontend/libs/pt-bridge/src/{types,guards,bridge,pt,native,index}.ts` + `{guards,bridge,pt,native}.spec.ts`
- `docs/MOBILE_INTEGRATION.md`
- `samples/react-native/**` (11 file)

## Lệnh đã chạy và kết quả
- **Chưa chạy** `tsc` hoặc `vitest`, vì máy không có node/npm. Code được viết tay, đã tự rà soát kiểu.
- Không commit git.

## Quyết định / diễn giải hợp đồng (cần Tech Lead xác nhận)
1. **Không có sự kiện "xin token"** trong mục 12, nên `auth:expired` được dùng với nghĩa "web chưa có hoặc không còn token dùng được, native hãy gửi `auth:token`". Native xử lý: lần 1 gửi token hiện tại; lần thứ 2 liên tiếp thì bắt buộc làm mới qua SSO.
2. **`media:pick` không có `conversationId`**, trong khi `UploadFileCommand` cần `ConversationId`. Tạm thời native đọc conversationId từ URL WebView (`#/c/{id}`).
   → **Đề xuất** thêm `conversationId?: string` (tuỳ chọn, không phá vỡ hợp đồng) vào `media:pick`. Chưa tự thêm vì phải tuân thủ chính xác mục 12.
3. Hợp đồng không có sự kiện huỷ chọn ảnh hay lỗi vị trí:
   - `chooseImage` kết thúc sau 1,5 giây kể từ ảnh cuối, hoặc sau 5 phút.
   - `getLocation` timeout sau 20 giây.
4. Fallback của `openDeposit` trên web: không có URL trong đặc tả, nên phải cấu hình `depositWebUrl`; nếu không cấu hình thì trả `false`.

## Bổ sung sau quyết định của Tech Lead (19/11/2026)
1. **Chấp nhận** dùng `auth:expired` làm yêu cầu xin token, hợp đồng mục 12 giữ nguyên. Đã ghi rõ trong JSDoc `AuthExpiredMessage` (`types.ts`), comment `pt.getToken`, README và mục 2 + mục 4 của `MOBILE_INTEGRATION.md`.
2. **Đã duyệt** trường tuỳ chọn `conversationId?: string` cho `media:pick` (tương thích ngược). Đã cập nhật:
   - `types.ts`: thêm `MediaPickMessage.conversationId?`.
   - `guards.ts`: `isWebToNative` chấp nhận chuỗi, từ chối nếu không phải chuỗi.
   - `pt.ts`: `chooseImage({ conversationId })` gửi kèm trường này.
   - `native.ts`: `BRIDGE_VERSION` tăng từ 1 lên 2.
   - Test: thêm ca hợp lệ và không hợp lệ trong `guards.spec.ts`, thêm test chooseImage kèm conversationId trong `pt.spec.ts`, sửa `native.spec.ts` theo bridgeVersion 2.
   - `MOBILE_INTEGRATION.md`: cập nhật mục 2 và mục 9.
   - Mẫu RN: `bridgeHandler.ts` dùng `msg.conversationId ?? currentConversationId()` (fallback đọc URL `#/c/{id}`); cập nhật comment `config.ts`.
   - **frontend-angular**: gọi `pt.chooseImage({ kind, max, conversationId })`.
   - Các mục "Quyết định / diễn giải hợp đồng" số 1 và 2 ở trên đã được giải quyết.
   - Vẫn chưa chạy test (máy không có node).

## Việc còn lại
- Chạy `npm i && npm test && npm run typecheck` trong `frontend/libs/pt-bridge` trên máy có node. Sửa lỗi nếu có.
- Đối chiếu tên trường multipart `POST /api/files`, body `POST /api/devices` và response `GET /api/unread-count` với `docs/API.md` khi backend chốt. Mẫu hiện giả định `conversationId/file/thumbnail/width/height/durationSec`, `{token,platform,appType}` và `{count}`.

## Cần ai làm gì
- **frontend-angular**:
  - Import `@phongtot/pt-bridge` (alias tới `frontend/libs/pt-bridge/src/index.ts`) và thêm `libs/pt-bridge` vào workspace (vitest/tsconfig paths).
  - Dùng `pt.getToken()` cho `accessTokenFactory` và gắn query `app=pt.getAppCode()` cho Hub.
  - Gọi `pt.configure({ webTokenProvider })` khi chạy web thường.
  - Xử lý `pt.on('chat:open')` và `app:foreground` (reconnect + `/sync`).
  - Gọi `pt.setUnreadBadge()` mỗi khi tổng số chưa đọc đổi.
  - Đặt route hội thoại là `#/c/{conversationId}`, hoặc báo lại để sửa `CONVERSATION_ROUTE`.
  - Ẩn tab bar khi `?embed=1` hoặc khi `<html>` có class `pt-embed`.
- **Tech Lead**: quyết định đề xuất 1 và 2 ở trên. Nếu thêm trường thì cập nhật `types.ts`, `guards.ts` và tăng `BRIDGE_VERSION`.
- **backend-dotnet**:
  - Khi URL ký bị hết hạn, trả 403 (đang là `invalid_signature`) hoặc 410. Native coi cả hai là `expired_url`.
  - Payload FCM `data: { kind:'chat', conversationId, unread? }`.
- **Đội React Native**: làm theo `docs/MOBILE_INTEGRATION.md`, copy mẫu từ `samples/react-native`.
