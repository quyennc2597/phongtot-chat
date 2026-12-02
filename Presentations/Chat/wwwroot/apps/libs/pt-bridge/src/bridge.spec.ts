import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  __resetBridgeForTests,
  configureBridge,
  isInWebView,
  isTrustedMessageEvent,
  onNativeMessage,
  postToNative,
  receiveFromNative,
} from './bridge';
import { encodeNativeToWeb } from './native';
import type { NativeToWeb } from './types';

function installWebView() {
  const postMessage = vi.fn<(data: string) => void>();
  window.ReactNativeWebView = { postMessage };
  return postMessage;
}

afterEach(() => {
  __resetBridgeForTests();
  delete window.ReactNativeWebView;
});

describe('phát hiện WebView', () => {
  it('false khi không có window.ReactNativeWebView', () => {
    expect(isInWebView()).toBe(false);
    expect(postToNative({ type: 'nav:back' })).toBe(false);
  });

  it('postToNative gửi JSON khi trong WebView', () => {
    const post = installWebView();
    expect(postToNative({ type: 'nav:room', roomId: 'R1' })).toBe(true);
    expect(JSON.parse(post.mock.calls[0]?.[0] ?? '')).toEqual({ type: 'nav:room', roomId: 'R1' });
  });

  it('không gửi message sai hợp đồng', () => {
    const post = installWebView();
    // @ts-expect-error cố tình sai kiểu
    expect(postToNative({ type: 'nav:room' })).toBe(false);
    expect(post).not.toHaveBeenCalled();
  });
});

describe('onNativeMessage', () => {
  it('nhận message hợp lệ, bỏ qua message lạ, trả hàm huỷ', () => {
    const got: NativeToWeb[] = [];
    const off = onNativeMessage((m) => got.push(m));
    expect(receiveFromNative('{"type":"app:foreground"}')).toBe(true);
    expect(receiveFromNative({ type: 'evil', payload: 1 })).toBe(false);
    expect(receiveFromNative('not-json')).toBe(false);
    off();
    receiveFromNative({ type: 'app:background' });
    expect(got).toEqual([{ type: 'app:foreground' }]);
  });

  it('lọc theo types', () => {
    const got: string[] = [];
    onNativeMessage((m) => got.push(m.type), ['chat:open']);
    onNativeMessage(() => undefined); // handler nhận mọi loại để không bị đệm
    receiveFromNative({ type: 'app:foreground' });
    receiveFromNative({ type: 'chat:open', conversationId: 'c1' });
    expect(got).toEqual(['chat:open']);
  });

  it('đệm message đến trước và giao cho handler quan tâm đăng ký sau', () => {
    const tokens: string[] = [];
    const opens: string[] = [];
    receiveFromNative({ type: 'auth:token', token: 't1', appType: 'customer' });
    receiveFromNative({ type: 'chat:open', roomId: 'R9' });
    onNativeMessage((m) => m.type === 'auth:token' && tokens.push(m.token), ['auth:token']);
    // chat:open vẫn còn đệm dù đã có handler khác đăng ký trước
    onNativeMessage((m) => m.type === 'chat:open' && opens.push(m.roomId ?? ''), ['chat:open']);
    expect(tokens).toEqual(['t1']);
    expect(opens).toEqual(['R9']);
  });

  it('xử lý hàng đợi __ptBridgeQueue do script inject tạo trước khi web khởi động', () => {
    window.__ptBridgeQueue = [JSON.stringify({ type: 'chat:open', conversationId: 'c7' })];
    const got: NativeToWeb[] = [];
    onNativeMessage((m) => got.push(m));
    expect(got).toEqual([{ type: 'chat:open', conversationId: 'c7' }]);
    expect(typeof window.__ptBridgeReceive).toBe('function');
  });

  it('chạy được đoạn JS sinh bởi encodeNativeToWeb', () => {
    const got: NativeToWeb[] = [];
    onNativeMessage((m) => got.push(m));
    // eslint-disable-next-line no-new-func -- mô phỏng injectJavaScript của react-native-webview
    new Function(encodeNativeToWeb({ type: 'file:progress', id: 'f</script>', percent: 10 }))();
    expect(got).toEqual([{ type: 'file:progress', id: 'f</script>', percent: 10 }]);
  });

  it('nhận MessageEvent không origin (native) nhưng bỏ qua origin lạ', () => {
    const got: NativeToWeb[] = [];
    onNativeMessage((m) => got.push(m));
    window.dispatchEvent(new MessageEvent('message', { data: '{"type":"app:foreground"}' }));
    window.dispatchEvent(new MessageEvent('message', { data: '{"type":"app:background"}', origin: 'https://evil.example' }));
    expect(got).toEqual([{ type: 'app:foreground' }]);
  });
});

describe('isTrustedMessageEvent', () => {
  it('chấp nhận origin trong allowedOrigins', () => {
    configureBridge({ allowedOrigins: ['https://chat.phongtot.com'] });
    const ev = new MessageEvent('message', { data: '', origin: 'https://chat.phongtot.com' });
    expect(isTrustedMessageEvent(ev)).toBe(true);
  });

  it('từ chối message đến từ cửa sổ khác (iframe)', () => {
    const other = {} as Window;
    const ev = new MessageEvent('message', { data: '', origin: '' });
    Object.defineProperty(ev, 'source', { value: other });
    expect(isTrustedMessageEvent(ev)).toBe(false);
  });
});
