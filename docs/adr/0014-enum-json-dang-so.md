# ADR-0014: Enum trong JSON body là SỐ

- Trạng thái: Chấp nhận · Ngày: 2026-11-19 · Người quyết: Tech Lead (#20, review C-01/C-02) · Ghi: solution-architect

## Quyết định
- JSON request/response (REST + SignalR) serialize enum dạng **số**, khớp `TINYINT`, PROMPT và NSwag. Không dùng `JsonStringEnumConverter` cho output.
- Query string (`filter`, `role`, `appType`…) chấp nhận cả số lẫn tên, **không phân biệt hoa thường** (parse ở Api).
- OpenAPI (Swashbuckle) xuất enum số kèm `x-enumNames` để NSwag sinh TS enum có tên.
- Header `X-App-Type` / query `app` của auth vẫn là chuỗi `PFR|PFP|PFH|PFW|customer|broker|host|admin` (ADR-0003), không thuộc phạm vi ADR này.

## Hệ quả
+ Một quy ước chung cho DB, API và client sinh tự động. − JSON khó đọc bằng mắt hơn; phía TS dùng tên enum.
