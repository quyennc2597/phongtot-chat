/**
 * Lớp vận chuyển phía WEB (chạy trong chat-web / WebView).
 *
 * Gửi:   window.ReactNativeWebView.postMessage(JSON.stringify(msg))
 * Nhận:  native gọi `window.__ptBridgeReceive(json)` qua `webViewRef.injectJavaScript(...)`
 *        (xem `encodeNativeToWeb` trong native.ts). Trước khi web khởi động xong, script
 *        `injectedJavaScriptBeforeContentLoaded` đệm message vào `window.__ptBridgeQueue`.
 *        Ngoài ra vẫn nghe sự kiện `message` trên window/document (tương thích
 *        `webViewRef.postMessage` cũ) nhưng CHỈ nhận khi origin hợp lệ và không đến từ iframe.
 *
 * Mọi message nhận được đều qua type guard `isNativeToWeb`; message lạ bị bỏ qua.
 */
import { isNativeToWeb, isWebToNative, parseMessage } from './guards';
import type { NativeToWeb, NativeToWebType, WebToNative } from './types';

export interface ReactNativeWebViewLike {
  postMessage(data: string): void;
}

/** Thông tin native gắn sẵn qua injectedJavaScriptBeforeContentLoaded (KHÔNG chứa token). */
export interface PtEmbedInfo {
  platform?: 'ios' | 'android';
  appVersion?: string;
  bridgeVersion?: number;
}

declare global {
  interface Window {
    ReactNativeWebView?: ReactNativeWebViewLike;
    __ptBridgeReceive?: (data: unknown) => void;
    __ptBridgeQueue?: unknown[];
    __PT_EMBED__?: PtEmbedInfo;
  }
}

export type NativeMessageHandler = (msg: NativeToWeb) => void;

export interface BridgeOptions {
  /** Origin được phép gửi `message` event (ngoài origin của trang và origin rỗng do native inject). */
  allowedOrigins?: readonly string[];
  /** In cảnh báo khi bỏ qua message lạ (chỉ bật khi dev). */
  debug?: boolean;
}

const MAX_BUFFER = 50;
const BUFFER_TTL_MS = 60_000;

interface HandlerEntry {
  handler: NativeMessageHandler;
  types: ReadonlySet<NativeToWebType> | null;
}

interface Buffered {
  msg: NativeToWeb;
  at: number;
}

const handlers = new Set<HandlerEntry>();
let buffer: Buffered[] = [];
let listening = false;
let options: BridgeOptions = {};
let detachDomListeners: (() => void) | null = null;

/**
 * Chế độ "trang cha" (D-056): chat-web nằm trong iframe của website khác (`?auth=parent`), trang cha đưa token như app mobile.
 * Chỉ nhận từ ĐÚNG `window.parent` các loại dưới đây; chỉ gửi ra trang cha `auth:expired` (không chứa dữ liệu).
 * Site nào được nhúng do server quyết định (CSP `frame-ancestors`).
 */
const PARENT_IN_TYPES: ReadonlySet<NativeToWebType> = new Set<NativeToWebType>(['auth:token', 'chat:open']);
const PARENT_OUT_TYPES: ReadonlySet<WebToNative['type']> = new Set<WebToNative['type']>(['auth:expired']);
let parentHost = false;
/** Origin của trang cha, biết sau message hợp lệ đầu tiên; trước đó gửi '*' (message không chứa dữ liệu). */
let parentOrigin: string | null = null;

/**
 * Bật chế độ trang cha. Chỉ bật khi trang thật sự nằm trong iframe. Trả `true` nếu đã bật.
 * Gọi MỘT lần lúc khởi động, trước khi cần token.
 */
export function enableParentHost(): boolean {
  const win = getWindow();
  parentHost = Boolean(win && win.parent && win.parent !== win && !getReactNativeWebView());
  return parentHost;
}

/** true khi token do trang cha (iframe) cung cấp qua postMessage. */
export function isParentHost(): boolean {
  return parentHost;
}

/**
 * Khách CHƯA đăng nhập trong app (D-057): app mở WebView với `?guest=1` và không có token → token lấy từ phiên web
 * (khách vãng lai, cookie) thay vì `auth:token` của native. Các tính năng native khác (chọn ảnh, mở màn phòng…) giữ nguyên.
 */
let webSessionAuth = false;

/** Bật lấy token theo phiên web dù đang trong WebView. Chỉ gọi khi app không có token. */
export function enableWebSessionAuth(): void {
  webSessionAuth = true;
}

/** Đang lấy token theo phiên web (khách vãng lai trong app). */
export function isWebSessionAuth(): boolean {
  return webSessionAuth;
}

function getWindow(): Window | undefined {
  return typeof window === 'undefined' ? undefined : window;
}

/** Cấu hình bridge (gọi 1 lần khi khởi động app, không bắt buộc). */
export function configureBridge(opts: BridgeOptions): void {
  options = { ...options, ...opts };
}

/** Lấy đối tượng `ReactNativeWebView` nếu đang chạy trong react-native-webview. */
export function getReactNativeWebView(): ReactNativeWebViewLike | null {
  const rn = getWindow()?.ReactNativeWebView;
  return rn && typeof rn.postMessage === 'function' ? rn : null;
}

/** true nếu chat-web đang chạy bên trong WebView của app React Native. */
export function isInWebView(): boolean {
  return getReactNativeWebView() !== null;
}

/** Thông tin môi trường native (nếu có). */
export function getEmbedInfo(): PtEmbedInfo | null {
  return getWindow()?.__PT_EMBED__ ?? null;
}

/**
 * Gửi message sang native. Trả `false` nếu không ở trong WebView hoặc message sai hợp đồng.
 */
export function postToNative(msg: WebToNative): boolean {
  const rn = getReactNativeWebView();
  if (!rn) return postToParent(msg);
  if (!isWebToNative(msg)) {
    warn('postToNative: message sai hợp đồng, không gửi', msg);
    return false;
  }
  rn.postMessage(JSON.stringify(msg));
  return true;
}

/** Chế độ trang cha: chỉ gửi các loại trong PARENT_OUT_TYPES; loại khác trả false để web dùng cách web thường. */
function postToParent(msg: WebToNative): boolean {
  const win = getWindow();
  if (!parentHost || !win || !PARENT_OUT_TYPES.has(msg.type) || !isWebToNative(msg)) return false;
  win.parent.postMessage({ ...msg }, parentOrigin ?? '*');
  return true;
}

/**
 * Đăng ký nhận message từ native. Trả về hàm huỷ đăng ký.
 *
 * `types`: chỉ nhận các loại này (bỏ trống = mọi loại).
 * Message đến khi CHƯA có handler nào quan tâm loại đó được đệm (tối đa 50, hạn 60 giây)
 * và giao cho handler quan tâm đầu tiên đăng ký sau đó (giao 1 lần) — để `chat:open`,
 * `auth:token` gửi trước khi Angular khởi động xong không bị mất.
 * Lưu ý: handler có thể được gọi ĐỒNG BỘ ngay trong lúc gọi hàm này (khi có message đệm).
 */
export function onNativeMessage(handler: NativeMessageHandler, types?: readonly NativeToWebType[]): () => void {
  ensureListening();
  const entry: HandlerEntry = { handler, types: types && types.length > 0 ? new Set(types) : null };
  handlers.add(entry);
  if (buffer.length > 0) {
    const now = Date.now();
    const keep: Buffered[] = [];
    const deliver: NativeToWeb[] = [];
    for (const b of buffer) {
      if (now - b.at > BUFFER_TTL_MS) continue;
      if (wants(entry, b.msg)) deliver.push(b.msg);
      else keep.push(b);
    }
    buffer = keep;
    for (let i = 0; i < deliver.length; i++) {
      if (!handlers.has(entry)) {
        // Handler đã tự huỷ trong lúc nhận (vd waitFor) → trả phần chưa giao về buffer.
        const rest: Buffered[] = deliver.slice(i).map((msg) => ({ msg, at: now }));
        buffer = [...rest, ...buffer];
        break;
      }
      safeCall(handler, deliver[i] as NativeToWeb);
    }
  }
  return () => {
    handlers.delete(entry);
  };
}

/**
 * Điểm vào duy nhất cho dữ liệu thô từ native: parse + validate + phát cho handler.
 * Export để test và để native có thể gọi trực tiếp qua `window.__ptBridgeReceive`.
 */
export function receiveFromNative(raw: unknown): boolean {
  const msg = parseMessage(raw, isNativeToWeb);
  if (!msg) {
    warn('Bỏ qua message không đúng hợp đồng', raw);
    return false;
  }
  const targets = [...handlers].filter((e) => wants(e, msg));
  if (targets.length === 0) {
    buffer.push({ msg, at: Date.now() });
    if (buffer.length > MAX_BUFFER) buffer.shift();
    return true;
  }
  for (const e of targets) {
    if (handlers.has(e)) safeCall(e.handler, msg);
  }
  return true;
}

function wants(entry: HandlerEntry, msg: NativeToWeb): boolean {
  return entry.types === null || entry.types.has(msg.type);
}

/** Kiểm tra origin của `MessageEvent`. */
export function isTrustedMessageEvent(ev: MessageEvent, win: Window | undefined = getWindow()): boolean {
  // Message đến từ iframe/cửa sổ khác: source là window khác → từ chối.
  if (ev.source && win && ev.source !== win) return false;
  const origin = ev.origin ?? '';
  if (origin === '' || origin === 'null') return true; // native inject (react-native-webview) không có origin
  if (win && origin === win.location.origin) return true;
  return (options.allowedOrigins ?? []).includes(origin);
}

function ensureListening(): void {
  if (listening) return;
  const win = getWindow();
  if (!win) return;
  listening = true;

  // 1) Kênh chính: hàm toàn cục native gọi qua injectJavaScript.
  const queued = Array.isArray(win.__ptBridgeQueue) ? win.__ptBridgeQueue : [];
  win.__ptBridgeReceive = (data: unknown) => {
    receiveFromNative(data);
  };
  win.__ptBridgeQueue = [];
  for (const q of queued) receiveFromNative(q);

  // 2) Kênh tương thích: MessageEvent (iOS bắn trên window, Android bắn trên document).
  const onMessage = (ev: Event) => {
    const me = ev as MessageEvent;
    if (parentHost && me.source === win.parent && me.source !== win) {
      receiveFromParent(me);
      return;
    }
    if (!isTrustedMessageEvent(me, win)) {
      warn('Bỏ qua message từ origin không tin cậy', me.origin);
      return;
    }
    receiveFromNative(me.data);
  };
  win.addEventListener('message', onMessage);
  const doc = typeof document === 'undefined' ? undefined : document;
  doc?.addEventListener('message', onMessage);
  detachDomListeners = () => {
    win.removeEventListener('message', onMessage);
    doc?.removeEventListener('message', onMessage);
  };
}

/** Message từ trang cha (chế độ iframe): chỉ nhận `auth:token`, `chat:open`; nhớ origin để trả lời đúng trang cha. */
function receiveFromParent(me: MessageEvent): void {
  const origin = me.origin ?? '';
  if (!origin || origin === 'null' || (parentOrigin !== null && origin !== parentOrigin)) {
    warn('Bỏ qua message trang cha: origin không hợp lệ', origin);
    return;
  }
  const msg = parseMessage(me.data, isNativeToWeb);
  if (!msg || !PARENT_IN_TYPES.has(msg.type)) {
    warn('Bỏ qua message trang cha không được phép', msg?.type);
    return;
  }
  parentOrigin = origin;
  receiveFromNative(msg);
}

function safeCall(h: NativeMessageHandler, m: NativeToWeb): void {
  try {
    h(m);
  } catch (err) {
    warn('Handler pt-bridge ném lỗi', err);
  }
}

function warn(text: string, detail?: unknown): void {
  if (options.debug && typeof console !== 'undefined') {
    // Không log token: chỉ in type nếu là message hợp lệ.
    console.warn(`[pt-bridge] ${text}`, typeof detail === 'object' && detail !== null ? '(object)' : detail);
  }
}

/** CHỈ dùng trong unit test: xoá toàn bộ trạng thái module. */
export function __resetBridgeForTests(): void {
  handlers.clear();
  buffer = [];
  options = {};
  detachDomListeners?.();
  detachDomListeners = null;
  listening = false;
  parentHost = false;
  parentOrigin = null;
  webSessionAuth = false;
  const win = getWindow();
  if (win) {
    delete win.__ptBridgeReceive;
    delete win.__ptBridgeQueue;
  }
}
