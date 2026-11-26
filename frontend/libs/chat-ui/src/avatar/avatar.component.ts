import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { type RoleKind } from '../models/view-models';

/**
 * Avatar tròn: ảnh hoặc chữ viết tắt trên nền theo vai trò, chấm online 12px (viền trắng).
 * Kích thước chuẩn: 52 (danh sách mobile), 44 (web), 40 (header/admin), 32 (trong tin).
 */
@Component({
  selector: 'pt-avatar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="av" [class]="toneClass()" [style.width.px]="size()" [style.height.px]="size()" [style.font-size.px]="fontSize()">
      @if (url()) {
        <img [src]="url()" alt="" [width]="size()" [height]="size()" loading="lazy" />
      } @else {
        <span aria-hidden="true">{{ initials() }}</span>
      }
    </span>
    @if (online()) {
      <span class="dot" [style.width.px]="dotSize()" [style.height.px]="dotSize()"></span>
      <span class="pt-visually-hidden">Đang hoạt động</span>
    }
  `,
  styles: `
    :host {
      position: relative;
      display: inline-flex;
      flex: none;
    }

    .av {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      overflow: hidden;
      border-radius: 50%;
      font-weight: var(--pt-fw-bold);
      letter-spacing: 0.02em;
      background: var(--pt-teal-50);
      color: var(--pt-teal-dark);
    }

    .av img {
      width: 100%;
      height: 100%;
      object-fit: cover;
    }

    .tone-customer {
      background: var(--pt-avatar-indigo-bg);
      color: var(--pt-avatar-indigo-fg);
    }

    .tone-customer-admin {
      background: var(--pt-tag-customer-bg);
      color: var(--pt-tag-customer-fg);
    }

    .tone-broker-admin {
      background: var(--pt-tag-broker-admin-bg);
      color: var(--pt-tag-broker-admin-fg);
    }

    .tone-support {
      background: var(--pt-tag-support-bg);
      color: var(--pt-teal);
    }

    .tone-neutral {
      background: var(--pt-input);
      color: var(--pt-muted-2);
    }

    .dot {
      position: absolute;
      right: 0;
      bottom: 0;
      border: 2px solid var(--pt-surface);
      border-radius: 3px;
      background: var(--pt-online);
    }
  `,
})
export class AvatarComponent {
  readonly initials = input<string>('');
  readonly url = input<string | null>(null);
  readonly size = input<number>(44);
  readonly online = input<boolean>(false);
  readonly role = input<RoleKind | null>(null);
  /** Bảng màu admin (khách xanh dương, môi giới vàng). */
  readonly admin = input<boolean>(false);

  protected readonly fontSize = computed(() => Math.round(this.size() * 0.34));
  protected readonly dotSize = computed(() => (this.size() >= 48 ? 12 : 10));
  protected readonly toneClass = computed(() => {
    const role = this.role();
    if (role === 'support') return 'av tone-support';
    if (role === 'customer') return this.admin() ? 'av tone-customer-admin' : 'av tone-customer';
    if (role === 'broker' && this.admin()) return 'av tone-broker-admin';
    if (role === null) return 'av tone-neutral';
    return 'av';
  });
}
