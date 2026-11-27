# Rà soát frontend — 26/11/2026

Phạm vi: `frontend/` (apps/chat-web, apps/admin, libs/chat-core, chat-ui, chat-feature, design-tokens, pt-bridge, api-client).
Chỉ đọc, không sửa code. Tiêu chí chính của người dùng: **"các component tái sử dụng thì phải dùng chung, đặc biệt là phần chat"**.

## Điểm

| Hạng mục | Điểm /10 | Nhận xét ngắn |
|---|---|---|
| Tái sử dụng | **6** | Khung chat đã gộp (`pt-chat-thread`, ADR-0021), `pt-conversation-item`, `pt-avatar`, `pt-composer`, `pt-media-viewer` dùng chung tốt. Nhưng **cột danh sách hội thoại** (tìm kiếm + chip lọc + danh sách ảo + trạng thái rỗng + placeholder) bị viết lại 3 lần, **header hội thoại** 2 lần, **hộp thoại / ngăn trượt / toast** 3–4 lần, logic "phòng của hội thoại", "tải tệp", "đang nhập" lặp hoặc lệch giữa web và admin. |
| Code thừa | **7** | Ít code chết. Thừa: bản sao `view-models.ts` (+ file kiểm tra `view-model-compat.ts`), `@angular/forms` không dùng, `AdminApiService.lock/assign`, `ChatApiService.registerDevice/getUnreadCount`, input `RoomPanelComponent.tags`, `PtChatElementComponent.app`, icon `users`/`layers`, alias `@phongtot/api-client` trỏ file không tồn tại. |
| Cấu trúc | **6.5** | Ranh giới lib bằng ESLint rõ ràng, route lazy đúng, bundle trong budget. Nhưng `libs/chat-feature` **không có project trong `angular.json` → `ng lint` không quét**; rule chặn mã màu không áp cho chat-feature; `npm run lint` **đỏ 22 lỗi**; `npm test` **đỏ 2 test pt-bridge** trên Node 26; page gọi API trực tiếp (vi phạm AGENTS §4). |

## Kết quả chạy lệnh (26/11/2026, Node v26.13.1)

| Lệnh | Kết quả |
|---|---|
| `npm run lint` (`ng lint`) | **ĐỎ — 22 lỗi**: 21 × `@typescript-eslint/no-invalid-void-type` (`Observable<void>`, `output<void>()`), 1 × `no-dynamic-delete`. Chi tiết mục 4. `libs/chat-feature` không được lint (không có project). Chạy tay `npx eslint libs/chat-feature/src` → sạch. |
| `npm test` | chat-core: 3 file / 49 test **xanh**. pt-bridge: **2 test đỏ** `src/pt.spec.ts:125`, `:152` — `localStorage` undefined (Node ≥ 25 có `localStorage` toàn cục ghi đè jsdom). |
| `ng build chat-web` (prod, ra scratchpad) | Initial **561,8 kB** (budget cảnh báo 600 kB — đã dùng 94%), lazy: inbox 33 kB, conversation 34 kB, tus 61 kB. Cảnh báo CommonJS `url-parse` (từ tus-js-client). |
| `ng build admin` (prod) | Initial **577,4 kB** (budget 700 kB). Các trang lazy 6–28 kB. |
| ngc kiểm tra `conversation.page.ts` + `admin-conversation.page.ts` bằng `frontend/tsconfig.json` (TS 5.9 của dự án và TS 6.0.3 của extension) | **Không lỗi** — xem mục 3 (lỗi IDE). |

---

## 1. Bảng "Trùng lặp cần gộp vào lib"

| # | Vị trí A | Vị trí B (và C) | Đề xuất lib | Tên component / hàm đề xuất |
|---|---|---|---|---|
| D1 | **Cột danh sách hội thoại** `apps/chat-web/src/app/features/inbox/inbox.page.html:11-59` + `inbox.page.ts:55-79` (search debounce, `trackById`, `onScrolledIndex` +15, `cdk-virtual-scroll-viewport`) | `apps/admin/src/app/features/inbox/inbox.page.html:5-28` + `inbox.page.ts:53-75`; **C:** `apps/admin/src/app/features/monitor/monitor.page.ts:26-53, 126-146` (còn mượn `styleUrl: '../inbox/inbox.page.scss'` dòng 66) | `chat-ui` (presentational: `items`, `selectedId`, `variant`, `itemSize`, `chips`, `activeChip`, `keyword`, `loading`, `error`, `emptyText`; output `search` (đã debounce), `chipChange`, `select`, `nearEnd`, `retry`) | `pt-conversation-list` (bên trong dùng `pt-search-box`, `pt-filter-chips`, `pt-conversation-item`). Gộp luôn SCSS `inbox.page.scss:43-126` (web) và `inbox.page.scss:27-145` (admin). |
| D2 | Ô tìm kiếm + debounce 400ms: `chat-web inbox.page.html:11-23`, `inbox.page.ts:59-65` | `admin inbox.page.html:5-9`/`ts:61-65`; `monitor.page.ts:26-30,126-130`; `new-message.dialog.html:43-55`/`.ts:119-122` (300ms) | `chat-ui` | `pt-search-box` (input `placeholder`, `value`, `debounceMs`; output `search`). |
| D3 | Chip lọc `role="radiogroup"`: `chat-web inbox.page.html:25-40` | `admin inbox.page.html:10-16`; `monitor.page.ts:31-41` | `chat-ui` | `pt-filter-chips<T>` (input `options: {value,label,count?}[]`, `value`; output `valueChange`). |
| D4 | Trạng thái rỗng / lỗi / placeholder: `chat-web inbox.page.html:42-49, 64-69` | `admin inbox.page.html:17-19, 33-38`; `monitor.page.ts:42-44, 57-62`; `room-panel.component.ts:49,65` | `chat-ui` | `pt-empty-state` (icon, text, `actionLabel` → output `action`). Admin hiện **không hiển thị lỗi tải danh sách** (`store.error` không dùng) — dùng chung sẽ có luôn. |
| D5 | **Header hội thoại** (nút quay lại, avatar, tên, chấm online + presence, vùng nút): `chat-web conversation.page.html:2-68`, SCSS `conversation.page.scss:21-90` | `admin admin-conversation.page.html:2-53`, SCSS `admin-conversation.page.scss:22-82` | `chat-ui` | `pt-conversation-header` (input `title`, `initials`, `avatarUrl`, `role`, `roleLabel?`, `online`, `presence`, `showBack`, `admin`; output `back`; `<ng-content select="[actions]">` cho nút riêng từng màn). |
| D6 | Tính "người đối diện" `initials/role/presence/title`: `chat-web conversation.page.ts:79-86` | `admin-conversation.page.ts:75-83`; `new-message.dialog.ts:140-146` | `chat-core` (`view/view-mappers.ts`) | `toCounterpartView(cp, { admin })` → `{ name, initials, role, roleLabel, presence, online, avatarUrl, phone }`. |
| D7 | Tiêu đề cặp "A ↔ B": `admin-conversation.page.ts:85-88` | `monitor.page.ts:108-111` (ghi đè `name`, `preview` sau khi map) | `chat-core` | thêm tuỳ chọn `pair: true` cho `toConversationItemView` + hàm `pairTitle(conv)`. |
| D8 | **Phòng của hội thoại** (duyệt ngược tin RoomCard → `toMessageView` → fallback ngữ cảnh): `chat-web conversation.page.ts:152-172` | `admin-conversation.page.ts:126-139` (copy gần y hệt, khác điều kiện `roomId === contextId`) | `chat-core` | `roomOfConversation(messages, conv)` trong `view-mappers.ts`; phần lấy giá "live" (`conversation.page.ts:117-149`, gọi `ChatApiService` + `.subscribe` trong component) chuyển vào store: `ConversationStore.liveRoom(id)` (signal). Admin hiện **không** lấy giá live → hiển thị lệch với web. |
| D9 | **Tải tệp** qua bridge: `chat-web conversation.page.ts:271-283` (tính `kind` theo mime) | `admin-conversation.page.ts:234-244` (cứng `kind: 'document'`) | `chat-core` (`ChatSession`/`BridgeFacade`) hoặc xử lý mặc định trong `pt-chat-thread` | `BridgeFacade.downloadAttachment(attachmentId)`; `pt-chat-thread` tự xử lý `download` khi trang không bắt output. |
| D10 | Mở vị trí / chỉ đường Google Maps: `chat-web conversation.page.ts:285-302` | admin **không xử lý** `(openLocation)`/`(appointmentAction)` (`admin-conversation.page.html:67-87`) → bấm vị trí trong admin không có tác dụng | `chat-feature` (`ChatThreadComponent`) + helper `mapsUrl()` ở `chat-core/format` | Xử lý mặc định trong `pt-chat-thread`. |
| D11 | "Đang nhập" — tính `typingName` + timer 1s: `chat-web conversation.page.ts:62,110-114,199-201` | admin **không truyền** `typingName` → admin không thấy "đang nhập" | `chat-feature` | Đưa vào `ChatThreadComponent` (đọc `MessageStore.typingIn` + tick nội bộ), bỏ input `typingName`. |
| D12 | Dựng `rows` (`buildMessageRows` + `signedUrls` + `readStates`): `chat-web conversation.page.ts:101-108` | `admin-conversation.page.ts:90-104` | `chat-feature` | `pt-chat-thread` nhận `rowOptions` (showSenderNames/admin/monitor) và tự dựng rows; admin truyền thêm `hiddenFlagIds`. Trang không phải biết `signedUrls/readStates`. |
| D13 | Gửi thẻ phòng `sendRoomCard`: `chat-web conversation.page.ts:255-262` | `admin-conversation.page.ts:201-208` (logic khác nhau: web dùng `contextId`, admin dùng `room()`) | `chat-feature` | Xử lý mặc định trong `pt-chat-thread` (input `roomId`), thống nhất một quy tắc. |
| D14 | Toast "notice" + `flash()` 3,5s: `chat-web conversation.page.ts:350-355`, `conversation.page.scss:141-153` | `admin-conversation.page.ts:332-337`, `admin-conversation.page.scss:110-120` | `chat-ui` (`pt-toast`) + `chat-core` (`NoticeStore` signal) | `pt-toast` + `NoticeService.flash(text)`. |
| D15 | **Hộp thoại modal** (nền tối + `cdkTrapFocus` + Esc + `role=dialog`): `chat-web conversation.page.html:145-180` | `admin new-message.dialog.html:1-9` (+ `.scss` backdrop); `chat-ui media-viewer.component.ts` | `chat-ui` | `pt-dialog` (input `title`, `size`; output `closed`; `ng-content` thân + `[actions]`). Hộp xác nhận `admin-conversation.page.html:131-141` dùng `pt-confirm-dialog`. |
| D16 | **Ngăn trượt / cột thông tin**: `chat-web conversation.page.html:117-143` (drawer + backdrop + trap focus) | `admin-conversation.page.html:94-155` (side + backdrop + `toggleSide` focus, `.ts:183-192`) | `chat-ui` | `pt-side-panel` (input `open`, `mode: 'inline'|'drawer'`; output `closed`). |
| D17 | Khối phòng ở cột phải: `chat-web room-panel.component.ts` (cục bộ app) | `admin-conversation.page.html:145-154` ("Phòng liên quan") | `chat-ui` | Chuyển `RoomPanelComponent` sang `chat-ui` (`pt-room-panel`, có `variant="admin"`). |
| D18 | Badge số: `chat-ui conversation-item.component.ts:58-60` | `admin admin-shell.component.ts:57-61, 149-166` | `chat-ui` | `pt-badge` (input `count`, `tone: 'teal'|'red'`, `max=99`). |
| D19 | Định dạng số chấm nghìn: `apps/admin/src/app/core/format-count.ts:2-9` | `libs/chat-core/src/format/money.ts:12` (cùng regex) | `chat-core/format` | `formatNumber(n)`; `formatMoney` gọi lại nó; xoá `format-count.ts`. |
| D20 | Breakpoint: `chat-web core/layout.service.ts` dùng `ptBreakpoints` | admin viết cứng `1280/1024/768` ở `admin-shell.component.ts:182,226`, `admin-top-bar.component.ts:109,131`, `admin-conversation.page.scss:260,309,317`, `inbox.page.scss:104,113,133` | `design-tokens` (mixin SCSS `bp-up/bp-down`) + `LayoutService` chuyển vào `chat-core` (hoặc chat-feature) | Admin dùng chung `LayoutService`, SCSS dùng mixin. |
| D21 | `WORK_WEB = 'https://work.phongtot.com'`: `admin-conversation.page.ts:41` | `admin-shell.component.ts:15` | `apps/admin/src/app/core/` (hằng số) hoặc `ChatConfig` | `ADMIN_LINKS`. |
| D22 | `fetchDevToken`: `apps/chat-web/src/dev-session.ts:35` | `apps/admin/src/dev-session.ts:9` | `chat-core` (thư mục `dev/`, chỉ import động) | `fetchDevToken()` dùng chung. |
| D23 | View model: `libs/chat-core/src/view/view-models.ts` | `libs/chat-ui/src/models/view-models.ts` (bản sao 129 dòng, khác mỗi chú thích) + `apps/chat-web/src/app/core/view-model-compat.ts` để bắt lệch | **lib mới** `libs/chat-models` (type:model, chỉ `type`/`interface`, không Angular) | Xem mục 2.1. |

---

## 2. Code thừa / chết

1. **View model nhân đôi** — `libs/chat-core/src/view/view-models.ts` ≡ `libs/chat-ui/src/models/view-models.ts` (diff chỉ khác dòng 2 và 4).
   Phải giữ thêm `apps/chat-web/src/app/core/view-model-compat.ts` + `include` trong `apps/chat-web/tsconfig.app.json` để phát hiện lệch. **Đề xuất (Nên sửa):** tạo `libs/chat-models/src/index.ts` (alias `@phongtot/chat-models`, tag type:model — chỉ chứa type, không import gì), chat-core và chat-ui cùng import; ESLint cho phép `chat-ui → chat-models`, `chat-core → chat-models`, cấm `chat-models → *`. Sau đó xoá 1 bản sao và `view-model-compat.ts`.
2. **Dependency không dùng:** `@angular/forms` (`package.json:28`) — không file nào import. (Các dep khác đều có dùng: `dexie` → `offline-queue.ts`, `tus-js-client` → `upload.service.ts` import động, `@angular/elements` → `main.element.ts`, `jsdom` → test pt-bridge.)
3. **Method API không ai gọi:** `apps/admin/src/app/core/admin-api.service.ts:69` `lock`, `:73` `assign`; `libs/chat-core/src/api/chat-api.service.ts:72` `getUnreadCount`, `:108` `registerDevice` (giữ nếu là hợp đồng sắp dùng, nếu không thì xoá; khi có `api-client` sinh tự động thì bỏ cả hai file viết tay).
4. **Input/thuộc tính chết:** `apps/chat-web/src/app/features/conversation/room-panel.component.ts:225` input `tags` (không trang nào truyền); `apps/chat-web/src/app/element/pt-chat.element.ts:32` input `app` (chỉ đọc qua attribute trong `main.element.ts`).
5. **Icon không dùng:** `users`, `layers` trong `libs/chat-ui/src/icon/icons.ts`.
6. **Export nội bộ không cần public:** `pastedImages`, `MAX_PASTED_IMAGES` (`chat-ui/src/composer/composer.component.ts:24,45`), `fitWithin`, `IMAGE_*`/`THUMB_*` (`chat-core/src/upload/image-processing.ts`), `RECONNECT_DELAYS_MS` (`chat-hub.service.ts`), `APP_KEY_TO_TYPE` (`models/enums.ts`) — đi ra public API qua `export *`. Gợi ý: bỏ `export` hoặc đánh dấu nội bộ.
7. **Design tokens TS:** `ptColors/ptFonts/ptRadius/ptSize` (`libs/design-tokens/src/tokens.ts`) không nơi nào dùng (chỉ `ptBreakpoints`). Giữ nếu dự kiến dùng cho canvas/meta, nếu không thì bỏ để khỏi phải đồng bộ tay với `_tokens.scss`.
8. **`libs/api-client`** chỉ có `PLACEHOLDER.md`; alias `@phongtot/api-client` (`frontend/tsconfig.json:28`) trỏ tới `libs/api-client/src/index.ts` **không tồn tại**. Hoặc sinh client (`npm run gen:api`) và thay thân `ChatApiService`/`AdminApiService`, hoặc tạm bỏ alias.
9. **`dev-session` lọt vào bản prod** dưới dạng chunk lazy (`dev-session` 3,3 kB chat-web / 1 kB admin) — không chạy (guard `isDevMode()`), nhưng có thể loại hẳn bằng `fileReplacements` cấu hình production.

## 3. Cấu trúc & ranh giới

| Mức | Vị trí | Vấn đề | Đề xuất |
|---|---|---|---|
| **Chặn** | `frontend/angular.json` (chỉ có chat-web, admin, chat-core, chat-ui, design-tokens) | **`libs/chat-feature` không có project → `ng lint` không bao giờ quét**; lib quan trọng nhất (khung chat dùng chung) nằm ngoài cổng CI. | Thêm project `chat-feature` (`root: libs/chat-feature`, target `lint` với `libs/chat-feature/src/**/*.ts`). |
| Nên sửa | `frontend/eslint.config.js:56` (`files: ['apps/**/*.ts', 'libs/chat-ui/**/*.ts', 'libs/chat-core/**/*.ts']`) | Rule chặn mã màu hex/rgb trong style inline **không áp cho `libs/chat-feature`**. | Thêm `'libs/chat-feature/**/*.ts'`. |
| Nên sửa | `eslint.config.js:83-87` | chat-feature chỉ cấm `apps` + HttpClient; chưa cấm `@phongtot/pt-bridge`, `@phongtot/api-client` (phải đi qua chat-core). | Thêm vào `restrict`. |
| Nên sửa | `eslint.config.js:22` ignore `libs/pt-bridge/**` | pt-bridge không được lint ở đâu cả (không có project lint, không script riêng). | Thêm project lint hoặc script `eslint libs/pt-bridge`. |
| **Chặn** (AGENTS §4 "Không gọi API trong component", "mọi subscription tự huỷ") | `apps/chat-web/src/app/features/conversation/conversation.page.ts:57,131-148` | Page inject `ChatApiService` và `.subscribe()` không `takeUntilDestroyed`. | Chuyển vào `ConversationStore` (xem D8). |
| Nên sửa | `vitest.config.ts:23` `include` chỉ `chat-core`, `design-tokens` | Không có test nào cho `chat-feature` (logic gửi/trả lời/xem ảnh), `chat-ui`, app. | Thêm spec cho `ChatThreadComponent` (startReply, openImage, sendFiles tách ảnh/video/tệp) — logic thuần đã đủ để test bằng `Injector.create`. |
| Nên sửa | `libs/pt-bridge/src/pt.spec.ts:125,152` | Đỏ trên Node 26: `localStorage` toàn cục của Node ghi đè jsdom. | Trong `libs/pt-bridge/vitest.config.ts` thêm `poolOptions`/`execArgv: ['--no-webstorage']` (hoặc `NODE_OPTIONS=--no-webstorage` trong script `test`), hoặc dùng `window.localStorage` trong spec; ghim `engines.node` `>=22.12 <25` nếu muốn. |
| Gợi ý | `angular.json` chat-web budget initial 600 kB / thực tế 561,8 kB | Còn 38 kB trước khi cảnh báo. | Theo dõi; cân nhắc tải `@microsoft/signalr`/Dexie sau khi render danh sách. Thêm `allowedCommonJsDependencies: ["url-parse"]` để tắt cảnh báo. |
| Ổn | `app.routes.ts` hai app | Mọi page `loadComponent` lazy; admin `/monitor`, `/flags` dùng chung page. | — |
| Gợi ý | `AGENTS.md:72`, `docs/ARCHITECTURE.md` | Chưa nhắc `chat-feature` (type:feature) trong quy tắc ranh giới. | Cập nhật theo ADR-0021. |

## 4. Lint đỏ — chi tiết

`no-invalid-void-type` (21): `chat-web room-panel.component.ts:231`; `admin admin-api.service.ts:57,62,66,70,74`; `admin new-message.dialog.ts:57`; `chat-core chat-api.service.ts:69,95,101,105,109`; `chat-ui composer.component.ts:407,410,411,412`; `context-banner.component.ts:96`; `flagged-message.component.ts:89,90`; `media-viewer.component.ts:98`; `message-list.component.ts:241`.
→ `output<void>()` đổi thành `output()` (như `chat-thread.component.ts:126-128` đã làm); `Observable<void>` cho HTTP: hoặc cấu hình rule `{ allowInGenericTypeArguments: true }` (khuyên dùng — `Observable<void>`/`Promise<void>` là hợp lệ), hoặc `Observable<unknown>`.
`no-dynamic-delete` (1): `libs/chat-core/src/state/message.store.ts:272` → dùng destructuring `const { [key]: _, ...rest } = obj` hoặc `Map`.

## 5. Lỗi IDE: "Can't bind to 'showPlus' …" và "'imports' must be an array … could not be determined statically"

**Kết luận: cấu hình tsconfig KHÔNG sai; lỗi do Angular Language Service trong VS Code đang giữ trạng thái cũ (không phân giải được `@phongtot/chat-feature`).**

Bằng chứng:
- `ChatThreadComponent` có input `showPlus` (`libs/chat-feature/src/chat-thread/chat-thread.component.ts:115`), alias có ở `frontend/tsconfig.json:27`.
- Tệp `conversation.page.ts` nằm dưới `frontend/` → language service (giống tsserver) tìm `tsconfig.json` gần nhất đi ngược lên: `apps/chat-web/` chỉ có `tsconfig.app.json` (không được tsserver nhận) → dùng `frontend/tsconfig.json` (không có `include` → bao toàn bộ `frontend/**`, có `paths` đầy đủ). Không có `tsconfig.json` ở gốc repo nên không có project khác "giành" tệp.
- Chạy `ngc` với chính `frontend/tsconfig.json` trên `conversation.page.ts` và `admin-conversation.page.ts`: **0 lỗi**. Chạy `tsc` 6.0.3 (bản extension `angular.ng-template-22.2.0` mang theo) với `frontend/tsconfig.json`: `@phongtot/chat-feature` phân giải được, chỉ có 1 lỗi không liên quan (`vitest.config.ts` TS2591 thiếu `@types/node`).
- Tái hiện: bỏ alias `@phongtot/chat-feature` khỏi `paths` → TS2307 "Cannot find module '@phongtot/chat-feature'" → Angular báo đúng cặp lỗi người dùng thấy (NG1010 `'imports' must be an array…` vì phần tử `ChatThreadComponent` không xác định tĩnh được; kéo theo NG8001/NG8002 "Can't bind to …" cho thuộc tính của `pt-chat-thread`).
- `libs/chat-feature` và alias được thêm lúc 25/11 06:06 khi VS Code đang mở; ngserver/tsserver cache kết quả "không tìm thấy module" và trên Windows watcher phía server hay bỏ sót thay đổi `paths`/thư mục mới → lỗi còn mãi đến khi khởi động lại. `ng build` luôn tạo chương trình mới nên không bị.
- Không phải do thiếu tsconfig/ng-package riêng của lib: `chat-ui`, `chat-core` cũng không có và IDE vẫn nhận.

Yếu tố góp phần (môi trường):
- VS Code mở ở `d:\app\phongtot-chat` — gốc không có `node_modules`, `.vscode/settings.json` không có `typescript.tsdk` → extension 22.2.0 dùng **TypeScript 6.0.3 + Language Service 22.2 đóng gói sẵn**, khác TS 5.9 / Angular 20.3 của dự án.
- `frontend/tsconfig.json` vừa là base vừa là project IDE "bao hết" (kéo cả `vitest.config.ts`, spec) → IDE còn hiện lỗi giả `vitest.config.ts` (TS2591).

Cách sửa cụ thể:
1. Ngay: Command Palette → **"Angular: Restart Angular Language Server"** và **"TypeScript: Restart TS Server"** (hoặc "Developer: Reload Window").
2. Thêm vào `.vscode/settings.json`:
   ```jsonc
   "typescript.tsdk": "frontend/node_modules/typescript/lib",
   "angular.server.useClientSideFileWatcher": true,   // watcher của VS Code, bắt được paths/thư mục mới trên Windows
   "angular.log": "verbose"                            // khi cần xem LS dùng tsconfig nào
   ```
   và tuỳ chọn tạo `phongtot-chat.code-workspace` với 2 folder `.` và `frontend` (hoặc mở thẳng `frontend/`) để extension dò đúng `frontend/node_modules`.
3. Làm `frontend/tsconfig.json` sạch cho IDE: thêm `"include": ["apps/**/*.ts", "libs/**/*.ts"]`, `"exclude": ["node_modules", "dist", "libs/pt-bridge/**", "libs/**/*.spec.ts"]`; đưa `vitest.config.ts` sang `tsconfig.node.json` riêng (`types: ["node"]`, cần `@types/node`) hoặc thêm `@types/node` vào devDependencies.
4. Bổ sung project `chat-feature` vào `angular.json` (mục 3) để lint/IDE đối xử như các lib khác.

## 6. Kiểm tra nhanh Angular (đạt)

OnPush + standalone toàn bộ (ESLint bắt buộc); zoneless (`provideZonelessChangeDetection`); không `any`; không `eslint-disable`/`ts-ignore` ngoài spec pt-bridge (có lý do); không mã màu trong SCSS app; `chat-ui` chỉ inject `DestroyRef` (`composer.component.ts:432`) — chấp nhận được; `takeUntilDestroyed` dùng ở `chat-session.service.ts:34`. Ngoại lệ: `conversation.page.ts:131` (đã nêu), `upload.service.ts:133` (HTTP hoàn tất tự nhiên, chấp nhận).

## 7. Đề xuất theo ưu tiên

**P0 — Chặn**
1. Thêm project `chat-feature` vào `angular.json` + mở rộng rule màu/ranh giới ESLint cho chat-feature (mục 3).
2. Sửa 22 lỗi lint (mục 4) — `npm run lint` phải xanh.
3. Chuyển `getConversationRoom` + subscribe ra khỏi `conversation.page.ts` vào `ConversationStore` (D8) — vi phạm AGENTS §4.
4. Khắc phục IDE theo mục 5 (restart LS; `typescript.tsdk`, `useClientSideFileWatcher`).

**P1 — Nên sửa (tái sử dụng, đúng yêu cầu người dùng)**
5. `pt-conversation-list` (+ `pt-search-box`, `pt-filter-chips`, `pt-empty-state`) trong chat-ui; thay 3 chỗ D1–D4.
6. `pt-conversation-header` (chat-ui) + `toCounterpartView` (chat-core) — D5, D6, D7.
7. Mở rộng `pt-chat-thread`: tự tính "đang nhập", tự dựng rows từ `rowOptions`, mặc định xử lý tải tệp / vị trí / thẻ phòng — D9–D13. Sửa luôn 2 lỗi chức năng của admin: không thấy "đang nhập", bấm vị trí không phản hồi.
8. `roomOfConversation` (chat-core) + `liveRoom` trong store — D8; admin cùng hiển thị giá live.
9. `pt-dialog`, `pt-side-panel`, `pt-toast` + `NoticeService`, `pt-badge`, chuyển `RoomPanelComponent` sang chat-ui — D14–D18.
10. Lib `chat-models` thay 2 bản `view-models.ts` (mục 2.1).
11. Sửa 2 test pt-bridge trên Node 26; thêm test cho `ChatThreadComponent`.

**P2 — Gợi ý**
12. `formatNumber` vào chat-core (D19), mixin breakpoint + `LayoutService` dùng chung (D20), hằng `WORK_WEB` (D21), `fetchDevToken` (D22).
13. Dọn: `@angular/forms`, `lock/assign/registerDevice/getUnreadCount`, input `tags`/`app`, icon `users`/`layers`, export nội bộ, alias `api-client` hoặc sinh client thật.
14. Loại `dev-session` khỏi bản prod bằng `fileReplacements`; `allowedCommonJsDependencies: ["url-parse"]`; theo dõi budget chat-web (94%).
15. Cập nhật `AGENTS.md` §4 và `docs/ARCHITECTURE.md` với type:feature (`chat-feature`) và type:model (nếu tạo `chat-models`).

**Kết luận: YÊU CẦU SỬA** (lint đỏ, chat-feature ngoài lint, page gọi API trực tiếp, nhiều phần chat còn viết lặp giữa chat-web và admin).
