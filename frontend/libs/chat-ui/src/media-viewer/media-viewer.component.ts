import { A11yModule } from '@angular/cdk/a11y';
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { PtIconComponent } from '../icon/pt-icon.component';

/**
 * Xem ảnh / video cỡ lớn (bấm vào ảnh trong tin nhắn). Dùng chung cho chat-web và admin.
 * Đóng: nút ×, phím Esc, hoặc bấm vào vùng tối bên ngoài ảnh. "Mở ảnh gốc" mở tab mới (URL ký, hạn 15 phút).
 */
@Component({
  selector: 'pt-media-viewer',
  imports: [A11yModule, PtIconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div
      class="backdrop"
      role="dialog"
      aria-modal="true"
      [attr.aria-label]="video() ? 'Xem video' : 'Xem ảnh'"
      cdkTrapFocus
      [cdkTrapFocusAutoCapture]="true"
      (click)="onBackdrop($event)"
      (keydown.escape)="closed.emit()"
    >
      <div class="bar">
        @if (!video()) {
          <a class="btn" [href]="url()" target="_blank" rel="noopener noreferrer">Mở ảnh gốc</a>
        }
        <button type="button" class="btn round" aria-label="Đóng" cdkFocusInitial (click)="closed.emit()">
          <pt-icon name="close" />
        </button>
      </div>
      @if (video()) {
        <video class="media" [src]="url()" controls autoplay playsinline></video>
      } @else {
        <img class="media" [src]="url()" [alt]="alt()" />
      }
    </div>
  `,
  styles: `
    .backdrop {
      position: fixed;
      inset: 0;
      z-index: 50;
      display: flex;
      align-items: center;
      justify-content: center;
      padding: 56px 12px 12px;
      background: var(--pt-overlay-viewer);
    }

    .media {
      max-width: 100%;
      max-height: 100%;
      border-radius: var(--pt-radius-button);
      object-fit: contain;
      box-shadow: var(--pt-shadow-modal);
    }

    .bar {
      position: absolute;
      top: 8px;
      right: 8px;
      display: flex;
      gap: 8px;
      align-items: center;
    }

    .btn {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      min-height: 40px;
      padding: 0 14px;
      border: 0;
      border-radius: 20px;
      font-size: 14px;
      text-decoration: none;
      color: var(--pt-on-accent);
      background: var(--pt-overlay-btn);
    }

    .btn.round {
      width: 40px;
      padding: 0;
    }

    .btn:hover,
    .btn:focus-visible {
      background: var(--pt-overlay-btn-hover);
    }
  `,
})
export class MediaViewerComponent {
  readonly url = input.required<string>();
  readonly video = input<boolean>(false);
  readonly alt = input<string>('Ảnh trong tin nhắn');

  readonly closed = output<void>();

  /** Chỉ đóng khi bấm vào vùng tối, không đóng khi bấm vào ảnh / nút. */
  protected onBackdrop(event: MouseEvent): void {
    if (event.target === event.currentTarget) {
      this.closed.emit();
    }
  }
}
