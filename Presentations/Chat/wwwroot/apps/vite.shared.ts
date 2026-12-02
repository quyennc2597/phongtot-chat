import { fileURLToPath } from 'node:url';
import vue from '@vitejs/plugin-vue';
import { type UserConfig, mergeConfig } from 'vite';

/** Gốc workspace Vue (Presentations/Chat/wwwroot/apps — file này nằm ở đó). */
export const FRONTEND_ROOT = fileURLToPath(new URL('.', import.meta.url));
const r = (p: string): string => fileURLToPath(new URL(p, import.meta.url));

/** Alias thư viện dùng chung — giữ khớp `tsconfig.json` (paths) và `vitest.config.ts`. */
export const LIB_ALIASES: Record<string, string> = {
  '@phongtot/chat-core': r('./libs/chat-core/src/index.ts'),
  '@phongtot/chat-ui/shell': r('./libs/chat-ui/src/shell.ts'),
  '@phongtot/chat-ui': r('./libs/chat-ui/src/index.ts'),
  '@phongtot/chat-feature/login': r('./libs/chat-feature/src/login/index.ts'),
  '@phongtot/chat-feature': r('./libs/chat-feature/src/index.ts'),
  '@phongtot/design-tokens': r('./libs/design-tokens/src/index.ts'),
  '@phongtot/pt-bridge': r('./libs/pt-bridge/src/index.ts'),
};

/** Backend .NET 8 khi chạy `vite` dev server (cổng 4200/4300). App gộp (ADR-0020) không cần proxy. */
const API_TARGET = process.env['API_TARGET'] ?? 'http://localhost:5080';
const proxy = Object.fromEntries(
  ['/api', '/files', '/hubs', '/dev'].map((p) => [p, { target: API_TARGET, changeOrigin: true, secure: false, ws: p === '/hubs' }]),
);

/**
 * Cấu hình chung cho mọi app Vue (ADR-0026).
 * `root` = thư mục app (chứa index.html); bản build ra `wwwroot/apps/dist/<app>/browser` (đường dẫn backend dev đọc).
 */
export function defineAppConfig(app: 'chat-web' | 'admin', overrides: UserConfig): UserConfig {
  return mergeConfig(
    {
      root: r(`./apps/${app}`),
      publicDir: 'public',
      plugins: [vue()],
      resolve: { alias: LIB_ALIASES },
      css: {
        preprocessorOptions: {
          // `@use 'tokens';` / `@use 'base';` tìm trong design-tokens (như stylePreprocessorOptions.includePaths cũ).
          scss: { api: 'modern-compiler', loadPaths: [r('./libs/design-tokens/src')] },
        },
      },
      build: {
        outDir: r(`./dist/${app}/browser`),
        emptyOutDir: true,
        target: 'es2022',
        chunkSizeWarningLimit: 600,
      },
      server: { proxy, strictPort: true },
      preview: { proxy },
    } satisfies UserConfig,
    overrides,
  );
}
