// Public API của @phongtot/chat-ui (type:ui) — component hiển thị Vue: chỉ props/emits/slot, không gọi service (ADR-0026).
// Danh mục props / emits / slot: libs/chat-ui/API.md.
export * from './models/view-models';
export * from './icon/icons';
export type { ConversationItemVariant } from './conversation-item/types';
export type { ConversationListChip, ConversationListVariant } from './conversation-list/types';
export type { ConversationHeaderVariant } from './conversation-header/types';
export type { ImageOpenEvent } from './message-bubble/types';
export type { AppointmentActionEvent } from './message-list/types';
export { type ComposerTemplate, type ComposerVariant, MAX_PASTED_IMAGES, pastedImages } from './composer/types';
export type { AppointmentAction, AppointmentCardVariant } from './appointment-card/types';
export type { ContextBannerVariant } from './context-banner/types';

export { default as PtIcon } from './icon/PtIcon.vue';
export { default as PtAvatar } from './avatar/PtAvatar.vue';
export { default as PtRoleTag } from './role-tag/PtRoleTag.vue';
export { default as PtConversationItem } from './conversation-item/PtConversationItem.vue';
export { default as PtConversationList } from './conversation-list/PtConversationList.vue';
export { default as PtConversationHeader } from './conversation-header/PtConversationHeader.vue';
export { default as PtAccountMenu } from './account-menu/PtAccountMenu.vue';
export { default as PtMessageBubble } from './message-bubble/PtMessageBubble.vue';
export { default as PtMessageList } from './message-list/PtMessageList.vue';
export { default as PtComposer } from './composer/PtComposer.vue';
export { default as PtRoomCard } from './room-card/PtRoomCard.vue';
export { default as PtAppointmentCard } from './appointment-card/PtAppointmentCard.vue';
export { default as PtDepositCard } from './deposit-card/PtDepositCard.vue';
export { default as PtDateChip } from './date-chip/PtDateChip.vue';
export { default as PtTypingIndicator } from './typing-indicator/PtTypingIndicator.vue';
export { default as PtFlaggedMessage } from './flagged-message/PtFlaggedMessage.vue';
export { default as PtContextBanner } from './context-banner/PtContextBanner.vue';
export { default as PtMediaViewer } from './media-viewer/PtMediaViewer.vue';
export { default as PtModal } from './modal/PtModal.vue';
export * from './assets/renter';
