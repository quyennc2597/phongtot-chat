import { BridgeFacade } from '../bridge/bridge.facade';
import { CHAT_CONFIG } from '../config/chat-config';
import { inject } from '../di';
import { signal } from '../reactivity';

export const APP_TYPE_HEADER = 'X-App-Type';

/**
 * Nguồn token duy nhất cho REST + SignalR.
 * - Web: lấy từ phiên đăng nhập Phòng Tốt (BridgeFacade → pt-bridge webTokenProvider).
 * - WebView: native gửi `auth:token` qua pt-bridge; hết hạn → `auth:expired`.
 * Token chỉ nằm trong bộ nhớ (pt-bridge giữ), KHÔNG localStorage/sessionStorage, KHÔNG đọc từ URL.
 * Gắn header cho REST: xem `ChatHttp` (thay authInterceptor của Angular).
 */
export class AuthTokenProvider {
  private readonly bridge = inject(BridgeFacade);
  private readonly config = inject(CHAT_CONFIG);

  /** true sau khi server trả 401 hai lần liên tiếp (UI hiện "Phiên đăng nhập hết hạn"). */
  readonly expired = signal(false);

  async getToken(forceRefresh = false): Promise<string> {
    const token = await this.bridge.getToken(forceRefresh);
    this.expired.set(false);
    return token;
  }

  get appKey(): string {
    return this.config.appKey;
  }

  markExpired(): void {
    this.expired.set(true);
    this.bridge.notifyAuthExpired();
  }
}
