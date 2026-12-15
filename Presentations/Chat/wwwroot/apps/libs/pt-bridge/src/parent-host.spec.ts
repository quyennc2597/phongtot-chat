import { afterEach, describe, expect, it, vi } from 'vitest';
import { __resetBridgeForTests, enableParentHost, isParentHost, onNativeMessage, postToNative } from './bridge';
import { createPt } from './pt';
import type { NativeToWeb } from './types';

/** jsdom: trang là cửa sổ trên cùng → giả "trang cha" bằng cửa sổ của một iframe thật (MessageEvent.source phải là Window). */
function installParent(): { parent: Window; post: ReturnType<typeof vi.fn> } {
  const frame = document.createElement('iframe');
  document.body.appendChild(frame);
  const parent = frame.contentWindow as Window;
  const post = vi.fn();
  parent.postMessage = post as unknown as Window['postMessage'];
  Object.defineProperty(window, 'parent', { configurable: true, get: () => parent });
  return { parent, post };
}

function fromParent(parent: Window, data: unknown, origin = 'https://chunha.example.vn'): void {
  window.dispatchEvent(new MessageEvent('message', { data, origin, source: parent }));
}

afterEach(() => {
  __resetBridgeForTests();
  Object.defineProperty(window, 'parent', { configurable: true, get: () => window });
  document.body.innerHTML = '';
});

describe('chế độ trang cha (iframe, D-056)', () => {
  it('không bật khi trang không nằm trong iframe', () => {
    expect(enableParentHost()).toBe(false);
    expect(isParentHost()).toBe(false);
    expect(postToNative({ type: 'auth:expired' })).toBe(false);
  });

  it('chỉ gửi auth:expired ra trang cha; loại khác trả false (dùng cách web thường)', () => {
    const { post } = installParent();
    expect(enableParentHost()).toBe(true);
    expect(postToNative({ type: 'auth:expired' })).toBe(true);
    expect(post).toHaveBeenCalledWith({ type: 'auth:expired' }, '*');
    expect(postToNative({ type: 'nav:room', roomId: 'R1' })).toBe(false);
    expect(post).toHaveBeenCalledTimes(1);
  });

  it('nhận auth:token / chat:open từ đúng trang cha, bỏ qua loại khác và cửa sổ khác', () => {
    const { parent } = installParent();
    enableParentHost();
    const got: NativeToWeb[] = [];
    onNativeMessage((m) => got.push(m));

    fromParent(parent, { type: 'auth:token', token: 'a.b.c', appType: 'host' });
    fromParent(parent, { type: 'chat:open', roomId: 'R1', targetUserName: 'nam.broker', targetAppType: 'broker' });
    fromParent(parent, { type: 'file:done', id: 'f', localPath: '/x', savedTo: 'files' }); // không được phép từ trang cha
    window.dispatchEvent(new MessageEvent('message', { data: { type: 'auth:token', token: 'x.y.z', appType: 'host' }, origin: 'https://evil.example', source: window }));

    expect(got.map((m) => m.type)).toEqual(['auth:token', 'chat:open']);
  });

  it('khoá theo origin của trang cha sau message hợp lệ đầu tiên', () => {
    const { parent, post } = installParent();
    enableParentHost();
    const got: NativeToWeb[] = [];
    onNativeMessage((m) => got.push(m), ['auth:token']);

    fromParent(parent, { type: 'auth:token', token: 'a.b.c', appType: 'host' });
    fromParent(parent, { type: 'auth:token', token: 'd.e.f', appType: 'host' }, 'https://khac.example');
    postToNative({ type: 'auth:expired' });

    expect(got).toHaveLength(1);
    expect(post).toHaveBeenLastCalledWith({ type: 'auth:expired' }, 'https://chunha.example.vn');
  });

  it('pt.getToken xin token trang cha bằng auth:expired và nhận auth:token', async () => {
    const { parent, post } = installParent();
    enableParentHost();
    post.mockImplementation(() => fromParent(parent, { type: 'auth:token', token: 'a.b.c', appType: 'host' }));
    const pt = createPt();

    await expect(pt.getToken()).resolves.toBe('a.b.c');
    expect(post).toHaveBeenCalledWith({ type: 'auth:expired' }, '*');
  });
});
