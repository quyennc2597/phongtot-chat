import {
  isInWebView,
  onNativeMessage,
  postToNative,
  pt,
  type ChatTargetAppType,
  type ChooseImageResult,
  type DownloadRequest,
  type DownloadResult,
  type NativeToWeb,
} from '@phongtot/pt-bridge';
import { isApiResponse } from '../api/chat-http';
import { CHAT_CONFIG } from '../config/chat-config';
import { inject } from '../di';
import { signal } from '../reactivity';

/** Lệnh "mở chat" do native gửi (`chat:open`) hoặc đọc từ URL web. */
export interface ChatOpenRequest {
  conversationId?: string;
  roomId?: string;
  /** Mã tòa nhà (URL web `?building=` hoặc native `chat:open.buildingId`, v7). Dùng khi không có `roomId`. */
  buildingId?: string;
  targetUserId?: string;
  targetUserName?: string;
  /** Số điện thoại môi giới (chỉ từ native `chat:open`, KHÔNG đọc từ URL). */
  targetPhone?: string;
  /** Vai trò người nhận do app chỉ định (chỉ từ native `chat:open`, v6). Không có → mặc định theo app. */
  targetAppType?: ChatTargetAppType;
}

/** Tiến trình tải file phía native (theo id = attachmentId dạng chuỗi). */
export interface NativeFileState {
  percent: number;
  localPath: string | null;
  error: string | null;
}

declare global {
  interface Window {
    /** Trang phongtot.com (web) có thể cung cấp sẵn phiên đăng nhập. */
    PhongTotSession?: { getToken(): Promise<string> | string };
  }
}

/**
 * Bọc `@phongtot/pt-bridge` cho chat-core: một nơi duy nhất nói chuyện với native.
 * - Trong WebView: dùng message bridge (`auth:token`, `nav:*`, `file:*`...).
 * - Web thường: pt-bridge tự fallback (input file, geolocation, <a download>, mở trang phòng).
 * Token KHÔNG lưu localStorage — pt-bridge giữ trong bộ nhớ.
 * Singleton sống cùng app (lắng nghe native suốt vòng đời trang; `dispose()` để gỡ).
 */
export class BridgeFacade {
  private readonly config = inject(CHAT_CONFIG);

  /** true khi chạy trong WebView react-native-webview. */
  readonly inWebView = signal<boolean>(isInWebView());
  /** Lệnh mở chat mới nhất từ native (container lắng nghe bằng effect). */
  readonly chatOpenRequest = signal<ChatOpenRequest | null>(null);
  /** Trạng thái tải file từ native. */
  readonly fileStates = signal<Readonly<Record<string, NativeFileState>>>({});
  /** App vừa quay lại foreground (để container gọi /sync). */
  readonly foregroundTick = signal(0);
  /**
   * App / tab đang hiện trên màn hình. Native báo `app:background` / `app:foreground`; web dùng `visibilitychange`.
   * Dùng để server biết người dùng có đang thật sự xem chat không (quyết định có push hay không).
   */
  readonly appActive = signal(typeof document === 'undefined' || document.visibilityState !== 'hidden');

  constructor() {
    pt.configure({
      webAppType: this.config.appKey,
      webTokenProvider: () => this.getWebSessionToken(),
    });
    this.offNative = onNativeMessage(
      (msg) => this.handleNative(msg),
      ['chat:open', 'file:progress', 'file:done', 'file:error', 'app:foreground', 'app:background'],
    );
    if (typeof document !== 'undefined') {
      const onVisibility = (): void => this.appActive.set(document.visibilityState !== 'hidden');
      document.addEventListener('visibilitychange', onVisibility);
      this.offVisibility = () => document.removeEventListener('visibilitychange', onVisibility);
    }
  }

  private offVisibility: () => void = () => undefined;

  private readonly offNative: () => void;

  /** Gỡ lắng nghe native (test / huỷ app). */
  dispose(): void {
    this.offNative();
    this.offVisibility();
  }

  /** Token mới nhất (WebView: `auth:token`; web: phiên Phòng Tốt). */
  getToken(forceRefresh = false): Promise<string> {
    return pt.getToken({ forceRefresh });
  }

  /** Báo native token hết hạn (native đăng nhập lại / cấp token mới). */
  notifyAuthExpired(): void {
    postToNative({ type: 'auth:expired' });
  }

  /**
   * Chọn ảnh/video. Trong WebView native tự upload (gắn `conversationId` vào `media:pick`) và trả attachment;
   * web thường trả File để chat-core tự resize/upload.
   */
  chooseImage(conversationId: string, max: number, kind: 'image' | 'video' = 'image'): Promise<ChooseImageResult> {
    return pt.chooseImage({
      conversationId,
      max,
      kind,
      accept: kind === 'image' ? 'image/jpeg,image/png,image/webp,image/heic' : 'video/mp4,video/quicktime',
    });
  }

  getLocation(): Promise<{ lat: number; lng: number; accuracy: number }> {
    return pt.getLocation();
  }

  /**
   * Mở phòng. Trong app (WebView), thẻ là TÒA NHÀ (hội thoại ngữ cảnh tòa nhà: `roomId === buildingId`) → `nav:building`;
   * còn lại `nav:room`. Web thường → trang phòng phongtot.com (pt-bridge).
   */
  openRoom(roomId: string, buildingId?: string | null): void {
    if (buildingId && roomId === buildingId && this.inWebView() && pt.openBuilding(buildingId)) {
      return;
    }
    pt.openRoom(roomId, buildingId ?? undefined);
  }

  /** Mở màn Chi tiết tòa nhà native (`nav:building`). Ngoài WebView trả false — container tự mở trang web. */
  openBuilding(buildingId: string): boolean {
    return pt.openBuilding(buildingId);
  }

  openDeposit(depositId: string): void {
    pt.openDeposit(depositId);
  }

  call(phone: string): void {
    pt.call(phone);
  }

  back(): boolean {
    return pt.back();
  }

  setUnreadBadge(count: number): void {
    pt.setUnreadBadge(count);
  }

  downloadFile(req: DownloadRequest, refreshUrl: () => Promise<string>): Promise<DownloadResult> {
    this.patchFile(req.id, { percent: 0, localPath: null, error: null });
    return pt.downloadFile(req, {
      refreshUrl,
      onProgress: (percent) => this.patchFile(req.id, { percent }),
    });
  }

  openFile(id: string, localPath: string, mime: string): void {
    pt.openFile({ id, localPath, mime });
  }

  shareFile(id: string, localPath: string, mime: string): Promise<boolean> {
    return pt.shareFile({ id, localPath, mime });
  }

  /** Native đã xử lý xong lệnh chat:open. */
  consumeChatOpen(): void {
    this.chatOpenRequest.set(null);
  }

  private handleNative(msg: NativeToWeb): void {
    switch (msg.type) {
      case 'chat:open':
        this.chatOpenRequest.set({
          conversationId: msg.conversationId,
          roomId: msg.roomId,
          buildingId: msg.buildingId,
          targetUserId: msg.targetUserId,
          targetUserName: msg.targetUserName,
          targetPhone: msg.targetPhone,
          targetAppType: msg.targetAppType,
        });
        break;
      case 'file:progress':
        this.patchFile(msg.id, { percent: msg.percent });
        break;
      case 'file:done':
        this.patchFile(msg.id, { percent: 100, localPath: msg.localPath });
        break;
      case 'file:error':
        this.patchFile(msg.id, { error: msg.reason });
        break;
      case 'app:foreground':
        this.appActive.set(true);
        this.foregroundTick.update((n) => n + 1);
        break;
      case 'app:background':
        this.appActive.set(false);
        break;
      default:
        break;
    }
  }

  private patchFile(id: string, patch: Partial<NativeFileState>): void {
    this.fileStates.update((all) => {
      const prev: NativeFileState = all[id] ?? { percent: 0, localPath: null, error: null };
      return { ...all, [id]: { ...prev, ...patch } };
    });
  }

  /** Lấy token từ phiên đăng nhập Phòng Tốt trên web (không dùng localStorage, không đọc từ URL). */
  private async getWebSessionToken(): Promise<string> {
    const session = typeof window === 'undefined' ? undefined : window.PhongTotSession;
    if (session) {
      return await session.getToken();
    }
    const url = this.config.webSessionTokenUrl;
    if (!url) {
      throw new Error('Không có phiên đăng nhập Phòng Tốt (cấu hình webSessionTokenUrl).');
    }
    const res = await fetch(url, { credentials: 'include', headers: { Accept: 'application/json' } });
    if (!res.ok) {
      throw new Error(`Lấy phiên đăng nhập thất bại (${res.status}).`);
    }
    const raw: unknown = await res.json();
    const body = (isApiResponse(raw) ? (raw.data ?? {}) : raw) as { token?: unknown };
    if (typeof body.token !== 'string' || body.token.length === 0) {
      throw new Error('Phiên đăng nhập không có token.');
    }
    return body.token;
  }
}
