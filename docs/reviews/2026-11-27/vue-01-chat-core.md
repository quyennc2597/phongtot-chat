# Rà soát chuyển đổi Vue 3 — `libs/chat-core` (27/11/2026)

- Phạm vi: `frontend/libs/chat-core/src/**` (reactivity, di, chat-http, realtime, state, offline, upload) + phần pt-bridge mà chat-core dựa vào (`getToken`).
- Hợp đồng: `docs/adr/0026-chuyen-frontend-sang-vue.md`. So sánh với bản Angular ở commit `5280eb2` (`git diff HEAD -- frontend/libs/chat-core`).
- Chế độ: CHỈ ĐỌC (không sửa code). Đã chạy: `npx vitest run` → 7 file / 72 test đạt (chat-core 61); `npm run typecheck` (vue-tsc) → 0 lỗi.
- Kiểm chứng thực nghiệm bằng script probe chạy trên đúng `node_modules` của repo (Vue 3.5.46), xem mục "Bằng chứng thực nghiệm".

## Điểm: 7/10

## Tóm tắt

Bản chuyển đổi bám sát bản Angular: store, hub, session gần như chỉ đổi `firstValueFrom` → `await` và `Subject` → `on(listener)`; luồng 401 → làm mới → thử lại 1 lần
được giữ nguyên ngữ nghĩa và có test. `signal/computed/untracked` đúng ở các tình huống thường gặp: set cùng giá trị không trigger, `equal` tuỳ biến hoạt động,
`untracked` lồng nhau và ném lỗi không làm hỏng tracking, computed đọc trong `untracked` vẫn tươi. ChatHubService đăng ký handler đúng một lần cho mỗi
`HubConnection` (đối tượng kết nối được dùng lại khi reconnect / retry) nên không bị đăng ký trùng sau reconnect. Token không vào localStorage/sessionStorage;
token chỉ nằm trên URL ở `access_token` của Hub, đúng như AGENTS.md cho phép.

Rủi ro chính nằm ở **ngữ nghĩa shim khác Angular** (effect bị gắn vào effect scope của component đang setup; `update()` bị theo dõi), mấy **lỗi kế thừa từ bản
Angular** chưa được sửa (hàng đợi offline dùng chung giữa các tài khoản, URL ký không bao giờ làm mới, race `loadMore`), và **test chưa bao phủ** các phần mới viết
tay (`reactivity.ts`, `di.ts`, XHR upload, hub, session, offline queue).

| Mức | Số lượng |
|---|---|
| Nghiêm trọng | 0 |
| Cao | 1 |
| Trung bình | 6 |
| Thấp | 9 |

## Bảng phát hiện

| # | Mức | Vị trí | Vấn đề | Nguồn gốc |
|---|---|---|---|---|
| 1 | Cao | `offline/offline-queue.ts:25`, `state/message.store.ts:231-258`, `realtime/chat-session.service.ts:193-194` | Hàng đợi offline IndexedDB `pt-chat-outbox` dùng chung mọi tài khoản, không xoá khi đăng xuất → tin của người trước bị gửi lại bằng token người sau, nội dung nằm trên đĩa | Kế thừa |
| 2 | Trung bình | `reactivity.ts:68-74` | `effect()` (watchEffect) tự gắn vào effect scope đang hoạt động → singleton tạo lười trong `<script setup>` sẽ bị dừng effect khi component đó unmount | Mới (Vue) |
| 3 | Trung bình | `reactivity.ts:29,38` | `update()` (và `set()` khi có `equal`) đọc `ref.value` có theo dõi → effect/computed gọi `update` sẽ phụ thuộc chính signal đó; Angular không như vậy | Mới (Vue) |
| 4 | Trung bình | `state/message.store.ts:100-101,159-171` | Cache URL ký (hạn 15 phút) không bao giờ hết hạn/làm mới → ảnh/video hỏng khi để màn chat mở > 15 phút | Kế thừa |
| 5 | Trung bình | `state/conversation.store.ts:127-138` | `loadMore` không có `requestSeq`; đổi bộ lọc khi `loadMore` đang chạy → `nextCursor` của bộ lọc cũ ghi đè, `loading` bị tắt sớm | Kế thừa |
| 6 | Trung bình | `api/chat-http.ts:160-177`; `libs/pt-bridge/src/pt.ts:258-273` | Nhiều request 401 đồng thời: chỉ được gộp khi còn `pendingToken`; request 401 về sau khi refresh xong lại `forceRefresh` thêm lần nữa, `markExpired` gọi N lần | Kế thừa (một phần) |
| 7 | Trung bình | `vitest.config.ts` (coverage.include), thiếu spec | Không có test cho `reactivity.ts`, `di.ts`, `ChatHubService`, `ChatSession`, `OfflineQueue`, `UploadService`, upload XHR/abort, 401 đồng thời; coverage chỉ đo format/state/view | Mới |
| 8 | Thấp | `api/chat-http.ts:192` | Upload XHR: `signal` đã abort trước khi gọi → không bao giờ huỷ (sự kiện `abort` không bắn lại) | Mới |
| 9 | Thấp | `api/chat-http.ts:212-217` | `isChatApiRequest` so khớp tiền tố không có ranh giới: `https://chat.phongtot.com.evil.tld/...` vẫn được gắn Bearer | Kế thừa |
| 10 | Thấp | `auth/auth-token.provider.ts:22-26` | `getToken()` luôn đặt `expired=false` → cờ "phiên hết hạn" bị xoá ngay ở request kế tiếp dù token vẫn hỏng | Kế thừa |
| 11 | Thấp | `state/message.store.ts:417-423`, `:93` | `URL.createObjectURL` cho ảnh xem trước không bao giờ `revokeObjectURL`; `pendingFiles` giữ `File` của tin lỗi mãi mãi | Kế thừa |
| 12 | Thấp | `upload/upload.service.ts:63,80` | tus lấy token một lần; upload video dài/tạm dừng lâu → 401 khi token hết hạn, tus không thử lại 401 | Kế thừa |
| 13 | Thấp | `realtime/chat-hub.service.ts:245-249` | `retryAttempt` không reset sau `onreconnected` → lần đứt kết nối sau bắt đầu ở mức chờ dài | Kế thừa |
| 14 | Thấp | `reactivity.ts:68-74` | Khác Angular: lần chạy đầu của effect bị hoãn (microtask, flush 'post'); effect tự ghi signal mình đọc không chạy lại; lỗi trong effect ở dev bị ném ra khỏi vòng flush | Mới (Vue) |
| 15 | Thấp | `di.ts:55-63` | `resetInjector()` không huỷ instance cũ (listener pt-bridge, effect, kết nối hub); `provide()` sau khi token đã bị tiêu thụ thì nơi tiêu thụ vẫn giữ giá trị cũ, không cảnh báo | Mới |
| 16 | Thấp | `reactivity.ts:1`, `frontend/package.json` (`@vue/reactivity` khai riêng) | `untracked` dựa vào `pauseTracking` của gói `@vue/reactivity` khai báo riêng; nếu lệch phiên bản → hai instance → `untracked` âm thầm không còn tác dụng | Mới |

## Chi tiết

### 1. [Cao] Hàng đợi offline dùng chung giữa các tài khoản, không xoá khi đăng xuất
- Bằng chứng: `offline-queue.ts:25` mở DB cố định `new Dexie('pt-chat-outbox')`, không có khoá theo user/app; class không có `clear()`. Không có chỗ nào trong
  `libs/` hay `apps/` xoá DB khi `logoutWebSession`/`clearWebSession`/`forceLogout`. Khi hub nối (`chat-session.service.ts:193-194`) → `flushOutbox()`
  (`message.store.ts:237-253`) đọc toàn bộ hàng đợi, `insertLocal` rồi `trySend` bằng token hiện tại.
- Kịch bản: thiết bị dùng chung / WebView native: tài khoản A gửi tin lúc mất mạng (tin nằm trong IndexedDB) → A đăng xuất → B đăng nhập trên cùng trình duyệt/WebView
  → hub nối → tin của A được gửi bằng danh tính B. Nếu B cũng là thành viên hội thoại đó (vd. một người có cả vai môi giới và chủ nhà) thì tin được lưu dưới tên B;
  nếu không thì bị từ chối nhưng nội dung tin của A vẫn nằm ở dạng rõ trên đĩa và được nạp vào bộ nhớ phiên của B.
- Sửa: đặt tên DB theo `userId + appKey` (lấy từ `/api/auth/session` hoặc claim `sub` của token), hoặc lưu `ownerUserId` trong từng item và lọc khi flush; thêm
  `OfflineQueue.clear()` và gọi khi đăng xuất / `forceLogout` khác `token_expired`.

### 2. [Trung bình] `effect()` gắn vào effect scope của component đang setup
- Bằng chứng: `reactivity.ts:69` gọi `watchEffect`, trong Vue 3.5 `ReactiveEffect` tự đẩy vào `activeEffectScope.effects`
  (`node_modules/@vue/reactivity/dist/reactivity.esm-bundler.js:225-231`); ngoài ra `:70-72` còn `onScopeDispose(stop)`. Chú thích `:63-66` nói
  "gọi trong store singleton → sống cùng app" — chỉ đúng nếu singleton được tạo NGOÀI mọi scope.
- Kịch bản: `di.inject()` tạo singleton lười ở lần gọi đầu. Nếu lần đầu xảy ra trong `<script setup>` (vd. thêm một store mới có `effect` trong constructor rồi chỉ
  inject trong một trang), effect của singleton bị dừng khi trang đó unmount; mọi nơi khác vẫn giữ instance nhưng effect đã chết. Probe mục 2: effect tạo
  trong `effectScope().run()` không chạy nữa sau `scope.stop()`.
- Hiện trạng: chỉ `ChatSession` dùng `effect` và nó được tạo ở `apps/chat-web/src/app/setup.ts:33` / `apps/admin/src/main.ts:38` ngoài component → chưa lỗi,
  nhưng là bẫy cho người viết store tiếp theo.
- Sửa: trong `di.inject` tạo instance bên trong một `effectScope(true)` (detached) dùng chung cho container (và `resetInjector` gọi `scope.stop()`), hoặc trong
  `effect()` thêm tuỳ chọn `{ detached: true }` chạy `effectScope(true).run(...)`. Cập nhật chú thích.

### 3. [Trung bình] `update()` bị theo dõi
- Bằng chứng: `reactivity.ts:38` `read.update = (fn) => write(fn(ref.value))` và `:29` `equal(ref.value, next)` đọc `ref.value` trong effect đang chạy → được track.
  Angular `signal.update` không đăng ký phụ thuộc. Probe 2 (`probe2.mjs`): effect gọi `log.update(...)`; sau đó `log.set([])` từ bên ngoài làm effect chạy lại (runs 1 → 2).
- Kịch bản: effect/`computed`/watchEffect nào gọi phương thức store có `update` (vd. `messageStore.setReadStates`, `conversationsStore.upsert` → `mergeAll` →
  `items.update`) sẽ chạy lại mỗi khi signal đó đổi → vòng gọi API/ghi lặp. Hiện các component dùng `watch(source, cb)` (cb không bị track) nên chưa lộ.
- Sửa: đọc giá trị hiện tại không theo dõi: `const cur = untracked(() => ref.value)` (hoặc `toRaw(ref).value`… với shallowRef dùng `pauseTracking`) trong
  `update` và nhánh `equal`. Thêm test.

### 4. [Trung bình] URL ký không bao giờ làm mới
- Bằng chứng: `message.store.ts:100-101` ghi rõ "hạn 15 phút"; `ensureSignedUrls` (`:159-171`) chỉ ký key chưa có (`!have[k]`); không lưu thời điểm ký,
  không xoá. `PtChatThread.vue:356` cũng chỉ ký khi chưa có.
- Kịch bản: mở hội thoại có ảnh, để tab mở 20 phút → cuộn lại / mở trình xem ảnh → URL hết hạn → 403, ảnh vỡ cho tới khi tải lại trang.
- Sửa: lưu `{ url, expiresAt }` (server trả hạn hoặc tính `now + 14 phút`), coi là thiếu khi sắp hết hạn; hoặc ký lại khi `<img @error>`.
  Thêm gộp request đang bay theo key để tránh ký trùng.

### 5. [Trung bình] Race `loadMore` với `load`
- Bằng chứng: `conversation.store.ts:127-138` không tăng/so `requestSeq`; `finally` luôn `loading.set(false)`.
- Kịch bản: cuộn cuối danh sách (`loadMore` đang chạy, `loading=true`) → bấm chip "Chưa đọc" → `load()` chạy song song (`setFilter` không kiểm tra loading).
  `load` xong trước, đặt `nextCursor` đúng; rồi `loadMore` cũ xong → `nextCursor` bị ghi bằng cursor của bộ lọc "Tất cả" → lần cuộn tiếp theo gửi cursor sai bộ lọc
  (bỏ sót/trùng); `loading` có thể tắt khi `load` vẫn đang chạy.
- Sửa: chụp `seq = this.requestSeq` ở đầu `loadMore`, bỏ kết quả nếu `seq !== this.requestSeq`, chỉ tắt `loading` khi seq khớp.

### 6. [Trung bình] Nhiều request 401 đồng thời
- Bằng chứng: `chat-http.ts:168-175`: mỗi request tự `getToken(true)`. WebView: `pt.ts:264-273` gộp bằng `pendingToken` chỉ trong lúc đang chờ; web:
  `webTokenProvider` bỏ qua `forceRefresh` (`pt.ts:259-261`, `bridge.facade.ts:58`).
- Kịch bản: mở hội thoại bắn 4-5 request cùng lúc với token vừa hết hạn; request thứ nhất 401 → xin token → `auth:token` về → `pendingToken=null`;
  request thứ hai 401 về muộn hơn vài ms → lại `forceRefresh` → gửi `auth:expired` lần nữa cho native (native có thể hiểu là bắt đăng nhập lại / cấp token liên tục).
  Nếu token mới cũng hỏng: `markExpired()` và `auth:expired` gửi N lần.
- Sửa: trong `ChatHttp` giữ `refreshPromise` dùng chung và ghi nhớ token đã dùng cho request: nếu token hiện tại khác token request đã dùng thì thử lại bằng token
  hiện tại, không `forceRefresh`; chỉ gọi `markExpired` một lần cho mỗi thế hệ token. Thêm test 2 request 401 song song.

### 7. [Trung bình] Test chưa bao phủ phần rủi ro
- Có: `chat-http.spec.ts` (header, 204, 401 retry, 401×2, ProblemDetails, lỗi mạng, buildUrl), `stores.spec.ts`, `template-room.spec.ts`, `view-mappers.spec.ts`.
- Thiếu: `reactivity.ts` (equal, untracked lồng, effect trong scope, update không track), `di.ts` (vòng phụ thuộc, factory, reset), `ChatHubService`
  (on/huỷ, reconnect không đăng ký trùng, forceLogout, retry), `ChatSession` (handle sự kiện, effect badge/foreground), `OfflineQueue` (fallback bộ nhớ),
  `UploadService` + `ChatHttp.upload` (progress, abort, 401 retry trên XHR), 401 đồng thời, abort của `request`.
- `vitest.config.ts` coverage chỉ `format/state/view` → ngưỡng 80% không phản ánh `api/realtime/offline/upload/reactivity/di`.
- Sửa: thêm spec cho các mục trên (`fake-indexeddb`, mock `XMLHttpRequest`, mock `HubConnectionBuilder`), mở rộng `coverage.include` ra toàn `libs/chat-core/src`.

### 8. [Thấp] Upload không huỷ được khi signal đã abort sẵn
- Bằng chứng: `chat-http.ts:192` chỉ `addEventListener('abort')`; nếu `signal.aborted === true` lúc gọi thì XHR vẫn gửi. Abort với `reason` tuỳ biến ở `request`
  (`:130`) bị bọc thành `HttpError(0)` (trông như lỗi mạng).
- Hiện `ChatApiService.uploadFile` chưa truyền `signal` → tiềm ẩn.
- Sửa: `if (opts.signal?.aborted) { reject(new DOMException(..., 'AbortError')); return; }` trước `xhr.send`; ở `request` kiểm tra `opts.signal?.aborted` thay vì chỉ `err.name`.

### 9. [Thấp] So khớp `apiBaseUrl` không có ranh giới
- Bằng chứng: `chat-http.ts:213` `url.startsWith(config.apiBaseUrl)`; `buildUrl` (`:143`) giữ nguyên URL tuyệt đối.
- Kịch bản: `apiBaseUrl = 'https://chat.phongtot.com'`, một chỗ gọi `http.get(urlTừServer)` với `https://chat.phongtot.com.attacker.tld/x` → bị gắn Bearer.
  Hiện mọi đường gọi đi qua `base = '/api'` nên khó khai thác.
- Sửa: so `new URL(url, location.origin).origin === new URL(apiBaseUrl).origin` và path bắt đầu bằng `/api/`.

### 10. [Thấp] Cờ `expired` bị xoá ngay
- `auth-token.provider.ts:24` đặt `expired=false` mỗi lần lấy token (kể cả token cũ đang hỏng). Banner "Phiên đăng nhập hết hạn" nhấp nháy/biến mất ở request kế tiếp.
- Sửa: chỉ xoá cờ khi token nhận được khác token lúc `markExpired`, hoặc khi có response 2xx.

### 11. [Thấp] Rò rỉ blob URL / File
- `message.store.ts:419` tạo blob URL cho mỗi ảnh/video gửi đi, không revoke khi tin đã có URL ký hoặc khi rời hội thoại; `pendingFiles` (`:93`) giữ `File` của tin
  lỗi vĩnh viễn. Gửi nhiều ảnh lớn trong một phiên dài → tốn bộ nhớ.
- Sửa: revoke khi `mergeDtos` ghép tin server có URL ký (hoặc khi xoá tin), dọn `pendingFiles` khi người dùng bỏ tin lỗi.

### 12. [Thấp] tus dùng token chụp một lần
- `upload.service.ts:63` lấy token trước, `:80` gắn cố định vào `headers`. Upload 100 MB qua mạng yếu, tạm dừng/tiếp tục → token hết hạn → 401 → `onError`.
- Sửa: dùng `onBeforeRequest: async (req) => req.setHeader('Authorization', \`Bearer ${await auth.getToken()}\`)`.

### 13. [Thấp] `retryAttempt` không reset sau tự reconnect thành công
- `chat-hub.service.ts:107` chỉ reset trong `connect()`; `onreconnected` (`:245-249`) không reset → nếu trước đó đã có vài lần retry thủ công, lần mất kết nối
  sau (sau khi auto-reconnect hết lượt) chờ ngay 10-30 giây.
- Sửa: `this.retryAttempt = 0` trong `onreconnected`.

### 14. [Thấp] Khác biệt ngữ nghĩa effect so với Angular (cần ghi vào ADR/chú thích)
- Probe mục 1: lần chạy đầu của `effect` bị hoãn sang microtask (cả khi không có component) — giống Angular về ý nghĩa nhưng test phải `await nextTick()`.
- Probe mục 6: effect ghi signal mà chính nó đọc → Vue bỏ qua tự kích hoạt (chạy 1 lần, giá trị 1), Angular sẽ chạy lại.
- Probe mục 7: lỗi trong effect ở dev/test bị ném ra khỏi `flushPostFlushCbs` (reject `nextTick`) → có thể làm bỏ qua các post-callback khác trong cùng lượt.
- Sửa: bọc `fn` trong try/catch + `console.error` trong `effect()`; ghi rõ các khác biệt trong chú thích `reactivity.ts`.

### 15. [Thấp] `di.ts`: reset không huỷ, provide muộn không cảnh báo
- `resetInjector` (`di.ts:60-63`) chỉ `clear()` map: `BridgeFacade` (listener `onNativeMessage`), effect của `ChatSession`, `HubConnection` của bản cũ vẫn sống → rò
  giữa các test nếu sau này test các lớp này. `provide` (`:55-57`) ghi đè token đã được lớp khác giữ tham chiếu → nơi đó dùng giá trị cũ mà không báo.
- Vòng phụ thuộc được phát hiện đúng (`:32-34`), `creating` được dọn trong `finally`.
- Sửa: hỗ trợ `dispose?()` trên instance và gọi trong `resetInjector`; cảnh báo dev khi `provide` một token đã được `inject`.

### 16. [Thấp] Phụ thuộc hai gói reactivity
- `reactivity.ts:1` import `pauseTracking/resetTracking` từ `@vue/reactivity` (khai riêng `^3.5.46` trong `frontend/package.json`), phần còn lại từ `vue`.
  Hiện chỉ có một bản 3.5.46 trong `node_modules` → đúng. Probe bản đầu (cố ý nạp `reactivity.esm-bundler.js` cạnh `vue` bản CJS) cho thấy hai instance làm
  `untracked` mất tác dụng mà không báo lỗi.
- Sửa: ghim cùng phiên bản (`overrides` hoặc `"@vue/reactivity": "3.5.46"` cùng `vue`), thêm test `untracked` để CI bắt lệch.

## Đã kiểm tra, không có vấn đề
- `signal` không `equal`: `shallowRef` dùng `Object.is` → set cùng giá trị không trigger (probe 1). `equal` tuỳ biến: cùng id không trigger, khác id trigger (probe 5);
  `triggerRef` thừa khi giá trị đã khác chỉ làm trigger 2 lần trong cùng lượt, không gây chạy thừa effect.
- `untracked` lồng nhau và ném lỗi: stack `trackStack` khôi phục đúng (probe 3); computed đọc trong `untracked` vẫn tính lại đúng (probe 4).
- `computed` của Vue 3.5 không gắn vào effect scope → không bị dừng theo component.
- `ChatHubService.on` trả hàm huỷ đúng; `emit` sao chép danh sách và cô lập lỗi từng listener. Handler `conn.on(...)` đăng ký một lần trong `build()`, kết nối
  được tái sử dụng khi auto-reconnect / `scheduleRetry` / `reconnectWithFreshToken` → không trùng. `ChatSession` đăng ký hub một lần, sống cùng app.
- 204 / thân rỗng → `undefined`; FormData không bị đặt Content-Type tay; `X-App-Type` + `Authorization` chỉ gắn cho API chat.
- Token: không ghi localStorage/sessionStorage, không đọc từ URL; `access_token` trên query Hub là ngoại lệ đã chốt trong AGENTS.md (server lọc log query).
- Các Promise bắn-và-quên trong store/session đều có `catch` nội bộ (`syncMissed`, `refreshConversation`, `markRead`, `ensureSignedUrls`, `flushOutbox` → `trySend`);
  các chỗ gọi từ UI (`loadMore`, `loadOlder`, `load`) đều `.catch(() => undefined)`.
- Đổi hội thoại nhanh: state tin nhắn, readStates, canSend đều khoá theo `conversationId` → kết quả về muộn không ghi nhầm hội thoại; `ConversationStore.load` có `requestSeq`.
- Gửi trùng do `flushOutbox` và `dispatch` chạy song song được server chặn bằng unique index `(ConversationId, ClientMsgId)`.

## Bằng chứng thực nghiệm
Script (chép logic `reactivity.ts`, chạy với `vue/index.mjs` + `@vue/reactivity/index.js` của repo, Node 22):
```
1. runs right after effect(): 0 | after nextTick: 1 | 2 lần set → 1 lần chạy | set cùng giá trị: không chạy
2. effect tạo trong effectScope: sau scope.stop() không chạy nữa
3. untracked lồng: y/z không trigger, x vẫn trigger; tracking bình thường sau khi untracked ném lỗi
4. computed trong untracked: không trigger, giá trị đọc trực tiếp vẫn mới (6)
5. equal: cùng id không trigger, khác id trigger
6. effect tự ghi signal mình đọc: chạy 1 lần, giá trị 1 (Angular: chạy lại tới 3)
7. lỗi trong effect: "[Vue warn] Unhandled error..." và nextTick bị reject
probe2: effect gọi log.update(); log.set([]) bên ngoài → effect chạy lại (1 → 2)
```
