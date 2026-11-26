/**
 * Cầu nối với hệ thống đăng nhập CÓ SẴN của app (JWT do SSO Phòng Tốt / pfr-api cấp).
 * Chat KHÔNG cấp token riêng — dùng lại đúng JWT app đang có.
 *
 * appType theo app:
 *   App khách  (PFR) → 'customer'
 *   App Pro    (PFP) → 'broker'
 *   App Host   (PFH) → 'host'
 */
import { toPfrAppCode, type AppType } from '@phongtot/pt-bridge/native';

// TODO(đội RN): thay bằng store/auth service thật của app (Redux, Zustand, MMKV-encrypted...).
declare const appAuth: {
  /** JWT hiện tại (có thể đã hết hạn). */
  getAccessToken(): Promise<string | null>;
  /** Gọi SSO Phòng Tốt làm mới token; trả null nếu phải đăng nhập lại. */
  refreshAccessToken(): Promise<string | null>;
};

/** Mỗi bản build app cố định 1 appType (ví dụ đọc từ biến build). */
export const APP_TYPE: AppType = 'broker';

/** Đọc `exp` của JWT (không verify — chỉ để biết có cần làm mới). */
function jwtExp(token: string): number | null {
  try {
    const part = token.split('.')[1];
    if (!part) return null;
    const json = globalThis.atob(part.replace(/-/g, '+').replace(/_/g, '/'));
    const exp = (JSON.parse(json) as { exp?: unknown }).exp;
    return typeof exp === 'number' ? exp : null;
  } catch {
    return null;
  }
}

/**
 * Token còn hạn ≥ 2 phút; nếu không thì làm mới.
 * `force=true` khi web báo `auth:expired` lần thứ 2 liên tiếp (token cũ bị server từ chối).
 */
export async function getFreshToken(force = false): Promise<string | null> {
  const current = await appAuth.getAccessToken();
  const exp = current ? jwtExp(current) : null;
  const stillValid = current && (exp === null || exp - Date.now() / 1000 > 120);
  if (stillValid && !force) return current;
  return appAuth.refreshAccessToken();
}

/** Header cho mọi request REST native tự gọi tới chat API. */
export async function chatHeaders(): Promise<Record<string, string>> {
  const token = await getFreshToken();
  if (!token) throw new Error('not_authenticated');
  return { Authorization: `Bearer ${token}`, 'X-App-Type': toPfrAppCode(APP_TYPE) };
}
