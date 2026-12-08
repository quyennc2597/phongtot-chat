import { describe, expect, it } from 'vitest';
import {
  buildInjectedJavaScriptBeforeContentLoaded,
  decodeNativeToWeb,
  decodeWebToNative,
  encodeNativeToWeb,
  fromPfrAppCode,
  isAllowedChatUrl,
  toJsStringLiteral,
  toPfrAppCode,
} from './native';
import type { NativeToWeb } from './types';

describe('decodeWebToNative', () => {
  it('parse chuỗi từ onMessage', () => {
    expect(decodeWebToNative('{"type":"nav:room","roomId":"R1"}')).toEqual({ type: 'nav:room', roomId: 'R1' });
  });

  it('trả null với message lạ (native phải bỏ qua)', () => {
    expect(decodeWebToNative('{"type":"eval","code":"x"}')).toBeNull();
    expect(decodeWebToNative('garbage')).toBeNull();
    expect(decodeNativeToWeb('{"type":"nav:back"}')).toBeNull();
  });
});

describe('encodeNativeToWeb', () => {
  it('ném lỗi khi message sai hợp đồng', () => {
    expect(() => encodeNativeToWeb({ type: 'auth:token', token: '', appType: 'customer' })).toThrow(TypeError);
  });

  it('escape ký tự nguy hiểm và kết thúc bằng true;', () => {
    const js = encodeNativeToWeb({ type: 'file:done', id: '</script><b>', localPath: '/a b', savedTo: 'files' });
    expect(js).not.toContain('</script>');
    expect(js).not.toContain(' ');
    expect(js.endsWith('true;')).toBe(true);
  });

  it('đệm vào __ptBridgeQueue khi web chưa sẵn sàng', () => {
    const win: { __ptBridgeQueue?: unknown[]; __ptBridgeReceive?: unknown } = {};
    const msg: NativeToWeb = { type: 'chat:open', conversationId: 'c1' };
    // eslint-disable-next-line no-new-func -- mô phỏng injectJavaScript
    new Function('window', encodeNativeToWeb(msg))(win);
    expect(win.__ptBridgeQueue).toHaveLength(1);
    expect(JSON.parse(String(win.__ptBridgeQueue?.[0]))).toEqual(msg);
  });

  it('toJsStringLiteral giữ nguyên nội dung sau khi eval', () => {
    const s = '{"a":"</script> x"}';
    // eslint-disable-next-line no-new-func
    expect(new Function(`return ${toJsStringLiteral(s)};`)()).toBe(s);
  });
});

describe('buildInjectedJavaScriptBeforeContentLoaded', () => {
  it('tạo __PT_EMBED__, hàng đợi, KHÔNG chứa token', () => {
    const js = buildInjectedJavaScriptBeforeContentLoaded({ platform: 'android', appVersion: '5.2.0' });
    const win: Record<string, unknown> = {};
    const doc = { documentElement: { classList: { add: (c: string) => (win['cls'] = c) } } };
    // eslint-disable-next-line no-new-func
    new Function('window', 'document', js)(win, doc);
    expect(win['__PT_EMBED__']).toEqual({ platform: 'android', appVersion: '5.2.0', bridgeVersion: 3 });
    expect(win['__ptBridgeQueue']).toEqual([]);
    expect(typeof win['__ptBridgeReceive']).toBe('function');
    expect(win['cls']).toBe('pt-embed');
    expect(js.toLowerCase()).not.toContain('token');
  });
});

describe('AppType ↔ mã pfr-api', () => {
  it('customer=PFR, broker=PFP, host=PFH', () => {
    expect(toPfrAppCode('customer')).toBe('PFR');
    expect(toPfrAppCode('broker')).toBe('PFP');
    expect(toPfrAppCode('host')).toBe('PFH');
    expect(toPfrAppCode('admin')).toBe('PFW');
    expect(fromPfrAppCode('pfp')).toBe('broker');
    expect(fromPfrAppCode('PFW')).toBe('admin');
    expect(fromPfrAppCode('XYZ')).toBeNull();
  });
});

describe('isAllowedChatUrl', () => {
  const allow = ['https://chat.phongtot.com'];
  it.each([
    ['https://chat.phongtot.com/#/c/1', true],
    ['https://CHAT.phongtot.com/', true],
    ['https://chat.phongtot.com.evil.com/', false],
    ['https://chat.phongtot.com@evil.com/', false],
    ['http://chat.phongtot.com/', false],
    ['javascript:alert(1)', false],
    ['about:blank', true],
  ])('%s → %s', (url, ok) => {
    expect(isAllowedChatUrl(url, allow)).toBe(ok);
  });
});
