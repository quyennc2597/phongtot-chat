# ADR-0010: File lưu trên ổ đĩa máy chủ, sẵn sàng MinIO

- Trạng thái: Chấp nhận · Ngày: 2026-11-19 · Ghi: solution-architect (theo PROMPT 10)

## Quyết định
- `LocalDiskStorage : IFileStorage`, gốc `Storage:RootPath` ngoài wwwroot; key `chat/{yyyy}/{MM}/{dd}/{conversationId:N}/{guid:N}_{epochMs}.{ext}` (UTC).
- Ghi stream thẳng, `FileMode.CreateNew`, SHA-256 trong lúc ghi, giới hạn byte khi ghi (không tin `Content-Length`). Không xử lý ảnh/video trên server.
- `IFileStorage.TryGetPhysicalPath` cho phép Api trả `PhysicalFile` (Range) hoặc `X-Accel-Redirect`; storage không phải đĩa trả `null` → Api stream từ `OpenReadAsync`.
- Job Hangfire hằng ngày xoá Attachment `Pending` > 24 giờ.

## Khi chuyển MinIO
`MinioStorage : IFileStorage` + `mc mirror` giữ nguyên key (`docs/MIGRATE_TO_MINIO.md`). Không đổi DB, không đổi nghiệp vụ. Thêm gói `Minio` → ghi `docs/DECISIONS.md`.

## Hệ quả
+ Đơn giản, rẻ. − Một điểm lưu trữ: bắt buộc sao lưu thư mục file (OPERATIONS.md), health check cảnh báo dung lượng < 20%.
