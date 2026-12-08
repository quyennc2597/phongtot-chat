import { afterEach, describe, expect, it, vi } from 'vitest';

import { clearWebSession, restoreWebToken, setWebAuthScope, startGuestChat } from './web-login';

function headersOf(call: unknown[]): Record<string, string> {
  return ((call[1] as RequestInit | undefined)?.headers ?? {}) as Record<string, string>;
}

describe('Vùng phiên khung chat khách (X-PT-Chat-Scope)', () => {
  afterEach(() => {
    setWebAuthScope('staff');
    vi.unstubAllGlobals();
  });

  it('khung chat khách: mọi lời gọi /api/auth gửi header customer', async () => {
    const fetchMock = vi.fn(
      async () => new Response(JSON.stringify({ isSuccess: true, data: { accessToken: 't', token: 't', expiresAt: 'x' } })),
    );
    vi.stubGlobal('fetch', fetchMock);
    setWebAuthScope('customer');

    await restoreWebToken('');
    await startGuestChat('', '0912345678', null);
    await clearWebSession('');

    expect(fetchMock).toHaveBeenCalledTimes(3);
    for (const call of fetchMock.mock.calls) {
      expect(headersOf(call)['X-PT-Chat-Scope']).toBe('customer');
    }
  });

  it('admin / môi giới (mặc định): không gửi header → dùng phiên chung', async () => {
    const fetchMock = vi.fn(async () => new Response(JSON.stringify({ isSuccess: true, data: { token: 't', expiresAt: 'x' } })));
    vi.stubGlobal('fetch', fetchMock);

    await restoreWebToken('');

    expect(headersOf(fetchMock.mock.calls[0] ?? [])['X-PT-Chat-Scope']).toBeUndefined();
  });
});
