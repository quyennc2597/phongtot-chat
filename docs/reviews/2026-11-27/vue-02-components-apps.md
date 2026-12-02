# Rà soát Vue 02 — component chat-ui, chat-feature, app chat-web và admin (27/11/2026)

Phạm vi: `frontend/libs/chat-ui`, `frontend/libs/chat-feature`, `frontend/apps/chat-web`, `frontend/apps/admin` sau khi chuyển từ Angular 20 sang Vue 3
(ADR-0026). `libs/chat-core` chỉ đọc khi cần hiểu luồng. Chỉ đọc: không sửa code, không commit.

Kiểm chứng đã chạy: `npm run lint` sạch · `npm run typecheck` (vue-tsc) 0 lỗi · `npx vitest run` 7 file / 72 test đều qua.
Đã so với bản Angular trong `HEAD` (`git show HEAD:…component.ts`) để tách lỗi **mới do chuyển đổi** và lỗi **kế thừa**.

## Điểm: 7/10

## Tóm tắt

Phần chuyển đổi làm cẩn thận: `defineProps`/`defineEmits` khai báo theo kiểu, không destructure props, không `v-html` ở đâu cả, chat-ui không
import chat-core (chỉ có type tương thích ở `view-model-compat.ts`), listener/timer/object URL đều được huỷ
(`PtAccountMenu`, `PtConversationList`, `PtComposer`, `NewMessageDialog`, `PtChatThread`). Router đúng hợp đồng (hash cho chat-web,
`createWebHistory('/admin/')`, lazy route), token không đi qua URL, mật khẩu được xoá sau khi đăng nhập.

Hai lỗi đáng sửa nhất cùng một nguyên nhân: **route `c/:id` (và `/inbox/:id`, `/monitor/:id`) dùng lại cùng instance component khi đổi id**,
nên trạng thái cục bộ của `PtComposer` (bản nháp, ảnh đã dán) và của `PtMessageList` (bám đáy, đếm dòng) đi sang hội thoại mới. Bản Angular
cũng có lỗi này (router Angular cũng dùng lại component), nhưng hậu quả là tin có thể gửi nhầm người.

Các vấn đề còn lại: IME trên WebKit chỉ dựa vào `isComposing`, danh sách hội thoại không tự tải thêm khi trang đầu không đủ cuộn, tải giám sát
bị đua (race), admin giám sát không bao giờ rời group SignalR, danh sách tin dựng lại toàn bộ ở mọi thay đổi và không có cuộn ảo hay
`content-visibility`, cùng vài điểm nhỏ về a11y và web component.

## Bảng phát hiện

| # | Mức | Vị trí | Vấn đề | Nguồn |
|---|---|---|---|---|
| H1 | Cao | `libs/chat-ui/src/composer/PtComposer.vue:66-68`, `libs/chat-feature/src/chat-thread/PtChatThread.vue:408` | Bản nháp và ảnh đã dán giữ nguyên khi đổi hội thoại, nên có thể gửi nhầm người | Kế thừa |
| H2 | Cao | `libs/chat-ui/src/message-list/PtMessageList.vue:66-82,98-107` | `stickToBottom`/`lastCount` không được đặt lại khi đổi hội thoại: hội thoại mới không mở ở cuối, có thể tự gọi `loadOlder` | Kế thừa |
| M1 | Trung bình (nghi vấn) | `PtComposer.vue:108-114,292` | Enter khi dùng IME: chỉ kiểm tra `isComposing`; WebKit (WKWebView iOS) có thể phát keydown Enter với `isComposing=false`/`keyCode 229` | Kế thừa |
| M2 | Trung bình | `libs/chat-ui/src/conversation-list/PtConversationList.vue:79-92,129` | `nearEnd` chỉ chạy khi mount và khi cuộn: trang đầu không đủ cuộn thì không tải thêm được; `lastIndex` và vị trí cuộn không reset khi đổi bộ lọc | Mới (bỏ cdk) |
| M3 | Trung bình | `apps/admin/src/app/features/monitor/MonitorPage.vue:52,58-62`, `apps/admin/src/app/core/admin.store.ts:76-85` | Tải giám sát bị đua: phản hồi về sai thứ tự ghi đè kết quả mới; `loadMore` khi đang tải thì nối trùng trang | Kế thừa |
| M4 | Trung bình | `apps/admin/src/app/features/conversation/AdminConversationPage.vue:135-148`, `libs/chat-core/src/realtime/chat-session.service.ts:120` | Giám sát gọi `JoinConversation` nhưng không bao giờ rời: group SignalR và tin trong store tích luỹ suốt phiên | Kế thừa |
| M5 | Trung bình | `PtChatThread.vue:172-189`, `PtMessageList.vue:117-172` | Mọi thay đổi `signedUrls()`/`readStates()` (của BẤT KỲ hội thoại nào) dựng lại toàn bộ `MessageView`, nên mọi bubble render lại; danh sách tin không có cuộn ảo hay `content-visibility` | Một phần mới |
| M6 | Trung bình | `apps/chat-web/src/main.element.ts:16-23`, `apps/chat-web/src/app/element/PtChatElement.vue:10` | Web component đọc `app` bằng `querySelector` một lần lúc nạp script; `<pt-chat>` chèn sau đó hoặc nhiều instance thì vai trò sai, router/hub bị khởi động lặp; prop `app` khai báo nhưng không dùng | Mới |
| L1 | Thấp | `libs/chat-core/src/env.ts:5`, `frontend/package.json:14` | `vite build --mode element` thì `MODE='element'`, nên `isDevMode()` trả `true` trong bundle production của web component | Mới |
| L2 | Thấp | `PtChatThread.vue:350-375` | `openImage`/`openMediaByKey` chờ ký URL xong mới mở viewer, kể cả khi đã sang hội thoại khác | Kế thừa |
| L3 | Thấp | `PtChatThread.vue:192-197,223-224` | `setInterval` 1 giây chạy liên tục dù không ai đang nhập | Kế thừa |
| L4 | Thấp | `apps/chat-web/src/app/features/conversation/ConversationPage.vue:240-264,107-115` | Menu `role="menu"` không có Esc, bấm ra ngoài hay phím mũi tên; đổi id không đóng `dialog` (báo cáo/chặn sẽ áp vào hội thoại mới) | Kế thừa |
| L5 | Thấp | `apps/admin/src/app/layout/AdminShell.vue:69`, `AdminConversationPage.vue:371-378`, `libs/chat-ui/src/media-viewer/PtMediaViewer.vue` | Ngăn trượt admin (menu, cột thông tin) không bẫy focus; modal không làm `inert` nền, không khoá cuộn body | Kế thừa |
| L6 | Thấp | `PtMessageList.vue:112` | `role="log"` + `aria-live="polite"` trên cả danh sách: tải tin cũ (chèn đầu) bị đọc cả loạt | Kế thừa |
| L7 | Thấp | `PtComposer.vue:221`, `apps/chat-web/src/app/features/conversation/RoomPanel.vue:47` | `:key` theo nội dung chuỗi (`q`, `t`): hai câu giống nhau thì trùng key | Kế thừa |
| L8 | Thấp | `PtChatThread.vue:325` | `lat,lng` từ payload ghép vào URL Google Maps mà không `encodeURIComponent` | Kế thừa |
| L9 | Thấp | `PtMessageList.vue:146-156` | Nhánh `PtFlaggedMessage` thiếu `data-mids`, nên bấm trích dẫn không cuộn tới tin bị gắn cờ | Kế thừa |
| L10 | Thấp | — | Không có unit test cho `PtChatThread`, `PtMessageList`, `vFocusTrap`, router; chỉ có `PtComposer` và `PtConversationList` | — |

Tổng: **0 nghiêm trọng · 2 cao · 6 trung bình · 10 thấp**.

## Chi tiết

### H1 — Bản nháp và ảnh dán đi theo sang hội thoại khác (Cao)

- `CHAT_WEB_ROUTES` (`apps/chat-web/src/app/router.ts:12`) để `ConversationPage` là route con, còn `<RouterView />` ở
  `InboxPage.vue:151` không có `:key`. Từ `#/c/A` sang `#/c/B`, Vue Router dùng lại instance và chỉ đổi prop `id`. Tương tự với
  `/inbox/:id` và `/monitor/:id` của admin (`AdminInboxPage.vue:84`, `MonitorPage.vue:98`).
- `PtChatThread` chỉ reset `replying`/`viewer` khi đổi `conversationId` (`PtChatThread.vue:204-210`). `PtComposer` giữ `text` và `pasted`
  (`PtComposer.vue:66-68`).
- Kịch bản (desktop, 3 cột): gõ dở "Số tài khoản của em là …" ở hội thoại A, hoặc dán 3 ảnh hợp đồng, rồi bấm hội thoại B ở cột trái. Ô soạn
  vẫn còn nội dung và ảnh. Nhấn Enter là gửi cho B. Admin cũng gặp khi chuyển giữa các hội thoại trong hộp thư.
- Cách sửa: trong `PtChatThread.vue:408` thêm `:key="conversationId"` cho `<PtComposer>` (khi unmount, `clearPasted()` đã thu hồi object
  URL). Nếu muốn giữ nháp riêng cho từng hội thoại thì lưu `Map<conversationId, draft>` ở tầng feature.

### H2 — Vị trí cuộn của hội thoại cũ dùng tiếp cho hội thoại mới (Cao)

- `PtMessageList.vue:66-67`: `stickToBottom` và `lastCount` là biến của instance. Khi `rows` đổi sang hội thoại khác, `followBottom` chỉ cuộn
  xuống đáy nếu `stickToBottom || lastCount === 0`.
- Kịch bản: ở A, cuộn lên đọc tin cũ (`stickToBottom=false`) rồi mở B. Danh sách B hiện ở `scrollTop` cũ, không thấy tin mới nhất. Nếu
  `scrollTop < 40`, lần cuộn đầu tiên phát `loadOlder` cho B dù người dùng chưa xem gì.
- Cách sửa: dùng `:key="conversationId"` cho `<PtMessageList>` trong `PtChatThread.vue:383` (đơn giản nhất). Hoặc thêm prop `resetKey`,
  watch nó để đặt `stickToBottom = true; lastCount = 0` rồi cuộn đáy sau `nextTick`.

### M1 — Enter trong lúc gõ IME (Trung bình, nghi vấn theo bộ gõ)

- `PtComposer.vue:109`: `if (e.shiftKey || e.isComposing) return;` và `@keydown.enter.exact` (dòng 292).
- WebKit (Safari, và WKWebView mà app iOS dùng) có lỗi đã biết: khi nhấn Enter để chốt chuỗi đang soạn, `compositionend` chạy trước keydown,
  nên `isComposing=false` nhưng `keyCode === 229`. Với bộ gõ có marked text (Telex/VNI trên macOS, một số bàn phím iOS), tin có thể bị gửi
  ngay lúc chốt chữ, hoặc gửi khi chữ cuối chưa được chốt. Chưa thử trên thiết bị thật nên ghi là nghi vấn.
- Cách sửa: `if (e.shiftKey || e.isComposing || e.keyCode === 229) return;`. Nên thêm cờ `composing` đặt ở `compositionstart` và hạ ở
  `compositionend` qua `setTimeout(0)`. Thêm test vitest cho `keyCode 229`.

### M2 — Danh sách hội thoại không tự tải thêm (Trung bình, phát sinh khi bỏ cdk)

- `PtConversationList.vue:79-92`: `checkNearEnd` chỉ chạy ở `onMounted` (lúc đó `items` thường còn rỗng: phát `nearEnd` trước khi có dữ
  liệu, `lastIndex=0`) và ở `@scroll`.
- Kịch bản 1: trang đầu có ít dòng hơn chiều cao khung (màn lớn, hoặc lọc "Chưa đọc" / tìm kiếm trả 8 dòng mà vẫn còn `nextCursor`). Khung
  không có thanh cuộn, không có sự kiện scroll, nên không bao giờ tải trang 2.
- Kịch bản 2: đổi chip hoặc từ khoá khi đang ở giữa danh sách. `items` thay mới nhưng `scrollTop` và `lastIndex` giữ nguyên, nên ngưỡng
  `nearEnd` tính sai.
- Cách sửa: `watch(() => props.items.length, () => { lastIndex = -1; void nextTick(checkNearEnd); })`. Tốt hơn là thay bằng một phần tử
  sentinel cuối danh sách với `IntersectionObserver` (nhớ `disconnect()` ở `onBeforeUnmount`). Đặt lại `scrollTop = 0` khi `activeChip` hoặc
  `keyword` đổi.

### M3 — Tải danh sách giám sát bị đua (Trung bình)

- `MonitorPage.vue:52`: `watch(filters, f => admin.loadMonitor(f))`. `admin.store.ts:76-85` không có số thứ tự request hay `AbortSignal`.
  `loadMore` (dòng 58-62) chỉ kiểm tra `monitorCursor()`, không kiểm tra `monitorLoading()`.
- Kịch bản: bấm nhanh "Khách ↔ Môi giới" rồi "Tất cả". Nếu phản hồi của request đầu về sau thì danh sách hiện kết quả lọc cũ, còn chip vẫn
  là "Tất cả". Cuộn nhanh xuống cuối thì `nearEnd` phát nhiều lần với cùng cursor, nên trang 2 bị nối 2 lần (trùng key `c.id` trong `v-for`).
- Cách sửa: giữ `seq` trong store (như `NewMessageDialog` đã làm với `searchSeq`) hoặc `AbortController` truyền vào `ChatHttp` qua
  `opts.signal`. Bỏ qua `loadMore` khi `monitorLoading()` đang bật.

### M4 — Giám sát không rời group SignalR (Trung bình)

- `AdminConversationPage.vue:140-143` gọi `session.watch(id)` → `JoinConversation` mỗi lần mở `/monitor/:id` hoặc `/flags/:id`. Không có
  thao tác ngược khi đổi id hay unmount, và chat-core cũng chưa có `leave` (`chat-session.service.ts:120`).
- Hậu quả: một ca trực mở 100 hội thoại giám sát thì kết nối nhận sự kiện realtime của cả 100 hội thoại. `MessageStore` giữ tin của tất cả,
  và server phải giữ membership của group suốt phiên.
- Cách sửa: thêm `LeaveConversation` ở hub (cần backend), sau đó gọi `session.unwatch(oldId)` trong callback của `watch`
  (`onCleanup` hoặc so `oldId`) và ở `onBeforeUnmount`. Việc này liên quan chat-core và backend nên cần báo cho người rà chat-core.

### M5 — Dựng lại toàn bộ danh sách tin (Trung bình, hiệu năng)

- `PtChatThread.vue:172-189`: `rows` phụ thuộc `messages.signedUrls()` và `messages.readStates()`, là map toàn cục của mọi hội thoại.
  `buildMessageRows` (`chat-core/src/view/view-mappers.ts:276`) tạo `MessageView` mới cho mọi tin. Vì vậy mỗi URL ảnh được ký (kể cả của
  hội thoại khác), mỗi `messagesRead` hay tin mới đều làm từng `PtMessageBubble` nhận object mới và render lại.
- `PtMessageList` render toàn bộ lịch sử đã tải. ADR-0026 mục 5 nói "danh sách thường (`content-visibility: auto`)", nhưng chỉ
  `PtConversationList.vue:217-219` làm điều này, danh sách tin thì không.
- Kịch bản: hội thoại 1.000+ tin (admin xem lịch sử dài, kéo "Xem tin cũ hơn" nhiều lần). Mỗi lần đọc, gõ hoặc ký ảnh đều kéo theo
  diff/render nghìn component. Trên WebView Android tầm trung sẽ thấy giật.
- Cách sửa: (1) trong `rows`, đọc riêng `readStates()[id]` và `signedUrls` qua một `computed` hẹp theo key của hội thoại; (2) cache
  `MessageView` theo `clientMsgId` + phiên bản (`WeakMap<ChatMessage, MessageView>`) để object không đổi thì giữ nguyên identity; (3) thêm
  `content-visibility: auto; contain-intrinsic-size: auto 72px` cho các dòng trong `.scroller` (cẩn thận với `scrollIntoView` của
  `jumpTo`), hoặc dùng `v-memo="[row.message]"`.

### M6 — Web component `<pt-chat>` (Trung bình)

- `main.element.ts:16-17`: `document.querySelector('pt-chat')` chạy một lần khi module được nạp. Trang host là SPA và chèn `<pt-chat app="broker">`
  sau đó thì `host` là `null`: vai trò lấy từ `?app=` hoặc mặc định `customer`, nên X-App-Type sai (môi giới bị coi là khách).
- `configureApp: (app) => installChatWeb(app)` chạy cho **mỗi** instance: mỗi `<pt-chat>` tạo một hash router riêng trên cùng
  `location.hash`, gọi lại `ChatSession.start()` và `TemplateStore.load()`.
- `PtChatElement.vue:10` khai báo prop `app` nhưng không dùng, dễ khiến người tích hợp tưởng đổi được vai trò lúc chạy.
- Cách sửa: chỉ cho một instance (cảnh báo hoặc bỏ qua instance thứ hai). Đọc `app` khi element connect lần đầu (trước khi gọi
  `setupChatWeb`), hoặc bắt buộc gắn thuộc tính trước khi nạp script và ghi rõ trong tài liệu. Bỏ prop không dùng hoặc thêm `watch` để
  cảnh báo khi prop đổi.

### L1 — `isDevMode()` đúng trong bundle element

`env.ts:5` so `MODE !== 'production'`. `build:element` chạy `--mode element`, nên `isDevMode()` trả `true`. Hiện `main.element.ts` chưa có
nhánh dev nào nên chưa gây hại, nhưng sau này ai thêm nhánh dev vào chat-core hoặc entry element thì nhánh đó sẽ lọt vào bản production.
Sửa: dùng `import.meta.env.DEV`, hoặc build element bằng `--mode production` rồi phân biệt qua biến env riêng (vd. `VITE_TARGET=element`).

### L2 — Viewer mở sau khi đã đổi hội thoại

`PtChatThread.vue:356-357,370-375`: `ensureSignedUrls(...).then(show)` không kiểm tra hội thoại hiện tại. Mạng chậm, bấm ảnh rồi chuyển hội
thoại thì ảnh của A bung lên trên B. Sửa: chụp `const id = props.conversationId` và trong `then` thoát nếu `id !== props.conversationId`.

### L3 — Interval "đang nhập"

`setInterval` 1 giây buộc `typingName` tính lại liên tục, kể cả khi không ai gõ (chi phí nhỏ vì `computed` trả cùng giá trị). Có thể chỉ
bật interval khi `messages.typingIn(id)` khác null (dùng `watchEffect` có `onCleanup`).

### L4 — Menu "Tuỳ chọn khác" và dialog khi đổi id

`ConversationPage.vue:251`: `role="menu"` nhưng không đóng bằng Esc, không đóng khi bấm ra ngoài, không điều hướng bằng mũi tên (APG yêu cầu).
`watch(props.id)` (dòng 107-115) đóng `menuOpen`/`drawerOpen` nhưng không đóng `dialog`. Nếu đổi hội thoại qua thông báo native (`chat:open`)
khi dialog "Chặn" đang mở, bấm "Chặn" sẽ chặn người của hội thoại mới. Sửa: thêm `dialog.value = null` vào watch. Menu nên dùng `PtAccountMenu`
hoặc thêm Esc và click-outside như component đó.

### L5 — Bẫy focus ở ngăn trượt admin

`AdminShell.vue` (menu trượt trên điện thoại) và cột thông tin `AdminConversationPage.vue:371` mở như ngăn kéo có nền tối nhưng không dùng
`v-focus-trap`, nên Tab đi ra phía sau. `vFocusTrap` và `PtMediaViewer` không đặt `inert`/`aria-hidden` cho phần nền và không khoá cuộn
`body`. Sửa: thêm `v-focus-trap` khi `open` (bọc `v-if` hoặc tách directive ra khỏi phần tử luôn hiện), và cân nhắc `inert` trên `<main>`.

### L6 — `aria-live` của danh sách tin

`role="log"` vốn đã là polite. Bấm "Xem tin cũ hơn" chèn 30 tin vào đầu nên trình đọc màn hình có thể đọc cả loạt. Cân nhắc
`aria-relevant="additions"` kết hợp một vùng `aria-live` riêng chỉ báo tin mới đến.

### L7 — Key theo nội dung

`PtComposer.vue:221` `:key="q"`, `RoomPanel.vue:47` `:key="t"`. Hai câu hỏi gợi ý hoặc hai tag trùng nhau sẽ gây cảnh báo duplicate key và
patch sai. Sửa: `:key="i + '-' + q"`.

### L8 — Tham số vị trí chưa encode

`PtChatThread.vue:325` ghép trực tiếp `${p.data.lat},${p.data.lng}`. Host cố định là google.com nên không thành XSS, nhưng nếu payload là chuỗi
tuỳ ý thì có thể chèn thêm tham số query. Sửa: kiểm tra `Number.isFinite`, rồi `encodeURIComponent`.

### L9 — Trích dẫn tới tin bị gắn cờ

Nhánh `PtFlaggedMessage` (`PtMessageList.vue:146-156`) không có `:data-mids`, nên `jumpTo` không tìm thấy tin gốc khi nó đang bị gắn cờ
(màn giám sát). Sửa: đặt `:data-mids` lên `PtFlaggedMessage`.

### L10 — Thiếu test

Nên thêm test cho: `PtChatThread` (đổi `conversationId` thì reset trả lời, nháp và viewer), `PtMessageList` (bám đáy, `loadOlder`, `jumpTo`),
`vFocusTrap` (Tab vòng, trả focus), `PtComposer` với `keyCode 229`, và router (`c/:id` dùng `props: true`; `/admin/` redirect).

## Ghi nhận tốt

- Không có `v-html` hay `innerHTML` trong app/lib (chỉ có ở spec của pt-bridge). Mọi nội dung người dùng đi qua nội suy `{{ }}`. `href` và
  `src` chỉ nhận URL ký từ server, `blob:` hoặc hằng số.
- Ranh giới lib đúng: `chat-ui` chỉ import nội bộ và design-tokens; `chat-ui/shell` tách gói nhẹ cho khung app.
- `defineProps`/`defineEmits` dạng kiểu, tên và mặc định khớp `API.md`. `defineExpose` chỉ lộ `openMediaByKey`, `sendImages`, `room`
  (`PtChatThread`) và `showRoles` (`PtLoginPage`).
- Dọn dẹp đầy đủ: listener `document` của `PtAccountMenu`, timer khử dội của `PtConversationList`/`NewMessageDialog`, object URL của ảnh dán,
  `clearInterval` trong `PtChatThread`, `searchSeq` chống đua ở `NewMessageDialog`.
- Không vi phạm reactivity: không destructure props, không mutate prop/mảng tại chỗ (`pasted`, `handledFlags` cập nhật bất biến), không dùng
  `v-if` chung phần tử với `v-for`, và mọi `v-for` đều có key.
- Router đúng ADR: `createWebHashHistory()` cho chat-web (khớp `CONVERSATION_ROUTE` của bridge), `createWebHistory('/admin/')`, lazy
  `() => import()`, catch-all redirect.
