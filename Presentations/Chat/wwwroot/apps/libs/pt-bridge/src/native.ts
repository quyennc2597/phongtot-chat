/**
 * Helper cho phía REACT NATIVE (không import 'react-native' để package vẫn thuần TS).
 *
 *   import { decodeWebToNative, encodeNativeToWeb, buildInjectedJavaScriptBeforeContentLoaded } from '@phongtot/pt-bridge/native';
 *
 *   <WebView
 *     injectedJavaScriptBeforeContentLoaded={buildInjectedJavaScriptBeforeContentLoaded({ platform: Platform.OS })}
 *     onMessage={(e) => { const msg = decodeWebToNative(e.nativeEvent.data); if (msg) handle(msg); }}
 *   />
 *   webViewRef.current?.injectJavaScript(encodeNativeToWeb({ type: 'auth:token', token, appType: 'broker' }));
 */
import { isNativeToWeb, isWebToNative, parseMessage } from './guards';
import type { AppType, NativeToWeb, PfrAppCode, WebToNative } from './types';

export { isAppType, isNativeToWeb, isWebToNative } from './guards';
// Phía RN chỉ cần import '@phongtot/pt-bridge/native' (không kéo kiểu DOM của bridge.ts).
export * from './types';

/**
 * Phiên bản giao thức bridge. Tăng khi thêm sự kiện/trường (không phá vỡ).
 *  1: hợp đồng PROMPT mục 12.
 *  2: thêm `media:pick.conversationId?` (19/11/2026).
 *  3: thêm appType `admin` (app Phòng Tốt for Work, WebView mở /admin/) (08/12/2026).
 *  4: thêm `media:cancel` (native → web: huỷ chọn / upload lỗi) và `nav:building` (web → native: mở màn tòa nhà) (08/12/2026).
 *  5: thêm `chat:open.targetPhone?` (app gửi số điện thoại môi giới; server tra ra đúng một môi giới) (09/12/2026).
 *  6: thêm `chat:open.targetAppType?` (`broker` | `host`: app chỉ định vai trò người nhận theo `targetUserName`) (15/12/2026).
 *  7: thêm `chat:open.buildingId?` (mở chat từ màn tòa nhà, ngữ cảnh tòa nhà) (16/12/2026).
 */
export const BRIDGE_VERSION = 7;

/**
 * Parse `event.nativeEvent.data` của `onMessage`. Trả `null` nếu không đúng hợp đồng
 * (native PHẢI bỏ qua message null — không thực thi gì).
 */
export function decodeWebToNative(data: unknown): WebToNative | null {
  return parseMessage(data, isWebToNative);
}

/** Parse message native → web (dùng khi test/ghi log phía native). */
export function decodeNativeToWeb(data: unknown): NativeToWeb | null {
  return parseMessage(data, isNativeToWeb);
}

/**
 * Tạo đoạn JS để truyền vào `webViewRef.current.injectJavaScript(...)`.
 * JSON được nhúng dưới dạng chuỗi JS đã escape (an toàn với `</script>`, U+2028/2029).
 * Ném lỗi nếu message sai hợp đồng — lỗi lập trình phía native, nên phát hiện sớm.
 */
export function encodeNativeToWeb(msg: NativeToWeb): string {
  if (!isNativeToWeb(msg))
    throw new TypeError(`pt-bridge: message native→web sai hợp đồng (type=${String((msg as { type?: unknown }).type)})`);
  const literal = toJsStringLiteral(JSON.stringify(msg));
  // Nếu web chưa sẵn sàng thì đệm vào hàng đợi; `true;` ở cuối là yêu cầu của react-native-webview.
  return (
    '(function(){try{var d=' +
    literal +
    ';if(typeof window.__ptBridgeReceive==="function"){window.__ptBridgeReceive(d);}' +
    'else{(window.__ptBridgeQueue=window.__ptBridgeQueue||[]).push(d);}}catch(e){}})();true;'
  );
}

/** Chuỗi JSON → literal chuỗi JS an toàn để nhúng vào mã. */
export function toJsStringLiteral(s: string): string {
  return JSON.stringify(s)
    .replace(/</g, '\\u003c')
    .replace(/>/g, '\\u003e')
    .replace(/\u2028/g, '\\u2028')
    .replace(/\u2029/g, '\\u2029');
}

export interface InjectedScriptOptions {
  platform?: 'ios' | 'android' | string;
  appVersion?: string;
  /** Gắn class `pt-embed` lên <html> để CSS có thể ẩn tab bar web ngay từ đầu. Mặc định true. */
  markEmbedded?: boolean;
}

/**
 * Script mẫu cho `injectedJavaScriptBeforeContentLoaded`:
 *  - tạo hàng đợi `window.__ptBridgeQueue` + hàm `window.__ptBridgeReceive` tạm (đệm message
 *    đến trước khi Angular khởi động; pt-bridge web sẽ thay hàm này và xử lý hàng đợi),
 *  - gắn `window.__PT_EMBED__ = { platform, appVersion, bridgeVersion }`.
 * KHÔNG chèn token vào đây (token chỉ đi qua message `auth:token`).
 */
export function buildInjectedJavaScriptBeforeContentLoaded(opts: InjectedScriptOptions = {}): string {
  const info = {
    platform: opts.platform === 'ios' || opts.platform === 'android' ? opts.platform : undefined,
    appVersion: typeof opts.appVersion === 'string' ? opts.appVersion.slice(0, 32) : undefined,
    bridgeVersion: BRIDGE_VERSION,
  };
  const mark = opts.markEmbedded !== false;
  return (
    '(function(){' +
    'if(window.__PT_EMBED__){return;}' +
    'window.__PT_EMBED__=JSON.parse(' +
    toJsStringLiteral(JSON.stringify(info)) +
    ');' +
    'window.__ptBridgeQueue=window.__ptBridgeQueue||[];' +
    'if(typeof window.__ptBridgeReceive!=="function"){window.__ptBridgeReceive=function(d){window.__ptBridgeQueue.push(d);};}' +
    (mark ? 'try{document.documentElement.classList.add("pt-embed");}catch(e){}' : '') +
    '})();true;'
  );
}

/** appType bridge → mã pfr-api (để native gắn header `X-App-Type` khi tự gọi API chat). */
export function toPfrAppCode(appType: AppType): PfrAppCode {
  switch (appType) {
    case 'broker':
      return 'PFP';
    case 'host':
      return 'PFH';
    case 'admin':
      return 'PFW';
    default:
      return 'PFR';
  }
}

/** Suy appType bridge từ mã app của pfr-api (PFR/PFP/PFH/PFW). Mã lạ → null. */
export function fromPfrAppCode(code: string): AppType | null {
  switch (code.toUpperCase()) {
    case 'PFR':
      return 'customer';
    case 'PFP':
      return 'broker';
    case 'PFH':
      return 'host';
    case 'PFW':
      return 'admin';
    default:
      return null;
  }
}

/**
 * Kiểm tra URL WebView muốn mở có thuộc domain chat không (dùng trong `onShouldStartLoadWithRequest`).
 * Ví dụ: isAllowedChatUrl(req.url, ['https://chat.phongtot.com'])
 */
export function isAllowedChatUrl(url: string, allowedOrigins: readonly string[]): boolean {
  const m = /^(https?:\/\/[^/?#]+)/i.exec(url);
  if (!m || !m[1]) return url === 'about:blank';
  const origin = m[1].toLowerCase();
  return allowedOrigins.some((o) => o.toLowerCase() === origin);
}
