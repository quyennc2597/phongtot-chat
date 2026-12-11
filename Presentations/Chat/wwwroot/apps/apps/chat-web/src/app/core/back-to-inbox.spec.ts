import { afterEach, describe, expect, it, vi } from 'vitest';
import type { Router } from 'vue-router';
import { backToInbox } from './back-to-inbox';

function fakeRouter(): Router {
  return { back: vi.fn(), replace: vi.fn(() => Promise.resolve()) } as unknown as Router;
}

describe('backToInbox', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('vừa đi từ danh sách vào → router.back() (không chồng lịch sử)', () => {
    vi.stubGlobal('history', { state: { back: '/' } });
    const r = fakeRouter();
    backToInbox(r);
    expect(r.back).toHaveBeenCalledOnce();
    expect(r.replace).not.toHaveBeenCalled();
  });

  it('mở thẳng hội thoại (không có danh sách phía trước) → replace("/")', () => {
    vi.stubGlobal('history', { state: { back: null } });
    const r = fakeRouter();
    backToInbox(r);
    expect(r.replace).toHaveBeenCalledWith('/');
    expect(r.back).not.toHaveBeenCalled();
  });
});
