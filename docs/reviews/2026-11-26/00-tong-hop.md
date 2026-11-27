# Rà soát tổng thể Phòng Tốt Chat — 26/11/2026

Team 4 reviewer (bảo mật, backend, frontend, DevOps) rà toàn bộ repo theo ba yêu cầu bắt buộc của chủ dự án:

1. Đóng gói bằng .NET 8: chạy hoặc triển khai **một app .NET 8** là có cả backend lẫn frontend.
2. Không tách frontend thành server riêng.
3. Component tái sử dụng phải dùng chung, **đặc biệt là phần chat**.

| Báo cáo | Điểm | Kết luận |
|---|---|---|
| [01 Bảo mật](01-bao-mat.md) | 8/10 | 0 Critical · 1 High · 3 Medium · 10 Low |
| [02 Backend](02-backend.md) | Code thừa 7 · Tái sử dụng 6.5 · Cấu trúc 7 · Chuẩn hóa 4.5 · Test 6 · 1 app 7.5 | Yêu cầu sửa |
| [03 Frontend](03-frontend.md) | Tái sử dụng 6 · Code thừa 7 · Cấu trúc 6.5 | Yêu cầu sửa (23 chỗ trùng lặp) |
| [04 Dọn rác](04-don-rac.md) | — | Thu hồi được khoảng 265 MB; có danh sách các file đang track, cần chủ dự án duyệt trước khi xóa |
| [05 Triển khai](05-trien-khai.md) | — | Publish thử ra 1 gói .NET 8 có đủ BE và FE; 4 lỗi đóng gói/cấu hình |

## Phải sửa trước khi lên production

| # | Việc | Nguồn |
|---|---|---|
| 1 | Production đang nhận khóa mẫu `DEV-ONLY-` → chặn khởi động ngoài môi trường Development | 01 H-01 |
| 2 | `docker-compose.yml:78-79` ghi đè CORS bằng localhost → xóa 2 dòng này | 05 |
| 3 | Gói publish thiếu `web.config` IIS nên upload trên ~28 MB lỗi 404.13 → đưa web.config vào gói | 05 |
| 4 | `appsettings.Development.json` lọt vào gói Release → `CopyToPublishDirectory=Never` | 05 |
| 5 | Thêm CSP và `frame-ancestors` cho `/` và `/admin/`; bật nén response | 01 M-01, 02 |
| 6 | Thống nhất pipeline lỗi và log (traceId, CorrelationId, body 401/403/404, mỗi lỗi chỉ log một lần) | 02 |
| 7 | Sửa lỗi phân trang danh sách hội thoại (hội thoại chưa có tin bị mất) | 02 |
| 8 | Giới hạn dung lượng upload theo người dùng | 01 M-02 |

## Đã làm trong đợt rà soát

- Xóa rác không track: `PhongTot_AI_Team.zip`, `frontend/.angular/cache`, `frontend/dist/release`, các thư mục `bin/Release` và các thư mục publish tạm.
- Bổ sung `.gitignore`.
- Thêm `typescript.tsdk` và `angular.server.useClientSideFileWatcher` vào `.vscode/settings.json` để sửa lỗi IDE báo sai ở `pt-chat-thread`.
