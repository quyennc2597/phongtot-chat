import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** Nhãn ngày ("Hôm nay") hoặc nhãn tin hệ thống, giữa khung chat, nền `--pt-chip-date`. */
@Component({
  selector: 'pt-date-chip',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span [attr.role]="system() ? 'note' : 'separator'">{{ label() }}</span>`,
  styles: `
    :host {
      display: flex;
      justify-content: center;
      margin: var(--pt-space-2) 0;
    }

    span {
      max-width: 90%;
      padding: 3px 10px;
      border-radius: var(--pt-radius-pill);
      font-size: var(--pt-fs-caption);
      color: var(--pt-muted-2);
      text-align: center;
      background: var(--pt-chip-date);
    }
  `,
})
export class DateChipComponent {
  readonly label = input.required<string>();
  /** Tin hệ thống ("Phòng Tốt Hỗ trợ bắt đầu cuộc trò chuyện · 16:55"). */
  readonly system = input<boolean>(false);
}
