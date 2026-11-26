# ADR-0008: `libs/api-client` sinh bằng NSwag — quy trình `gen:api`

- Trạng thái: Chấp nhận, **chưa thực hiện được** trên máy dev hiện tại (không có node/npm) · Ngày: 2026-11-19 · Ghi: solution-architect

## Bối cảnh
PROMPT 1/16.4: client TypeScript sinh tự động từ OpenAPI, CI fail nếu khác biệt. Trên .NET 8, `Microsoft.AspNetCore.OpenApi` **không** tự sinh document (tính năng .NET 9+) → document do **Swashbuckle** sinh; Scalar chỉ để hiển thị.

## Quyết định
- Backend: Swashbuckle sinh `/swagger/v1/swagger.json` (operationId ổn định = `{Group}_{Action}` qua `WithName`, enum dạng số + `x-enumNames`).
- **Cập nhật theo TL #12 (D-021):** `gen:api` (`frontend/scripts/gen-api.mjs`) đọc spec từ URL trong env `OPENAPI_URL` (mặc định `http://localhost:5080/swagger/v1/swagger.json`) rồi chạy NSwag với `frontend/nswag.json`. Không dùng `dotnet swagger tofile` (phương án ban đầu bị thay thế).
- Frontend: `nswag` (devDependency), template `Angular`, `injectionType: inject`, `typeStyle: Interface`, `dateTimeType: string`, RxJS. Output trong `frontend/libs/api-client` — **không sửa tay** (ESLint/Prettier ignore).
- CI: chạy API Dev + SQL service → `npm run gen:api` → `git diff --exit-code frontend/libs/api-client` → fail nếu khác (đã có trong `.github/workflows/ci.yml`).
- Khi chưa có client sinh (giai đoạn hiện tại): frontend được phép viết **interface tạm** trong `chat-core/models` đánh dấu `// TODO(gen:api)` và thay bằng DTO sinh khi chạy được; không viết tay trong `libs/api-client`.

## Hệ quả
+ Một nguồn sự thật cho hợp đồng REST; CI bắt lỗi quên gen.
− Máy dev hiện tại không chạy được → lần chạy đầu sẽ ở máy có node hoặc CI; ghi "chưa chạy" trong handoff.
− Sinh client cần API đang chạy (kèm SQL) — CI dựng service; ở local chạy `scripts/dev.*` trước.
