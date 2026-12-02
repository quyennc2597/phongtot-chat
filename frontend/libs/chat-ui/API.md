# API `@phongtot/chat-ui` (Vue 3, ADR-0026)

Component hiển thị (type:ui): chỉ props / emits / slot, không gọi service, không import chat-core / pt-bridge.
Import: `import { PtComposer, type ComposerTemplate } from '@phongtot/chat-ui'`. Khung app nạp nhẹ: `@phongtot/chat-ui/shell`
(`PtIcon`, `PtAccountMenu`, `PT_ICONS`, `PtIconName`).

## Quy ước chung

- **Phần tử gốc giữ tên thẻ cũ**: mỗi SFC render gốc là `<pt-xxx>` (vd. `<pt-composer>`, `<pt-message-bubble>`) bằng
  `<component :is="'pt-xxx'">` (chuỗi → `resolveDynamicComponent`, không cần `isCustomElement`, không đệ quy chính nó) — bộ E2E (`tools/e2e-realtime`) và CSS của trang cha chọn theo tên thẻ (`pt-message-list pt-room-card`,
  `pt-composer textarea`…). Class/`host` cũ đặt trên phần tử gốc này. `class`, `id`, `data-*` cha truyền vào rơi xuống gốc (fallthrough).
  Trang/khung ở chat-feature & apps cũng nên làm vậy cho `pt-inbox-page`, `pt-login-page`, `pt-admin-inbox-page`… (E2E dùng).
- Style `:host` cũ → selector theo tên thẻ gốc trong `<style scoped>` (vd. `pt-conversation-list.admin .chip`); CSS scoped của cha
  áp được lên phần tử gốc của con (vd. `.card-row pt-room-card`), không vào sâu hơn (cần `:deep()`).
- Tên emit camelCase như `output()` cũ: cha nghe `@select-item` hoặc `@selectItem`. Emit không payload ghi `—`.
- Prop không ghi mặc định = bắt buộc (`input.required`).
- Không component nào `defineExpose` (trước đây không có cha nào gọi method chat-ui qua `viewChild`).

## Kiểu export (TS thuần)

`models/view-models.ts` (giữ nguyên): `RoleKind`, `ConversationItemView`, `BubbleState`, `ImageTileView`, `VideoView`, `FileView`,
`RoomCardView`, `AppointmentStatusKind`, `AppointmentView`, `DepositView`, `LocationView`, `MessageKind`, `MessageView`,
`ReplyQuoteView`, `MessageRow`, `ConversationHeaderView`.

Khác: `PT_ICONS`, `PtIconName` · `ConversationItemVariant = 'mobile'|'web'|'admin'` · `ConversationListVariant` (= ConversationItemVariant) ·
`ConversationListChip { key; label; badge? }` · `ConversationHeaderVariant` · `ComposerVariant` · `ComposerTemplate { id: number|string; label; body }` ·
`pastedImages(data: DataTransfer|null): File[]` · `MAX_PASTED_IMAGES = 10` · `ImageOpenEvent { messageKey: string; index: number }` ·
`AppointmentAction = 'reschedule'|'directions'|'propose'|'confirm'` · `AppointmentCardVariant = 'mobile'|'web'` ·
`AppointmentActionEvent { appointmentId: string; action: AppointmentAction }` · `ContextBannerVariant = 'safety'|'context'`.

## Component

### PtIcon (`<pt-icon>`)

| Props       | Kiểu         | Mặc định   |
| ----------- | ------------ | ---------- |
| name        | `PtIconName` | (bắt buộc) |
| size        | `number`     | 24         |
| strokeWidth | `number`     | 2          |
| filled      | `boolean`    | false      |

Emits: — · Slots: —

### PtAvatar (`<pt-avatar>`)

Props: `initials: string = ''`, `url: string|null = null`, `size: number = 44`, `online: boolean = false`, `role: RoleKind|null = null`,
`admin: boolean = false`. Emits/slots: —

### PtRoleTag (`<pt-role-tag>`)

Props: `role: RoleKind|null` (bắt buộc), `label: string` (bắt buộc), `admin: boolean = false`, `plain: boolean = false`.

### PtDateChip (`<pt-date-chip>`)

Props: `label: string` (bắt buộc), `system: boolean = false`.

### PtTypingIndicator (`<pt-typing-indicator>`)

Props: `name: string` (bắt buộc).

### PtContextBanner (`<pt-context-banner>`)

Props: `variant: ContextBannerVariant = 'safety'`, `prefix = ''`, `highlight = ''`, `text = ''`, `actionLabel = ''` (đều `string`).
Emits: `action` —.

### PtFlaggedMessage (`<pt-flagged-message>`)

Props: `reason: string` (bắt buộc), `readOnly: boolean = false`, `busy: boolean = false`.
Emits: `hideMessage` —, `dismiss` —. Slot: **default** (nội dung tin, thay `<ng-content>`).

### PtConversationItem (`<pt-conversation-item>`)

Props: `item: ConversationItemView` (bắt buộc), `selected: boolean = false`, `variant: ConversationItemVariant = 'mobile'`.
Emits: `selectItem` (`id: string`).

### PtConversationList (`<pt-conversation-list class="{variant}">`)

| Props             | Kiểu                              | Mặc định                            |
| ----------------- | --------------------------------- | ----------------------------------- |
| items             | `readonly ConversationItemView[]` | (bắt buộc)                          |
| selectedId        | `string \| null`                  | null                                |
| variant           | `ConversationListVariant`         | 'mobile'                            |
| keyword           | `string`                          | ''                                  |
| searchPlaceholder | `string`                          | 'Tìm theo tên, tòa nhà...'          |
| searchLabel       | `string`                          | 'Tìm hội thoại'                     |
| chips             | `readonly ConversationListChip[]` | []                                  |
| activeChip        | `string \| null`                  | null                                |
| chipsLabel        | `string`                          | 'Lọc hội thoại'                     |
| loading           | `boolean`                         | false                               |
| error             | `string \| null`                  | null                                |
| emptyText         | `string`                          | 'Chưa có tin nhắn nào.'             |
| noMatchText       | `string`                          | 'Không tìm thấy hội thoại phù hợp.' |

Emits: `keywordChange` (`string`, phát ngay khi gõ) · `searchSettled` (`string` đã trim, sau 400ms ngừng gõ) · `chipChange` (`key: string`) ·
`selectItem` (`id: string`) · `nearEnd` — (cuộn gần cuối: phần tử đầu đang thấy + 15 ≥ số dòng; phát 1 lần khi gắn) · `retry` —.
Slots: `listExtra` (cuối hàng chip, chỉ hiện khi có chip — thay `[listExtra]`), `listEmpty` (dưới chữ rỗng, chỉ khi không có từ khoá).
Ví dụ: `<template #listExtra><label class="toggle">…</label></template>`.

### PtConversationHeader (`<pt-conversation-header class="{variant}">`)

Props: `view: ConversationHeaderView` (bắt buộc), `variant: ConversationHeaderVariant = 'mobile'`, `titleId: string = 'conv-title'`,
`showBack: boolean = false`, `backLabel: string = 'Quay lại'`. Emits: `back` —. Slot: **default** (nút thao tác bên phải).

### PtAccountMenu (`<pt-account-menu class="{variant} [up] [compact]">`)

Props: `name: string` (bắt buộc), `initials: string = '?'`, `subtitle: string = ''`, `variant: 'light'|'dark' = 'light'`,
`placement: 'down'|'up' = 'down'`, `compact: boolean = false`. Emits: `logout` —.
Hành vi: bấm `.trigger` mở/đóng, focus "Đăng xuất" khi mở; bấm ngoài → đóng; Esc → đóng và trả focus về `.trigger`.

### PtMessageBubble (`<pt-message-bubble>`)

Props: `message: MessageView` (bắt buộc), `gridColumns: number = 2`, `withAvatars: boolean = false`, `replyable: boolean = false`.
Emits: `retry` (`string[]` retryKeys) · `openImage` (`ImageOpenEvent`) · `download` (`attachmentId: number`) · `openLocation` (`messageKey: string`) ·
`reply` (`MessageView`) · `jumpTo` (`messageId: number`).

### PtMessageList (`<pt-message-list>`)

Props: `rows: readonly MessageRow[]` (bắt buộc), `gridColumns: number = 2`, `withAvatars: boolean = false`,
`appointmentVariant: AppointmentCardVariant = 'mobile'`, `canRespond: boolean = false`, `typingName: string|null = null`,
`hasOlder: boolean = false`, `moderation: boolean = false`, `busyMessageId: number|null = null`, `replyable: boolean = false`.
Emits: `reply` (`MessageView`) · `loadOlder` — · `retry` (`string[]`) · `openImage` (`ImageOpenEvent`) · `download` (`number`) ·
`openLocation` (`string`) · `openRoom` (`{ roomId: string; buildingId: string|null }`) · `openDeposit` (`string`) ·
`appointmentAction` (`AppointmentActionEvent`) · `hideFlagged` (`messageId: number`) · `dismissFlagged` (`messageId: number`).
Slot: `ptListHeader` (đầu vùng cuộn — thay `[ptListHeader]`).
Hành vi: bám đáy khi có dòng mới nếu đang ở gần đáy (< 80px) hoặc lần đầu; cuộn lên < 40px và `hasOlder` → `loadOlder`;
bấm trích dẫn → cuộn tới `[data-mids~=id]` + class `pt-flash` 1,6s.

### PtComposer (`<pt-composer>`)

| Props              | Kiểu                          | Mặc định           |
| ------------------ | ----------------------------- | ------------------ |
| variant            | `ComposerVariant`             | 'mobile'           |
| placeholder        | `string`                      | 'Nhập tin nhắn...' |
| quickReplies       | `readonly string[]`           | []                 |
| templates          | `readonly ComposerTemplate[]` | []                 |
| canManageTemplates | `boolean`                     | false              |
| disabled           | `boolean`                     | false              |
| nativePicker       | `boolean`                     | false              |
| showRoomButton     | `boolean`                     | false              |
| showPlus           | `boolean`                     | true               |
| replyTo            | `ReplyQuoteView \| null`      | null               |

Emits: `send` (`string`) · `manageTemplates` — · `cancelReply` — · `typing` — · `pickImages` (`File[]`) · `pickFiles` (`File[]`) ·
`requestImage` — · `roomCard` — · `plus` —.
Hành vi: Enter gửi (Shift+Enter / IME xuống dòng), textarea tự giãn tới 120px, dán ảnh → xem trước (tối đa 10), Esc bỏ ảnh dán rồi huỷ trả lời,
`replyTo` khác null → focus ô nhập, chip mẫu tin điền nội dung vào ô.

### PtRoomCard (`<pt-room-card>`)

Props: `room: RoomCardView` (bắt buộc), `pinned: boolean = false`. Emits: `openRoom` (`roomId: string`).

### PtAppointmentCard (`<pt-appointment-card>`)

Props: `appointment: AppointmentView` (bắt buộc), `variant: AppointmentCardVariant = 'mobile'`, `canRespond: boolean = true`.
Emits: `act` (`AppointmentAction`).

### PtDepositCard (`<pt-deposit-card>`)

Props: `deposit: DepositView` (bắt buộc). Emits: `openDeposit` (`depositId: string`).

### PtMediaViewer (`<pt-media-viewer>`)

Props: `url: string` (bắt buộc), `video: boolean = false`, `alt: string = 'Ảnh trong tin nhắn'`. Emits: `closed` —.
Hành vi: bẫy focus (Tab/Shift+Tab quay vòng trong hộp), focus nút "Đóng" khi mở, trả focus phần tử trước đó khi đóng; Esc / bấm nền → `closed`.

### PtModal (`<dialog class="pt-modal">`)

Hộp thoại dùng chung (biểu mẫu thêm/sửa, xác nhận xoá…), dựng trên `<dialog>` + `showModal()` (trình duyệt tự giữ focus, trả focus khi đóng).
Props: `open: boolean` (bắt buộc), `title: string` (bắt buộc), `subtitle?: string`, `width: string = '560px'`. Emits: `close` —
(Esc, bấm nền, nút ×; cha tự đặt `open = false`). Slots: mặc định (thân), `footer` (hàng nút; nút submit dùng `form="<id form>"`).

## Test

`src/**/*.spec.ts` (@vue/test-utils), mỗi file mở đầu `// @vitest-environment jsdom`. `vitest.config.ts` cần plugin `vue()` và
`include` thêm `libs/chat-ui/src/**/*.spec.ts`.
