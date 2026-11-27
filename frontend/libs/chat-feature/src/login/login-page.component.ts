import { ChangeDetectionStrategy, Component, type ElementRef, computed, input, output, signal, viewChild } from '@angular/core';
import { type AppKey, WebLoginError, type WebSessionInfo, clearWebSession, fetchWebSession, loginWithPhongTot } from '@phongtot/chat-core';

export interface WebLoginOutcome {
  token: string;
  app: AppKey;
  session: WebSessionInfo;
}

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

/**
 * MÀN ĐĂNG NHẬP DÙNG CHUNG (chat-web chạy độc lập + admin) — tài khoản Phòng Tốt (pfr-api /User/Login).
 * Bước 1: số điện thoại / tên đăng nhập + mật khẩu. Bước 2 (khi tài khoản có nhiều vai trò trong `allowedApps`): chọn vai trò.
 * Không dùng trong WebView (native truyền token + vai trò).
 */
@Component({
  selector: 'pt-login-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main class="wrap">
      <section class="card" [attr.aria-labelledby]="'login-title'">
        <p class="brand">
          Phòng tốt<span>{{ subtitle() }}</span>
        </p>

        @if (step() === 'form') {
          <h1 id="login-title">Đăng nhập</h1>
          <p class="hint">Dùng tài khoản Phòng Tốt của bạn.</p>
          <form (submit)="submit($event)" novalidate>
            <label for="pt-login-user">Số điện thoại hoặc tên đăng nhập</label>
            <input
              #user
              id="pt-login-user"
              name="username"
              autocomplete="username"
              inputmode="text"
              required
              [disabled]="busy()"
              [value]="userName()"
              (input)="userName.set(user.value)"
            />
            <label for="pt-login-pass">Mật khẩu</label>
            <div class="pass">
              <input
                #pass
                id="pt-login-pass"
                name="password"
                autocomplete="current-password"
                required
                [type]="showPass() ? 'text' : 'password'"
                [disabled]="busy()"
                [value]="password()"
                (input)="password.set(pass.value)"
              />
              <button type="button" class="toggle" [attr.aria-pressed]="showPass()" (click)="showPass.set(!showPass())">
                {{ showPass() ? 'Ẩn' : 'Hiện' }}
              </button>
            </div>
            @if (error(); as err) {
              <p class="error" role="alert">{{ err }}</p>
            }
            <button type="submit" class="submit" [disabled]="busy()">{{ busy() ? 'Đang đăng nhập…' : 'Đăng nhập' }}</button>
          </form>
          @if (devAccounts().length > 0) {
            <details class="dev">
              <summary>Tài khoản thử (chỉ có ở bản dev)</summary>
              <p>Mật khẩu bất kỳ. Ví dụ:</p>
              <ul>
                @for (a of devAccounts(); track a) {
                  <li>
                    <button type="button" class="link" (click)="userName.set(a)">{{ a }}</button>
                  </li>
                }
              </ul>
            </details>
          }
        } @else {
          <h1 id="login-title">Chọn vai trò</h1>
          <p class="hint">
            Xin chào <strong>{{ session()?.displayName || session()?.userName }}</strong>. Tài khoản của bạn có nhiều vai trò — chọn vai trò
            để chat.
          </p>
          <ul class="roles">
            @for (r of roles(); track r.app) {
              <li>
                <button type="button" class="role" (click)="choose(r.app)">
                  <strong>{{ r.label }}</strong>
                  <span>{{ r.description }}</span>
                </button>
              </li>
            }
          </ul>
          <button type="button" class="link back" (click)="reset()">← Đăng nhập tài khoản khác</button>
        }
      </section>
    </main>
  `,
  styles: `
    :host {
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
      font-size: var(--pt-fs-body);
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
  `,
})
export class LoginPageComponent {
  /** Gốc API chat ('' = cùng origin — app .NET gộp). */
  readonly apiBaseUrl = input<string>('');
  readonly subtitle = input<string>('Chat');
  /** Vai trò app này cho phép (admin: ['admin']; web chat: customer / broker / host). */
  readonly allowedApps = input.required<readonly AppKey[]>();
  /** Thông báo khi tài khoản không có vai trò nào trong `allowedApps`. */
  readonly noRoleMessage = input<string>('Tài khoản không có quyền dùng ứng dụng này.');
  /** Vai trò ưu tiên khi tài khoản có (trang admin → 'admin') — có thì vào luôn, không hỏi. */
  readonly preferApp = input<AppKey | null>(null);
  /** Chỉ bản dev: gợi ý tài khoản seed. */
  readonly devAccounts = input<readonly string[]>([]);

  readonly done = output<WebLoginOutcome>();

  protected readonly step = signal<'form' | 'role'>('form');
  protected readonly userName = signal('');
  protected readonly password = signal('');
  protected readonly showPass = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly session = signal<WebSessionInfo | null>(null);
  private token: string | null = null;

  private readonly userInput = viewChild<ElementRef<HTMLInputElement>>('user');

  protected readonly roles = computed(() => {
    const allowed = this.allowedApps();
    return (this.session()?.apps ?? []).filter((a) => allowed.includes(a)).map((a) => ROLE_OPTIONS[a]);
  });

  protected async submit(e: Event): Promise<void> {
    e.preventDefault();
    const user = this.userName().trim();
    if (!user || !this.password()) {
      this.error.set('Nhập số điện thoại / tên đăng nhập và mật khẩu.');
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    try {
      const token = await loginWithPhongTot(this.apiBaseUrl(), user, this.password());
      const session = await fetchWebSession(this.apiBaseUrl(), token);
      this.token = token;
      this.session.set(session);
      const roles = this.roles();
      const preferred = roles.find((r) => r.app === this.preferApp());
      if (roles.length === 0) {
        this.error.set(this.noRoleMessage());
        this.token = null;
        this.session.set(null);
      } else if (preferred) {
        this.choose(preferred.app);
      } else if (roles.length === 1 && roles[0]) {
        this.choose(roles[0].app);
      } else {
        this.step.set('role');
      }
    } catch (err: unknown) {
      this.error.set(err instanceof WebLoginError ? err.message : 'Đăng nhập thất bại. Vui lòng thử lại.');
    } finally {
      this.password.set('');
      this.busy.set(false);
    }
  }

  protected choose(app: AppKey): void {
    const session = this.session();
    if (this.token && session) {
      this.done.emit({ token: this.token, app, session });
    }
  }

  /** Phiên khôi phục từ cookie nhưng tài khoản có nhiều vai trò → mở thẳng bước chọn vai trò. */
  showRoles(token: string, session: WebSessionInfo): void {
    this.token = token;
    this.session.set(session);
    this.step.set('role');
  }

  protected reset(): void {
    void clearWebSession(this.apiBaseUrl());
    this.token = null;
    this.session.set(null);
    this.step.set('form');
    setTimeout(() => this.userInput()?.nativeElement.focus(), 0);
  }
}
