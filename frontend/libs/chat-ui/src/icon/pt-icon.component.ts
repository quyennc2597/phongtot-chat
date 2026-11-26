import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { PT_ICONS, type PtIconName } from './icons';

/**
 * Icon SVG nét (stroke 2, round cap/join), màu theo `currentColor`. Không dùng emoji.
 * Icon trang trí → aria-hidden; nút chỉ có icon phải đặt aria-label ở <button>.
 */
@Component({
  selector: 'pt-icon',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg
      xmlns="http://www.w3.org/2000/svg"
      viewBox="0 0 24 24"
      [attr.width]="size()"
      [attr.height]="size()"
      [attr.fill]="filled() ? 'currentColor' : 'none'"
      stroke="currentColor"
      [attr.stroke-width]="strokeWidth()"
      stroke-linecap="round"
      stroke-linejoin="round"
      aria-hidden="true"
      focusable="false"
    >
      @for (d of paths(); track $index) {
        <path [attr.d]="d" />
      }
    </svg>
  `,
  styles: `
    :host {
      display: inline-flex;
      flex: none;
      line-height: 0;
    }
  `,
})
export class PtIconComponent {
  readonly name = input.required<PtIconName>();
  readonly size = input<number>(24);
  readonly strokeWidth = input<number>(2);
  readonly filled = input<boolean>(false);

  protected readonly paths = computed<readonly string[]>(() => PT_ICONS[this.name()]);
}
