import { fileURLToPath } from 'node:url';
import { defineConfig } from 'vitest/config';

const r = (p: string): string => fileURLToPath(new URL(p, import.meta.url));

/**
 * Unit test cho logic thuần (format, store) — không cần Angular compiler AOT.
 * Store dùng `inject()` được dựng bằng `Injector.create` (JIT, xem vitest.setup.ts).
 */
export default defineConfig({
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
    include: ['libs/chat-core/src/**/*.spec.ts', 'libs/design-tokens/src/**/*.spec.ts'],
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
