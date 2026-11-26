import { createCustomElement } from '@angular/elements';
import { createApplication } from '@angular/platform-browser';
import { chatWebConfig } from './app/app.config';
import { readLaunchOptions } from './app/core/launch-options';
import { PtChatElementComponent } from './app/element/pt-chat.element';

/**
 * Entry riêng cho Angular Elements: build bằng `ng build chat-web --configuration production,element`
 * → dist/chat-web-element/browser/main.js. Dùng: `<script type="module" src=".../main.js"></script><pt-chat app="customer"></pt-chat>`.
 */
async function defineElement(): Promise<void> {
  if (customElements.get('pt-chat')) {
    return;
  }
  const host = document.querySelector('pt-chat');
  const launch = readLaunchOptions(host?.getAttribute('app') ?? null);
  const app = await createApplication(chatWebConfig(launch));
  customElements.define('pt-chat', createCustomElement(PtChatElementComponent, { injector: app.injector }));
}

defineElement().catch((err: unknown) => console.error(err));
