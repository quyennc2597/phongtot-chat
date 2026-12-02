import { defineCustomElement } from 'vue';
import { readLaunchOptions } from './app/core/launch-options';
import PtChatElement from './app/element/PtChatElement.vue';
import { installChatWeb, setupChatWeb } from './app/setup';
import './styles.scss';

/**
 * Entry riêng cho web component: `npm run build:element` → dist/chat-web-element/main.js (+ file CSS).
 * Dùng: `<link rel="stylesheet" href=".../style.css"><script type="module" src=".../main.js"></script><pt-chat app="customer"></pt-chat>`.
 * `shadowRoot: false`: style của component con (chat-ui, chat-feature) đi theo CSS thường của bản build, không cần đưa vào shadow root.
 */
function defineElement(): void {
  if (customElements.get('pt-chat')) {
    return;
  }
  const host = document.querySelector('pt-chat');
  setupChatWeb(readLaunchOptions(host?.getAttribute('app') ?? null));
  customElements.define(
    'pt-chat',
    defineCustomElement(PtChatElement, {
      shadowRoot: false,
      configureApp: (app) => installChatWeb(app),
    }),
  );
}

try {
  defineElement();
} catch (err: unknown) {
  console.error(err);
}
