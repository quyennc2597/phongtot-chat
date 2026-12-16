import { createApp } from 'vue';
import { type AppKey, isDevMode, setWebAuthScope } from '@phongtot/chat-core';
import { enableParentHost, enableWebSessionAuth, isInWebView } from '@phongtot/pt-bridge';
import App from './app/App.vue';
import type { GuestHint } from '@phongtot/chat-feature/login';
import { readLaunchOptions } from './app/core/launch-options';
import { installChatWeb, setupChatWeb } from './app/setup';
import './styles.scss';

/** Tài khoản seed gợi ý trên màn đăng nhập bản dev (backend dev nhận mật khẩu bất kỳ). */
const DEV_ACCOUNTS = ['hoanganh', 'tuan.broker', 'lan.host', 'quocbao', 'thuha.admin'];

/**
 * Bản mới vừa deploy thì các chunk lazy của bản cũ (vd. ConversationPage-<hash>.js) đã bị xoá → trang đang mở (khung nhúng phongtot.com
 * giữ lâu) không mở được màn hội thoại. Tải lại MỘT lần để lấy index.html mới (index không cache); cờ trong sessionStorage chống lặp vô hạn.
 */
const RELOAD_FLAG = 'pt-chat:chunk-reload';
window.addEventListener('vite:preloadError', (event) => {
  if (sessionStorage.getItem(RELOAD_FLAG)) {
    return;
  }
  sessionStorage.setItem(RELOAD_FLAG, '1');
  event.preventDefault();
  window.location.reload();
});
window.setTimeout(() => sessionStorage.removeItem(RELOAD_FLAG), 30_000);

/**
 * Hai cách vào chat:
 *  1. WebView (app Phòng Tốt): native truyền token + vai trò (`?app=`) qua pt-bridge → khởi động luôn.
 *  2. iframe trong website khác có `?auth=parent` (D-056): trang cha đưa token qua postMessage (như app) → khởi động luôn.
 *  3. Web: trang host đã có phiên (`window.PhongTotSession`) → khởi động luôn; chưa có → cookie phiên / màn đăng nhập Phòng Tốt.
 *     MỌI loại tài khoản đăng nhập được; nhiều vai trò thì chọn; chọn "Quản trị" → chuyển sang /admin/.
 *  4. Khách CHƯA đăng nhập (D-057): web truyền `?customerPhone=&customerFullName=&customerUserName=`; app (WebView, không có token)
 *     thêm `?guest=1`. Có token / phiên thì luôn dùng token (1–3); không có → khách vãng lai (ADR-0027) với thông tin đó.
 */
/** Tham số trên URL (cả dạng `#/?…`). */
function urlParam(name: string): string | null {
  const fromSearch = new URLSearchParams(window.location.search).get(name);
  if (fromSearch !== null) {
    return fromSearch;
  }
  const q = window.location.hash.indexOf('?');
  return q >= 0 ? new URLSearchParams(window.location.hash.slice(q + 1)).get(name) : null;
}

/** UserName pfr-api (cùng mẫu launch-options / server GuestIdentity.CleanUserName). */
const USERNAME_PATTERN = /^[\w.@+-]{1,64}$/;

/** Thông tin khách chưa đăng nhập trên URL (D-057). Server vẫn kiểm tra / làm sạch lại. */
function guestHintFromUrl(): GuestHint | null {
  const phone = urlParam('customerPhone')?.trim().slice(0, 30) || null;
  const fullName = urlParam('customerFullName')?.trim().slice(0, 60) || null;
  const rawUser = urlParam('customerUserName')?.trim() ?? '';
  const userName = USERNAME_PATTERN.test(rawUser) ? rawUser : null;
  return phone || fullName || userName ? { phone, fullName, userName } : null;
}

/** `?app=` trên URL. */
function requestedApp(): string | null {
  return urlParam('app');
}

async function main(): Promise<void> {
  let chosen: AppKey | null = null;
  // Bật TRƯỚC khi app cần token; chỉ có tác dụng khi trang thật sự nằm trong iframe.
  const parentAuth = urlParam('auth') === 'parent' && enableParentHost();
  // App mở chat cho khách chưa đăng nhập (D-057): không chờ `auth:token` của native, dùng phiên khách vãng lai.
  const appGuest = isInWebView() && !parentAuth && urlParam('guest') === '1';
  if (appGuest) {
    enableWebSessionAuth();
  }
  if ((!isInWebView() || appGuest) && !parentAuth && !(window as unknown as { PhongTotSession?: unknown }).PhongTotSession) {
    // Dev + `?as=<userId>`: vào nhanh bằng /dev/token (test E2E). Bản production không có nhánh này.
    const quickDev = isDevMode() && new URLSearchParams(window.location.search).has('as');
    if (quickDev) {
      const { installDevSession } = await import('./dev-session');
      installDevSession();
    } else {
      // Khung chat khách (`?app=customer`, nút chat ở phongtot.com): phiên đăng nhập riêng, không dùng chung với admin / môi giới.
      if (requestedApp() === 'customer' || appGuest) {
        setWebAuthScope('customer');
      }
      const { startWebSession } = await import('@phongtot/chat-feature/login');
      chosen = await startWebSession({
        here: 'web',
        subtitle: 'Chat',
        devAccounts: isDevMode() ? DEV_ACCOUNTS : [],
        guest: guestHintFromUrl(),
      });
    }
  }
  const launch = readLaunchOptions(chosen);
  if (chosen && chosen !== 'admin') {
    launch.appKey = chosen; // vai trò người dùng vừa chọn thắng `?app=` trên URL
  }
  setupChatWeb(launch);
  const app = createApp(App);
  installChatWeb(app);
  app.mount('#app');
}

main().catch((err: unknown) => console.error(err));
