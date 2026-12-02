import type { Directive } from 'vue';

/**
 * `v-focus-trap` — thay `cdkTrapFocus [cdkTrapFocusAutoCapture]="true"` của Angular CDK (ADR-0026):
 *  - khi gắn: nhớ phần tử đang focus, đưa focus vào phần tử tabbable đầu tiên trong vùng;
 *  - Tab / Shift+Tab đi vòng trong vùng;
 *  - khi gỡ: trả focus về phần tử cũ.
 * Dùng cho ngăn kéo / hộp thoại của các trang (chat-web, admin).
 */
const TABBABLE = [
  'a[href]',
  'button:not([disabled])',
  'input:not([disabled]):not([type="hidden"])',
  'select:not([disabled])',
  'textarea:not([disabled])',
  '[tabindex]',
  '[contenteditable="true"]',
].join(',');

interface TrapState {
  previous: HTMLElement | null;
  onKeydown: (e: KeyboardEvent) => void;
}

const states = new WeakMap<HTMLElement, TrapState>();

function tabbables(root: HTMLElement): HTMLElement[] {
  return Array.from(root.querySelectorAll<HTMLElement>(TABBABLE)).filter(
    (el) => el.tabIndex >= 0 && !el.hasAttribute('inert') && el.getClientRects().length > 0,
  );
}

export const vFocusTrap: Directive<HTMLElement> = {
  mounted(el) {
    const previous = document.activeElement instanceof HTMLElement ? document.activeElement : null;
    const onKeydown = (e: KeyboardEvent): void => {
      if (e.key !== 'Tab') {
        return;
      }
      const list = tabbables(el);
      const first = list[0];
      const last = list[list.length - 1];
      if (!first || !last) {
        e.preventDefault();
        return;
      }
      const active = document.activeElement;
      if (e.shiftKey && (active === first || !el.contains(active))) {
        e.preventDefault();
        last.focus();
      } else if (!e.shiftKey && (active === last || !el.contains(active))) {
        e.preventDefault();
        first.focus();
      }
    };
    el.addEventListener('keydown', onKeydown);
    states.set(el, { previous, onKeydown });
    // Chờ khung hình sau để nội dung (v-if con) đã dựng xong.
    setTimeout(() => {
      if (!el.contains(document.activeElement)) {
        (tabbables(el)[0] ?? el).focus();
      }
    }, 0);
  },
  unmounted(el) {
    const s = states.get(el);
    if (!s) {
      return;
    }
    el.removeEventListener('keydown', s.onKeydown);
    states.delete(el);
    if (s.previous?.isConnected) {
      s.previous.focus();
    }
  },
};
