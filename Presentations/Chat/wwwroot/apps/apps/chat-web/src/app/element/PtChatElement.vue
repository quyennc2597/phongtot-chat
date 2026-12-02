<script setup lang="ts">
/**
 * Chế độ 2: web component `<pt-chat app="customer">` nhúng vào trang khác (vd phongtot.com) — `defineCustomElement` của Vue.
 * Thuộc tính `app` được đọc lúc khởi động (main.element.ts) để cấu hình X-App-Type; đổi sau khi chạy không có tác dụng.
 * Không dùng shadow root: style của mọi component nằm trong CSS của bản build element — trang host phải nạp file CSS đó
 * (chứa design tokens) và cung cấp `window.PhongTotSession`.
 */
import { RouterView } from 'vue-router';

withDefaults(defineProps<{ app?: string }>(), { app: 'customer' });
</script>

<template>
  <div class="pt-chat-root"><RouterView /></div>
</template>

<style lang="scss">
pt-chat {
  display: block;
  height: 100%;
  min-height: 480px;
  font-family: var(--pt-font-body);
  color: var(--pt-ink);
}

pt-chat > .pt-chat-root {
  display: flex;
  flex-direction: column;
  height: 100%;
}
</style>
