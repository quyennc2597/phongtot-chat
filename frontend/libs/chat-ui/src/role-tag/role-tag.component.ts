import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { type RoleKind } from '../models/view-models';

/** Nhãn vai trò: 11px/600, padding 2px 7px, bo 6px. Màu theo vai trò (admin: môi giới vàng). */
@Component({
  selector: 'pt-role-tag',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span [class]="cls()">{{ label() }}</span>`,
  styles: `
    :host {
      display: inline-flex;
      flex: none;
    }

    span {
      display: inline-block;
      padding: 2px 7px;
      border-radius: var(--pt-radius-tag);
      font-size: var(--pt-fs-tag);
      font-weight: var(--pt-fw-semibold);
      line-height: 1.3;
      white-space: nowrap;
    }

    .customer {
      background: var(--pt-tag-customer-bg);
      color: var(--pt-tag-customer-fg);
    }

    .broker,
    .host {
      background: var(--pt-tag-host-bg);
      color: var(--pt-tag-host-fg);
    }

    .broker.admin {
      background: var(--pt-tag-broker-admin-bg);
      color: var(--pt-tag-broker-admin-fg);
    }

    .support {
      background: var(--pt-tag-support-bg);
      color: var(--pt-tag-support-fg);
    }

    .plain {
      padding: 0;
      background: none;
      color: var(--pt-teal-dark);
    }

    .plain.customer {
      color: var(--pt-tag-customer-fg);
    }
  `,
})
export class RoleTagComponent {
  readonly role = input.required<RoleKind | null>();
  readonly label = input.required<string>();
  readonly admin = input<boolean>(false);
  /** Kiểu chữ không nền (dòng "Tuấn · Môi giới" phía trên bong bóng). */
  readonly plain = input<boolean>(false);

  protected readonly cls = computed(() =>
    [this.role() ?? 'host', this.admin() ? 'admin' : '', this.plain() ? 'plain' : ''].join(' ').trim(),
  );
}
