import { isDevMode } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import { adminConfig } from './app/app.config';
import { AdminShellComponent } from './app/layout/admin-shell.component';

/**
 * Vào admin: Phòng Tốt for Work đã có phiên (`window.PhongTotSession`) → khởi động luôn; chưa có → cookie phiên / màn đăng nhập.
 * MỌI loại tài khoản đăng nhập được: có quyền quản trị (role Admin / Manager — `Auth:AdminRoles`) → vào admin (nhiều vai trò thì chọn);
 * không có → chuyển sang web chat với vai trò của mình.
 */
async function main(): Promise<void> {
  if (!(window as unknown as { PhongTotSession?: unknown }).PhongTotSession) {
    // Dev + `?as=<userId>`: vào nhanh bằng /dev/token (test E2E). Bản production không có nhánh này.
    if (isDevMode() && new URLSearchParams(window.location.search).has('as')) {
      const { installAdminDevSession } = await import('./dev-session');
      installAdminDevSession();
    } else {
      const { startWebSession } = await import('@phongtot/chat-feature/login');
      await startWebSession({
        here: 'admin',
        subtitle: 'for Work · Quản trị chat',
        devAccounts: isDevMode() ? ['thuha.admin', 'hoanganh', 'quocbao'] : [],
      });
    }
  }
  await bootstrapApplication(AdminShellComponent, adminConfig);
}

main().catch((err: unknown) => console.error(err));
