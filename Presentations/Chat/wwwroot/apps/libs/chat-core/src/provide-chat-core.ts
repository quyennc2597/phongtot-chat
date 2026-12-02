import { CHAT_CONFIG, type ChatConfig, DEFAULT_CHAT_CONFIG } from './config/chat-config';
import { provide } from './di';

/**
 * Đăng ký cấu hình chat-core cho một app — gọi MỘT lần trước `createApp(...)`.
 * HTTP (gắn token / X-App-Type, thử lại khi 401) do `ChatHttp` tự xử lý, không cần đăng ký thêm.
 */
export function provideChatCore(config: Partial<ChatConfig>): void {
  provide(CHAT_CONFIG, { ...DEFAULT_CHAT_CONFIG, ...config } satisfies ChatConfig);
}
