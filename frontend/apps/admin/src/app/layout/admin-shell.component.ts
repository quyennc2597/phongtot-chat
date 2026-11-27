import { ChangeDetectionStrategy, Component, type ElementRef, computed, inject, signal, viewChild } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { ConversationStore, logoutWebSession, webAccountView } from '@phongtot/chat-core';
import { AccountMenuComponent, PtIconComponent, type PtIconName } from '@phongtot/chat-ui/shell';
import { AdminStore } from '../core/admin.store';

interface NavItem {
  label: string;
  icon: PtIconName;
  route: string | null;
  href: string | null;
  badge: 'inbox' | 'flags' | null;
}

const WORK_WEB = 'https://work.phongtot.com';

/**
 * Khung admin (AdminChat.png): sidebar navy 220px — logo "Phòng tốt" trắng, "for Work · Quản trị",
 * menu (mục chọn nền trắng chữ navy, badge teal; "Bị gắn cờ" badge đỏ; mục khác chữ `--pt-navy-muted-text`).
 */
@Component({
  selector: 'pt-admin-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, PtIconComponent, AccountMenuComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <!-- Điện thoại (<768px): thanh trên có nút ☰ mở menu trượt. -->
    <header class="mobile-bar">
      <button
        type="button"
        class="menu-btn"
        aria-label="Mở menu"
        [attr.aria-expanded]="menuOpen()"
        aria-controls="admin-nav"
        (click)="openMenu()"
      >
        <pt-icon name="menu" [size]="22" />
        @if (inboxBadge() + flagBadge() > 0) {
          <span class="dot" aria-hidden="true"></span>
        }
      </button>
      <span class="logo">Phòng tốt</span>
      <span class="sub">for Work</span>
    </header>
    @if (menuOpen()) {
      <!-- Nền tối chỉ để bấm chuột ra ngoài; bàn phím / trình đọc màn hình dùng nút × hoặc Esc. -->
      <button type="button" class="backdrop" tabindex="-1" aria-hidden="true" (click)="menuOpen.set(false)"></button>
    }
    <aside id="admin-nav" class="sidebar" tabindex="-1" [class.open]="menuOpen()" (keydown.escape)="menuOpen.set(false)">
      <div class="brand">
        <span class="logo">Phòng tốt</span>
        <span class="sub">for Work · Quản trị</span>
        <button #menuClose type="button" class="close-btn" aria-label="Đóng menu" (click)="menuOpen.set(false)">
          <pt-icon name="close" [size]="20" />
        </button>
      </div>
      <nav aria-label="Quản trị">
        <ul>
          @for (item of nav; track item.label) {
            <li>
              @if (item.route) {
                <a
                  [routerLink]="item.route"
                  routerLinkActive="active"
                  ariaCurrentWhenActive="page"
                  [attr.title]="item.label"
                  (click)="menuOpen.set(false)"
                >
                  <pt-icon [name]="item.icon" [size]="20" />
                  <span class="label">{{ item.label }}</span>
                  @if (item.badge === 'inbox' && inboxBadge() > 0) {
                    <span class="badge" [attr.aria-label]="inboxBadge() + ' chưa đọc'">{{ inboxBadge() }}</span>
                  }
                  @if (item.badge === 'flags' && flagBadge() > 0) {
                    <span class="badge red" [attr.aria-label]="flagBadge() + ' bị gắn cờ'">{{ flagBadge() }}</span>
                  }
                </a>
              } @else {
                <a [href]="item.href" [attr.title]="item.label">
                  <pt-icon [name]="item.icon" [size]="20" />
                  <span class="label">{{ item.label }}</span>
                </a>
              }
            </li>
          }
        </ul>
      </nav>
      @if (account; as a) {
        <pt-account-menu
          class="account"
          variant="dark"
          placement="up"
          [name]="a.name"
          [initials]="a.initials"
          [subtitle]="a.subtitle"
          (logout)="logout()"
        />
      }
    </aside>
    <main class="content">
      <router-outlet />
    </main>
  `,
  styles: `
    :host {
      display: flex;
      height: 100vh;
      background: var(--pt-bg);
    }

    .sidebar {
      display: flex;
      flex: none;
      flex-direction: column;
      width: var(--pt-admin-sidebar);
      padding: var(--pt-space-5) var(--pt-space-3);
      color: var(--pt-navy-muted-text);
      background: var(--pt-navy);
    }

    .brand {
      display: flex;
      flex-direction: column;
      padding: 0 var(--pt-space-2) var(--pt-space-6);
    }

    .logo {
      font-family: var(--pt-font-heading);
      font-size: 19px;
      font-weight: var(--pt-fw-bold);
      color: var(--pt-on-accent);
    }

    .sub {
      font-size: var(--pt-fs-caption);
      color: var(--pt-teal-sidebar-sub);
    }

    ul {
      display: flex;
      flex-direction: column;
      gap: 4px;
      margin: 0;
      padding: 0;
      list-style: none;
    }

    a {
      display: flex;
      gap: var(--pt-space-3);
      align-items: center;
      min-height: var(--pt-touch);
      padding: 0 var(--pt-space-3);
      border-radius: var(--pt-radius-button);
      font-size: var(--pt-fs-body);
      color: var(--pt-navy-muted-text);
      text-decoration: none;
    }

    a:hover {
      background: var(--pt-navy-dark-2);
    }

    a.active {
      font-weight: var(--pt-fw-semibold);
      color: var(--pt-navy);
      background: var(--pt-surface);
    }

    .account {
      margin-top: auto;
    }

    .label {
      flex: 1;
    }

    .badge {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      min-width: 20px;
      height: 18px;
      padding: 0 6px;
      border-radius: var(--pt-radius-pill);
      font-size: var(--pt-fs-time);
      font-weight: var(--pt-fw-bold);
      color: var(--pt-navy-dark);
      background: var(--pt-teal);
    }

    .badge.red {
      color: var(--pt-flag-badge-fg);
      background: var(--pt-flag-badge-bg);
    }

    .content {
      display: flex;
      flex: 1;
      flex-direction: column;
      min-width: 0;
      min-height: 0;
    }

    .mobile-bar,
    .close-btn {
      display: none;
    }

    /* ---------- 768–1279px: sidebar thu gọn còn icon (rail) ---------- */
    @media (width < 1280px) {
      .sidebar {
        align-items: center;
        width: 72px;
        padding: var(--pt-space-4) var(--pt-space-2);
      }

      .brand {
        padding: 0 0 var(--pt-space-5);
      }

      .brand .logo {
        font-size: 13px;
        text-align: center;
      }

      .brand .sub,
      .label {
        position: absolute;
        width: 1px;
        height: 1px;
        overflow: hidden;
        clip-path: inset(50%);
        white-space: nowrap;
      }

      a {
        position: relative;
        justify-content: center;
        width: 52px;
        padding: 0;
      }

      .badge {
        position: absolute;
        top: 2px;
        right: 0;
        min-width: 18px;
        height: 16px;
        padding: 0 4px;
      }
    }

    /* ---------- <768px (điện thoại): thanh trên + menu trượt ---------- */
    @media (width < 768px) {
      :host {
        flex-direction: column;
        height: 100dvh;
      }

      .mobile-bar {
        display: flex;
        flex: none;
        gap: var(--pt-space-2);
        align-items: center;
        height: 52px;
        padding: 0 var(--pt-space-2);
        color: var(--pt-on-accent);
        background: var(--pt-navy);
      }

      .mobile-bar .logo {
        font-family: var(--pt-font-heading);
        font-size: 17px;
        font-weight: var(--pt-fw-bold);
      }

      .mobile-bar .sub {
        font-size: var(--pt-fs-caption);
        color: var(--pt-teal-sidebar-sub);
      }

      .menu-btn,
      .close-btn {
        position: relative;
        display: inline-flex;
        align-items: center;
        justify-content: center;
        width: var(--pt-touch);
        height: var(--pt-touch);
        padding: 0;
        border: 0;
        border-radius: 50%;
        color: inherit;
        background: none;
      }

      .menu-btn .dot {
        position: absolute;
        top: 9px;
        right: 9px;
        width: 9px;
        height: 9px;
        border-radius: 50%;
        background: var(--pt-teal);
      }

      .backdrop {
        position: fixed;
        inset: 0;
        z-index: 59;
        padding: 0;
        border: 0;
        background: var(--pt-overlay-45);
      }

      /* Menu trượt: đầy đủ chữ như desktop. */
      .sidebar {
        position: fixed;
        top: 0;
        bottom: 0;
        left: 0;
        z-index: 60;
        align-items: stretch;
        width: min(280px, 86vw);
        padding: var(--pt-space-4) var(--pt-space-3);
        visibility: hidden; /* đóng: không nhận Tab / trình đọc màn hình */
        transform: translateX(-100%);
        transition:
          transform 0.18s ease-out,
          visibility 0s linear 0.18s;
      }

      .sidebar.open {
        visibility: visible;
        transform: none;
        box-shadow: var(--pt-shadow-modal);
        transition: transform 0.18s ease-out;
      }

      .brand {
        position: relative;
        padding: 0 var(--pt-space-2) var(--pt-space-5);
      }

      .brand .logo {
        font-size: 19px;
        text-align: left;
      }

      .brand .sub,
      .label {
        position: static;
        width: auto;
        height: auto;
        overflow: visible;
        clip-path: none;
      }

      .close-btn {
        position: absolute;
        top: -6px;
        right: -4px;
        display: inline-flex;
        color: var(--pt-navy-muted-text);
      }

      a {
        justify-content: flex-start;
        width: auto;
        padding: 0 var(--pt-space-3);
      }

      .badge {
        position: static;
      }
    }

    @media (prefers-reduced-motion: reduce) {
      .sidebar {
        transition: none;
      }
    }
  `,
})
export class AdminShellComponent {
  private readonly admin = inject(AdminStore);
  private readonly conversations = inject(ConversationStore);

  protected readonly nav: readonly NavItem[] = [
    { label: 'Tổng quan', icon: 'grid', route: null, href: `${WORK_WEB}/`, badge: null },
    { label: 'Tin nhắn', icon: 'message', route: '/inbox', href: null, badge: 'inbox' },
    { label: 'Bị gắn cờ', icon: 'flag', route: '/flags', href: null, badge: 'flags' },
    { label: 'Thông báo', icon: 'bell', route: '/broadcasts', href: null, badge: null },
    { label: 'Mẫu tin', icon: 'file', route: '/templates', href: null, badge: null },
    { label: 'Người dùng', icon: 'user', route: null, href: `${WORK_WEB}/users`, badge: null },
    { label: 'Quản lý phòng', icon: 'home', route: null, href: `${WORK_WEB}/rooms`, badge: null },
  ];

  /** Menu tài khoản (tên + Đăng xuất) khi đăng nhập bằng màn đăng nhập web (không có khi nhúng trong Phòng Tốt for Work). */
  protected readonly account = webAccountView();

  protected logout(): void {
    logoutWebSession();
  }

  /** Menu trượt trên điện thoại. */
  protected readonly menuOpen = signal(false);
  private readonly menuClose = viewChild<ElementRef<HTMLButtonElement>>('menuClose');

  /** Mở menu và đưa focus vào trong (Esc đóng, Tab đi trong menu). */
  protected openMenu(): void {
    this.menuOpen.set(true);
    setTimeout(() => this.menuClose()?.nativeElement.focus(), 0);
  }

  protected readonly inboxBadge = computed(() => this.admin.counts()?.myInboxUnread ?? this.conversations.unreadConversations());
  protected readonly flagBadge = computed(() => this.admin.counts()?.flagged ?? 0);
}
