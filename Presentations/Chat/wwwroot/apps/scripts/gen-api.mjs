// Sinh libs/api-client bằng NSwag. URL OpenAPI lấy từ biến môi trường OPENAPI_URL
// (mặc định http://localhost:5080/swagger/v1/swagger.json) — CI dùng để kiểm tra lệch api-client.
// Template NSwag "Fetch" (Promise + fetch, không phụ thuộc Angular/RxJS — ADR-0026). Client sinh ra nhận
// `(baseUrl, { fetch })`: truyền `fetch` gắn token (vd. bọc ChatHttp) khi dùng trong chat-core.
import { spawnSync } from 'node:child_process';

const url = process.env.OPENAPI_URL || 'http://localhost:5080/swagger/v1/swagger.json';
console.warn(`[gen:api] OpenAPI: ${url}`);
const args = ['nswag', 'run', 'nswag.json', '/runtime:Net80', `/variables:OpenApiUrl=${url}`];
const result = spawnSync('npx', args, { stdio: 'inherit', shell: process.platform === 'win32' });
process.exit(result.status ?? 1);
