import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AuthTokenProvider } from '../auth/auth-token.provider';
import { CHAT_CONFIG, DEFAULT_CHAT_CONFIG } from '../config/chat-config';
import { inject, provide, resetInjector } from '../di';
import { ChatHttp, HttpError } from './chat-http';

function res(status: number, body?: unknown): Response {
  const text = body === undefined ? '' : JSON.stringify(body);
  return new Response(status === 204 ? null : text, {
    status,
    headers: body === undefined ? {} : { 'content-type': 'application/json' },
  });
}

describe('ChatHttp', () => {
  let fetchMock: ReturnType<typeof vi.fn>;
  let auth: { getToken: ReturnType<typeof vi.fn>; markExpired: ReturnType<typeof vi.fn> };
  let http: ChatHttp;

  beforeEach(() => {
    resetInjector();
    provide(CHAT_CONFIG, { ...DEFAULT_CHAT_CONFIG, appKey: 'broker' });
    let n = 0;
    auth = { getToken: vi.fn(() => Promise.resolve(`t${++n}`)), markExpired: vi.fn() };
    provide(AuthTokenProvider, auth as unknown as AuthTokenProvider);
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
    http = inject(ChatHttp);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('gắn Authorization + X-App-Type, bỏ param null, gửi JSON', async () => {
    fetchMock.mockResolvedValueOnce(res(200, { ok: 1 }));
    const r = await http.post<{ ok: number }>('/api/x', { a: 1 }, { params: { q: 'á b', role: null, limit: 30, cursor: undefined } });
    expect(r).toEqual({ ok: 1 });
    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(url).toBe('/api/x?q=%C3%A1+b&limit=30');
    const headers = init.headers as Record<string, string>;
    expect(headers['Authorization']).toBe('Bearer t1');
    expect(headers['X-App-Type']).toBe('broker');
    expect(headers['Content-Type']).toBe('application/json');
    expect(init.body).toBe('{"a":1}');
  });

  it('204 → undefined', async () => {
    fetchMock.mockResolvedValueOnce(res(204));
    await expect(http.delete('/api/x')).resolves.toBeUndefined();
  });

  it('401 → xin token mới và thử lại 1 lần', async () => {
    fetchMock.mockResolvedValueOnce(res(401)).mockResolvedValueOnce(res(200, [1]));
    await expect(http.get('/api/x')).resolves.toEqual([1]);
    expect(auth.getToken).toHaveBeenLastCalledWith(true);
    expect((fetchMock.mock.calls[1]?.[1] as RequestInit).headers).toMatchObject({ Authorization: 'Bearer t2' });
    expect(auth.markExpired).not.toHaveBeenCalled();
  });

  it('401 hai lần → markExpired + HttpError', async () => {
    fetchMock.mockResolvedValueOnce(res(401)).mockResolvedValueOnce(res(401));
    await expect(http.get('/api/x')).rejects.toMatchObject({ status: 401 });
    expect(auth.markExpired).toHaveBeenCalledTimes(1);
  });

  it('ApiResponse thành công → trả data (null → undefined)', async () => {
    fetchMock.mockResolvedValueOnce(
      res(200, { isSuccess: true, statusCode: 200, errorCode: null, message: null, data: { id: 7 }, traceId: 'abc' }),
    );
    await expect(http.get('/api/x')).resolves.toEqual({ id: 7 });
    fetchMock.mockResolvedValueOnce(res(200, { isSuccess: true, statusCode: 200, data: null }));
    await expect(http.post('/api/x')).resolves.toBeUndefined();
  });

  it('ApiResponse lỗi → HttpError với problem.title = message, problem.code = errorCode', async () => {
    fetchMock.mockResolvedValueOnce(
      res(403, {
        isSuccess: false,
        statusCode: 403,
        errorCode: 'not_member',
        message: 'Bạn không phải thành viên.',
        data: null,
        traceId: 't1',
      }),
    );
    const err = (await http.get('/api/x').catch((e: unknown) => e)) as HttpError;
    expect(err).toBeInstanceOf(HttpError);
    expect(err.status).toBe(403);
    expect(err.problem).toMatchObject({ title: 'Bạn không phải thành viên.', code: 'not_member', traceId: 't1' });
    expect(err.message).toBe('Bạn không phải thành viên.');
  });

  it('lỗi có ProblemDetails', async () => {
    fetchMock.mockResolvedValueOnce(res(400, { title: 'Sai dữ liệu', status: 400, code: 'bad' }));
    const err = (await http.put('/api/x', {}).catch((e: unknown) => e)) as HttpError;
    expect(err).toBeInstanceOf(HttpError);
    expect(err.problem?.title).toBe('Sai dữ liệu');
    expect(err.message).toBe('Sai dữ liệu');
  });

  it('lỗi mạng → HttpError status 0; URL ngoài API chat không gắn token', async () => {
    fetchMock.mockRejectedValueOnce(new TypeError('failed'));
    await expect(http.get('/api/x')).rejects.toMatchObject({ status: 0 });
    fetchMock.mockResolvedValueOnce(res(200, {}));
    await http.get('https://cdn.example.com/a.json');
    expect((fetchMock.mock.calls[1]?.[1] as RequestInit).headers).not.toHaveProperty('Authorization');
  });

  it('buildUrl ghép apiBaseUrl', () => {
    resetInjector();
    provide(CHAT_CONFIG, { ...DEFAULT_CHAT_CONFIG, apiBaseUrl: 'https://chat.phongtot.com' });
    provide(AuthTokenProvider, auth as unknown as AuthTokenProvider);
    const h = inject(ChatHttp);
    expect(h.buildUrl('/api/a')).toBe('https://chat.phongtot.com/api/a');
    expect(h.buildUrl('https://chat.phongtot.com/api/a', { x: 1 })).toBe('https://chat.phongtot.com/api/a?x=1');
  });
});
