# ADR-0005: `SignalRNotifier` đặt ở Api (ngoại lệ có kiểm soát so với PROMPT)

- Trạng thái: Chấp nhận · Ngày: 2026-11-19 · Người quyết: Tech Lead · Ghi: solution-architect

## Bối cảnh
PROMPT 2A.1 đặt `SignalRNotifier : IRealtimeNotifier` trong Infrastructure, dùng `IHubContext<ChatHub>`. Nhưng `ChatHub` nằm ở Api, và Infrastructure không được tham chiếu Api (sẽ tạo vòng). Các lựa chọn:
1. Đưa `ChatHub` xuống Infrastructure — trái PROMPT ("Api: Hubs/ChatHub.cs").
2. Dùng hub không định kiểu `IHubContext` qua `Hub` cơ sở / tên chuỗi — mất kiểu, dễ lỗi.
3. **Đặt `SignalRNotifier` ở Api** cạnh `ChatHub`.

## Quyết định
Chọn (3): `backend/src/PhongTot.Chat.Api/Realtime/SignalRNotifier.cs` hiện thực `IRealtimeNotifier`, đăng ký DI trong Api. Tên group và tên sự kiện định nghĩa hằng số ở **một chỗ** trong Api (`ChatHubEvents`, `ChatGroups`).

Ràng buộc:
- Notifier chỉ map DTO → `Clients.Group(...).SendAsync(...)`, không logic nghiệp vụ, không truy cập DB.
- Được gọi SAU commit từ handler.
- Test kiến trúc: Application/Infrastructure không tham chiếu `Microsoft.AspNetCore.SignalR`; chỉ Api được.

## Hệ quả
+ Không vòng phụ thuộc; ChatHub định kiểu; thêm Redis backplane/Azure SignalR chỉ đổi `AddSignalR()` ở Program.cs.
− Lệch PROMPT về vị trí file — đã ghi ở `docs/DECISIONS.md` để reviewer không báo lỗi.
