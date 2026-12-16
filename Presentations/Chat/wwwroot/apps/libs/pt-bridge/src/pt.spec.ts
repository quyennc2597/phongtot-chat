import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { __resetBridgeForTests, enableWebSessionAuth, receiveFromNative } from './bridge';
import { BridgeError, createPt, readJwtExp, sanitizePhone } from './pt';
import type { WebToNative } from './types';

/** Tạo JWT giả (không ký) với exp cho trước. */
function fakeJwt(exp: number): string {
  const b64 = (o: object) => btoa(JSON.stringify(o)).replace(/=+$/, '').replace(/\+/g, '-').replace(/\//g, '_');
  return `${b64({ alg: 'HS256' })}.${b64({ nameid: '42', exp })}.sig`;
}

function installWebView() {
  const sent: WebToNative[] = [];
  window.ReactNativeWebView = { postMessage: (d: string) => sent.push(JSON.parse(d) as WebToNative) };
  return sent;
}

afterEach(() => {
  __resetBridgeForTests();
  delete window.ReactNativeWebView;
  vi.useRealTimers();
  document.body.innerHTML = '';
});

describe('tiện ích', () => {
  it('readJwtExp đọc exp từ payload base64url', () => {
    expect(readJwtExp(fakeJwt(1_900_000_000))).toBe(1_900_000_000);
    expect(readJwtExp('not-a-jwt')).toBeNull();
  });

  it('sanitizePhone chỉ giữ số và dấu + đầu', () => {
    expect(sanitizePhone(' +84 90-123.4567 ')).toBe('+84901234567');
    expect(sanitizePhone('0901 234 567;alert(1)')).toBe('09012345671');
    expect(sanitizePhone('abc')).toBe('');
  });
});

// ------------------------------------------------------------------ fallback web

describe('fallback khi KHÔNG trong WebView', () => {
  it('isEmbedded() = false', () => {
    expect(createPt().isEmbedded()).toBe(false);
  });

  it('openRoom mở https://phongtot.com/phong/{id} ở tab mới', () => {
    const open = vi.spyOn(window, 'open').mockReturnValue(null);
    expect(createPt().openRoom('R 1/2')).toBe(true);
    expect(open).toHaveBeenCalledWith('https://phongtot.com/phong/R%201%2F2', '_blank', 'noopener');
  });

  it('openDeposit trả false khi chưa cấu hình depositWebUrl', () => {
    const open = vi.spyOn(window, 'open').mockReturnValue(null);
    expect(createPt().openDeposit('D1')).toBe(false);
    expect(createPt({ depositWebUrl: (id) => `https://phongtot.com/coc/${id}` }).openDeposit('D1')).toBe(true);
    expect(open).toHaveBeenCalledTimes(1);
  });

  it('downloadFile tạo <a download> và click', async () => {
    let captured: { href: string; download: string } | null = null;
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      captured = { href: this.href, download: this.download };
    });
    const res = await createPt().downloadFile({
      id: 'a1',
      url: 'https://chat.phongtot.com/files/k?sig=1&dl=1',
      fileName: 'hop-dong.pdf',
      mime: 'application/pdf',
      kind: 'document',
    });
    expect(captured).toEqual({ href: 'https://chat.phongtot.com/files/k?sig=1&dl=1', download: 'hop-dong.pdf' });
    expect(res).toEqual({ id: 'a1', source: 'web', localPath: '', savedTo: 'files' });
    expect(document.querySelector('a')).toBeNull(); // đã dọn thẻ a
  });

  it('chooseImage dùng input file và trả tối đa `max` file', async () => {
    const files = [new File(['1'], '1.jpg', { type: 'image/jpeg' }), new File(['2'], '2.jpg', { type: 'image/jpeg' })];
    let accept = '';
    let multiple = false;
    vi.spyOn(HTMLInputElement.prototype, 'click').mockImplementation(function (this: HTMLInputElement) {
      accept = this.accept;
      multiple = this.multiple;
      Object.defineProperty(this, 'files', { value: files });
      this.dispatchEvent(new Event('change'));
    });
    const res = await createPt().chooseImage({ max: 1 });
    expect(accept).toBe('image/*');
    expect(multiple).toBe(false);
    expect(res).toEqual({ source: 'web', files: [files[0]] });
  });

  it('chooseImage trả mảng rỗng khi người dùng huỷ', async () => {
    vi.spyOn(HTMLInputElement.prototype, 'click').mockImplementation(function (this: HTMLInputElement) {
      this.dispatchEvent(new Event('cancel'));
    });
    await expect(createPt().chooseImage({ kind: 'video', max: 3 })).resolves.toEqual({ source: 'web', files: [] });
  });

  it('getLocation dùng navigator.geolocation', async () => {
    const getCurrentPosition = vi.fn((ok: PositionCallback) =>
      ok({ coords: { latitude: 21, longitude: 105, accuracy: 9 } } as GeolocationPosition),
    );
    vi.stubGlobal('navigator', { ...navigator, geolocation: { getCurrentPosition } });
    await expect(createPt().getLocation()).resolves.toEqual({ lat: 21, lng: 105, accuracy: 9 });
    vi.unstubAllGlobals();
  });

  it('getLocation báo permission_denied khi bị từ chối', async () => {
    const getCurrentPosition = vi.fn((_ok: PositionCallback, err: PositionErrorCallback) =>
      err({ code: 1, message: 'denied' } as GeolocationPositionError),
    );
    vi.stubGlobal('navigator', { ...navigator, geolocation: { getCurrentPosition } });
    await expect(createPt().getLocation()).rejects.toMatchObject({ code: 'permission_denied' });
    vi.unstubAllGlobals();
  });

  it('getToken dùng webTokenProvider, không có thì not_supported', async () => {
    await expect(createPt().getToken()).rejects.toBeInstanceOf(BridgeError);
    const p = createPt({ webTokenProvider: () => Promise.resolve('web-token') });
    await expect(p.getToken()).resolves.toBe('web-token');
    expect(p.getAppCode()).toBe('PFR');
  });

  it('không đọc token từ URL hay localStorage', async () => {
    window.history.replaceState(null, '', '/?access_token=leak&token=leak');
    localStorage.setItem('token', 'leak');
    const p = createPt({ webTokenProvider: () => Promise.resolve('from-session') });
    await expect(p.getToken()).resolves.toBe('from-session');
    localStorage.clear();
    window.history.replaceState(null, '', '/');
  });
});

// ------------------------------------------------------------------ trong WebView

describe('khách chưa đăng nhập trong app (D-057)', () => {
  it('enableWebSessionAuth → token lấy theo phiên web, KHÔNG xin auth:token của native', async () => {
    const sent = installWebView();
    enableWebSessionAuth();
    const p = createPt({ webTokenProvider: () => Promise.resolve('guest-session') });
    await expect(p.getToken()).resolves.toBe('guest-session');
    expect(sent.filter((m) => m.type === 'auth:expired')).toEqual([]);
  });

  it('không bật → vẫn theo luồng token của native (ưu tiên token)', () => {
    const sent = installWebView();
    const p = createPt({ webTokenProvider: () => Promise.resolve('guest-session'), tokenTimeoutMs: 50 });
    void p.getToken().catch(() => undefined);
    expect(sent.some((m) => m.type === 'auth:expired')).toBe(true);
  });
});

describe('trong WebView', () => {
  let sent: WebToNative[];
  beforeEach(() => {
    sent = installWebView();
  });

  it('getToken gửi auth:expired và chờ auth:token; lần sau dùng cache trong bộ nhớ', async () => {
    const p = createPt();
    const jwt = fakeJwt(Math.floor(Date.now() / 1000) + 3600);
    const promise = p.getToken();
    expect(sent).toEqual([{ type: 'auth:expired' }]);
    receiveFromNative({ type: 'auth:token', token: jwt, appType: 'broker' });
    await expect(promise).resolves.toBe(jwt);
    await expect(p.getToken()).resolves.toBe(jwt);
    expect(sent).toHaveLength(1);
    expect(p.getAppType()).toBe('broker');
    await expect(p.authHeaders()).resolves.toEqual({ Authorization: `Bearer ${jwt}`, 'X-App-Type': 'PFP' });
    expect(localStorage.length).toBe(0);
  });

  it('nhận token native gửi sớm (trước khi gọi getToken)', async () => {
    const jwt = fakeJwt(Math.floor(Date.now() / 1000) + 3600);
    receiveFromNative({ type: 'auth:token', token: jwt, appType: 'host' });
    const p = createPt();
    await expect(p.getToken()).resolves.toBe(jwt);
    expect(sent).toHaveLength(0);
    expect(p.getAppCode()).toBe('PFH');
  });

  it('xin token mới khi token sắp hết hạn', async () => {
    const p = createPt();
    receiveFromNative({ type: 'auth:token', token: fakeJwt(Math.floor(Date.now() / 1000) + 30), appType: 'customer' });
    const promise = p.getToken();
    expect(sent).toEqual([{ type: 'auth:expired' }]);
    receiveFromNative({ type: 'auth:token', token: 'fresh', appType: 'customer' });
    await expect(promise).resolves.toBe('fresh');
  });

  it('getToken timeout khi native không trả lời', async () => {
    vi.useFakeTimers();
    const promise = createPt({ tokenTimeoutMs: 1000 }).getToken();
    vi.advanceTimersByTime(1001);
    await expect(promise).rejects.toMatchObject({ code: 'timeout' });
  });

  it('openRoom / openDeposit / call / back / close / setUnreadBadge gửi đúng sự kiện', () => {
    const p = createPt();
    p.openRoom('R1', 'B1');
    p.openRoom('R2');
    p.openDeposit('D1');
    p.call('0901 234 567');
    p.back();
    p.close();
    p.setUnreadBadge(3);
    p.setUnreadBadge(3); // trùng → không gửi lại
    p.setUnreadBadge(-5);
    expect(sent).toEqual([
      { type: 'nav:room', roomId: 'R1', buildingId: 'B1' },
      { type: 'nav:room', roomId: 'R2' },
      { type: 'nav:deposit', depositId: 'D1' },
      { type: 'nav:call', phone: '0901234567' },
      { type: 'nav:back' },
      { type: 'nav:close' },
      { type: 'unread:count', count: 3 },
      { type: 'unread:count', count: 0 },
    ]);
  });

  it('chooseImage gửi media:pick và gom media:picked', async () => {
    const promise = createPt().chooseImage({ max: 2 });
    expect(sent).toEqual([{ type: 'media:pick', kind: 'image', max: 2 }]);
    receiveFromNative({ type: 'media:picked', attachmentId: 1, key: 'k1', kind: 'image' });
    receiveFromNative({ type: 'media:picked', attachmentId: 2, key: 'k2', kind: 'image', thumbKey: 't2' });
    await expect(promise).resolves.toEqual({
      source: 'native',
      items: [
        { attachmentId: 1, key: 'k1', kind: 'image' },
        { attachmentId: 2, key: 'k2', kind: 'image', thumbKey: 't2' },
      ],
    });
  });

  it('chooseImage gửi kèm conversationId khi có', async () => {
    const promise = createPt().chooseImage({ kind: 'video', conversationId: 'c-123' });
    expect(sent).toEqual([{ type: 'media:pick', kind: 'video', max: 1, conversationId: 'c-123' }]);
    receiveFromNative({ type: 'media:picked', attachmentId: 9, key: 'k9', kind: 'video' });
    await expect(promise).resolves.toEqual({ source: 'native', items: [{ attachmentId: 9, key: 'k9', kind: 'video' }] });
  });

  it('chooseImage kết thúc ngay khi native báo media:cancel (huỷ picker)', async () => {
    const promise = createPt().chooseImage({ max: 5 });
    receiveFromNative({ type: 'media:cancel', reason: 'cancelled' });
    await expect(promise).resolves.toEqual({ source: 'native', items: [], cancel: { reason: 'cancelled' } });
  });

  it('chooseImage giữ ảnh đã upload khi native báo upload_failed', async () => {
    const promise = createPt().chooseImage({ max: 3 });
    receiveFromNative({ type: 'media:picked', attachmentId: 1, key: 'k1', kind: 'image' });
    receiveFromNative({ type: 'media:cancel', kind: 'image', reason: 'upload_failed', message: 'Mạng yếu' });
    await expect(promise).resolves.toEqual({
      source: 'native',
      items: [{ attachmentId: 1, key: 'k1', kind: 'image' }],
      cancel: { reason: 'upload_failed', message: 'Mạng yếu' },
    });
  });

  it('media:cancel thiếu reason → cancelled; media:cancel khác kind bị bỏ qua', async () => {
    const promise = createPt().chooseImage({ kind: 'video' });
    receiveFromNative({ type: 'media:cancel', kind: 'image', reason: 'upload_failed' });
    receiveFromNative({ type: 'media:cancel' });
    await expect(promise).resolves.toEqual({ source: 'native', items: [], cancel: { reason: 'cancelled' } });
  });

  it('media:cancel đến trễ (không có lượt chọn) không làm hỏng lượt chọn sau', async () => {
    const p = createPt();
    const first = p.chooseImage({ max: 1 });
    receiveFromNative({ type: 'media:picked', attachmentId: 1, key: 'k1', kind: 'image' });
    await first;
    receiveFromNative({ type: 'media:cancel', reason: 'upload_failed' }); // trễ → bị nuốt
    const second = p.chooseImage({ max: 1 });
    receiveFromNative({ type: 'media:picked', attachmentId: 2, key: 'k2', kind: 'image' });
    await expect(second).resolves.toEqual({ source: 'native', items: [{ attachmentId: 2, key: 'k2', kind: 'image' }] });
  });

  it('openBuilding gửi nav:building', () => {
    const p = createPt();
    expect(p.openBuilding('3512')).toBe(true);
    expect(p.openBuilding('')).toBe(false);
    expect(sent).toEqual([{ type: 'nav:building', buildingId: '3512' }]);
  });

  it('getLocation gửi location:request và chờ location:result', async () => {
    const promise = createPt().getLocation();
    expect(sent).toEqual([{ type: 'location:request' }]);
    receiveFromNative({ type: 'location:result', lat: 10.7, lng: 106.6, accuracy: 20 });
    await expect(promise).resolves.toEqual({ lat: 10.7, lng: 106.6, accuracy: 20 });
  });

  it('downloadFile báo tiến trình rồi trả kết quả file:done', async () => {
    const progress: number[] = [];
    const promise = createPt().downloadFile(
      { id: 'f1', url: 'https://chat.phongtot.com/files/k?dl=1', fileName: 'a.jpg', mime: 'image/jpeg', kind: 'image' },
      { onProgress: (p) => progress.push(p) },
    );
    expect(sent[0]).toMatchObject({ type: 'file:download', id: 'f1', kind: 'image' });
    receiveFromNative({ type: 'file:progress', id: 'other', percent: 99 });
    receiveFromNative({ type: 'file:progress', id: 'f1', percent: 50 });
    receiveFromNative({ type: 'file:done', id: 'f1', localPath: 'ph://1', savedTo: 'gallery' });
    await expect(promise).resolves.toEqual({ id: 'f1', source: 'native', localPath: 'ph://1', savedTo: 'gallery' });
    expect(progress).toEqual([50]);
  });

  it('downloadFile tự xin URL mới 1 lần khi expired_url', async () => {
    const refreshUrl = vi.fn(() => Promise.resolve('https://chat.phongtot.com/files/k?new=1'));
    const promise = createPt().downloadFile(
      { id: 'f2', url: 'https://chat.phongtot.com/files/k?old=1', fileName: 'a.pdf', mime: 'application/pdf', kind: 'document' },
      { refreshUrl },
    );
    receiveFromNative({ type: 'file:error', id: 'f2', reason: 'expired_url' });
    await vi.waitFor(() => expect(sent).toHaveLength(2));
    expect(sent[1]).toMatchObject({ type: 'file:download', url: 'https://chat.phongtot.com/files/k?new=1' });
    receiveFromNative({ type: 'file:error', id: 'f2', reason: 'expired_url' });
    await expect(promise).rejects.toMatchObject({ code: 'expired_url' });
    expect(refreshUrl).toHaveBeenCalledTimes(1);
  });

  it('downloadFile reject với lý do native trả về', async () => {
    const promise = createPt().downloadFile({ id: 'f3', url: 'u', fileName: 'v.mp4', mime: 'video/mp4', kind: 'video' });
    receiveFromNative({ type: 'file:error', id: 'f3', reason: 'storage_full' });
    await expect(promise).rejects.toMatchObject({ code: 'storage_full' });
  });

  it('openFile / shareFile gửi file:open / file:share', async () => {
    const p = createPt();
    p.openFile({ id: 'f1', localPath: '/d/a.pdf', mime: 'application/pdf' });
    await p.shareFile({ id: 'f1', localPath: '/d/a.pdf', mime: 'application/pdf' });
    expect(sent).toEqual([
      { type: 'file:open', id: 'f1', localPath: '/d/a.pdf', mime: 'application/pdf' },
      { type: 'file:share', id: 'f1', localPath: '/d/a.pdf', mime: 'application/pdf' },
    ]);
  });

  it('pt.on nhận chat:open', () => {
    const got: unknown[] = [];
    createPt().on('chat:open', (m) => got.push(m.roomId));
    receiveFromNative({ type: 'chat:open', roomId: 'R5', targetUserId: 'U1' });
    expect(got).toEqual(['R5']);
  });
});
