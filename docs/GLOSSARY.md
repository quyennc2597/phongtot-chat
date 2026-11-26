# GLOSSARY — Thuật ngữ Phòng Tốt Chat

> Chủ sở hữu: product-analyst. Dùng thống nhất trong code, tài liệu, story. Cập nhật 19/11/2026.

## Hệ sinh thái & vai trò

| Thuật ngữ | Định nghĩa |
|---|---|
| **Phòng Tốt** | App/web cho **khách thuê**. AppType `Customer = 1`, mã pfr-api **`PFR`**. |
| **Phòng Tốt for Pro** | App cho **môi giới**. AppType `Broker = 2`, mã **`PFP`**. Role pfr-api tương ứng: `Agent`. |
| **Phòng Tốt for Host** | App cho **chủ nhà**. AppType `Host = 3`, mã **`PFH`**. Role: `Owner`. |
| **Phòng Tốt for Work** | App quản trị cho **admin / nhân viên hỗ trợ**. AppType `Admin = 4`, mã **`PFW`**. Role: `Admin`, `Manager`, `Management`, `Salesman`, `Leader`, `Digman` (xem Q-04). |
| **AppType** | Vai trò mà người dùng đang dùng chat (1 Customer, 2 Broker, 3 Host, 4 Admin; lưu `TINYINT`). Nguồn theo thứ tự: claim `app` → header `X-App-Type` (REST) / query `app` (Hub) → suy từ role như `AppTypes.FromRoles` của pfr-api. Giá trị chấp nhận: `PFR/PFP/PFH/PFW` hoặc `customer/broker/host/admin`. Server kiểm tài khoản có role cho app đó (Customer luôn được). |
| **PFR / PFP / PFH / PFW** | Mã chuỗi AppType của pfr-api: **R**enter (khách thuê), **P**ro (môi giới), **H**ost (chủ nhà), **W**ork (admin). Ánh xạ 1-1 với `Customer/Broker/Host/Admin`. |
| **Khách / Khách thuê** | Người dùng Customer. Nhãn vai trò "Khách" (admin), "Khách thuê" (mobile). |
| **Môi giới** | Người dùng Broker. Nhãn "Môi giới". |
| **Chủ nhà** | Người dùng Host. Nhãn "Chủ nhà". |
| **Phòng Tốt Hỗ trợ** | Danh tính chung của **mọi admin** khi nói chuyện với người dùng (`SupportIdentity.DisplayName`). Người dùng thấy "Phòng Tốt Hỗ trợ"; dòng phụ có tên nhân viên ("Thu Hà"). |
| **pfr-api** | Hệ thống API Phòng Tốt hiện có (`D:\app\pfr-api`, ASP.NET Core 8, chỉ đọc). Nguồn hồ sơ người dùng, tòa nhà/phòng. Response dạng `ReturnResult { IsSuccess, Message, Data }`. |
| **SSO Phòng Tốt** | Dịch vụ cấp JWT (`/User/Login`). Chat không cấp token, chỉ kiểm tra. |

## Danh tính & xác thực

| Thuật ngữ | Định nghĩa |
|---|---|
| **JWT dùng chung** | Token HS256 do SSO cấp, `iss = aud = https://phongtot.com`, khóa `Jwt:Key`. Chat bắt buộc kiểm `exp` (pfr-api không kiểm). |
| **UserId** | Định danh người dùng trong hệ sinh thái: `sub ?? nameid`. Một UserId có thể có nhiều Participant (mỗi AppType một). |
| **Participant / ChatParticipant** | Bản ghi chat của cặp `(UserId, AppType)` (bảng `chat.ChatParticipants`, unique). Mọi tin, hội thoại, chặn đều gắn với **ParticipantId**, không gắn UserId. |
| **UserName** | Tên đăng nhập pfr-api (claim `unique_name`), lưu ở `ChatParticipants.UserName` để gọi `/User/GetProfile?userName=`. |
| **Participant snapshot** | Participant tạo sẵn từ hồ sơ pfr-api cho người **chưa từng vào chat** (để nhắn được cho họ). Được cập nhật khi người đó đăng nhập chat. |
| **Actor** | Người đang thực hiện thao tác (đã xác thực + ánh xạ participant): `ParticipantId, UserId, AppType, DisplayName`. |
| **ParticipantStatus** | `Active` (1) bình thường · `Restricted` (2) bị hạn chế: không gửi/mở hội thoại, vẫn đọc · `Banned` (3) cấm: ngắt kết nối, không vào được (xem Q-12). |
| **ChatUser / ChatAdmin** | Hai authorization policy: người đã xác thực / người có AppType Admin. |
| **ServiceToken** | Token máy-với-máy chat dùng để gọi pfr-api (`PhongTot:ServiceToken`, biến môi trường). |
| **IUserDirectory** | Cổng (port) lấy hồ sơ/tìm người dùng từ pfr-api; `FakeUserDirectory` khi `PhongTot:UseFake=true`. |
| **PhoneMasked** | SĐT đã che, dạng `090•••• 812`. Chat không lưu SĐT đầy đủ. |

## Hội thoại

| Thuật ngữ | Định nghĩa |
|---|---|
| **Conversation (Hội thoại)** | Cuộc trò chuyện **1-1**. Không có nhóm. Id là GUID tuần tự (dùng trong key file). |
| **ConversationType** | `Direct` (1): giữa 2 participant theo ma trận quyền · `Support` (2): người dùng ↔ hộp thư Phòng Tốt Hỗ trợ. |
| **Ma trận quyền** | Bảng mục 4 PROMPT: ai được mở hội thoại Direct với ai. Customer↔Broker, Broker↔Host, Admin→Customer/Broker/Host. **Customer không nhắn trực tiếp Host.** Cài đặt ở `ChatPolicy` (server). |
| **ChatPolicy** | Lớp duy nhất quyết định quyền mở/đọc/gửi. |
| **PairKey** | Khóa duy nhất của hội thoại Direct: `"{minParticipantId}:{maxParticipantId}:{ContextType}:{ContextId}"`. Unique index có filter → cùng cặp + cùng ngữ cảnh chỉ có 1 hội thoại. Support không có PairKey. |
| **Context (Ngữ cảnh)** | Đối tượng hội thoại gắn vào: `ContextType` (0 None, 1 Room, 2 Building, 3 Appointment, 4 Deposit) + `ContextId`. |
| **ContextTitle** | Tiêu đề ngữ cảnh **lưu sẵn** lúc tạo hội thoại (vd "Suha Home Phú Mỹ · P.402"), để hiển thị khi pfr-api chậm/lỗi. ≤ 200 ký tự. |
| **Support inbox (Hộp thư hỗ trợ)** | Tập hội thoại `Support` dùng chung của đội admin. Có `AssignedAdminParticipantId` (người phụ trách). |
| **Hộp thư của tôi** | Màn admin: Support chưa phân công + Support giao cho tôi + Direct tôi là thành viên (Q-27). |
| **Giám sát hội thoại (Monitor)** | Admin đọc **chỉ đọc** hội thoại Customer↔Broker, Broker↔Host; không gửi, không làm đổi trạng thái đã đọc. |
| **Hội thoại chung của đội admin** | Hội thoại Direct có một thành viên là Admin: mọi admin đều gửi được (đứng tên "Phòng Tốt Hỗ trợ" + tên nhân viên), nhưng chỉ admin mở đầu là thành viên; Direct luôn đúng 2 thành viên. |
| **ConversationStatus** | `Open` (1) · `Resolved` (2) "Đã xử lý" · `Locked` (3) khóa, không ai gửi được (Q-13). |
| **ConversationMember** | Thành viên hội thoại, giữ `LastReadMessageId`, `UnreadCount`, `MutedUntil`, `IsArchived`. |
| **UnreadCount** | Số tin chưa đọc của 1 thành viên trong 1 hội thoại; tăng khi người khác gửi, về 0 khi đọc tới tin cuối. |
| **Người liên quan** | (Admin) những người có hội thoại cùng ngữ cảnh với vụ việc đang xem — vd khách thuê và môi giới phụ trách phòng P.402 (Q-24). |

## Tin nhắn

| Thuật ngữ | Định nghĩa |
|---|---|
| **Message (Tin)** | Một tin trong hội thoại. `SenderParticipantId = NULL` là tin hệ thống. |
| **MessageType** | 1 Text, 2 Image, 3 Video, 4 File, 5 Location, 6 RoomCard (thẻ phòng), 7 Appointment (lịch hẹn), 8 Deposit (phiếu cọc), 9 System. |
| **ClientMsgId** | GUID do **client** sinh cho mỗi tin. Unique `(ConversationId, ClientMsgId)` → gửi lại không tạo trùng; dùng để ghép tin lạc quan với tin server trả. |
| **Payload** | JSON (NVARCHAR(MAX), `ISJSON`) chứa dữ liệu theo loại tin (mục 6.2): thông tin file, tọa độ, **snapshot** thẻ phòng/lịch hẹn/phiếu cọc. |
| **Snapshot** | Dữ liệu hiển thị (tên, giá, trạng thái) **sao lưu tại thời điểm gửi** trong Payload/ContextTitle — chat không phụ thuộc pfr-api để vẽ lại tin cũ. |
| **MessageStatus** | `Sent` (1) · `HiddenByAdmin` (2) người dùng thấy "Tin nhắn đã bị ẩn" · `DeletedBySender` (3) (chưa có tính năng — Q-33). |
| **FlagReason / Gắn cờ** | Lý do bộ lọc tự động đánh dấu tin: `off_platform_payment` (giao dịch ngoài nền tảng), `abusive_language` (xúc phạm). Tin vẫn được gửi; hội thoại `IsFlagged = 1`. |
| **AutoModerator** | Bộ lọc chạy khi lưu tin (SĐT, số tài khoản, từ khoá "chuyển khoản riêng", "cọc ngoài", từ xúc phạm), quy tắc cấu hình được. |
| **Optimistic UI (gửi lạc quan)** | Tin hiện ngay khi bấm gửi ("Đang gửi…") trước khi server xác nhận. |
| **OfflineQueue** | Hàng đợi tin chờ gửi lưu trong IndexedDB (Dexie) khi mất mạng; gửi lại đúng thứ tự. |
| **Sync** | `GET /api/sync?sinceMessageId=` trả tin bị lỡ (≤ 500) sau khi kết nối lại. |
| **Keyset pagination** | Phân trang bằng điều kiện `Id < @before` / `(LastMessageAt, Id)`; **cấm OFFSET**. |
| **Typing / Presence** | "đang nhập..." (throttle 3s) / trạng thái online ("Đang hoạt động"), lưu trong bộ nhớ. |
| **"Đã xem"** | Hiển thị khi `LastReadMessageId` của đối phương ≥ Id tin của mình. |
| **Mẫu tin (Template)** | Câu soạn sẵn cho admin, lọc theo `TargetAppType` (seed 3 mẫu). |
| **Broadcast (Thông báo hàng loạt)** | Admin gửi một nội dung tới mọi người dùng của 1 hay nhiều AppType, chạy nền bằng Hangfire. |
| **AdminAuditLog** | Nhật ký mọi thao tác ghi của admin (ai, làm gì, trên đối tượng nào, dữ liệu JSON, lúc nào). |

## Kiểm duyệt & an toàn

| Thuật ngữ | Định nghĩa |
|---|---|
| **Báo cáo (MessageReport)** | Người dùng báo cáo tin; lý do: Spam, Abusive (xúc phạm), Scam (lừa đảo), OffPlatformPayment, Other. Trạng thái Open/Resolved/Rejected. |
| **Chặn (UserBlock)** | `(Blocker, Blocked)`: người bị chặn không gửi được cho người chặn. |
| **Hạn chế tài khoản (Restrict)** | Admin đặt participant `Restricted`/`Banned`. |
| **Ẩn tin (Hide)** | Admin đặt tin `HiddenByAdmin`; phát `messageUpdated`. |
| **Khóa hội thoại (Lock)** | Admin đặt `Locked`; không ai gửi được. |
| **Đánh dấu đã xử lý (Resolve)** | Admin đóng vụ việc; người dùng nhắn lại thì mở lại (Q-13). |

## File

| Thuật ngữ | Định nghĩa |
|---|---|
| **Attachment** | File đã upload. `Pending` (chưa gắn tin — mồ côi), `Attached`, `Deleted`. |
| **StorageKey** | Khóa file trên đĩa: `chat/{yyyy}/{MM}/{dd}/{conversationId:N}/{guid:N}_{epochMs}.{ext}` (UTC). DB chỉ lưu key. |
| **File mồ côi** | Attachment `Pending` > 24 giờ; job Hangfire xoá hằng ngày. |
| **URL ký (signed URL)** | `/files/{key}?p={participantId}&exp=&sig=&dl=`, HMAC-SHA256 trên `key|p|exp|dl`, hạn 15 phút. `dl=1` → tải về (`Content-Disposition: attachment`). |
| **Magic bytes** | Byte đầu file dùng để xác định định dạng thật (jpg, png, webp, heic, mp4, mov, pdf). |
| **tus** | Giao thức upload từng phần, tải tiếp được (`tusdotnet` / `tus-js-client`), dùng cho video lớn. |

## Realtime & tích hợp client

| Thuật ngữ | Định nghĩa |
|---|---|
| **Hub** | SignalR `/hubs/chat`. Phương thức client gọi: `SendMessage`, `MarkRead`, `Typing`, `JoinConversation`. Sự kiện server: `message`, `messageUpdated`, `read`, `typing`, `conversationUpdated`, `presence`, `forceLogout`. |
| **Group `conv:{id}` / `user:{participantId}`** | Nhóm SignalR theo hội thoại / theo người. |
| **forceLogout** | Sự kiện buộc client ngắt (vd tài khoản bị cấm). |
| **chat-web** | App Angular UI chat dùng chung: web khách, `<pt-chat>` (Angular Elements), WebView trong 3 app mobile (`?app=customer|broker|host`, `?embed=1` ẩn tab bar). |
| **admin** | App Angular "Phòng Tốt for Work" (route `/inbox`, `/monitor`, `/flags`, `/broadcasts`, `/templates`). |
| **pt-bridge** | Package TypeScript định nghĩa sự kiện 2 chiều WebView ↔ React Native (`NativeToWeb`, `WebToNative`) + hàm tiện ích `pt.*`, có fallback web. |
| **Embed** | Chế độ chat-web chạy nhúng trong app native (`?embed=1`). |
| **Nhắn môi giới** | Nút ở **màn Chi tiết phòng native**: mở ChatScreen + `chat:open { roomId, targetUserId }` → mở/tạo hội thoại Customer↔Broker gắn phòng. |
| **Màn phòng native** | Màn Chi tiết phòng có sẵn trong app React Native; chat mở bằng `nav:room` (`pt.openRoom`), WebView chat không bị huỷ. |
| **Push (FCM)** | Thông báo đẩy Firebase cho người không có kết nối SignalR; `data.conversationId` để mở đúng hội thoại. |
| **DeviceToken** | FCM token của 1 thiết bị, gắn participant. |

## Định dạng hiển thị

| Thuật ngữ | Quy ước |
|---|---|
| Tiền | `3.500.000đ` (vi-VN). |
| Thời gian | Hôm nay "16:40"; hôm qua "Hôm qua"; trong tuần "T2…CN"; cũ hơn "28/10". Lưu UTC, hiển thị giờ Việt Nam (Asia/Ho_Chi_Minh). |
| Nhãn vai trò | Khách (xanh dương) · Môi giới (teal ở mobile/web, vàng ở admin) · Chủ nhà (teal) · Hỗ trợ. |
