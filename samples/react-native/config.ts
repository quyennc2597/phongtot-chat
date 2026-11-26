/**
 * Cấu hình chung cho mẫu tích hợp chat. Đội RN thay bằng config/env của app.
 */
import type { AppType } from '@phongtot/pt-bridge/native';

/** Domain chat duy nhất WebView được phép mở (originWhitelist + onShouldStartLoadWithRequest). */
export const CHAT_ORIGIN = 'https://chat.phongtot.com';

/** API chat (REST) — cùng domain với chat-web. */
export const CHAT_API = `${CHAT_ORIGIN}/api`;

/**
 * URL chat-web trong WebView.
 *  - `app=`  : customer | broker | host (chat-web dùng để chọn giao diện + header X-App-Type)
 *  - `embed=1`: ẩn tab bar web (app native đã có tab bar riêng)
 * KHÔNG BAO GIỜ đưa token vào URL.
 */
export function chatUrl(appType: AppType): string {
  return `${CHAT_ORIGIN}/?app=${appType}&embed=1#/`;
}

/**
 * Lấy conversationId đang mở từ URL WebView (chat-web dùng HashLocationStrategy).
 * Chỉ là FALLBACK cho upload ảnh từ native: từ BRIDGE_VERSION 2, `media:pick` kèm `conversationId?`
 * và native ưu tiên trường đó. Mẫu route: `#/c/{conversationId}` — đồng bộ với frontend-angular.
 */
export const CONVERSATION_ROUTE = /#\/c\/([0-9a-fA-F-]{32,36})(?:[/?]|$)/;

/** Tên app trong thư mục tải về. */
export const DOWNLOAD_FOLDER = 'PhongTot';
