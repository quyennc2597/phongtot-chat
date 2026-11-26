# Chuyển file đính kèm từ ổ đĩa sang MinIO

> Chủ sở hữu: devops-engineer. Nguyên tắc: **giữ nguyên key** — `chat.Attachments.StorageKey`
> (`chat/{yyyy}/{MM}/{dd}/{conversationId:N}/{guid:N}_{epochMs}.{ext}`) trở thành **object key** trong bucket.
> Không phải sửa dữ liệu DB, không đổi URL ký `/files/{key}`.

## 0. Chuẩn bị
- MinIO (hoặc S3 tương thích) đã chạy, có bucket riêng, **không public**: `phongtot-chat`.
- Backend đã có `MinioStorage : IFileStorage` (cùng interface `SaveAsync/OpenReadAsync/DeleteAsync/ExistsAsync` với `LocalDiskStorage`)
  và cấu hình chọn provider, ví dụ `Storage__Provider=Minio`, `Storage__Minio__Endpoint`, `Storage__Minio__Bucket`,
  `Storage__Minio__AccessKey`, `Storage__Minio__SecretKey` (secret qua biến môi trường).
- Cài MinIO Client `mc`: https://min.io/docs/minio/linux/reference/minio-mc.html

## 1. Khai báo alias & bucket
```bash
mc alias set ptminio https://minio.internal:9000 "$MINIO_ACCESS_KEY" "$MINIO_SECRET_KEY"
mc mb --ignore-existing ptminio/phongtot-chat
mc anonymous set none ptminio/phongtot-chat          # cấm truy cập ẩn danh
mc version enable ptminio/phongtot-chat              # khuyến nghị: bật versioning
```

## 2. Đồng bộ lần đầu (API vẫn chạy với ổ đĩa)
`Storage:RootPath` chứa thư mục `chat/...` → mirror **từ RootPath** để key giữ nguyên:
```bash
# Linux
mc mirror --preserve --overwrite=false /var/lib/phongtot-chat/storage/ ptminio/phongtot-chat/
# Windows (mc.exe)
mc.exe mirror --preserve E:\PhongTotChat\storage\ ptminio/phongtot-chat/
```
- Không dùng `--remove` (không xoá object phía MinIO).
- Chạy lại nhiều lần được (chỉ chép file mới) — key bất biến nên an toàn.

## 3. Cắt chuyển (giờ vắng)
1. Đồng bộ lần cuối: lặp lại lệnh `mc mirror` ở bước 2 (vài giây/phút vì chỉ còn file mới).
2. Đổi cấu hình API: `Storage__Provider=Minio` (+ endpoint/bucket/khoá), `Storage__UseXAccelRedirect=false`
   (hoặc cấu hình nginx proxy tới presigned URL nếu backend hỗ trợ). Restart API.
3. Đồng bộ "vá" các file ghi vào đĩa trong lúc restart:
   `mc mirror --preserve /var/lib/phongtot-chat/storage/ ptminio/phongtot-chat/`
4. Kiểm tra (mục 4). Giữ thư mục đĩa ở chế độ chỉ đọc ≥ 30 ngày trước khi xoá.

## 4. Kiểm tra toàn vẹn
```bash
# So số lượng/khác biệt (không in gì = khớp)
mc diff /var/lib/phongtot-chat/storage/ ptminio/phongtot-chat/
# Mẫu ngẫu nhiên StorageKey từ DB phải tồn tại trên MinIO
sqlcmd -S <server> -d PhongTotChat -C -h -1 -W -Q "SET NOCOUNT ON; SELECT TOP 20 StorageKey FROM chat.Attachments ORDER BY NEWID();" \
  | while read -r key; do [ -n "$key" ] && mc stat --quiet "ptminio/phongtot-chat/$key" >/dev/null || echo "THIẾU: $key"; done
```
- Thử tải 1 ảnh và 1 video qua chat-web (URL ký `/files/...` vẫn hoạt động).
- `/health/ready` xanh (kiểm tra dung lượng ổ file không còn áp dụng — backend thay bằng kiểm tra MinIO).

## 5. Rollback
Đổi lại `Storage__Provider=LocalDisk`, restart API, rồi chép ngược file mới phát sinh trên MinIO về đĩa:
`mc mirror --preserve ptminio/phongtot-chat/ /var/lib/phongtot-chat/storage/` (key giữ nguyên nên DB không đổi).

## 6. Sao lưu sau khi chuyển
Thay `scripts/backup/backup-files.*` bằng `mc mirror --preserve ptminio/phongtot-chat/ backupminio/phongtot-chat-backup/`
(hoặc bucket replication của MinIO) và cập nhật `docs/OPERATIONS.md` mục 6.
