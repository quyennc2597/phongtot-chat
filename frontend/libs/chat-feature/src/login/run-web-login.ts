import { provideZonelessChangeDetection } from '@angular/core';
import { createApplication } from '@angular/platform-browser';
import {
  type AppKey,
  type WebSessionInfo,
  fetchWebSession,
  installWebSession,
  parseAppKey,
  rememberWebApp,
  restoreWebToken,
} from '@phongtot/chat-core';
import { LoginPageComponent, type WebLoginOutcome } from './login-page.component';

const ALL_APPS: readonly AppKey[] = ['customer', 'broker', 'host', 'admin'];

export interface StartWebSessionOptions {
  /** App đang mở: web chat (khách / môi giới / chủ nhà) hay admin. */
  here: 'web' | 'admin';
  subtitle: string;
  apiBaseUrl?: string;
  /** URL web chat và admin — chọn vai trò thuộc app kia thì chuyển sang (cookie phiên đi theo, không đăng nhập lại). */
  webUrl?: string;
  adminUrl?: string;
  devAccounts?: readonly string[];
}

/**
 * MỌI tài khoản (khách thuê, môi giới, chủ nhà, admin) đăng nhập ở CẢ web chat lẫn admin — ADR-0023:
 *  1. Cookie phiên còn hạn → lấy lại token (không hiện màn đăng nhập).
 *  2. Chưa có → màn đăng nhập Phòng Tốt.
 *  3. Vai trò: `?app=` trên URL (nếu tài khoản có) → 1 vai trò thì dùng luôn → nhiều thì cho chọn.
 *  4. Vai trò thuộc app kia (admin ↔ web chat) → chuyển trang; cùng app → cài `window.PhongTotSession` và trả vai trò.
 */
export async function startWebSession(options: StartWebSessionOptions): Promise<AppKey> {
  const api = options.apiBaseUrl ?? '';
  const restored = await restoreWebToken(api);
  if (restored) {
    try {
      const session = await fetchWebSession(api, restored.token);
      const preset = presetApp(options.here, session.apps, restored.app);
      if (preset) {
        return finish(options, { token: restored.token, app: preset, session });
      }
      return finish(options, await showLogin(options, { token: restored.token, session }));
    } catch {
      // cookie cũ / token không còn hợp lệ → đăng nhập lại
    }
  }
  return finish(options, await showLogin(options, null));
}

/**
 * Vai trò xác định được không cần hỏi: đang ở trang admin và có quyền admin; vai trò đã chọn lần trước (server nhớ);
 * `?app=` khi được chuyển từ trang admin sang; hoặc tài khoản chỉ có 1 vai trò.
 */
function presetApp(here: 'web' | 'admin', apps: readonly AppKey[], saved: AppKey | null): AppKey | null {
  if (here === 'admin' && apps.includes('admin')) {
    return 'admin';
  }
  const requested = parseAppKey(new URLSearchParams(window.location.search).get('app'));
  for (const app of [saved, requested]) {
    if (here === 'web' && app && app !== 'admin' && apps.includes(app)) {
      return app;
    }
  }
  return apps.length === 1 ? (apps[0] ?? null) : null;
}

async function showLogin(
  options: StartWebSessionOptions,
  preset: { token: string; session: WebSessionInfo } | null,
): Promise<WebLoginOutcome> {
  const host = document.createElement('pt-login-page');
  document.body.prepend(host);
  const appRef = await createApplication({ providers: [provideZonelessChangeDetection()] });
  const ref = appRef.bootstrap(LoginPageComponent, host);
  ref.setInput('apiBaseUrl', options.apiBaseUrl ?? '');
  ref.setInput('subtitle', options.subtitle);
  ref.setInput('allowedApps', ALL_APPS);
  ref.setInput('devAccounts', options.devAccounts ?? []);
  ref.setInput('preferApp', options.here === 'admin' ? 'admin' : null);
  document.title = `Đăng nhập · Phòng Tốt ${options.subtitle}`;
  if (preset) {
    ref.instance.showRoles(preset.token, preset.session);
    ref.changeDetectorRef.detectChanges();
  }

  const outcome = await new Promise<WebLoginOutcome>((resolve) => {
    const sub = ref.instance.done.subscribe((o) => {
      sub.unsubscribe();
      resolve(o);
    });
  });
  appRef.destroy();
  host.remove();
  return outcome;
}

/** Cùng app → cài phiên + trả vai trò; khác app → chuyển trang (Promise không bao giờ resolve). */
async function finish(options: StartWebSessionOptions, outcome: WebLoginOutcome): Promise<AppKey> {
  await rememberWebApp(options.apiBaseUrl ?? '', outcome.app);
  const isAdmin = outcome.app === 'admin';
  if (isAdmin && options.here === 'web') {
    window.location.assign(options.adminUrl ?? '/admin/');
    return new Promise<AppKey>(() => undefined);
  }
  if (!isAdmin && options.here === 'admin') {
    window.location.assign(`${options.webUrl ?? '/'}?app=${outcome.app}#/`);
    return new Promise<AppKey>(() => undefined);
  }
  installWebSession(outcome.token, outcome.session.expiresAt, options.apiBaseUrl ?? '', {
    displayName: outcome.session.displayName || outcome.session.userName || 'Tài khoản',
    userName: outcome.session.userName,
    app: outcome.app,
  });
  return outcome.app;
}
