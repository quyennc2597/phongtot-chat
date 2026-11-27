import { ChangeDetectionStrategy, Component, ElementRef, inject, input, output, signal, viewChild } from '@angular/core';
import { PtIconComponent } from '../icon/pt-icon.component';

let nextId = 0;

/**
 * MENU TÀI KHOẢN DÙNG CHUNG (web chat header / đầu danh sách, sidebar admin): avatar chữ + tên; bấm mở menu
 * (tên, dòng phụ vd. "Môi giới · 0912…", "Đăng xuất"). Esc / bấm ra ngoài để đóng.
 * `variant="dark"`: trên nền navy (sidebar admin) — 768–1279px chỉ còn avatar (sidebar thu gọn).
 * `placement="up"`: menu mở lên trên (đặt ở đáy sidebar). `compact`: chỉ avatar (đầu danh sách trên điện thoại).
 */
@Component({
  selector: 'pt-account-menu',
  imports: [PtIconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': 'variant()',
    '[class.up]': "placement() === 'up'",
    '[class.compact]': 'compact()',
    '(document:click)': 'onDocumentClick($event)',
    '(keydown.escape)': 'close(true)',
  },
  template: `
    <button
      #trigger
      type="button"
      class="trigger"
      aria-haspopup="menu"
      [attr.aria-expanded]="open()"
      [attr.aria-controls]="menuId"
      [attr.aria-label]="'Tài khoản: ' + name()"
      [attr.title]="name()"
      (click)="toggle()"
    >
      <span class="avatar" aria-hidden="true">{{ initials() }}</span>
      <span class="name">{{ name() }}</span>
      <pt-icon class="chev" name="more" [size]="18" />
    </button>
    @if (open()) {
      <div class="menu" role="menu" [id]="menuId" [attr.aria-label]="'Tài khoản ' + name()">
        <div class="who">
          <strong>{{ name() }}</strong>
          @if (subtitle()) {
            <span>{{ subtitle() }}</span>
          }
        </div>
        <button #logoutBtn type="button" role="menuitem" class="item danger" (click)="logout.emit()">
          <pt-icon name="logout" [size]="18" />
          Đăng xuất
        </button>
      </div>
    }
  `,
  styles: `
    :host {
      position: relative;
      display: inline-flex;
    }

    .trigger {
      display: inline-flex;
      gap: var(--pt-space-2);
      align-items: center;
      max-width: 220px;
      min-height: var(--pt-touch);
      padding: 0 var(--pt-space-2);
      border: 0;
      border-radius: var(--pt-radius-button);
      color: var(--pt-ink);
      background: none;
    }

    .trigger:hover {
      background: var(--pt-input);
    }

    .avatar {
      display: inline-flex;
      flex: none;
      align-items: center;
      justify-content: center;
      width: 32px;
      height: 32px;
      border-radius: 50%;
      font-size: var(--pt-fs-caption);
      font-weight: var(--pt-fw-bold);
      color: var(--pt-on-accent);
      background: var(--pt-navy);
    }

    .name {
      overflow: hidden;
      font-size: var(--pt-fs-sub);
      font-weight: var(--pt-fw-medium);
      white-space: nowrap;
      text-overflow: ellipsis;
    }

    .chev {
      flex: none;
      color: var(--pt-muted);
    }

    :host(.compact) .name,
    :host(.compact) .chev {
      display: none;
    }

    .menu {
      position: absolute;
      top: calc(100% + 6px);
      right: 0;
      z-index: 70;
      min-width: 220px;
      padding: var(--pt-space-2);
      border: 1px solid var(--pt-border);
      border-radius: var(--pt-radius-button);
      color: var(--pt-ink);
      background: var(--pt-surface);
      box-shadow: var(--pt-shadow-modal);
    }

    :host(.up) .menu {
      top: auto;
      right: auto;
      bottom: calc(100% + 6px);
      left: 0;
    }

    .who {
      display: flex;
      flex-direction: column;
      gap: 2px;
      padding: var(--pt-space-2) var(--pt-space-3) var(--pt-space-3);
      border-bottom: 1px solid var(--pt-divider);
    }

    .who span {
      font-size: var(--pt-fs-caption);
      color: var(--pt-muted);
    }

    .item {
      display: flex;
      gap: var(--pt-space-2);
      align-items: center;
      width: 100%;
      min-height: var(--pt-touch);
      margin-top: var(--pt-space-1);
      padding: 0 var(--pt-space-3);
      border: 0;
      border-radius: var(--pt-radius-input);
      font-size: var(--pt-fs-body);
      text-align: left;
      color: var(--pt-ink);
      background: none;
    }

    .item:hover,
    .item:focus-visible {
      background: var(--pt-input);
    }

    .item.danger {
      color: var(--pt-danger-fg);
    }

    /* ---- trên nền navy (sidebar admin) ---- */
    :host(.dark) {
      display: flex;
    }

    :host(.dark) .trigger {
      width: 100%;
      max-width: none;
      color: var(--pt-navy-muted-text);
    }

    :host(.dark) .trigger:hover {
      background: var(--pt-navy-dark-2);
    }

    :host(.dark) .avatar {
      color: var(--pt-navy-dark);
      background: var(--pt-teal);
    }

    :host(.dark) .name {
      flex: 1;
      text-align: left;
      color: var(--pt-on-accent);
    }

    :host(.dark) .chev {
      color: var(--pt-navy-muted-text);
    }

    /* Sidebar thu gọn (768–1279px): chỉ avatar. */
    @media (768px <= width < 1280px) {
      :host(.dark) .trigger {
        justify-content: center;
        padding: 0;
      }

      :host(.dark) .name,
      :host(.dark) .chev {
        display: none;
      }
    }
  `,
})
export class AccountMenuComponent {
  readonly name = input.required<string>();
  readonly initials = input<string>('?');
  /** Dòng phụ trong menu (vai trò · tên đăng nhập). */
  readonly subtitle = input<string>('');
  readonly variant = input<'light' | 'dark'>('light');
  readonly placement = input<'down' | 'up'>('down');
  readonly compact = input<boolean>(false);

  readonly logout = output();

  protected readonly menuId = `pt-account-menu-${nextId++}`;
  protected readonly open = signal(false);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly trigger = viewChild<ElementRef<HTMLButtonElement>>('trigger');
  private readonly logoutBtn = viewChild<ElementRef<HTMLButtonElement>>('logoutBtn');

  protected toggle(): void {
    const next = !this.open();
    this.open.set(next);
    if (next) {
      setTimeout(() => this.logoutBtn()?.nativeElement.focus(), 0);
    }
  }

  protected close(focusTrigger = false): void {
    if (!this.open()) {
      return;
    }
    this.open.set(false);
    if (focusTrigger) {
      this.trigger()?.nativeElement.focus();
    }
  }

  protected onDocumentClick(e: MouseEvent): void {
    if (this.open() && !this.host.nativeElement.contains(e.target as Node)) {
      this.close();
    }
  }
}
