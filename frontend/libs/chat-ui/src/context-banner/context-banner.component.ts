import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { PtIconComponent } from '../icon/pt-icon.component';

export type ContextBannerVariant = 'safety' | 'context';

/**
 * Banner phía trên danh sách tin.
 * - `safety` (MobileHost.png): khiên + "Đặt cọc và thanh toán qua Phòng Tốt để được bảo vệ quyền lợi." nền teal-50.
 * - `context` (AdminChat.png): icon link + "Liên quan: **Phòng P.402 · Suha Home Phú Mỹ** · ..." + link "Xem phòng", nền teal-25.
 */
@Component({
  selector: 'pt-context-banner',
  imports: [PtIconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="banner" [class.context]="variant() === 'context'" role="note">
      <pt-icon [name]="variant() === 'safety' ? 'shield' : 'link'" [size]="18" />
      <p>
        @if (prefix()) {
          <span>{{ prefix() }} </span>
        }
        @if (highlight()) {
          <strong>{{ highlight() }}</strong>
        }
        <span>{{ text() }}</span>
      </p>
      @if (actionLabel()) {
        <button type="button" class="link" (click)="action.emit()">{{ actionLabel() }}</button>
      }
    </div>
  `,
  styles: `
    :host {
      display: block;
    }

    .banner {
      display: flex;
      flex-wrap: wrap;
      gap: var(--pt-space-2);
      align-items: flex-start;
      padding: var(--pt-space-3) var(--pt-space-4);
      font-size: var(--pt-fs-sub);
      color: var(--pt-teal-dark);
      background: var(--pt-teal-50);
    }

    .banner.context {
      flex-direction: column;
      background: var(--pt-teal-25);
      color: var(--pt-ink);
    }

    .banner.context pt-icon {
      color: var(--pt-teal-dark);
    }

    p {
      flex: 1;
    }

    strong {
      font-weight: var(--pt-fw-bold);
      color: var(--pt-teal-dark);
    }

    .link {
      align-self: flex-end;
      min-height: 32px;
      padding: 0;
      border: 0;
      background: none;
      font-weight: var(--pt-fw-semibold);
      color: var(--pt-teal-link);
      text-decoration: underline;
    }

    .link {
      position: relative;
    }

    .link::after {
      /* vùng chạm ≥ 44px, giữ kích thước hiển thị như mockup */
      position: absolute;
      inset: -6px -2px;
      content: '';
    }
  `,
})
export class ContextBannerComponent {
  readonly variant = input<ContextBannerVariant>('safety');
  readonly prefix = input<string>('');
  readonly highlight = input<string>('');
  readonly text = input<string>('');
  readonly actionLabel = input<string>('');
  readonly action = output<void>();
}
