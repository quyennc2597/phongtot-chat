import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { ptBreakpoints } from '@phongtot/design-tokens';

/** Theo dõi bố cục: mobile 1 cột (390) ↔ desktop 3 cột (1440). */
@Injectable({ providedIn: 'root' })
export class LayoutService {
  readonly desktop = signal(false);
  /** Đủ rộng để hiện cột phải 320px cố định (ngược lại cột phải thành drawer). */
  readonly wide = signal(false);

  constructor() {
    if (typeof window === 'undefined' || typeof window.matchMedia !== 'function') {
      return;
    }
    const desktopMq = window.matchMedia(`(min-width: ${ptBreakpoints.desktop}px)`);
    const wideMq = window.matchMedia(`(min-width: ${ptBreakpoints.wide}px)`);
    const update = (): void => {
      this.desktop.set(desktopMq.matches);
      this.wide.set(wideMq.matches);
    };
    update();
    desktopMq.addEventListener('change', update);
    wideMq.addEventListener('change', update);
    inject(DestroyRef).onDestroy(() => {
      desktopMq.removeEventListener('change', update);
      wideMq.removeEventListener('change', update);
    });
  }
}
