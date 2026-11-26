/**
 * CHỈ DÙNG KHI DEV (ng serve). Giả lập phiên đăng nhập Phòng Tốt bằng `/dev/token` của backend
 * (endpoint này chỉ bật ở Development + khoá DEV-ONLY-, xem ADR-0015).
 *
 * - Chọn tài khoản seed qua `?as=<userId>` (chỉ là userId, KHÔNG phải token) — không có thì hiện bảng chọn.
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

/** Thử qua proxy của ng serve (cùng origin) trước, không có thì gọi thẳng API dev (CORS cho localhost:4200/4300). */
async function fetchDevToken(path: string): Promise<{ accessToken: string; expiresAt: string }> {
  for (const base of ['', DEV_API]) {
    try {
      const res = await fetch(base + path);
      if (res.ok && (res.headers.get('content-type') ?? '').includes('json')) {
        return (await res.json()) as { accessToken: string; expiresAt: string };
      }
    } catch {
      // thử nguồn tiếp theo
    }
  }
  throw new Error('Không lấy được dev token. Backend đã chạy ở Development chưa?');
}

/** true = đã có tài khoản, tiếp tục khởi động app; false = đang hiện bảng chọn. */
export function installDevSession(): boolean {
  const params = new URLSearchParams(window.location.search);
  const userId = params.get('as');
  if (!userId) {
    renderPicker();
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

function switchUrl(u: DevUser): string {
  return `${window.location.pathname}?app=${u.app}&as=${encodeURIComponent(u.id)}#/`;
}

function renderPicker(): void {
  const box = document.createElement('div');
  box.style.cssText =
    'position:fixed;inset:0;display:flex;align-items:center;justify-content:center;background:#f3f4f6;font-family:system-ui,sans-serif;z-index:99999';
  const card = document.createElement('div');
  card.style.cssText =
    'background:#fff;border-radius:12px;padding:24px;max-width:420px;width:calc(100% - 32px);box-shadow:0 8px 30px rgba(0,0,0,.12)';
  const title = document.createElement('h2');
  title.textContent = 'Chọn tài khoản test (DEV)';
  title.style.cssText = 'margin:0 0 4px;font-size:18px';
  const hint = document.createElement('p');
  hint.textContent = 'Mở thêm tab khác với tài khoản khác để chat qua lại.';
  hint.style.cssText = 'margin:0 0 16px;color:#6b7280;font-size:13px';
  card.append(title, hint);
  for (const u of DEV_USERS) {
    const a = document.createElement('a');
    a.href = switchUrl(u);
    a.textContent = u.label;
    a.style.cssText =
      'display:block;padding:10px 12px;margin:6px 0;border:1px solid #e5e7eb;border-radius:8px;color:#111827;text-decoration:none;font-size:14px';
    card.append(a);
  }
  box.append(card);
  document.body.append(box);
}

function renderBadge(userId: string, app: string): void {
  const a = document.createElement('a');
  a.href = window.location.pathname;
  a.title = 'Bấm để đổi tài khoản';
  a.textContent = `DEV: ${userId} (${app}) · đổi`;
  a.style.cssText =
    'position:fixed;right:8px;bottom:8px;z-index:99999;background:#111827;color:#fff;font:12px system-ui,sans-serif;padding:4px 8px;border-radius:6px;opacity:.75;text-decoration:none';
  document.body.append(a);
}
