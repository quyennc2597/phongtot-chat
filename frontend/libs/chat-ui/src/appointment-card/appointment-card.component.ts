import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { PtIconComponent } from '../icon/pt-icon.component';
import { type AppointmentView } from '../models/view-models';

export type AppointmentAction = 'reschedule' | 'directions' | 'propose' | 'confirm';
export type AppointmentCardVariant = 'mobile' | 'web';

/**
 * Thẻ lịch hẹn.
 * - Đã xác nhận (MobileChat.png): icon lịch nền teal-50, nút "Đổi giờ" (viền) + "Chỉ đường" (teal). Web: link "Chỉ đường" bên phải.
 * - Yêu cầu xem phòng (MobileHost.png, người nhận): "Đề xuất giờ khác" (viền) + "Xác nhận" (teal).
 */
@Component({
  selector: 'pt-appointment-card',
  imports: [PtIconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let a = appointment();
    <article class="card" [class.web]="variant() === 'web'" [attr.aria-label]="a.title">
      <div class="head">
        <span class="ico"><pt-icon name="calendar" [size]="20" /></span>
        <div class="txt">
          <h3>{{ a.title }}</h3>
          <p>{{ a.subtitle }}</p>
        </div>
        @if (variant() === 'web' && a.status === 'confirmed') {
          <button type="button" class="link" (click)="act.emit('directions')">Chỉ đường</button>
        }
      </div>
      @if (variant() === 'mobile' && a.status === 'confirmed') {
        <div class="actions">
          <button type="button" class="btn" (click)="act.emit('reschedule')">Đổi giờ</button>
          <button type="button" class="btn primary" (click)="act.emit('directions')">Chỉ đường</button>
        </div>
      }
      @if (a.status === 'requested' && canRespond()) {
        <div class="actions wide">
          <button type="button" class="btn" (click)="act.emit('propose')">Đề xuất giờ khác</button>
          <button type="button" class="btn primary" (click)="act.emit('confirm')">Xác nhận</button>
        </div>
      }
    </article>
  `,
  styles: `
    :host {
      display: block;
    }

    .card {
      padding: var(--pt-space-3) var(--pt-space-4);
      border: 1px solid var(--pt-border);
      border-radius: var(--pt-radius-card);
      background: var(--pt-surface);
    }

    .card.web {
      max-width: 450px;
    }

    .head {
      display: flex;
      gap: var(--pt-space-3);
      align-items: center;
    }

    .ico {
      display: inline-flex;
      flex: none;
      align-items: center;
      justify-content: center;
      width: 36px;
      height: 36px;
      border-radius: var(--pt-radius-button);
      color: var(--pt-teal);
      background: var(--pt-teal-50);
    }

    .txt {
      flex: 1;
      min-width: 0;
    }

    h3 {
      font-size: var(--pt-fs-body);
      font-weight: var(--pt-fw-semibold);
    }

    p {
      font-size: var(--pt-fs-sub);
      color: var(--pt-muted);
    }

    .actions {
      display: flex;
      gap: var(--pt-space-2);
      margin-top: var(--pt-space-3);
    }

    .actions.wide .btn {
      flex: 1;
    }

    .btn {
      min-height: var(--pt-touch);
      padding: 0 var(--pt-space-4);
      border: 1px solid var(--pt-border);
      border-radius: var(--pt-radius-button);
      font-weight: var(--pt-fw-semibold);
      color: var(--pt-ink);
      background: var(--pt-surface);
    }

    .btn.primary {
      border-color: var(--pt-teal);
      color: var(--pt-on-accent);
      background: var(--pt-teal);
    }

    .link {
      min-height: var(--pt-touch);
      border: 0;
      background: none;
      font-weight: var(--pt-fw-semibold);
      color: var(--pt-teal);
    }
  `,
})
export class AppointmentCardComponent {
  readonly appointment = input.required<AppointmentView>();
  readonly variant = input<AppointmentCardVariant>('mobile');
  /** Người xem là bên nhận yêu cầu (chủ nhà) → hiện "Đề xuất giờ khác" / "Xác nhận". */
  readonly canRespond = input<boolean>(true);
  readonly act = output<AppointmentAction>();
}
