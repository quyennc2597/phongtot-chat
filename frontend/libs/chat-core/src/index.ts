// Public API của @phongtot/chat-core (type:data) — ViewModel dùng chung, KHÔNG chứa UI.
export * from './models';
export * from './format';
export * from './config/chat-config';
export * from './provide-chat-core';
export * from './auth/auth-token.provider';
export * from './api/chat-api.service';
export * from './bridge/bridge.facade';
export * from './realtime/chat-hub.service';
export * from './realtime/chat-session.service';
export * from './state/conversation.store';
export * from './state/message.store';
export * from './offline/offline-queue';
export * from './upload/upload.service';
export * from './upload/image-processing';
export * from './view/view-models';
export * from './view/view-mappers';
export { newClientMsgId } from './util/ids';
