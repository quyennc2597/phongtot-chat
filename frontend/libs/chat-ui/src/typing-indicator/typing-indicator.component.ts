import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** "• • • Tuấn đang nhập..." (WebChat.png). Thông báo cho trình đọc màn hình qua aria-live. */
@Component({
  selector: 'pt-typing-indicator',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="dots" aria-hidden="true"><i></i><i></i><i></i></span>
    <span aria-live="polite">{{ name() }} đang nhập...</span>
  `,
  styles: `
    :host {
      display: inline-flex;
      gap: var(--pt-space-2);
      align-items: center;
      font-size: var(--pt-fs-sub);
      color: var(--pt-muted);
    }

    .dots {
      display: inline-flex;
      gap: 4px;
    }

    i {
      width: 6px;
      height: 6px;
      border-radius: 50%;
      background: var(--pt-muted);
      opacity: 0.4;
      animation: pt-typing 1.2s infinite ease-in-out;
    }

    i:nth-child(2) {
      animation-delay: 0.2s;
    }

    i:nth-child(3) {
      animation-delay: 0.4s;
    }

    @keyframes pt-typing {
      0%,
      80%,
      100% {
        opacity: 0.35;
      }

      40% {
        opacity: 1;
      }
    }

    @media (prefers-reduced-motion: reduce) {
      i {
        animation: none;
      }
    }
  `,
})
export class TypingIndicatorComponent {
  readonly name = input.required<string>();
}
