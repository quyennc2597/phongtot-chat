import { isDevMode } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import type { AppKey } from '@phongtot/chat-core';
import { isInWebView } from '@phongtot/pt-bridge';
import { AppComponent } from './app/app.component';
import { chatWebConfig } from './app/app.config';
import { readLaunchOptions } from './app/core/launch-options';

/** Tài khoản seed gợi ý trên màn đăng nhập bản dev (backend dev nhận mật khẩu bất kỳ). */
const DEV_ACCOUNTS = ['hoanganh', 'tuan.broker', 'lan.host', 'quocbao', 'thuha.admin'];

/**
 * Hai cách vào chat:
 *  1. WebView (app Phòng Tốt): native truyền token + vai trò (`?app=`) qua pt-bridge → khởi động luôn.
 *  2. Web: trang host đã có phiên (`window.PhongTotSession`) → khởi động luôn; chưa có → cookie phiên / màn đăng nhập Phòng Tốt.
 *     MỌI loại tài khoản đăng nhập được; nhiều vai trò thì chọn; chọn "Quản trị" → chuyển sang /admin/.
 */
async function main(): Promise<void> {
  let chosen: AppKey | null = null;
  if (!isInWebView() && !(window as unknown as { PhongTotSession?: unknown }).PhongTotSession) {
    // Dev + `?as=<userId>`: vào nhanh bằng /dev/token (test E2E). Bản production không có nhánh này.
    const quickDev = isDevMode() && new URLSearchParams(window.location.search).has('as');
    if (quickDev) {
      const { installDevSession } = await import('./dev-session');
      installDevSession();
    } else {
      const { startWebSession } = await import('@phongtot/chat-feature/login');
      chosen = await startWebSession({ here: 'web', subtitle: 'Chat', devAccounts: isDevMode() ? DEV_ACCOUNTS : [] });
    }
  }
  const launch = readLaunchOptions(chosen);
  if (chosen && chosen !== 'admin') {
    launch.appKey = chosen; // vai trò người dùng vừa chọn thắng `?app=` trên URL
  }
  await bootstrapApplication(AppComponent, chatWebConfig(launch));
}

main().catch((err: unknown) => console.error(err));
