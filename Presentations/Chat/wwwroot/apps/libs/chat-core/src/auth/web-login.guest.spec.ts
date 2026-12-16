import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { WebLoginError, startGuestChat } from './web-login';

function res(status: number, body: unknown): Response {
  return new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } });
}

/** ADR-0027: khách chỉ nhập số điện thoại là chat được. */
describe('startGuestChat', () => {
  let fetchMock: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('gửi SĐT + tên tới /api/auth/guest (cookie cùng origin) và trả token', async () => {
    fetchMock.mockResolvedValueOnce(res(200, { isSuccess: true, statusCode: 200, message: '', data: { accessToken: 'tk' } }));

    await expect(startGuestChat('', '0912 345 678', 'Lan')).resolves.toBe('tk');

    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(url).toBe('/api/auth/guest');
    expect(init.method).toBe('POST');
    expect(init.credentials).toBe('same-origin');
    expect(JSON.parse(init.body as string)).toEqual({ phone: '0912 345 678', name: 'Lan' });
  });

  it('có UserName khách do trang / app truyền (D-057) → gửi kèm userName', async () => {
    fetchMock.mockResolvedValueOnce(res(200, { isSuccess: true, statusCode: 200, message: '', data: { accessToken: 'tk' } }));

    await startGuestChat('', '0912345678', 'Nguyễn Văn A', 'khach.a');

    const [, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(JSON.parse(init.body as string)).toEqual({ phone: '0912345678', name: 'Nguyễn Văn A', userName: 'khach.a' });
  });

  it('số sai → lỗi có thông báo của server', async () => {
    fetchMock.mockResolvedValueOnce(
      res(400, { isSuccess: false, statusCode: 400, message: 'Số điện thoại không hợp lệ.', errorCode: 'invalid_phone', data: null }),
    );

    const err = await startGuestChat('', '123', null).catch((e: unknown) => e);
    expect(err).toBeInstanceOf(WebLoginError);
    expect((err as WebLoginError).code).toBe('invalid_phone');
    expect((err as WebLoginError).message).toBe('Số điện thoại không hợp lệ.');
  });

  it('429 → báo thử quá nhiều lần; mất mạng → network', async () => {
    fetchMock.mockResolvedValueOnce(res(429, {}));
    await expect(startGuestChat('', '0912345678', null)).rejects.toMatchObject({ code: 'rate_limited' });

    fetchMock.mockRejectedValueOnce(new TypeError('offline'));
    await expect(startGuestChat('', '0912345678', null)).rejects.toMatchObject({ code: 'network' });
  });
});
