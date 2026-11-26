# Handoff — frontend-angular — 19/11/2026

> **Chưa chạy `npm install` / `ng build` / `ng lint` / `vitest` / `stylelint` vì máy không có node/npm.**
> Toàn bộ file viết tay, đã tự rà import/kiểu/cú pháp template, nhưng CHƯA được compiler xác nhận.
> Việc đầu tiên khi có node: `cd frontend && npm install && npm run lint && npm test && npm run build && npm run stylelint`.

## ADR-FE-001 — Workspace: Angular CLI multi-project (không Nx), Angular 20

- **Quyết định:** Angular CLI 20 (`@angular/*` ^20.3, builder `@angular/build:application`, zoneless, TypeScript ~5.9), một `angular.json` gồm 2 app (`chat-web`, `admin`) + 3 lib chỉ có target lint (`chat-core`, `chat-ui`, `design-tokens`). Lib dùng trực tiếp từ source qua path alias `@phongtot/*` (không build ng-packagr).
- **Lý do:** ít cấu hình hơn Nx (không chạy thử được nên ưu tiên bề mặt cấu hình nhỏ, API chắc chắn); Angular 20 có zoneless, `input()/output()`, `@let`, `afterRenderEffect` ổn định.
- **Ranh giới module** (thay `@nx/enforce-module-boundaries`): `no-restricted-imports` theo thư mục trong `eslint.config.js` — chat-ui (type:ui) không import chat-core/api-client/pt-bridge/HttpClient; chat-core (type:data) không import chat-ui/app; design-tokens không import gì; chat-web không import apps/admin.
- **Hệ quả:** CI (`ci.yml`) đã có nhánh không-Nx (`npm run lint`, `npm test`, `npm run build`). Muốn chuyển Nx sau: thêm `nx.json` + `project.json` có tag `type:*`/`scope:*`, giữ nguyên cấu trúc thư mục.
- Test: **Vitest** (không cần AOT) cho format/store/view-mapper của chat-core; store dựng bằng `Injector.create` + `@angular/compiler` (JIT) trong `vitest.setup.ts`. Ngưỡng coverage 80% áp cho `chat-core/src/{format,state,view}`.

## Đã làm

1. **Workspace** `frontend/`: `package.json` (start:chat-web, start:admin, build, lint, test, stylelint, `gen:api`), `angular.json` (baseHref `./` cho chat-web, cấu hình `element`), `tsconfig.json` strict + `noUncheckedIndexedAccess` + `noImplicitOverride` + strictTemplates + strictInjectionParameters, `eslint.config.js` (angular-eslint + typescript-eslint strict, prefer-on-push, prefer-standalone, no-explicit-any, no-console trừ warn/error, chặn mã màu trong template literal), `.prettierrc`, `.stylelintrc.json` (color-no-hex, cấm rgb/hsl/tên màu, trừ `libs/design-tokens/**`), `vitest.config.ts`, `nswag.json`, `proxy.conf.json` (/api, /files, /hubs → :5080).
   - `gen:api` = `node scripts/gen-api.mjs` → đọc **`OPENAPI_URL`** (mặc định `http://localhost:5080/swagger/v1/swagger.json`) và truyền `/variables:OpenApiUrl=` cho NSwag (theo yêu cầu Tech Lead/devops).
   - `npm test` chạy cả test chat-core và `libs/pt-bridge` (jsdom).
2. **libs/design-tokens**: `_tokens.scss` (mọi màu mục 7, typography, radius, spacing, kích thước, overlay), `_base.scss` (reset, font, focus ring, `.pt-btn`, `.pt-visually-hidden`), `tokens.ts`. Montserrat nạp bằng Google Fonts trong `index.html`.
3. **libs/api-client**: chỉ README + placeholder (sinh bằng `npm run gen:api`, KHÔNG sửa tay).
4. **libs/chat-core** (không UI):
   - `models/` khớp DTO backend (camelCase, enum số), `parsePayload` an toàn.
   - `api/chat-api.service.ts` (HttpClient, ghi chú thay NSwag), `auth/auth-token.provider.ts` (+ `authInterceptor`: Bearer + `X-App-Type`, 401 → xin token mới 1 lần → `auth:expired`), token chỉ trong bộ nhớ.
   - `bridge/bridge.facade.ts` bọc `@phongtot/pt-bridge` (getToken, chooseImage **có `conversationId`**, openRoom/openDeposit/call/back, downloadFile + tiến trình, `chat:open`, `app:foreground`, setUnreadBadge).
   - `realtime/chat-hub.service.ts` (`withAutomaticReconnect([0,2000,5000,10000,30000])`, `onreconnected` → `/sync` lặp khi hasMore, `accessTokenFactory` lấy token mới nhất, query `app` + header `X-App-Type`, typing throttle 3s, tự thử lại khi hết lượt reconnect), `realtime/chat-session.service.ts` (nối sự kiện → store, flush hàng đợi khi kết nối, badge unread, mở hội thoại/markRead).
   - `state/conversation.store.ts`, `state/message.store.ts` (signals; optimistic + ghép theo `clientMsgId`; "Đang gửi…" / "Gửi lỗi – Thử lại"; upload rồi gửi), `offline/offline-queue.ts` (Dexie, fallback bộ nhớ), `upload/` (resize 1600 q0.8, thumbnail 320, xoá EXIF bằng canvas, tiến trình, tus-js-client cho video), `format/` (3.500.000đ, 16:40, Hôm qua, T5, 28/10…), `view/` (mapper DTO → view model, gộp ảnh thành lưới, nhãn ngày, "Đã xem").
   - Test: `format/format.spec.ts`, `state/stores.spec.ts`, `view/view-mappers.spec.ts`.
5. **libs/chat-ui** (presentational, chỉ input/output, OnPush, không inject): `pt-icon` (SVG stroke 2), avatar, role-tag, conversation-item, message-bubble (lưới 2/3 cột, "+N" phủ 55%, tiến trình upload, trạng thái, Đã xem), message-list, composer (3 biến thể), room-card, appointment-card, deposit-card, date-chip, typing-indicator, flagged-message, context-banner. View model là bản sao cấu trúc của `chat-core/view/view-models.ts` (2 lib không được import nhau).
6. **apps/chat-web**: HashLocationStrategy, route `#/` và **`#/c/{conversationId}`** (khớp CONVERSATION_ROUTE của pt-bridge); `?app=customer|broker|host`, `?embed=1`/WebView/`html.pt-embed` → ẩn tab bar; web ≥1024 header 64px + 3 cột (360 | chat | 320, cột phải thành drawer khi <1280); mobile: hội thoại đè toàn màn (giữ vị trí cuộn danh sách); virtual scroll (`cdk-virtual-scroll-viewport`); menu "…" có **Báo cáo** (chọn lý do) và **Chặn người này**; xem ảnh/video toàn màn hình trên web; tải file qua bridge. Angular Elements `<pt-chat app="customer">`: entry `src/main.element.ts`, build `npm run build:element`.
7. **apps/admin**: sidebar navy, routes `/inbox`, `/monitor`, `/flags`, `/broadcasts`, `/templates`; hộp thư theo AdminChat.png (segmented tab, chip vai trò navy, chat với tư cách Phòng Tốt Hỗ trợ, mẫu tin, cột phải: hồ sơ, nhắn riêng người liên quan, thao tác, phòng liên quan); modal **Nhắn tin mới** (radiogroup 3 thẻ có phím mũi tên, chọn đúng 1 người, gắn phòng, mẫu tin theo loại, footer) → `POST /api/admin/conversations`; giám sát chỉ đọc + tin gắn cờ (**Ẩn tin nhắn / Bỏ qua**) + "Xuất lịch sử".

## File thay đổi (đều mới, trong `frontend/`, KHÔNG đụng `libs/pt-bridge/**`)
- Gốc: `package.json`, `angular.json`, `tsconfig.json`, `tsconfig.spec.json`, `eslint.config.js`, `.prettierrc`, `.prettierignore`, `.stylelintrc.json`, `.gitignore`, `vitest.config.ts`, `vitest.setup.ts`, `nswag.json`, `proxy.conf.json`, `scripts/gen-api.mjs`
- `libs/design-tokens/src/{_tokens.scss,_base.scss,tokens.ts,index.ts}`, `libs/api-client/{README.md,src/PLACEHOLDER.md}`
- `libs/chat-core/src/**` (models, format, config, auth, api, bridge, realtime, state, offline, upload, view, util, provide-chat-core.ts, index.ts + 3 spec)
- `libs/chat-ui/src/**` (15 component + models/view-models.ts + icons.ts + index.ts)
- `apps/chat-web/**`, `apps/admin/**`

## Lệnh đã chạy & kết quả
- Không chạy được lệnh node nào (máy không có node/npm). Chỉ kiểm tra bằng mắt + grep (không `any`, không `!` non-null ngoài spec, không mã hex trong component — chỉ `<meta theme-color>` trong index.html).

## Việc còn lại
- Chạy `npm install` để sinh `package-lock.json` (CI cần), rồi lint/test/build/stylelint và sửa lỗi compiler nếu có.
- `npm run gen:api` khi backend có OpenAPI → thay thân `ChatApiService`/`AdminApiService` bằng client NSwag (giữ chữ ký).
- Chụp Playwright so với 6 mockup (chưa làm được).
- Lịch hẹn (Đổi giờ / Đề xuất giờ khác / Xác nhận) và "Chuyển cho nhân viên khác" mới hiện thông báo — chưa có API.
- Avatar người dùng hiện tại ở header web là icon chung (chưa có API "me").
- Tương phản chữ trắng trên `--pt-teal` (nút Gửi/Đặt cọc) ~2.1:1 — mockup yêu cầu, KHÔNG đạt WCAG AA → cần designer quyết.

## Cần ai làm gì
- **backend-dotnet** (client đang gọi theo giả định, cần xác nhận/hiện thực):
  - `GET /api/conversations` tham số tìm kiếm tên `q`; `POST /api/files/sign {keys}` → `{ [key]: url }` (SignFileUrlsHandler); multipart `POST /api/files` theo THỨ TỰ: `conversationId, width?, height?, durationSec?, thumbnail?, file` (file CUỐI — đã sửa ở vòng 1).
  - tus `/api/files/tus`: metadata `conversationId, filename, filetype, width, height, durationSec`; response cuối trả header `X-Attachment-Id`, `X-Attachment-Key`, `X-Thumb-Key` (nhớ `Access-Control-Expose-Headers`).
  - Payload sự kiện Hub: `read {conversationId, participantId, lastMessageId}`, `typing {conversationId, participantId, displayName}`, `presence {participantId, isOnline}`, `message`/`messageUpdated` = MessageDto, `conversationUpdated` = ConversationListItemDto.
  - Admin: `POST /api/admin/conversations {targetParticipantId?, targetUserId, targetAppType, contextType, contextId?, firstMessage, clientMsgId}` → ConversationListItemDto; `GET /api/admin/monitor/counts` → MonitorCountsDto; `POST /api/admin/messages/{id}/dismiss-flag`; `GET /api/admin/participants/rooms?userId=&appType=` → `[{roomId,title}]`; `POST /api/admin/messages/{id}/hide {reason}`; `POST /api/admin/participants/{id}/restrict {reason}`; `POST /api/admin/broadcasts {title, body, targetAppType, scheduledAt}`.
  - `nav:call` cần số điện thoại thật — hiện client chỉ có `phoneMasked`.
- **Tech Lead / đội web Phòng Tốt**: cách lấy token trên web — chat-web gọi `window.PhongTotSession.getToken()` (trang host cung cấp) hoặc endpoint cookie `webSessionTokenUrl` (đang `null`). Cần chốt.
- **mobile-integration**: đã dùng `pt.chooseImage({conversationId})`, `pt.getToken()` (tự gửi `auth:expired` để xin `auth:token`), route `#/c/{id}`, ẩn tab bar khi `?embed=1` hoặc `html.pt-embed`. Hub dùng query `app=customer|broker|host|admin` (server chấp nhận cả PFR/PFP/PFH/PFW theo briefing).
- **qa-test-engineer / ui-fidelity-reviewer**: sau khi build được, chụp 390×844 (`#/`, `#/c/<id>`, `?app=host`) và 1440 (web, admin `/inbox`, modal Nhắn tin mới) để so mockup.


---

## Vòng sửa 1 (19/11/2026) — theo `docs/reviews/code-20261119.md`, `docs/reviews/ui-20261119.md`, quyết định Tech Lead #20, #21, #25

> Vẫn **chưa chạy npm install/build/lint/test** (máy không có node). Đã rà lại từng file sửa như trình biên dịch.

| Mục | Đã sửa | File |
|---|---|---|
| C-01 / #20 | Giữ enum **số** (`models/enums.ts` không đổi) — backend bỏ `JsonStringEnumConverter`. | — |
| C-03 | `conversationUpdated` = `{conversationId}` → `ChatSession.scheduleRefresh` (khử dội 300ms) gọi `GET /api/conversations/{id}` rồi `upsert(detail.conversation)` + read state + canSend. Tin của hội thoại chưa có trong danh sách cũng tải theo id (không tải lại cả danh sách). | `models/message.model.ts`, `realtime/chat-hub.service.ts`, `realtime/chat-session.service.ts` |
| C-04 | `AdminStartConversationResult {conversation, created, firstMessage}`; store dùng `res.conversation`. Body: `firstMessage`, `clientMsgId` tuỳ chọn. | `models/participant.model.ts`, `apps/admin/.../core/admin-api.service.ts`, `admin.store.ts` |
| H-01 | Multipart theo thứ tự `conversationId, width, height, thumbnail, file`. | `upload/upload.service.ts` |
| H-02 | tus xong → fileId = đoạn cuối `upload.url` → `GET /api/files/tus-result/{fileId}` (thử lại khi 404 ~10s) → `result.attachmentId/key/thumbKey` hoặc `errorCode`. | `upload/upload.service.ts`, `api/chat-api.service.ts` |
| H-04 | `POST /api/blocks/{id}?conversationId=` — `ConversationStore.block(participantId, conversationId)`, trang hội thoại truyền id hiện tại. | `api/chat-api.service.ts`, `state/conversation.store.ts`, `conversation.page.ts` |
| H-05 | `GET /api/admin/counts`. | `admin-api.service.ts` |
| H-06 | Giữ `POST /api/admin/messages/{id}/dismiss-flag` (backend bổ sung). | — |
| H-07 | Restrict gửi `{status: 2 (Restricted), reason: null, forceLogout: true}` → `ParticipantStateDto`. | `admin-api.service.ts`, `admin.store.ts` |
| H-08 | Broadcast gửi `targets: AppType[]` (checkbox nhiều nhóm, mặc định cả 3) + `scheduledAt` ISO UTC có `Z`; response `BroadcastDto`. | `broadcasts.page.ts`, `participant.model.ts` |
| M-01 / #21 | Đọc `presence.isOnline` (vẫn chấp nhận `online` cũ). | `chat-hub.service.ts` |
| M-08 | Bỏ gọi `/api/admin/participants/rooms` (không tồn tại). Dropdown "Gắn với phòng" lấy phòng từ ngữ cảnh các hội thoại sẵn có với người đó + ô "nhập mã phòng". | `admin.store.ts` (`knownRoomsOf`), `new-message.dialog.*` |
| #25 | `forceLogout {reason:"token_expired"}`, `HubException("token_expired")` khi invoke, hoặc `onclose` với lỗi token_expired → `reconnectWithFreshToken()` (xin token `forceRefresh`, dừng, kết nối lại; tin đang gửi giữ trong hàng đợi và gửi lại khi `connected`). Lý do khác (banned/restricted) → `auth:expired` + ngắt. | `chat-hub.service.ts` |
| L-05 | Thêm kiểm tra **biên dịch** hai bản view model bằng kiểu `Equal<>` (lỗi build nếu lệch). | `apps/chat-web/src/app/core/view-model-compat.ts`, `tsconfig.app.json` |
| Templates | `GET /api/admin/templates?includeInactive=true` cho trang quản lý; composer/modal lọc `isActive`. | `admin-api.service.ts`, `admin.store.ts` |

**UI review:**
- WebChat 4.11: `RoomCardView.tags` (cả 2 bản view model) + cột phải/drawer hiện tag từ thẻ phòng. **Cần backend** thêm `tags` (từ `RoomInfo.Tags`) vào snapshot payload thẻ phòng trong `PayloadNormalizer` — hiện payload chưa có nên chỉ hiện tag "Chỉ còn N phòng trống".
- AdminChat 5.12: tin gắn cờ hiện khung đỏ **ngay trong luồng tin** (`pt-message-list` input `moderation`, `busyMessageId`, output `hideFlagged`/`dismissFlagged`), bỏ khối lặp phía trên, chỉ còn dòng tóm tắt "N tin bị gắn cờ". Tin đã xử lý trong phiên bỏ khung đỏ ngay.
- AdminChat 5.2: bỏ mục "Mẫu tin" khỏi sidebar; vào `/templates` qua nút "Quản lý mẫu tin" ở trang Thông báo.
- AdminChat 5.13: tab Giám sát có ô tìm kiếm (`q`, khử dội 400ms).
- Giám sát: hội thoại admin không phải thành viên được `ChatSession.watch()` (JoinConversation, tham gia lại khi kết nối lại) và **không** bị đưa vào "Hộp thư của tôi", không markRead thay người khác.
- MobileChat 2.3: thẻ phòng ghim nằm ngoài vùng cuộn (giữa header và danh sách tin).
- G5 vùng chạm: "Gửi lỗi – Thử lại", link banner, link cột phải admin, nút nhỏ "Nhắn", chip mẫu tin modal, chip lọc admin, segmented tab, "Xem tin cũ hơn" → mở rộng vùng chạm bằng `::after` (giữ kích thước hiển thị); checkbox giám sát cao 44px.
- Chưa đổi: tương phản màu (G1–G3, chờ người dùng, #22); nút "…" (2.2, chờ designer).

**Cần ai làm gì (bổ sung):**
- **backend-dotnet:** thêm `tags` vào payload thẻ phòng; xác nhận `filter=all|unread|support` (C-02) và field `isOnline` (M-01) đã đổi; endpoint `dismiss-flag` (H-06).

**Còn lại sau vòng 1:** chạy `npm install` + lint/test/build/stylelint (chưa có node); chụp Playwright so mockup; tag phòng chờ backend thêm vào payload; tương phản màu chờ người dùng (#22); nút "…" chờ designer. Hợp đồng REST/Hub giữ nguyên khi backend tái cấu trúc 3 lớp → không cần sửa thêm phía client.
