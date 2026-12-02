// Public API của @phongtot/chat-feature (type:feature) — component chat "thông minh" dùng chung cho mọi app:
// ghép store của chat-core với component hiển thị của chat-ui. Được import chat-core + chat-ui, KHÔNG import app.
export { default as PtChatThread } from './chat-thread/PtChatThread.vue';
export { vFocusTrap } from './focus-trap';
