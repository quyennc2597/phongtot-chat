import { defineConfig } from 'vite';
import { defineAppConfig } from '../../vite.shared';

/**
 * chat-web: phục vụ ở `/` của app .NET (ADR-0020). base './' + hash router để chạy được trong WebView / mini app.
 * `vite build --mode element` → web component `<pt-chat>` (dist/chat-web-element/main.js).
 */
export default defineConfig(({ mode }) =>
  mode === 'element'
    ? defineAppConfig('chat-web', {
        build: {
          outDir: '../../dist/chat-web-element',
          lib: { entry: 'src/main.element.ts', formats: ['es'], fileName: () => 'main.js' },
        },
        define: { 'process.env.NODE_ENV': JSON.stringify('production') },
      })
    : defineAppConfig('chat-web', { base: './', server: { port: 4200 } }),
);
