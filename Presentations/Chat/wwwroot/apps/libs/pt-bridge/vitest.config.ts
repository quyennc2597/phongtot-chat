import { defineConfig } from 'vitest/config';

export default defineConfig({
  test: {
    environment: 'jsdom',
    include: ['src/**/*.spec.ts'],
    restoreMocks: true,
    // Node ≥ 25 có `localStorage` toàn cục riêng (undefined khi thiếu --localstorage-file) che mất localStorage của jsdom.
    execArgv: ['--no-experimental-webstorage'],
  },
});
