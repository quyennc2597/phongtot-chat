import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { PtIconComponent } from '../icon/pt-icon.component';

/**
 * Tin bị gắn cờ (admin giám sát, PROMPT 8.5.6): khung đỏ, dòng "Hệ thống phát hiện: ...",
 * nút "Ẩn tin nhắn" và "Bỏ qua". Nội dung tin hiển thị qua <ng-content>.
 */
@Component({
  selector: 'pt-flagged-message',
  imports: [PtIconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="box" role="group" [attr.aria-label]="'Tin bị gắn cờ: ' + reason()">
      <p class="reason">
        <pt-icon name="alert" [size]="16" />
        <span>Hệ thống phát hiện: {{ reason() }}</span>
      </p>
      <ng-content />
      @if (!readOnly()) {
        <div class="actions">
          <button type="button" class="hide" [disabled]="busy()" (click)="hideMessage.emit()">
            <pt-icon name="eye-off" [size]="16" />
            Ẩn tin nhắn
          </button>
          <button type="button" class="ignore" [disabled]="busy()" (click)="dismiss.emit()">Bỏ qua</button>
        </div>
      }
    </div>
  `,
  styles: `
    :host {
      display: block;
    }

    .box {
      padding: var(--pt-space-3);
      border: 1px solid var(--pt-danger-border);
      border-radius: var(--pt-radius-card);
      background: var(--pt-danger-bg);
    }

    .reason {
      display: flex;
      gap: 6px;
      align-items: center;
      margin-bottom: var(--pt-space-2);
      font-size: var(--pt-fs-caption);
      font-weight: var(--pt-fw-semibold);
      color: var(--pt-danger-fg);
    }

    .actions {
      display: flex;
      gap: var(--pt-space-2);
      margin-top: var(--pt-space-3);
    }

    button {
      display: inline-flex;
      gap: 6px;
      align-items: center;
      min-height: var(--pt-touch);
      padding: 0 var(--pt-space-4);
      border-radius: var(--pt-radius-button);
      font-weight: var(--pt-fw-semibold);
    }

    .hide {
      border: 1px solid var(--pt-danger-border);
      color: var(--pt-danger-fg);
      background: var(--pt-surface);
    }

    .ignore {
      border: 1px solid var(--pt-border);
      color: var(--pt-ink);
      background: var(--pt-surface);
    }

    button[disabled] {
      opacity: 0.55;
    }
  `,
})
export class FlaggedMessageComponent {
  readonly reason = input.required<string>();
  readonly readOnly = input<boolean>(false);
  readonly busy = input<boolean>(false);
  readonly hideMessage = output<void>();
  readonly dismiss = output<void>();
}
