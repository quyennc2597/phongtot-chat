/**
 * Thay `isDevMode()` của Angular (ADR-0026). Bản build production (`vite build`, mode mặc định) → false và nhánh dev
 * (đăng nhập nhanh `?as=`, tài khoản seed gợi ý) bị loại khỏi bundle. `--mode development` (VS F5) và vitest → true.
 */
export function isDevMode(): boolean {
  return import.meta.env.MODE !== 'production';
}
