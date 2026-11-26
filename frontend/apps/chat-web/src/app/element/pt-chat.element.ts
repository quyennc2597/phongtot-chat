import { ChangeDetectionStrategy, Component, ViewEncapsulation, inject, input } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';

/**
 * Chế độ 2: Angular Elements `<pt-chat app="customer">` nhúng vào trang khác (vd phongtot.com).
 * Thuộc tính `app` được đọc lúc khởi động (main.element.ts) để cấu hình X-App-Type; đổi sau khi chạy không có tác dụng.
 * Trang host phải nạp `styles.css` của bản build element (chứa design tokens) và cung cấp `window.PhongTotSession`.
 */
@Component({
  selector: 'pt-chat-element',
  imports: [RouterOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  encapsulation: ViewEncapsulation.Emulated,
  template: `<div class="pt-chat-root"><router-outlet /></div>`,
  styles: `
    :host {
      display: block;
      height: 100%;
      min-height: 480px;
      font-family: var(--pt-font-body);
      color: var(--pt-ink);
    }

    .pt-chat-root {
      display: flex;
      flex-direction: column;
      height: 100%;
    }
  `,
})
export class PtChatElementComponent {
  readonly app = input<string>('customer');

  constructor() {
    // Custom element không đi qua appRef.bootstrap → tự khởi động điều hướng ban đầu.
    inject(Router).initialNavigation();
  }
}
