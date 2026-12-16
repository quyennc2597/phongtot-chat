<script setup lang="ts">
/**
 * MÀN ĐĂNG NHẬP DÙNG CHUNG (chat-web chạy độc lập + admin) — tài khoản Phòng Tốt (pfr-api /User/Login).
 * Bước 1: số điện thoại / tên đăng nhập + mật khẩu. Bước 2 (khi tài khoản có nhiều vai trò trong `allowedApps`): chọn vai trò.
 * `allowGuest` (web chat — ADR-0027): mở đầu bằng "nhập số điện thoại để chat ngay", không cần tài khoản; có link sang đăng nhập.
 * Không dùng trong WebView (native truyền token + vai trò).
 */
import { computed, ref, shallowRef, useTemplateRef } from 'vue';
import {
  type AppKey,
  WebLoginError,
  type WebSessionInfo,
  clearWebSession,
  fetchWebSession,
  loginWithPhongTot,
  startGuestChat,
} from '@phongtot/chat-core';
import type { GuestHint, WebLoginOutcome } from './types';

interface RoleOption {
  app: AppKey;
  label: string;
  description: string;
}

const ROLE_OPTIONS: Readonly<Record<AppKey, RoleOption>> = {
  customer: { app: 'customer', label: 'Khách thuê', description: 'Nhắn với môi giới, chủ nhà và Phòng Tốt Hỗ trợ' },
  broker: { app: 'broker', label: 'Môi giới', description: 'Trả lời khách thuê, trao đổi với chủ nhà' },
  host: { app: 'host', label: 'Chủ nhà', description: 'Trao đổi với môi giới về phòng của bạn' },
  admin: { app: 'admin', label: 'Quản trị (Phòng Tốt Hỗ trợ)', description: 'Hộp thư hỗ trợ, giám sát hội thoại' },
};

const props = withDefaults(
  defineProps<{
    /** Gốc API chat ('' = cùng origin — app .NET gộp). */
    apiBaseUrl?: string;
    subtitle?: string;
    /** Vai trò app này cho phép (admin: ['admin']; web chat: customer / broker / host). */
    allowedApps: readonly AppKey[];
    /** Thông báo khi tài khoản không có vai trò nào trong `allowedApps`. */
    noRoleMessage?: string;
    /** Vai trò ưu tiên khi tài khoản có (trang admin → 'admin') — có thì vào luôn, không hỏi. */
    preferApp?: AppKey | null;
    /** Chỉ bản dev: gợi ý tài khoản seed. */
    devAccounts?: readonly string[];
    /** Cho khách chưa có tài khoản nhập số điện thoại để chat ngay (web chat; admin thì không). */
    allowGuest?: boolean;
    /** Điền sẵn form khách (D-057) — SĐT / tên / UserName do trang / app truyền sang. */
    guestPrefill?: GuestHint | null;
  }>(),
  {
    apiBaseUrl: '',
    subtitle: 'Chat',
    noRoleMessage: 'Tài khoản không có quyền dùng ứng dụng này.',
    preferApp: null,
    devAccounts: () => [],
    allowGuest: false,
    guestPrefill: null,
  },
);

const emit = defineEmits<{ done: [outcome: WebLoginOutcome] }>();

const firstStep = (): 'guest' | 'form' => (props.allowGuest ? 'guest' : 'form');
const step = ref<'guest' | 'form' | 'role'>(firstStep());
const guestPhone = ref(props.guestPrefill?.phone ?? '');
const guestName = ref(props.guestPrefill?.fullName ?? '');
const userName = ref('');
const password = ref('');
const showPass = ref(false);
const busy = ref(false);
const error = ref<string | null>(null);
const session = shallowRef<WebSessionInfo | null>(null);
let token: string | null = null;

const userInput = useTemplateRef<HTMLInputElement>('user');

const roles = computed(() => {
  const allowed = props.allowedApps;
  return (session.value?.apps ?? []).filter((a) => allowed.includes(a)).map((a) => ROLE_OPTIONS[a]);
});

async function submit(e: Event): Promise<void> {
  e.preventDefault();
  const user = userName.value.trim();
  if (!user || !password.value) {
    error.value = 'Nhập số điện thoại / tên đăng nhập và mật khẩu.';
    return;
  }
  busy.value = true;
  error.value = null;
  try {
    const t = await loginWithPhongTot(props.apiBaseUrl, user, password.value);
    const s = await fetchWebSession(props.apiBaseUrl, t);
    token = t;
    session.value = s;
    const list = roles.value;
    const preferred = list.find((r) => r.app === props.preferApp);
    if (list.length === 0) {
      error.value = props.noRoleMessage;
      token = null;
      session.value = null;
    } else if (preferred) {
      choose(preferred.app);
    } else if (list.length === 1 && list[0]) {
      choose(list[0].app);
    } else {
      step.value = 'role';
    }
  } catch (err: unknown) {
    error.value = err instanceof WebLoginError ? err.message : 'Đăng nhập thất bại. Vui lòng thử lại.';
  } finally {
    password.value = '';
    busy.value = false;
  }
}

/** Cùng quy tắc với server (GuestIdentity.NormalizePhone) — server vẫn là nơi kiểm tra cuối. */
function looksLikePhone(value: string): boolean {
  const digits = value.replace(/[\s.\-()]/g, '').replace(/^\+?84(?=\d{9}$)/, '0');
  return /^0[35789]\d{8}$/.test(digits);
}

async function submitGuest(e: Event): Promise<void> {
  e.preventDefault();
  const phone = guestPhone.value.trim();
  if (!looksLikePhone(phone)) {
    error.value = 'Số điện thoại không hợp lệ. Ví dụ: 0912 345 678.';
    return;
  }
  busy.value = true;
  error.value = null;
  try {
    const t = await startGuestChat(props.apiBaseUrl, phone, guestName.value.trim() || null, props.guestPrefill?.userName ?? null);
    const s = await fetchWebSession(props.apiBaseUrl, t);
    token = t;
    session.value = s;
    choose('customer');
  } catch (err: unknown) {
    error.value = err instanceof WebLoginError ? err.message : 'Không bắt đầu chat được. Vui lòng thử lại.';
  } finally {
    busy.value = false;
  }
}

function goTo(next: 'guest' | 'form'): void {
  error.value = null;
  step.value = next;
}

function choose(app: AppKey): void {
  const s = session.value;
  if (token && s) {
    emit('done', { token, app, session: s });
  }
}

/** Phiên khôi phục từ cookie nhưng tài khoản có nhiều vai trò → mở thẳng bước chọn vai trò. */
function showRoles(t: string, s: WebSessionInfo): void {
  token = t;
  session.value = s;
  step.value = 'role';
}

function reset(): void {
  void clearWebSession(props.apiBaseUrl);
  token = null;
  session.value = null;
  step.value = firstStep();
  setTimeout(() => userInput.value?.focus(), 0);
}

defineExpose({ showRoles });
</script>

<template>
  <component :is="'pt-login-page'">
    <main class="wrap">
      <section class="card" aria-labelledby="login-title">
        <p class="brand">
          Phòng tốt<span>{{ subtitle }}</span>
        </p>

        <template v-if="step === 'guest'">
          <h1 id="login-title">Chat với Phòng Tốt</h1>
          <p class="hint">Nhập số điện thoại để bắt đầu chat ngay, không cần tài khoản.</p>
          <form novalidate @submit="submitGuest($event)">
            <label for="pt-guest-phone">Số điện thoại</label>
            <input
              id="pt-guest-phone"
              v-model="guestPhone"
              name="tel"
              type="tel"
              autocomplete="tel"
              inputmode="tel"
              placeholder="0912 345 678"
              required
              :disabled="busy"
            />
            <label for="pt-guest-name">Tên của bạn <span class="optional">(không bắt buộc)</span></label>
            <input id="pt-guest-name" v-model="guestName" name="name" autocomplete="name" maxlength="60" :disabled="busy" />
            <p v-if="error" class="error" role="alert">{{ error }}</p>
            <button type="submit" class="submit" :disabled="busy">{{ busy ? 'Đang mở chat…' : 'Chat ngay' }}</button>
          </form>
          <p class="switch">
            Đã có tài khoản Phòng Tốt?
            <button type="button" class="link" @click="goTo('form')">Đăng nhập</button>
          </p>
        </template>
        <template v-else-if="step === 'form'">
          <h1 id="login-title">Đăng nhập</h1>
          <p class="hint">Dùng tài khoản Phòng Tốt của bạn.</p>
          <form novalidate @submit="submit($event)">
            <label for="pt-login-user">Số điện thoại hoặc tên đăng nhập</label>
            <input
              id="pt-login-user"
              ref="user"
              v-model="userName"
              name="username"
              autocomplete="username"
              inputmode="text"
              required
              :disabled="busy"
            />
            <label for="pt-login-pass">Mật khẩu</label>
            <div class="pass">
              <input
                id="pt-login-pass"
                v-model="password"
                name="password"
                autocomplete="current-password"
                required
                :type="showPass ? 'text' : 'password'"
                :disabled="busy"
              />
              <button type="button" class="toggle" :aria-pressed="showPass" @click="showPass = !showPass">
                {{ showPass ? 'Ẩn' : 'Hiện' }}
              </button>
            </div>
            <p v-if="error" class="error" role="alert">{{ error }}</p>
            <button type="submit" class="submit" :disabled="busy">{{ busy ? 'Đang đăng nhập…' : 'Đăng nhập' }}</button>
          </form>
          <p v-if="allowGuest" class="switch">
            <button type="button" class="link" @click="goTo('guest')">← Chat không cần tài khoản</button>
          </p>
          <details v-if="devAccounts.length > 0" class="dev">
            <summary>Tài khoản thử (chỉ có ở bản dev)</summary>
            <p>Mật khẩu bất kỳ. Ví dụ:</p>
            <ul>
              <li v-for="a in devAccounts" :key="a">
                <button type="button" class="link" @click="userName = a">{{ a }}</button>
              </li>
            </ul>
          </details>
        </template>
        <template v-else>
          <h1 id="login-title">Chọn vai trò</h1>
          <p class="hint">
            Xin chào <strong>{{ session?.displayName || session?.userName }}</strong>. Tài khoản của bạn có nhiều vai trò — chọn vai trò để
            chat.
          </p>
          <ul class="roles">
            <li v-for="r in roles" :key="r.app">
              <button type="button" class="role" @click="choose(r.app)">
                <strong>{{ r.label }}</strong>
                <span>{{ r.description }}</span>
              </button>
            </li>
          </ul>
          <button type="button" class="link back" @click="reset()">← Đăng nhập tài khoản khác</button>
        </template>
      </section>
    </main>
  </component>
</template>

<style scoped lang="scss">
pt-login-page {
  display: block;
  min-height: 100dvh;
  background: var(--pt-bg);
}

.wrap {
  display: flex;
  align-items: center;
  justify-content: center;
  min-height: 100dvh;
  padding: var(--pt-space-4);
}

.card {
  width: min(400px, 100%);
  padding: var(--pt-space-6);
  border: 1px solid var(--pt-border);
  border-radius: var(--pt-radius-panel);
  background: var(--pt-surface);
  box-shadow: var(--pt-shadow-modal);
}

.brand {
  display: flex;
  flex-direction: column;
  margin: 0 0 var(--pt-space-5);
  font-family: var(--pt-font-heading);
  font-size: 22px;
  font-weight: var(--pt-fw-bold);
  color: var(--pt-navy);
}

.brand span {
  font-family: inherit;
  font-size: var(--pt-fs-caption);
  font-weight: var(--pt-fw-medium);
  color: var(--pt-muted);
}

h1 {
  margin: 0;
  font-size: var(--pt-fs-h1-web);
  font-weight: var(--pt-fw-bold);
}

.hint {
  margin: var(--pt-space-1) 0 var(--pt-space-5);
  color: var(--pt-muted);
}

form {
  display: flex;
  flex-direction: column;
  gap: var(--pt-space-2);
}

label {
  font-size: var(--pt-fs-sub);
  font-weight: var(--pt-fw-medium);
}

input {
  width: 100%;
  height: var(--pt-touch);
  padding: 0 var(--pt-space-3);
  border: 1px solid var(--pt-border);
  border-radius: var(--pt-radius-input);
  font-size: var(--pt-fs-input);
  color: var(--pt-ink);
  background: var(--pt-surface);
}

input:focus-visible {
  border-color: var(--pt-navy);
  outline: 2px solid var(--pt-focus-ring);
  outline-offset: 1px;
}

.pass {
  position: relative;
  margin-bottom: var(--pt-space-2);
}

.pass input {
  padding-right: 64px;
}

.toggle {
  position: absolute;
  top: 0;
  right: 0;
  height: var(--pt-touch);
  padding: 0 var(--pt-space-3);
  border: 0;
  font-size: var(--pt-fs-sub);
  color: var(--pt-muted);
  background: none;
}

.error {
  margin: 0;
  padding: var(--pt-space-2) var(--pt-space-3);
  border-radius: var(--pt-radius-input);
  font-size: var(--pt-fs-sub);
  color: var(--pt-danger-fg);
  background: var(--pt-danger-bg);
}

.submit {
  height: var(--pt-touch);
  margin-top: var(--pt-space-2);
  border: 0;
  border-radius: var(--pt-radius-button);
  font-size: var(--pt-fs-body);
  font-weight: var(--pt-fw-semibold);
  color: var(--pt-on-accent);
  background: var(--pt-navy);
}

.submit:disabled {
  opacity: 0.7;
}

.roles {
  display: flex;
  flex-direction: column;
  gap: var(--pt-space-2);
  margin: 0 0 var(--pt-space-4);
  padding: 0;
  list-style: none;
}

.role {
  display: flex;
  flex-direction: column;
  gap: 2px;
  width: 100%;
  padding: var(--pt-space-3) var(--pt-space-4);
  border: 1px solid var(--pt-border);
  border-radius: var(--pt-radius-button);
  text-align: left;
  color: var(--pt-ink);
  background: var(--pt-surface);
}

.role:hover,
.role:focus-visible {
  border-color: var(--pt-navy);
}

.role span {
  font-size: var(--pt-fs-sub);
  color: var(--pt-muted);
}

.link {
  padding: 0;
  border: 0;
  font-size: var(--pt-fs-sub);
  color: var(--pt-navy);
  background: none;
  text-decoration: underline;
}

.optional {
  font-weight: var(--pt-fw-regular);
  color: var(--pt-muted);
}

.switch {
  margin: var(--pt-space-4) 0 0;
  font-size: var(--pt-fs-sub);
  color: var(--pt-muted);
}

.dev {
  margin-top: var(--pt-space-5);
  font-size: var(--pt-fs-sub);
  color: var(--pt-muted);
}

.dev ul {
  display: flex;
  flex-wrap: wrap;
  gap: var(--pt-space-2) var(--pt-space-3);
  margin: 0;
  padding: 0;
  list-style: none;
}
</style>
