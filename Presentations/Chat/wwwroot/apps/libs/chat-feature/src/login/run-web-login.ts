import { createApp, h, ref } from 'vue';
import {
  webAuthScope,
  type AppKey,
  type WebSessionInfo,
  fetchWebSession,
  installWebSession,
  parseAppKey,
  rememberWebApp,
  restoreWebToken,
  startGuestChat,
} from '@phongtot/chat-core';
import PtLoginPage from './PtLoginPage.vue';
import type { GuestHint, WebLoginOutcome } from './types';

const CUSTOMER_ONLY: readonly AppKey[] = ['customer'];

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
  /** Khách chưa đăng nhập do trang / app truyền sang (D-057). Chỉ dùng khi không có phiên. */
  guest?: GuestHint | null;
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
  // Không có phiên (luồng token / phiên luôn được ưu tiên ở trên) → khách vãng lai theo thông tin trang / app truyền sang.
  const guest = options.here === 'web' ? (options.guest ?? null) : null;
  if (guest?.phone) {
    try {
      const token = await startGuestChat(api, guest.phone, guest.fullName, guest.userName);
      const session = await fetchWebSession(api, token);
      return finish(options, { token, app: 'customer', session });
    } catch {
      // SĐT sai / server từ chối → hiện form khách đã điền sẵn để khách sửa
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
  // Khung chat khách: luôn là Khách thuê (phiên riêng — không lấy vai trò admin / môi giới đã chọn ở nơi khác).
  if (here === 'web' && webAuthScope() === 'customer' && apps.includes('customer')) {
    return 'customer';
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
  const host = document.createElement('div');
  host.className = 'pt-login-host';
  document.body.prepend(host);
  document.title = `Đăng nhập · Phòng Tốt ${options.subtitle}`;

  const outcome = await new Promise<WebLoginOutcome>((resolve) => {
    const page = ref<InstanceType<typeof PtLoginPage> | null>(null);
    const app = createApp({
      mounted() {
        if (preset) {
          page.value?.showRoles(preset.token, preset.session);
        }
      },
      render: () =>
        h(PtLoginPage, {
          ref: page,
          apiBaseUrl: options.apiBaseUrl ?? '',
          subtitle: options.subtitle,
          // Khung chat khách: chỉ vai trò Khách thuê.
          allowedApps: webAuthScope() === 'customer' ? CUSTOMER_ONLY : ALL_APPS,
          devAccounts: options.devAccounts ?? [],
          preferApp: options.here === 'admin' ? 'admin' : null,
          // ADR-0027: web chat cho khách nhập số điện thoại là chat ngay (admin thì không).
          allowGuest: options.here === 'web',
          guestPrefill: options.here === 'web' ? (options.guest ?? null) : null,
          onDone: (o: WebLoginOutcome) => {
            app.unmount();
            resolve(o);
          },
        }),
    });
    app.mount(host);
  });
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
