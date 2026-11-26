import { isDevMode } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import { AdminShellComponent } from './app/layout/admin-shell.component';
import { adminConfig } from './app/app.config';

async function main(): Promise<void> {
  // Chỉ khi `ng serve` (dev): giả lập đăng nhập Phòng Tốt for Work bằng /dev/token. Bản production không chạy nhánh này.
  if (isDevMode() && !(window as unknown as { PhongTotSession?: unknown }).PhongTotSession) {
    const { installAdminDevSession } = await import('./dev-session');
    installAdminDevSession();
  }
  await bootstrapApplication(AdminShellComponent, adminConfig);
}

main().catch((err: unknown) => console.error(err));
