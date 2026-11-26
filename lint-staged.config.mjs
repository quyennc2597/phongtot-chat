// lint-staged — chạy trên file đã stage trước khi commit (PROMPT mục 16.3).
// Mỗi file chỉ khớp MỘT glob (tránh 2 tác vụ song song cùng sửa 1 file); lệnh trong mảng chạy tuần tự.
// Đường dẫn tuyệt đối -> tương đối gốc repo để dotnet format --include và eslint (cwd frontend/) hiểu đúng.
import path from 'node:path';

const root = process.cwd();
const rel = (files) => files.map((f) => path.relative(root, f).split(path.sep).join('/'));
const quote = (files) => files.map((f) => `"${f}"`).join(' ');

export default {
  // Frontend TS: prettier rồi eslint --fix (eslint chạy trong frontend/ để dùng eslint.config của workspace)
  'frontend/**/*.ts': (files) => {
    const r = rel(files).filter((f) => !f.startsWith('frontend/libs/api-client/'));
    if (!r.length) return [];
    const inFrontend = r.map((f) => f.replace(/^frontend\//, ''));
    return [`prettier --write ${quote(r)}`, `node scripts/hooks/frontend-eslint.mjs ${quote(inFrontend)}`];
  },
  'frontend/**/*.{html,scss}': (files) => [`prettier --write ${quote(rel(files))}`],
  // Backend: dotnet format chỉ trên file thay đổi
  'backend/**/*.cs': (files) => [`dotnet format backend/PhongTot.Chat.sln --include ${quote(rel(files))}`],
  // JSON/YAML/Markdown ở mọi nơi
  '*.{md,yml,yaml,json}': (files) => [`prettier --write ${quote(rel(files))}`],
};
