# Mẫu React Native — vỏ chat Phòng Tốt

Mẫu tham khảo (không phải app chạy độc lập). Hướng dẫn đầy đủ: [`docs/MOBILE_INTEGRATION.md`](../../docs/MOBILE_INTEGRATION.md).

```
ChatScreen.tsx              WebView nhúng chat-web + back Android + chat:open từ params
config.ts                   CHAT_ORIGIN, chatUrl(appType), regex lấy conversationId từ URL
auth/chatAuth.ts            lấy JWT pfr-api có sẵn của app, APP_TYPE, header X-App-Type
bridge/useChatBridge.ts     hook: onMessage/onLoadEnd/sendToWeb/AppState
bridge/bridgeHandler.ts     xử lý từng sự kiện WebToNative (thuần, dễ test)
bridge/location.ts          location:request → location:result
media/pickAndUpload.ts      media:pick → chọn ảnh, resize, upload POST /api/files → media:picked
media/permissions.ts        quyền camera / ảnh / vị trí
download/downloadFile.ts    file:download / file:open / file:share
push/chatPush.ts            FCM: đăng ký /api/devices, bấm thông báo → chat:open
push/badge.ts               badge chưa đọc (unread:count, GET /api/unread-count)
```

Gói cần cài (phiên bản theo app hiện tại):

```
react-native-webview react-native-blob-util @react-native-camera-roll/camera-roll
react-native-file-viewer react-native-share react-native-image-picker
@bam.tech/react-native-image-resizer react-native-permissions
@react-native-community/geolocation @react-native-firebase/app @react-native-firebase/messaging
@notifee/react-native
```

`@phongtot/pt-bridge` lấy từ `frontend/libs/pt-bridge` (publish nội bộ hoặc `file:` / alias Metro). Phía RN chỉ import `@phongtot/pt-bridge/native`.
