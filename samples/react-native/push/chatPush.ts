/**
 * Push FCM cho chat: đăng ký token thiết bị và mở đúng hội thoại khi bấm thông báo.
 * Thư viện: @react-native-firebase/messaging (+ @notifee/react-native để hiện thông báo khi app đang mở).
 *
 * Payload server gửi (data-only hoặc notification+data) — ĐỒNG BỘ với backend FcmPushSender:
 *   data: { kind: 'chat', conversationId: '<guid>', unread?: '<số>' }
 * KHÔNG đưa nội dung nhạy cảm vào push khi máy khoá (server tự rút gọn).
 */
import messaging, { type FirebaseMessagingTypes } from '@react-native-firebase/messaging';
import { Platform } from 'react-native';
import { toPfrAppCode } from '@phongtot/pt-bridge/native';
import { APP_TYPE, chatHeaders } from '../auth/chatAuth';
import { CHAT_API } from '../config';
import { setAppBadge } from './badge';

/** Điều hướng tới ChatScreen và gửi `chat:open` — app truyền vào (dùng navigationRef). */
export type OpenChat = (params: { conversationId?: string; roomId?: string; targetUserId?: string }) => void;

/** Gọi sau khi đăng nhập thành công. */
export async function registerChatPush(): Promise<void> {
  const status = await messaging().requestPermission(); // iOS; Android 13+ cần thêm POST_NOTIFICATIONS
  const enabled =
    status === messaging.AuthorizationStatus.AUTHORIZED || status === messaging.AuthorizationStatus.PROVISIONAL;
  if (!enabled) return;

  const token = await messaging().getToken();
  await postDevice(token);
  messaging().onTokenRefresh((t) => void postDevice(t));
}

async function postDevice(fcmToken: string): Promise<void> {
  // POST /api/devices — tên trường đối chiếu docs/API.md.
  await fetch(`${CHAT_API}/devices`, {
    method: 'POST',
    headers: { ...(await chatHeaders()), 'Content-Type': 'application/json' },
    body: JSON.stringify({ token: fcmToken, platform: Platform.OS, appType: toPfrAppCode(APP_TYPE) }),
  }).catch(() => undefined);
}

function readChatData(msg: FirebaseMessagingTypes.RemoteMessage | null): { conversationId: string } | null {
  const data = msg?.data;
  if (!data || data['kind'] !== 'chat' || typeof data['conversationId'] !== 'string') return null;
  return { conversationId: data['conversationId'] };
}

function applyUnread(msg: FirebaseMessagingTypes.RemoteMessage): void {
  const raw = msg.data?.['unread'];
  const n = typeof raw === 'string' ? Number.parseInt(raw, 10) : NaN;
  if (Number.isFinite(n)) setAppBadge(n);
}

/**
 * Gắn handler mở chat từ push. Gọi 1 lần trong App (sau khi navigation sẵn sàng).
 *  - App bị kill → getInitialNotification
 *  - App ở nền   → onNotificationOpenedApp
 *  - App đang mở → onMessage: chỉ cập nhật badge (WebView đã nhận realtime qua SignalR)
 */
export function attachChatPushHandlers(openChat: OpenChat): () => void {
  void messaging()
    .getInitialNotification()
    .then((m) => {
      const d = readChatData(m);
      if (d) openChat(d);
    });

  const offOpened = messaging().onNotificationOpenedApp((m) => {
    const d = readChatData(m);
    if (d) openChat(d);
  });

  const offForeground = messaging().onMessage(async (m) => {
    applyUnread(m);
    // Tuỳ chọn: hiện banner trong app bằng notifee nếu người dùng KHÔNG ở ChatScreen.
  });

  return () => {
    offOpened();
    offForeground();
  };
}

/** Đăng ký ở index.js (ngoài component): nhận push khi app ở nền để cập nhật badge. */
export function registerBackgroundHandler(): void {
  messaging().setBackgroundMessageHandler(async (m) => {
    applyUnread(m);
  });
}
