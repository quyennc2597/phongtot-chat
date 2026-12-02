# ADR-0011: Frontend dùng Angular CLI multi-project (không Nx), Angular 20

- Trạng thái: **Thay thế bởi [ADR-0026](0026-chuyen-frontend-sang-vue.md)** (26/11/2026, chuyển sang Vue 3) · Trước đó: Chấp nhận · Ngày: 2026-11-19 · Đề xuất: frontend-angular (ADR-FE-001 trong `docs/handoff/20261119-frontend-angular.md`) · Duyệt & ghi: solution-architect

## Bối cảnh
PROMPT cho phép Nx hoặc Angular CLI multi-project. Máy dev chưa có node nên không chạy thử được, vì vậy ưu tiên bề mặt cấu hình nhỏ.

## Quyết định
- `frontend/angular.json`: 2 app `chat-web`, `admin`; các lib `chat-core`, `chat-ui`, `design-tokens`, `pt-bridge`, `api-client` dùng trực tiếp từ source qua path alias `@phongtot/*` (không ng-packagr).
- Angular 20 (zoneless, standalone, Signals, OnPush), builder `@angular/build:application`, Vitest.
- **Ranh giới lib** thay `@nx/enforce-module-boundaries` bằng `no-restricted-imports` theo thư mục trong `eslint.config.js`: chat-ui (type:ui) không import chat-core/api-client/pt-bridge/HttpClient; chat-core (type:data) không import chat-ui/app; design-tokens không import gì; chat-web không import `apps/admin`.
- Lệnh chuẩn (trong `frontend/`): `npm run lint`, `npm test`, `npm run build`, `npm run stylelint`, `npm run gen:api`.

## Hệ quả
+ Ít cấu hình, ít công cụ. − Không có `affected`/cache của Nx; ranh giới dựa trên ESLint theo đường dẫn. Muốn chuyển Nx sau: thêm `nx.json` + `project.json` có tag, giữ cấu trúc thư mục, ghi ADR mới.
