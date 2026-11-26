/**
 * Bộ xử lý thuần (không React) cho mọi sự kiện WebToNative.
 * Dễ unit test: truyền `deps` giả vào là chạy được.
 *
 * Nguyên tắc:
 *  - Message đã qua `decodeWebToNative` (type guard). Message lạ → bị bỏ qua từ trước.
 *  - `switch` phủ ĐỦ mọi loại (biến `_exhaustive: never`) — thêm sự kiện mới vào hợp đồng
 *    thì TypeScript báo lỗi ở đây, buộc đội RN xử lý.
 */
import type { AppType, NativeToWeb, WebToNative } from '@phongtot/pt-bridge/native';

export interface BridgeDeps {
  appType: AppType;
  /** Gửi message vào WebView (qua injectJavaScript + encodeNativeToWeb). */
  send(msg: NativeToWeb): void;
  /** Lấy JWT pfr-api (force=true: bắt buộc làm mới). null = phải đăng nhập lại. */
  getToken(force: boolean): Promise<string | null>;
  /** Token không làm mới được → đưa người dùng về màn đăng nhập của app. */
  onLoggedOut(): void;
  /** conversationId đọc từ URL WebView (#/c/{id}) — FALLBACK khi media:pick không kèm conversationId. */
  currentConversationId(): string | null;
  pickAndUpload(kind: 'image' | 'video', max: number, conversationId: string | null): Promise<NativeToWeb[]>;
  getLocation(): Promise<NativeToWeb | null>;
  setBadge(count: number): void;
  /** Mở màn Chi tiết phòng có sẵn (deep link phongtot://room/{id} hoặc React Navigation). */
  openRoom(roomId: string, buildingId?: string): void;
  /** Mở màn phiếu cọc / thanh toán native. */
  openDeposit(depositId: string): void;
  call(phone: string): void;
  /** Back trong chat-web đã về gốc → rời màn chat (navigation.goBack). */
  goBack(): void;
  close(): void;
  download(msg: Extract<WebToNative, { type: 'file:download' }>): Promise<void>;
  openFile(msg: Extract<WebToNative, { type: 'file:open' }>): Promise<void>;
  shareFile(msg: Extract<WebToNative, { type: 'file:share' }>): Promise<void>;
}

export interface BridgeHandler {
  handle(msg: WebToNative): Promise<void>;
  /** Gọi khi WebView tải xong trang (onLoadEnd) — chủ động gửi token. */
  onPageLoaded(): Promise<void>;
}

export function createBridgeHandler(deps: BridgeDeps): BridgeHandler {
  /** Số lần web báo auth:expired liên tiếp kể từ lần gửi token gần nhất. */
  let expiredStreak = 0;
  let sendingToken: Promise<void> | null = null;

  async function sendToken(force: boolean): Promise<void> {
    if (sendingToken) return sendingToken;
    sendingToken = (async () => {
      const token = await deps.getToken(force);
      if (!token) {
        deps.onLoggedOut();
        return;
      }
      deps.send({ type: 'auth:token', token, appType: deps.appType });
    })().finally(() => {
      sendingToken = null;
    });
    return sendingToken;
  }

  return {
    async onPageLoaded() {
      expiredStreak = 0;
      await sendToken(false);
    },

    async handle(msg) {
      switch (msg.type) {
        case 'auth:expired':
          // Lần 1: có thể web chỉ chưa nhận token → gửi token hiện tại (làm mới nếu sắp hết hạn).
          // Lần 2+ liên tiếp: token bị server từ chối → bắt buộc làm mới qua SSO.
          expiredStreak += 1;
          await sendToken(expiredStreak > 1);
          return;
        case 'media:pick': {
          // Ưu tiên conversationId trong message (BRIDGE_VERSION 2); web cũ không gửi → đọc URL #/c/{id}.
          const conversationId = msg.conversationId ?? deps.currentConversationId();
          const items = await deps.pickAndUpload(msg.kind, msg.max ?? 1, conversationId);
          for (const it of items) deps.send(it);
          return;
        }
        case 'location:request': {
          const loc = await deps.getLocation();
          if (loc) deps.send(loc);
          return;
        }
        case 'unread:count':
          deps.setBadge(msg.count);
          return;
        case 'nav:room':
          deps.openRoom(msg.roomId, msg.buildingId);
          return;
        case 'nav:deposit':
          deps.openDeposit(msg.depositId);
          return;
        case 'nav:call':
          deps.call(msg.phone);
          return;
        case 'nav:back':
          deps.goBack();
          return;
        case 'nav:close':
          deps.close();
          return;
        case 'file:download':
          await deps.download(msg);
          return;
        case 'file:open':
          await deps.openFile(msg);
          return;
        case 'file:share':
          await deps.shareFile(msg);
          return;
        default: {
          const _exhaustive: never = msg;
          return _exhaustive;
        }
      }
    },
  };
}
