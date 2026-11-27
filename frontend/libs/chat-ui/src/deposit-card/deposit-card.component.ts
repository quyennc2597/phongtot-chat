import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { PtIconComponent } from '../icon/pt-icon.component';
import { type DepositView } from '../models/view-models';

/**
 * Thẻ phiếu đặt cọc (AdminChat.png): icon thẻ, "Phiếu đặt cọc · P.402", số tiền, trạng thái (vàng khi chờ),
 * nút "Xem phiếu" viền teal → container gọi `pt.openDeposit(depositId)`.
 */
@Component({
  selector: 'pt-deposit-card',
  imports: [PtIconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let d = deposit();
    <article class="card" [attr.aria-label]="d.title">
      <div class="head">
        <span class="ico"><pt-icon name="card" [size]="20" /></span>
        <div>
          <h3>{{ d.title }}</h3>
          @if (d.subtitle) {
            <p>{{ d.subtitle }}</p>
          }
        </div>
      </div>
      <dl>
        <div class="kv">
          <dt>Số tiền cọc</dt>
          <dd class="amount">{{ d.amount }}</dd>
        </div>
        <div class="kv">
          <dt>Trạng thái</dt>
          <dd>
            <span class="status" [class.pending]="d.pending">{{ d.statusLabel }}</span>
          </dd>
        </div>
      </dl>
      <button type="button" class="view" (click)="openDeposit.emit(d.id)">Xem phiếu</button>
    </article>
  `,
  styles: `
    :host {
      display: block;
      width: 100%;
      max-width: 390px;
    }

    .card {
      padding: var(--pt-space-4);
      border: 1px solid var(--pt-border);
      border-radius: var(--pt-radius-card);
      background: var(--pt-surface);
    }

    .head {
      display: flex;
      gap: var(--pt-space-3);
      align-items: center;
      margin-bottom: var(--pt-space-3);
    }

    .ico {
      display: inline-flex;
      flex: none;
      align-items: center;
      justify-content: center;
      width: 36px;
      height: 36px;
      border-radius: var(--pt-radius-button);
      color: var(--pt-teal-dark);
      background: var(--pt-teal-50);
    }

    h3 {
      font-size: var(--pt-fs-body);
      font-weight: var(--pt-fw-bold);
    }

    p {
      font-size: var(--pt-fs-sub);
      color: var(--pt-muted);
    }

    dl {
      margin: 0 0 var(--pt-space-3);
    }

    .kv {
      display: flex;
      justify-content: space-between;
      padding: 4px 0;
      font-size: var(--pt-fs-sub);
    }

    dt {
      color: var(--pt-muted);
    }

    dd {
      margin: 0;
    }

    .amount {
      font-weight: var(--pt-fw-bold);
    }

    .status {
      padding: 2px 8px;
      border-radius: var(--pt-radius-tag);
      font-weight: var(--pt-fw-semibold);
      background: var(--pt-teal-50);
      color: var(--pt-teal-dark);
    }

    .status.pending {
      background: var(--pt-pending-bg);
      color: var(--pt-pending-fg);
    }

    .view {
      width: 100%;
      min-height: var(--pt-touch);
      border: 1px solid var(--pt-teal);
      border-radius: var(--pt-radius-button);
      font-weight: var(--pt-fw-semibold);
      color: var(--pt-teal-dark);
      background: var(--pt-surface);
    }
  `,
})
export class DepositCardComponent {
  readonly deposit = input.required<DepositView>();
  readonly openDeposit = output<string>();
}
