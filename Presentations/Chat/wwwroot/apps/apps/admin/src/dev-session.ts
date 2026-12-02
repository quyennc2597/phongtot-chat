/**
 * CHỈ DÙNG KHI DEV (vite dev server / build --mode development). Giả lập phiên Phòng Tốt for Work bằng `/dev/token` (app=admin) của backend dev.
 * Chỉ khi có `?as=<userId>` (vào nhanh cho test E2E; chỉ userId, KHÔNG phải token). Không có → màn đăng nhập thật.
 * Token chỉ giữ trong bộ nhớ.
 */
const DEV_API = 'http://localhost:5080';

/** Thử qua proxy của vite dev server (cùng origin) trước, không có thì gọi thẳng API dev (CORS cho localhost:4200/4300). */
async function fetchDevToken(path: string): Promise<{ accessToken: string; expiresAt: string }> {
  for (const base of ['', DEV_API]) {
    try {
      const res = await fetch(base + path);
      if (res.ok && (res.headers.get('content-type') ?? '').includes('json')) {
        const body = (await res.json()) as { data?: { accessToken: string; expiresAt: string } };
        if (body.data) {
          return body.data; // mẫu response chung (D-036)
        }
      }
    } catch {
      // thử nguồn tiếp theo
    }
  }
  throw new Error('Không lấy được dev token. Backend đã chạy ở Development chưa?');
}

export function installAdminDevSession(): void {
  const userId = new URLSearchParams(window.location.search).get('as') ?? 'seed-admin-thuha';
  let cached: { token: string; expiresAt: number } | null = null;
  (window as unknown as { PhongTotSession: { getToken(): Promise<string> } }).PhongTotSession = {
    async getToken() {
      if (cached && cached.expiresAt - Date.now() > 60_000) {
        return cached.token;
      }
      const body = await fetchDevToken(`/dev/token?userId=${encodeURIComponent(userId)}&app=admin&name=${encodeURIComponent('Thu Hà')}`);
      cached = { token: body.accessToken, expiresAt: Date.parse(body.expiresAt) };
      return body.accessToken;
    },
  };
  const badge = document.createElement('div');
  badge.textContent = `DEV: ${userId} (admin)`;
  badge.style.cssText =
    'position:fixed;right:8px;bottom:8px;z-index:99999;background:#111827;color:#fff;font:12px system-ui,sans-serif;padding:4px 8px;border-radius:6px;opacity:.75;pointer-events:none';
  document.body.append(badge);
}
