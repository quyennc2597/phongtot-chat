/**
 * Badge số tin chưa đọc (giai đoạn 1: native KHÔNG kết nối SignalR).
 * Nguồn số liệu:
 *   1. WebView đang mở → web gửi `unread:count` (setAppBadge được gọi từ bridge).
 *   2. WebView chưa mở / app vừa vào foreground → gọi `GET /api/unread-count`.
 *   3. Push FCM đến khi app ở nền → server gửi kèm `data.unread` (nếu có) → cập nhật.
 * Thư viện: @notifee/react-native (badge icon iOS/Android launcher) + store của app (tab "Tin nhắn").
 */
import notifee from '@notifee/react-native';
import { chatHeaders } from '../auth/chatAuth';
import { CHAT_API } from '../config';

type Listener = (count: number) => void;
const listeners = new Set<Listener>();
let current = 0;

/** Tab bar native đăng ký để hiện badge trên tab "Tin nhắn". */
export function subscribeBadge(l: Listener): () => void {
  listeners.add(l);
  l(current);
  return () => {
    listeners.delete(l);
  };
}

export function setAppBadge(count: number): void {
  const n = Math.max(0, Math.floor(count));
  if (n === current) return;
  current = n;
  void notifee.setBadgeCount(n).catch(() => undefined);
  for (const l of listeners) l(n);
}

/** Gọi khi app vào foreground hoặc sau đăng nhập. Response kỳ vọng: `{ count: number }` (đối chiếu docs/API.md). */
export async function refreshUnreadCount(): Promise<void> {
  try {
    const res = await fetch(`${CHAT_API}/unread-count`, { headers: await chatHeaders() });
    if (!res.ok) return;
    const body = (await res.json()) as { count?: unknown; total?: unknown };
    const n = typeof body.count === 'number' ? body.count : typeof body.total === 'number' ? body.total : null;
    if (n !== null) setAppBadge(n);
  } catch {
    // mạng lỗi → giữ số cũ
  }
}
