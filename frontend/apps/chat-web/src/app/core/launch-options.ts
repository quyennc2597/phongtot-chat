import { type AppKey, parseAppKey } from '@phongtot/chat-core';
import { isInWebView } from '@phongtot/pt-bridge';

/**
 * Tuỳ chọn khởi động đọc từ URL: `?app=customer|broker|host`, `?embed=1`, `?room=<mã phòng>` (nút "Nhắn môi giới" ở trang phòng
 * phongtot.com → mở hội thoại theo phòng; phòng chưa có môi giới → Phòng Tốt Hỗ trợ). KHÔNG đọc token từ URL.
 */
export interface LaunchOptions {
  appKey: Exclude<AppKey, 'admin'>;
  embedded: boolean;
  roomId: string | null;
}

function readParam(name: string): string | null {
  if (typeof window === 'undefined') {
    return null;
  }
  const fromSearch = new URLSearchParams(window.location.search).get(name);
  if (fromSearch !== null) {
    return fromSearch;
  }
  // HashLocationStrategy: tham số có thể nằm sau dấu # (vd "#/?app=broker").
  const hash = window.location.hash;
  const q = hash.indexOf('?');
  return q >= 0 ? new URLSearchParams(hash.slice(q + 1)).get(name) : null;
}

export function readLaunchOptions(fallbackApp: string | null = null): LaunchOptions {
  const key = parseAppKey(readParam('app') ?? fallbackApp);
  const appKey = key === null || key === 'admin' ? 'customer' : key;
  const embedded =
    readParam('embed') === '1' ||
    isInWebView() ||
    (typeof document !== 'undefined' && document.documentElement.classList.contains('pt-embed'));
  if (embedded && typeof document !== 'undefined') {
    document.documentElement.classList.add('pt-embed');
  }
  const room = readParam('room')?.trim() ?? '';
  const roomId = /^[\w.-]{1,64}$/.test(room) ? room : null;
  return { appKey, embedded, roomId };
}
