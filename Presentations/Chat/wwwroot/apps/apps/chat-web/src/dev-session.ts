/**
 * CHỈ DÙNG KHI DEV (vite dev server / build --mode development). Giả lập phiên đăng nhập Phòng Tốt bằng `/dev/token` của backend
 * (endpoint này chỉ bật ở Development + khoá DEV-ONLY-, xem ADR-0015).
 *
 * - Vào nhanh bằng `?as=<userId>&app=` (chỉ là userId, KHÔNG phải token) — dùng cho test E2E. Không có `?as=` → màn đăng nhập thật
 *   (`@phongtot/chat-feature/login`, backend dev đăng nhập bằng tài khoản seed).
 * - Token chỉ giữ trong bộ nhớ, không localStorage, không đặt vào URL.
 */

const DEV_API = 'http://localhost:5080';

interface DevUser {
  id: string;
  app: 'customer' | 'broker' | 'host';
  label: string;
}

const DEV_USERS: DevUser[] = [
  { id: 'seed-customer-hoanganh', app: 'customer', label: 'Hoàng Anh — Khách' },
  { id: 'seed-customer-ngocmai', app: 'customer', label: 'Ngọc Mai — Khách' },
  { id: 'seed-customer-duchuy', app: 'customer', label: 'Đức Huy — Khách' },
  { id: 'seed-broker-tuan', app: 'broker', label: 'Nguyễn Minh Tuấn — Môi giới (Pro)' },
  { id: 'seed-broker-thuha', app: 'broker', label: 'Trần Thu Hà — Môi giới (Pro)' },
  { id: 'seed-broker-nam', app: 'broker', label: 'Lê Văn Nam — Môi giới (Pro)' },
  { id: 'seed-quocbao', app: 'broker', label: 'Phạm Quốc Bảo — Môi giới (Pro)' },
  { id: 'seed-quocbao', app: 'host', label: 'Phạm Quốc Bảo — Chủ nhà (Host)' },
  { id: 'seed-host-lan', app: 'host', label: 'Chị Lan — Chủ nhà (Host)' },
  { id: 'seed-host-thanhthu', app: 'host', label: 'Vũ Thanh Thu — Chủ nhà (Host)' },
];

interface PhongTotSessionLike {
  getToken(): Promise<string>;
}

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

/** Cài phiên dev cho `?as=<userId>`. */
export function installDevSession(): boolean {
  const params = new URLSearchParams(window.location.search);
  const userId = params.get('as');
  if (!userId) {
    return false;
  }
  const app = params.get('app') ?? 'customer';
  const known = DEV_USERS.find((u) => u.id === userId);
  const name = known?.label.split(' — ')[0] ?? userId;

  let cached: { token: string; expiresAt: number } | null = null;
  const session: PhongTotSessionLike = {
    async getToken() {
      if (cached && cached.expiresAt - Date.now() > 60_000) {
        return cached.token;
      }
      const body = await fetchDevToken(
        `/dev/token?userId=${encodeURIComponent(userId)}&app=${encodeURIComponent(app)}&name=${encodeURIComponent(name)}`,
      );
      cached = { token: body.accessToken, expiresAt: Date.parse(body.expiresAt) };
      return body.accessToken;
    },
  };
  (window as unknown as { PhongTotSession: PhongTotSessionLike }).PhongTotSession = session;
  renderBadge(userId, app);
  return true;
}

function renderBadge(userId: string, app: string): void {
  const a = document.createElement('a');
  a.href = window.location.pathname;
  a.title = 'Bấm để đăng nhập tài khoản khác';
  a.textContent = `DEV: ${userId} (${app}) · đổi`;
  a.style.cssText =
    'position:fixed;right:8px;bottom:8px;z-index:99999;background:#111827;color:#fff;font:12px system-ui,sans-serif;padding:4px 8px;border-radius:6px;opacity:.75;text-decoration:none';
  document.body.append(a);
}
