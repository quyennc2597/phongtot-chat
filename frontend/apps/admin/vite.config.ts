import { defineConfig } from 'vite';
import { defineAppConfig } from '../../vite.shared';

/** admin: phục vụ ở `/admin/` của app .NET (ADR-0020), router dạng path (deep link /admin/inbox/{id} → index.html). */
export default defineConfig(() => defineAppConfig('admin', { base: '/admin/', server: { port: 4300 } }));
