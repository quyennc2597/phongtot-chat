import { initialsOf } from '../format/names';
import { type AppKey, parseAppKey } from '../models';

/**
 * ĐĂNG NHẬP WEB (chat-web chạy độc lập, admin) bằng tài khoản Phòng Tốt — dùng chung cho mọi app web.
 * Trong WebView KHÔNG dùng: native truyền token + vai trò qua pt-bridge.
 *
 * Luồng: `POST /api/auth/login` (chat chuyển tiếp pfr-api /User/Login; server đặt cookie HttpOnly `pt_chat_session`)
 * → `GET /api/auth/session` (vai trò được dùng) → chọn vai trò nếu có nhiều → `installWebSession` cấp token cho chat-core
 * qua `window.PhongTotSession`. Tải lại trang / chuyển web chat ↔ admin: `restoreWebToken` đổi cookie lấy token.
 * Token trong trang CHỈ nằm trong bộ nhớ (không localStorage / sessionStorage / URL); JS không đọc được cookie.
 */
export interface WebSessionInfo {
  userId: string;
  userName: string | null;
  displayName: string | null;
  apps: AppKey[];
  expiresAt: string | null;
}

/** Lỗi đăng nhập có thông báo hiển thị được cho người dùng (lấy từ ProblemDetails `title`). */
export class WebLoginError extends Error {
  constructor(
    message: string,
    readonly code: string | null,
  ) {
    super(message);
    this.name = 'WebLoginError';
  }
}

async function problemOf(res: Response, fallback: string): Promise<WebLoginError> {
  try {
    const body = (await res.json()) as { title?: string; code?: string };
    return new WebLoginError(body.title || fallback, body.code ?? null);
  } catch {
    return new WebLoginError(fallback, null);
  }
}

export async function loginWithPhongTot(apiBaseUrl: string, userName: string, password: string): Promise<string> {
  let res: Response;
  try {
    res = await fetch(`${apiBaseUrl}/api/auth/login`, {
      method: 'POST',
      credentials: 'same-origin',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ userName, password }),
    });
  } catch {
    throw new WebLoginError('Không kết nối được máy chủ. Kiểm tra mạng và thử lại.', 'network');
  }
  if (res.status === 429) {
    throw new WebLoginError('Bạn thử đăng nhập quá nhiều lần. Vui lòng đợi vài phút.', 'rate_limited');
  }
  if (!res.ok) {
    throw await problemOf(res, 'Đăng nhập thất bại.');
  }
  return ((await res.json()) as { accessToken: string }).accessToken;
}

/** Header bắt buộc khi đổi cookie phiên lấy token (chống trang khác site). */
const CSRF_HEADER = { 'X-PT-Chat': '1' };

/** Đã đăng nhập trước đó (cookie phiên còn hạn) → token + vai trò đã chọn lần trước; chưa → null. */
export async function restoreWebToken(apiBaseUrl: string): Promise<{ token: string; expiresAt: string; app: AppKey | null } | null> {
  try {
    const res = await fetch(`${apiBaseUrl}/api/auth/token`, { credentials: 'same-origin', headers: CSRF_HEADER, cache: 'no-store' });
    if (!res.ok) {
      return null;
    }
    const body = (await res.json()) as { token: string; expiresAt: string; app?: string | null };
    return { token: body.token, expiresAt: body.expiresAt, app: parseAppKey(body.app ?? null) };
  } catch {
    return null;
  }
}

/** Server nhớ vai trò vừa chọn (cookie HttpOnly cùng hạn phiên) → tải lại trang / chuyển app không hỏi lại. */
export async function rememberWebApp(apiBaseUrl: string, app: AppKey): Promise<void> {
  try {
    await fetch(`${apiBaseUrl}/api/auth/app`, {
      method: 'POST',
      credentials: 'same-origin',
      headers: { ...CSRF_HEADER, 'Content-Type': 'application/json' },
      body: JSON.stringify({ app }),
    });
  } catch {
    // không nhớ được thì lần sau hỏi lại vai trò
  }
}

/** Xoá cookie phiên ở server (đăng xuất / đăng nhập tài khoản khác). */
export async function clearWebSession(apiBaseUrl: string): Promise<void> {
  try {
    await fetch(`${apiBaseUrl}/api/auth/logout`, { method: 'POST', credentials: 'same-origin', headers: CSRF_HEADER });
  } catch {
    // mạng lỗi: cookie sẽ tự hết hạn cùng token
  }
}

export async function fetchWebSession(apiBaseUrl: string, token: string): Promise<WebSessionInfo> {
  const res = await fetch(`${apiBaseUrl}/api/auth/session`, { headers: { Authorization: `Bearer ${token}` } });
  if (res.status === 401) {
    throw new WebLoginError('Phiên đăng nhập Phòng Tốt không hợp lệ với hệ thống chat. Liên hệ quản trị.', 'invalid_token');
  }
  if (!res.ok) {
    throw await problemOf(res, 'Không đọc được thông tin tài khoản.');
  }
  const body = (await res.json()) as Omit<WebSessionInfo, 'apps'> & { apps: string[] };
  return { ...body, apps: body.apps.map(parseAppKey).filter((a): a is AppKey => a !== null) };
}

/** Người đang đăng nhập qua màn đăng nhập web (hiển thị ở menu tài khoản). */
export interface WebSessionUser {
  displayName: string;
  userName: string | null;
  app: AppKey;
}

interface WebSessionHandle {
  getToken(): Promise<string>;
  logout(): void;
  user?: WebSessionUser;
}

/** Đặt nguồn token cho chat-core (BridgeFacade đọc `window.PhongTotSession`). Hết hạn → tải lại trang để đăng nhập lại. */
export function installWebSession(token: string, expiresAt: string | null, apiBaseUrl = '', user?: WebSessionUser): void {
  const expiry = expiresAt ? Date.parse(expiresAt) : Number.NaN;
  (window as unknown as { PhongTotSession: WebSessionHandle }).PhongTotSession = {
    user,
    getToken() {
      if (!Number.isNaN(expiry) && Date.now() > expiry - 30_000) {
        window.location.reload();
        return new Promise<string>(() => undefined);
      }
      return Promise.resolve(token);
    },
    logout() {
      void clearWebSession(apiBaseUrl).then(() => window.location.reload());
    },
  };
}

/** Người đăng nhập (chỉ phiên do màn đăng nhập web tạo); null khi WebView / trang host tự quản lý phiên / vào nhanh dev. */
export function webSessionUser(): WebSessionUser | null {
  if (typeof window === 'undefined') {
    return null;
  }
  return (window as unknown as { PhongTotSession?: WebSessionHandle }).PhongTotSession?.user ?? null;
}

const APP_LABEL: Readonly<Record<AppKey, string>> = { customer: 'Khách thuê', broker: 'Môi giới', host: 'Chủ nhà', admin: 'Quản trị' };

/** Dữ liệu cho `<pt-account-menu>`: tên, chữ viết tắt, dòng phụ "Môi giới · 0912…". null → không có menu tài khoản. */
export function webAccountView(): { name: string; initials: string; subtitle: string } | null {
  const u = webSessionUser();
  if (!u) {
    return null;
  }
  const role = APP_LABEL[u.app];
  return {
    name: u.displayName,
    initials: initialsOf(u.displayName),
    subtitle: u.userName && u.userName !== u.displayName ? `${role} · ${u.userName}` : role,
  };
}

/** true khi phiên hiện tại do màn đăng nhập web tạo (có thể đăng xuất). */
export function canLogout(): boolean {
  const s = (window as unknown as { PhongTotSession?: { logout?: unknown } }).PhongTotSession;
  return typeof s?.logout === 'function';
}

export function logoutWebSession(): void {
  const s = (window as unknown as { PhongTotSession?: { logout?: () => void } }).PhongTotSession;
  s?.logout?.();
}
