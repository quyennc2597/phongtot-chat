import { isDevMode } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import { isInWebView } from '@phongtot/pt-bridge';
import { AppComponent } from './app/app.component';
import { chatWebConfig } from './app/app.config';
import { readLaunchOptions } from './app/core/launch-options';

async function main(): Promise<void> {
  // Chỉ khi `ng serve` (dev) và KHÔNG ở trong WebView (WebView: token do native gửi qua `auth:token`):
  // giả lập đăng nhập Phòng Tốt bằng /dev/token. Bản build production không chạy nhánh này.
  if (isDevMode() && !isInWebView() && !(window as unknown as { PhongTotSession?: unknown }).PhongTotSession) {
    const { installDevSession } = await import('./dev-session');
    if (!installDevSession()) {
      return; // đang hiện bảng chọn tài khoản
    }
  }
  // Chế độ 1 (web độc lập) và 3 (WebView: ?embed=1&app=broker|host|customer).
  await bootstrapApplication(AppComponent, chatWebConfig(readLaunchOptions()));
}

main().catch((err: unknown) => console.error(err));
