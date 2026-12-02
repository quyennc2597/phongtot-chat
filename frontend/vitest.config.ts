import { fileURLToPath } from 'node:url';
import vue from '@vitejs/plugin-vue';
import { defineConfig } from 'vitest/config';

const r = (p: string): string => fileURLToPath(new URL(p, import.meta.url));

/**
 * Unit test cho logic thuần (format, store, view-mapper) của chat-core — TS thuần + reactivity của Vue (ADR-0026).
 * Store dùng `inject()` của chat-core/di: test gọi `resetInjector()` rồi `provide(Token, fake)`.
 */
export default defineConfig({
  plugins: [vue()],
  resolve: {
    alias: {
      '@phongtot/chat-core': r('./libs/chat-core/src/index.ts'),
      '@phongtot/chat-ui/shell': r('./libs/chat-ui/src/shell.ts'),
      '@phongtot/chat-ui': r('./libs/chat-ui/src/index.ts'),
      '@phongtot/chat-feature/login': r('./libs/chat-feature/src/login/index.ts'),
      '@phongtot/chat-feature': r('./libs/chat-feature/src/index.ts'),
      '@phongtot/design-tokens': r('./libs/design-tokens/src/index.ts'),
      '@phongtot/pt-bridge': r('./libs/pt-bridge/src/index.ts'),
    },
  },
  test: {
    globals: true,
    environment: 'node',
    include: [
      'libs/chat-core/src/**/*.spec.ts',
      'libs/design-tokens/src/**/*.spec.ts',
      // Component Vue: file test tự khai `// @vitest-environment jsdom`.
      'libs/chat-ui/src/**/*.spec.ts',
      'libs/chat-feature/src/**/*.spec.ts',
      'apps/*/src/**/*.spec.ts',
    ],
    setupFiles: ['./vitest.setup.ts'],
    coverage: {
      provider: 'v8',
      reporter: ['text', 'lcov'],
      include: ['libs/chat-core/src/format/**/*.ts', 'libs/chat-core/src/state/**/*.ts', 'libs/chat-core/src/view/**/*.ts'],
      exclude: ['**/*.spec.ts', '**/index.ts'],
      thresholds: {
        lines: 80,
        functions: 80,
        branches: 75,
        statements: 80,
      },
    },
  },
});
