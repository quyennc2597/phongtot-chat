# @phongtot/api-client

> **Sinh tự động bằng NSwag — KHÔNG sửa tay.**

```bash
# backend chạy ở http://localhost:5080 (Development, có /swagger/v1/swagger.json)
cd frontend
OPENAPI_URL=http://localhost:5080/swagger/v1/swagger.json npm run gen:api   # → libs/api-client/src/index.ts
```

- Cấu hình: `frontend/nswag.json` (template Angular, `HttpClient`, `InjectionToken API_BASE_URL`, DTO dạng interface, ngày giờ là chuỗi ISO).
- CI (`.github/workflows/ci.yml`) chạy lại `gen:api` và báo lỗi nếu thư mục này lệch với OpenAPI hiện tại.
- Hiện tại (19/11/2026) **chưa sinh** (máy dev không có node/npm). `libs/chat-core` tạm dùng
  `api/chat-api.service.ts` + model viết tay trong `chat-core/models` (khớp `ConversationDto.cs`, `MessageDto.cs`,
  `ParticipantDto.cs`, `AdminDtos.cs`, `Enums.cs` — JSON camelCase, enum là số).
  Khi đã sinh được client: thay phần thân `ChatApiService` bằng lời gọi client NSwag, giữ nguyên chữ ký công khai.
