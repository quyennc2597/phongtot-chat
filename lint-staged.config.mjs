// lint-staged — chạy trên file đã stage trước khi commit (PROMPT mục 16.3).
// Mỗi file chỉ khớp MỘT glob (tránh 2 tác vụ song song cùng sửa 1 file); lệnh trong mảng chạy tuần tự.
// Đường dẫn tuyệt đối -> tương đối gốc repo để dotnet format --include và eslint (cwd Presentations/Chat/wwwroot/apps/) hiểu đúng.
import path from 'node:path';

const root = process.cwd();
const rel = (files) => files.map((f) => path.relative(root, f).split(path.sep).join('/'));
const quote = (files) => files.map((f) => `"${f}"`).join(' ');

export default {
  // Frontend TS: prettier rồi eslint --fix (eslint chạy trong Presentations/Chat/wwwroot/apps/ để dùng eslint.config của workspace)
  'Presentations/Chat/wwwroot/apps/**/*.ts': (files) => {
    const r = rel(files).filter((f) => !f.startsWith('Presentations/Chat/wwwroot/apps/libs/api-client/'));
    if (!r.length) return [];
    const inFrontend = r.map((f) => f.replace(/^Presentations\/Chat\/wwwroot\/apps\//, ''));
    return [`prettier --write ${quote(r)}`, `node scripts/hooks/frontend-eslint.mjs ${quote(inFrontend)}`];
  },
  'Presentations/Chat/wwwroot/apps/**/*.{html,scss}': (files) => [`prettier --write ${quote(rel(files))}`],
  // Backend: dotnet format chỉ trên file thay đổi
  '{Core,Business,Presentations/Chat,tests}/**/*.cs': (files) => [`dotnet format Chat.sln --include ${quote(rel(files))}`],
  // JSON/YAML/Markdown ở mọi nơi
  '*.{md,yml,yaml,json}': (files) => [`prettier --write ${quote(rel(files))}`],
};
