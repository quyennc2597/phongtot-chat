import { InjectionToken } from '../di';
import { type AppKey } from '../models/enums';

/** Cấu hình runtime của chat (mỗi app cung cấp qua `provideChatCore`). */
export interface ChatConfig {
  /** Gốc API, vd '' (cùng origin, dev dùng proxy) hoặc 'https://chat.phongtot.com'. Không có dấu '/' cuối. */
  apiBaseUrl: string;
  /** Đường dẫn Hub SignalR. Mặc định '/hubs/chat'. */
  hubPath: string;
  /** App đang chạy: customer | broker | host (chat-web) hoặc admin. Gửi qua header X-App-Type / query app. */
  appKey: AppKey;
  /** true khi chạy trong WebView của app native (?embed=1 hoặc phát hiện ReactNativeWebView). */
  embedded: boolean;
  /**
   * URL lấy token từ phiên đăng nhập Phòng Tốt trên web (cookie của phongtot.com, `credentials: 'include'`),
   * trả `{ token: string }`. null → thử `window.PhongTotSession.getToken()`.
   */
  webSessionTokenUrl: string | null;
}

export const DEFAULT_CHAT_CONFIG: ChatConfig = {
  apiBaseUrl: '',
  hubPath: '/hubs/chat',
  appKey: 'customer',
  embedded: false,
  webSessionTokenUrl: null,
};

/** App gọi `provideChatCore(config)` trước `createApp`; chưa provide (test) → DEFAULT_CHAT_CONFIG. */
export const CHAT_CONFIG = new InjectionToken<ChatConfig>('PT_CHAT_CONFIG', { factory: () => DEFAULT_CHAT_CONFIG });
