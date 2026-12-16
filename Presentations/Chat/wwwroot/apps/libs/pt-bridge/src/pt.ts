/**
 * API tiện ích `pt` cho chat-web. Tự chọn đường đi:
 *  - Trong WebView React Native → gửi WebToNative, chờ NativeToWeb tương ứng.
 *  - Ngoài WebView (web thường) → fallback API web (input file, geolocation, mở tab, <a download>).
 *
 * Bảo mật token: token CHỈ giữ trong bộ nhớ (closure). KHÔNG đọc từ URL, KHÔNG localStorage/sessionStorage.
 */
import { isInWebView, isParentHost, isWebSessionAuth, onNativeMessage, postToNative } from './bridge';
import {
  APP_TYPE_HEADER,
  PFR_APP_CODE,
  ROOM_WEB_URL,
  type AppType,
  type FileErrorReason,
  type FileKind,
  type FileSavedTo,
  type MediaCancelReason,
  type MediaKind,
  type MediaPickedMessage,
  type MessageOf,
  type NativeToWeb,
  type NativeToWebType,
  type PfrAppCode,
} from './types';

export type BridgeErrorCode = 'timeout' | 'not_supported' | 'aborted' | FileErrorReason;

export class BridgeError extends Error {
  readonly code: BridgeErrorCode;

  constructor(code: BridgeErrorCode, message?: string) {
    super(message ?? `pt-bridge: ${code}`);
    this.name = 'BridgeError';
    this.code = code;
  }
}

export interface PtConfig {
  /** Thời gian chờ `auth:token` (ms). Mặc định 10 000. */
  tokenTimeoutMs: number;
  /** Coi token sắp hết hạn trước bao nhiêu giây thì xin token mới. Mặc định 60. */
  tokenRefreshSkewSec: number;
  /** Thời gian chờ `location:result` (ms). Mặc định 20 000. */
  locationTimeoutMs: number;
  /** Tổng thời gian chờ người dùng chọn ảnh/video ở native (ms). Mặc định 300 000. */
  mediaTimeoutMs: number;
  /** Sau `media:picked` đầu tiên, chờ thêm bao lâu không có ảnh mới thì kết thúc (ms). Mặc định 1 500. */
  mediaIdleMs: number;
  /** Lấy token khi chạy web thường (từ phiên Phòng Tốt). Không có → getToken() báo `not_supported`. */
  webTokenProvider?: () => Promise<string>;
  /** appType khi chạy web thường. Mặc định 'customer'. */
  webAppType: AppType;
  /** URL trang phiếu cọc trên web (fallback của openDeposit). Không có → openDeposit() trả false. */
  depositWebUrl?: (depositId: string) => string;
  /** Hàm lấy thời gian hiện tại (ms) — để test. */
  now: () => number;
}

const DEFAULT_CONFIG: PtConfig = {
  tokenTimeoutMs: 10_000,
  tokenRefreshSkewSec: 60,
  locationTimeoutMs: 20_000,
  mediaTimeoutMs: 300_000,
  mediaIdleMs: 1_500,
  webAppType: 'customer',
  now: () => Date.now(),
};

export interface ChooseImageOptions {
  kind?: MediaKind;
  /** Số ảnh tối đa. Mặc định 1. */
  max?: number;
  /** Thuộc tính accept cho input file (fallback web). */
  accept?: string;
  /** Hội thoại đang mở — gửi kèm `media:pick` để native upload đúng hội thoại. NÊN luôn truyền. */
  conversationId?: string;
}

export type PickedMedia = Omit<MediaPickedMessage, 'type'>;

/**
 * Native đã tự upload (POST /api/files) và trả attachment; web nhận File để tự resize/upload.
 * `cancel` (chỉ native): native báo `media:cancel` — huỷ chọn / upload lỗi / thiếu quyền. `items` vẫn chứa các ảnh đã upload xong trước đó.
 */
export type ChooseImageResult =
  { source: 'native'; items: PickedMedia[]; cancel?: { reason: MediaCancelReason; message?: string } } | { source: 'web'; files: File[] };

export interface GeoPoint {
  lat: number;
  lng: number;
  accuracy: number;
}

export interface DownloadRequest {
  /** Id phía web để khớp tiến trình (thường là attachmentId dạng chuỗi). */
  id: string;
  /** URL có chữ ký từ `GET /api/files/{attachmentId}/download-url` (`dl=1`). */
  url: string;
  fileName: string;
  mime: string;
  kind: FileKind;
  sizeBytes?: number;
}

export interface DownloadOptions {
  onProgress?: (percent: number) => void;
  /** Khi native báo `expired_url`: xin URL mới rồi tự tải lại (tối đa 1 lần). */
  refreshUrl?: () => Promise<string>;
  signal?: AbortSignal;
}

export interface DownloadResult {
  id: string;
  source: 'native' | 'web';
  /** Rỗng khi tải bằng trình duyệt (không biết đường dẫn). */
  localPath: string;
  savedTo: FileSavedTo;
}

export interface LocalFileRef {
  id: string;
  localPath: string;
  mime: string;
}

export interface ShareFileRef extends LocalFileRef {
  /** Dùng cho fallback web (Web Share API). */
  url?: string;
  title?: string;
}

export interface Pt {
  isEmbedded(): boolean;
  configure(cfg: Partial<PtConfig>): void;
  getToken(opts?: { forceRefresh?: boolean }): Promise<string>;
  getAppType(): AppType;
  getAppCode(): PfrAppCode;
  /** Header cho REST: `Authorization` + `X-App-Type`. */
  authHeaders(): Promise<Record<string, string>>;
  onToken(handler: (token: string, appType: AppType) => void): () => void;
  on<T extends NativeToWebType>(type: T, handler: (msg: MessageOf<NativeToWeb, T>) => void): () => void;
  chooseImage(opts?: ChooseImageOptions): Promise<ChooseImageResult>;
  getLocation(): Promise<GeoPoint>;
  openRoom(roomId: string, buildingId?: string): boolean;
  /** Trong WebView: `nav:building` (màn tòa nhà native). Web thường: trả false (container tự mở trang web). */
  openBuilding(buildingId: string): boolean;
  openDeposit(depositId: string): boolean;
  downloadFile(req: DownloadRequest, opts?: DownloadOptions): Promise<DownloadResult>;
  openFile(file: LocalFileRef): boolean;
  shareFile(file: ShareFileRef): Promise<boolean>;
  setUnreadBadge(count: number): boolean;
  back(): boolean;
  close(): boolean;
  call(phone: string): boolean;
}

/** Đọc `exp` (giây) từ JWT mà KHÔNG verify (chỉ để biết lúc nào xin token mới). */
export function readJwtExp(token: string): number | null {
  const part = token.split('.')[1];
  if (!part || typeof atob !== 'function') return null;
  try {
    const b64 = part.replace(/-/g, '+').replace(/_/g, '/');
    const padded = b64 + '='.repeat((4 - (b64.length % 4)) % 4);
    const payload: unknown = JSON.parse(atob(padded));
    if (typeof payload === 'object' && payload !== null) {
      const exp = (payload as Record<string, unknown>)['exp'];
      return typeof exp === 'number' ? exp : null;
    }
  } catch {
    // token không phải JWT chuẩn → coi như không biết hạn
  }
  return null;
}

/** Chỉ giữ chữ số và dấu + ở đầu (chống chèn ký tự lạ vào `tel:`). */
export function sanitizePhone(phone: string): string {
  const trimmed = phone.trim();
  const digits = trimmed.replace(/\D/g, '');
  if (!digits) return '';
  return trimmed.startsWith('+') ? `+${digits}` : digits;
}

/**
 * Đăng ký an toàn với trường hợp handler được gọi ĐỒNG BỘ ngay lúc đăng ký (có message đệm):
 * `end()` gọi bên trong handler vẫn huỷ đúng.
 */
function listen(handler: (m: NativeToWeb, end: () => void) => void, types: readonly NativeToWebType[]): () => void {
  let active = true;
  let off: (() => void) | null = null;
  const end = (): void => {
    active = false;
    off?.();
  };
  off = onNativeMessage((m) => {
    if (active) handler(m, end);
  }, types);
  if (!active) off();
  return end;
}

export function createPt(initial: Partial<PtConfig> = {}): Pt {
  let cfg: PtConfig = { ...DEFAULT_CONFIG, ...initial };

  // ---- trạng thái token: CHỈ trong bộ nhớ
  let token: string | null = null;
  let tokenExp: number | null = null;
  let appType: AppType | null = null;
  let pendingToken: Promise<string> | null = null;
  const tokenListeners = new Set<(t: string, a: AppType) => void>();
  let tokenSubscribed = false;
  let lastBadge: number | null = null;

  function ensureTokenSubscription(): void {
    if (tokenSubscribed || !(isInWebView() || isParentHost())) return;
    tokenSubscribed = true;
    onNativeMessage(
      (m) => {
        if (m.type !== 'auth:token') return;
        token = m.token;
        tokenExp = readJwtExp(m.token);
        appType = m.appType;
        for (const l of [...tokenListeners]) l(m.token, m.appType);
      },
      ['auth:token'],
    );
  }

  function tokenStillValid(): boolean {
    if (!token) return false;
    if (tokenExp === null) return true;
    return cfg.now() / 1000 < tokenExp - cfg.tokenRefreshSkewSec;
  }

  /** Gửi yêu cầu rồi chờ một message native loại `type`, có timeout. */
  function waitFor<T extends NativeToWebType>(type: T, timeoutMs: number, send: () => boolean): Promise<MessageOf<NativeToWeb, T>> {
    return new Promise((resolve, reject) => {
      let timer: ReturnType<typeof setTimeout> | undefined;
      const stop = listen(
        (m, end) => {
          clearTimeout(timer);
          end();
          resolve(m as MessageOf<NativeToWeb, T>);
        },
        [type],
      );
      timer = setTimeout(() => {
        stop();
        reject(new BridgeError('timeout'));
      }, timeoutMs);
      if (!send()) {
        clearTimeout(timer);
        stop();
        reject(new BridgeError('not_supported', 'Không gửi được message sang native'));
      }
    });
  }

  const pt: Pt = {
    isEmbedded: () => isInWebView(),

    configure(next) {
      cfg = { ...cfg, ...next };
    },

    async getToken(opts) {
      // WebView (app) và iframe có trang cha đưa token (D-056) dùng chung hợp đồng auth:expired → auth:token.
      // Khách chưa đăng nhập trong app (D-057) → token theo phiên web như web thường.
      if ((!isInWebView() && !isParentHost()) || isWebSessionAuth()) {
        if (!cfg.webTokenProvider) throw new BridgeError('not_supported', 'Chưa cấu hình webTokenProvider');
        return cfg.webTokenProvider();
      }
      ensureTokenSubscription();
      if (!opts?.forceRefresh && tokenStillValid() && token) return token;
      if (pendingToken) return pendingToken;
      // Hợp đồng không có "auth:request": Tech Lead chốt dùng `auth:expired` làm yêu cầu xin token
      // ("web chưa có / không còn token dùng được → native gửi auth:token").
      pendingToken = waitFor('auth:token', cfg.tokenTimeoutMs, () => postToNative({ type: 'auth:expired' }))
        .then((m) => m.token)
        .finally(() => {
          pendingToken = null;
        });
      return pendingToken;
    },

    getAppType: () => appType ?? cfg.webAppType,
    getAppCode: () => PFR_APP_CODE[appType ?? cfg.webAppType],

    async authHeaders() {
      const t = await pt.getToken();
      return { Authorization: `Bearer ${t}`, [APP_TYPE_HEADER]: pt.getAppCode() };
    },

    onToken(handler) {
      ensureTokenSubscription();
      tokenListeners.add(handler);
      if (token && appType) handler(token, appType);
      return () => {
        tokenListeners.delete(handler);
      };
    },

    on(type, handler) {
      return onNativeMessage(
        (m) => {
          if (m.type === type) handler(m as MessageOf<NativeToWeb, typeof type>);
        },
        [type],
      );
    },

    chooseImage(opts = {}) {
      const kind: MediaKind = opts.kind ?? 'image';
      const max = Math.max(1, Math.floor(opts.max ?? 1));
      if (isInWebView()) return chooseNative(kind, max, opts.conversationId);
      return chooseWeb(opts.accept ?? (kind === 'image' ? 'image/*' : 'video/*'), max);
    },

    getLocation() {
      if (isInWebView()) {
        return waitFor('location:result', cfg.locationTimeoutMs, () => postToNative({ type: 'location:request' })).then(
          ({ lat, lng, accuracy }) => ({ lat, lng, accuracy }),
        );
      }
      return locateWeb(cfg.locationTimeoutMs);
    },

    openRoom(roomId, buildingId) {
      if (!roomId) return false;
      if (isInWebView()) {
        return postToNative(buildingId ? { type: 'nav:room', roomId, buildingId } : { type: 'nav:room', roomId });
      }
      return openWindow(ROOM_WEB_URL(roomId));
    },

    openBuilding(buildingId) {
      if (!buildingId || !isInWebView()) return false;
      return postToNative({ type: 'nav:building', buildingId });
    },

    openDeposit(depositId) {
      if (!depositId) return false;
      if (isInWebView()) return postToNative({ type: 'nav:deposit', depositId });
      return cfg.depositWebUrl ? openWindow(cfg.depositWebUrl(depositId)) : false;
    },

    downloadFile(req, opts = {}) {
      if (isInWebView()) return downloadNative(req, opts);
      try {
        return Promise.resolve(downloadWeb(req));
      } catch (err) {
        return Promise.reject(err);
      }
    },

    openFile(file) {
      if (isInWebView()) {
        return postToNative({ type: 'file:open', id: file.id, localPath: file.localPath, mime: file.mime });
      }
      return file.localPath ? openWindow(file.localPath) : false;
    },

    async shareFile(file) {
      if (isInWebView()) {
        return postToNative({ type: 'file:share', id: file.id, localPath: file.localPath, mime: file.mime });
      }
      const nav = typeof navigator === 'undefined' ? undefined : navigator;
      if (!nav || typeof nav.share !== 'function' || !file.url) return false;
      try {
        await nav.share({ url: file.url, title: file.title });
        return true;
      } catch {
        return false; // người dùng huỷ hoặc trình duyệt từ chối
      }
    },

    setUnreadBadge(count) {
      const n = Math.max(0, Math.floor(Number.isFinite(count) ? count : 0));
      if (n === lastBadge) return true;
      if (isInWebView()) {
        const ok = postToNative({ type: 'unread:count', count: n });
        if (ok) lastBadge = n;
        return ok;
      }
      const nav = typeof navigator === 'undefined' ? undefined : (navigator as Navigator & BadgeNavigator);
      if (nav && typeof nav.setAppBadge === 'function') {
        lastBadge = n;
        const p = n > 0 ? nav.setAppBadge(n) : nav.clearAppBadge?.();
        p?.catch(() => undefined);
        return true;
      }
      return false;
    },

    back() {
      if (isInWebView()) return postToNative({ type: 'nav:back' });
      if (typeof history === 'undefined') return false;
      history.back();
      return true;
    },

    close() {
      if (isInWebView()) return postToNative({ type: 'nav:close' });
      return false; // web thường: không tự đóng tab
    },

    call(phone) {
      const clean = sanitizePhone(phone);
      if (!clean) return false;
      if (isInWebView()) return postToNative({ type: 'nav:call', phone: clean });
      if (typeof location === 'undefined') return false;
      location.href = `tel:${clean}`;
      return true;
    },
  };

  // ---------------------------------------------------------------- đường native

  /**
   * `media:cancel` đến khi KHÔNG có lượt chọn nào đang chờ (vd native báo trễ sau khi web đã kết thúc theo `mediaIdleMs`)
   * phải bị nuốt, nếu không bridge sẽ đệm lại và kết thúc nhầm lượt chọn kế tiếp.
   */
  let cancelSinkOff: (() => void) | null = null;
  function ensureCancelSink(): void {
    if (!cancelSinkOff) cancelSinkOff = onNativeMessage(() => undefined, ['media:cancel']);
  }

  function chooseNative(kind: MediaKind, max: number, conversationId?: string): Promise<ChooseImageResult> {
    ensureCancelSink();
    return new Promise((resolve) => {
      const items: PickedMedia[] = [];
      let idleTimer: ReturnType<typeof setTimeout> | undefined;
      let totalTimer: ReturnType<typeof setTimeout> | undefined;
      let settled = false;
      let stop: () => void = () => undefined;
      const finish = (cancel?: { reason: MediaCancelReason; message?: string }): void => {
        if (settled) return;
        settled = true;
        clearTimeout(idleTimer);
        clearTimeout(totalTimer);
        stop();
        resolve(cancel ? { source: 'native', items, cancel } : { source: 'native', items });
      };
      // Gửi yêu cầu TRƯỚC khi nghe để không nhận nhầm media:picked cũ còn trong buffer.
      const sent = postToNative({ type: 'media:pick', kind, max, ...(conversationId ? { conversationId } : {}) });
      if (!sent) {
        finish();
        return;
      }
      stop = listen(
        (m) => {
          if (m.type === 'media:cancel') {
            if (m.kind !== undefined && m.kind !== kind) return;
            finish({ reason: m.reason ?? 'cancelled', ...(m.message ? { message: m.message } : {}) });
            return;
          }
          if (m.type !== 'media:picked' || m.kind !== kind) return;
          items.push({
            attachmentId: m.attachmentId,
            key: m.key,
            kind: m.kind,
            ...(m.thumbKey === undefined ? {} : { thumbKey: m.thumbKey }),
          });
          clearTimeout(idleTimer);
          if (items.length >= max) finish();
          else idleTimer = setTimeout(() => finish(), cfg.mediaIdleMs);
        },
        ['media:picked', 'media:cancel'],
      );
      // Native cũ (BRIDGE_VERSION < 4) không gửi `media:cancel` → hết giờ thì trả danh sách hiện có (có thể rỗng).
      if (!settled) totalTimer = setTimeout(() => finish(), cfg.mediaTimeoutMs);
    });
  }

  function downloadNative(req: DownloadRequest, opts: DownloadOptions): Promise<DownloadResult> {
    return new Promise((resolve, reject) => {
      if (opts.signal?.aborted) {
        reject(new BridgeError('aborted'));
        return;
      }
      let retried = false;
      let settled = false;
      let stop: () => void = () => undefined;
      const settle = (fn: () => void): void => {
        if (settled) return;
        settled = true;
        stop();
        opts.signal?.removeEventListener('abort', onAbort);
        fn();
      };
      const onAbort = (): void => settle(() => reject(new BridgeError('aborted')));
      const send = (url: string): boolean =>
        postToNative({
          type: 'file:download',
          id: req.id,
          url,
          fileName: req.fileName,
          mime: req.mime,
          kind: req.kind,
          ...(req.sizeBytes === undefined ? {} : { sizeBytes: req.sizeBytes }),
        });

      stop = listen(
        (m) => {
          if (settled || !('id' in m) || m.id !== req.id) return;
          if (m.type === 'file:progress') {
            opts.onProgress?.(Math.min(100, Math.max(0, m.percent)));
          } else if (m.type === 'file:done') {
            const { id, localPath, savedTo } = m;
            settle(() => resolve({ id, source: 'native', localPath, savedTo }));
          } else if (m.type === 'file:error') {
            const reason = m.reason;
            if (reason === 'expired_url' && opts.refreshUrl && !retried) {
              retried = true;
              opts
                .refreshUrl()
                .then((fresh) => {
                  if (!settled && !send(fresh)) throw new BridgeError('unknown');
                })
                .catch(() => settle(() => reject(new BridgeError('expired_url'))));
              return;
            }
            settle(() => reject(new BridgeError(reason)));
          }
        },
        ['file:progress', 'file:done', 'file:error'],
      );
      if (settled) return;
      opts.signal?.addEventListener('abort', onAbort);
      if (!send(req.url)) settle(() => reject(new BridgeError('unknown', 'Không gửi được file:download')));
    });
  }

  // Đăng ký nhận auth:token ngay khi tạo (nếu đang trong WebView) để không lỡ token native gửi sớm.
  ensureTokenSubscription();

  return pt;
}

// ---------------------------------------------------------------- fallback web

interface BadgeNavigator {
  setAppBadge?: (n?: number) => Promise<void>;
  clearAppBadge?: () => Promise<void>;
}

function openWindow(url: string): boolean {
  if (typeof window === 'undefined' || typeof window.open !== 'function') return false;
  window.open(url, '_blank', 'noopener');
  return true;
}

function chooseWeb(accept: string, max: number): Promise<ChooseImageResult> {
  return new Promise((resolve) => {
    if (typeof document === 'undefined') {
      resolve({ source: 'web', files: [] });
      return;
    }
    const input = document.createElement('input');
    input.type = 'file';
    input.accept = accept;
    input.multiple = max > 1;
    input.style.display = 'none';
    let settled = false;
    const done = (files: File[]): void => {
      if (settled) return;
      settled = true;
      input.remove();
      resolve({ source: 'web', files: files.slice(0, max) });
    };
    input.addEventListener('change', () => done(input.files ? Array.from(input.files) : []));
    input.addEventListener('cancel', () => done([]));
    document.body.appendChild(input);
    input.click();
  });
}

function locateWeb(timeoutMs: number): Promise<GeoPoint> {
  return new Promise((resolve, reject) => {
    const geo = typeof navigator === 'undefined' ? undefined : navigator.geolocation;
    if (!geo) {
      reject(new BridgeError('not_supported'));
      return;
    }
    geo.getCurrentPosition(
      (pos) => resolve({ lat: pos.coords.latitude, lng: pos.coords.longitude, accuracy: pos.coords.accuracy }),
      (err) => {
        const code: BridgeErrorCode = err.code === 1 ? 'permission_denied' : err.code === 3 ? 'timeout' : 'unknown';
        reject(new BridgeError(code));
      },
      { enableHighAccuracy: true, timeout: timeoutMs, maximumAge: 60_000 },
    );
  });
}

function downloadWeb(req: DownloadRequest): DownloadResult {
  if (typeof document === 'undefined') throw new BridgeError('not_supported');
  const a = document.createElement('a');
  a.href = req.url;
  a.download = req.fileName;
  a.rel = 'noopener';
  a.style.display = 'none';
  document.body.appendChild(a);
  a.click();
  a.remove();
  return { id: req.id, source: 'web', localPath: '', savedTo: 'files' };
}

/** Instance dùng chung cho toàn app. */
export const pt: Pt = createPt();
