# @phongtot/api-client

> **Sinh tự động bằng NSwag — KHÔNG sửa tay.**

```bash
# backend chạy ở http://localhost:5080 (Development, có /swagger/v1/swagger.json)
cd frontend
OPENAPI_URL=http://localhost:5080/swagger/v1/swagger.json npm run gen:api   # → libs/api-client/src/index.ts
```

- Cấu hình: `frontend/nswag.json` (template **Fetch** — Promise + `fetch`, không Angular/RxJS theo ADR-0026; DTO dạng interface,
  ngày giờ là chuỗi ISO, có `AbortSignal`). Client sinh ra: `new XxxApiClient(baseUrl, { fetch })` — khi dùng trong chat-core truyền
  `fetch` gắn `Authorization` + `X-App-Type` (cùng hành vi `ChatHttp`).
- Không có CI (D-034): đổi API backend thì tự chạy lại `npm run gen:api` trước khi publish.
- Đã sinh `src/index.ts` (01/12/2026) nhưng **chưa dùng**; lỗi còn lại: thiếu kiểu `FileParameter` (phải sửa trước khi import).
  `libs/chat-core` vẫn tạm dùng
  `api/chat-api.service.ts` + model viết tay trong `chat-core/models` (khớp `ConversationDto.cs`, `MessageDto.cs`,
  `ParticipantDto.cs`, `AdminDtos.cs`, `Enums.cs` — JSON camelCase, enum là số).
  Khi đã sinh được client: thay phần thân `ChatApiService` bằng lời gọi client NSwag, giữ nguyên chữ ký công khai (trả Promise).
