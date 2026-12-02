// Chạy eslint --fix trong workspace Vue Presentations/Chat/wwwroot/apps/ (để ESLint tìm eslint.config.* của workspace).
// Dùng bởi lint-staged.config.mjs. Tham số: đường dẫn file TƯƠNG ĐỐI so với Presentations/Chat/wwwroot/apps/.
import { spawnSync } from 'node:child_process';
import { existsSync } from 'node:fs';
import path from 'node:path';

const files = process.argv.slice(2);
const cwd = path.resolve('Presentations/Chat/wwwroot/apps');
if (!files.length) process.exit(0);
if (!existsSync(path.join(cwd, 'node_modules'))) {
  console.warn('[frontend-eslint] Presentations/Chat/wwwroot/apps/node_modules chưa có (chạy npm ci trong Presentations/Chat/wwwroot/apps/) — bỏ qua eslint.');
  process.exit(0);
}
const r = spawnSync('npx', ['--no-install', 'eslint', '--fix', ...files], {
  cwd,
  stdio: 'inherit',
  shell: process.platform === 'win32',
});
process.exit(r.status ?? 1);
