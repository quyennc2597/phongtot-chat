# OPEN QUESTIONS — Câu hỏi còn mở

> Chủ sở hữu: product-analyst. Mỗi câu ghi **Giả định đang dùng** (team cứ làm theo giả định cho tới khi có trả lời) và **Mức chặn**:
> - **Không chặn** — làm theo giả định, đổi sau chi phí thấp.
> - **Chặn một phần** — chặn đúng story/phần nêu, phần còn lại làm được.
> - **Chặn phát hành** — dev/test tiếp được với Fake, nhưng KHÔNG lên production khi chưa trả lời.
>
> Đã chốt, KHÔNG hỏi lại: backend **.NET 8** (`net8.0`) theo yêu cầu người dùng; frontend Angular; liên thông pfr-api chỉ đọc.
> Cập nhật 19/11/2026.

## Tóm tắt mức chặn

| Mức | Câu hỏi |
|---|---|
| Chặn phát hành | Q-04, Q-07, Q-08 |
| Chặn một phần | Q-06 (US-016 khi thiếu `targetUserId`), Q-09 (nút hành động trên thẻ lịch hẹn/phiếu cọc, "Đặt lịch xem", "Đặt cọc") |
| Không chặn | còn lại |
| Đã đóng | Q-03 (#13), Q-31 (#30) |

**Không có câu hỏi nào chặn tiến độ Giai đoạn 1 (backend lõi)** — mọi phụ thuộc pfr-api đều có Fake.

---

## Liên thông pfr-api & xác thực

### Q-04 — Role nào của PFW được làm Admin chat (giám sát mọi hội thoại)? — **Chặn phát hành**
pfr-api suy PFW từ `Admin|Manager|Management|Salesman|Leader|Digman`. Quyền admin chat rất rộng (đọc mọi hội thoại, hạn chế tài khoản, broadcast). Salesman/Digman có nên có quyền đó không? Có cần phân cấp (vd chỉ Admin/Manager được giám sát, broadcast, hạn chế)?
**Giả định (quyết định #28):** CHỈ role **`Admin`, `Manager`** được dùng app Admin chat (cấu hình `Auth:AdminRoles`); các role PFW khác (`Management`, `Salesman`, `Leader`, `Digman`) bị từ chối app Admin (403 `app_not_allowed`). Mở rộng chỉ bằng cấu hình khi người dùng trả lời. Tech Lead hỏi người dùng khi tổng kết (#14).

### Q-07 — Tra hồ sơ người dùng theo UserId (`nameid`) bằng endpoint nào? — **Chặn phát hành**
Chat định danh bằng `nameid`, nhưng pfr-api `GET /User/GetProfile?userName=` nhận **userName**. `chat:open { targetUserId }` và `POST /api/admin/conversations { userId }` chỉ có id.
**Đã có hướng xử lý (quyết định Tech Lead #5):** thêm cột `ChatParticipants.UserName` (từ claim `unique_name`); `IUserDirectory.GetProfileAsync(userId, userName?, ct)`: có userName → `/User/GetProfile?userName=`; không có → `/User/Autocomplete`/`SearchUser` theo id, lỗi → null.
**Còn mở:** cần đội pfr-api xác nhận `Autocomplete`/`SearchUser` tìm được theo **Id** và trả kèm **roles** (để kiểm người nhận có đúng AppType). Nếu không, người chưa từng vào chat sẽ không nhắn tới được qua `targetUserId`.
**Giả định:** hai endpoint đó chấp nhận id; roles không có thì tin vào `appType` client gửi (chỉ cho Broker/Host, vẫn qua ChatPolicy).

### Q-08 — Service token để chat gọi pfr-api? — **Chặn phát hành**
pfr-api xác thực bằng JWT người dùng. Chat cần token máy-với-máy (`PhongTot:ServiceToken`): ai cấp, role gì, hạn bao lâu, xoay vòng thế nào? Hay chat chuyển tiếp token của người dùng hiện tại?
**Giả định:** dùng một tài khoản dịch vụ do SSO cấp JWT dài hạn, đặt qua biến môi trường; nếu thiếu thì chuyển tiếp token người dùng hiện tại (chỉ cho truy vấn thuộc quyền họ).

### Q-05 — Một người có nhiều app có được tự nhắn cho chính mình ở vai khác không?
Vd user X vừa là Customer vừa là Broker.
**Giả định:** chặn (400 `self_conversation`) khi 2 participant cùng `UserId`. — Không chặn.

### Q-06 — "Nhắn môi giới": native luôn gửi `targetUserId`? Nếu không, môi giới nào phụ trách phòng? — **Chặn một phần (US-016 nhánh thiếu targetUserId)**
Một phòng có thể có nhiều môi giới; pfr-api `/Building/Detail` có trả môi giới phụ trách không?
**Giả định:** native luôn gửi `targetUserId`; nếu thiếu, server lấy môi giới đầu tiên trong dữ liệu tòa nhà từ `IRoomCatalog`; không có → 422 `room_has_no_broker` và UI gợi ý "Nhắn Phòng Tốt Hỗ trợ".

### Q-09 — Lịch hẹn & phiếu cọc: API nào, và các nút hành động làm gì? — **Chặn một phần**
pfr-api chưa khảo sát endpoint lịch hẹn/phiếu cọc. Mockup có nút "Đổi giờ", "Chỉ đường" (MobileChat, WebChat), "Đề xuất giờ khác"/"Xác nhận" (MobileHost), "Đặt lịch xem", "Đặt cọc", chip "Đặt cọc" (WebChat/MobileChat). `pt-bridge` mục 12 chỉ có `nav:deposit`, không có sự kiện cho lịch hẹn.
**Giả định:**
- `IAppointmentGateway`/`IDepositGateway` dùng Fake ở dev, trả null ở prod tới khi có endpoint.
- "Chỉ đường": mở bản đồ (web: Google Maps theo địa chỉ/toạ độ; app: deep link bản đồ).
- "Xác nhận"/"Đổi giờ"/"Đề xuất giờ khác"/"Đặt lịch xem": web điều hướng sang trang tương ứng của phongtot.com; WebView gửi sự kiện mới `nav:appointment { appointmentId?, roomId }` (mobile-integration đề xuất bổ sung hợp đồng, Tech Lead duyệt). Chat **không** tự thay đổi trạng thái lịch hẹn.
- "Đặt cọc": `pt.openDeposit` / trang đặt cọc.
Chặn: hành vi các nút trên (P2). Hiển thị thẻ không bị chặn.

### Q-10 — Vai trò nào được gửi loại thẻ nào?
**Giả định:** RoomCard: mọi vai; Appointment: Broker, Host, Admin; Deposit: Broker, Admin; Location: mọi vai. Customer không tự tạo thẻ Appointment/Deposit (lịch hẹn/cọc tạo ở pfr-api rồi mới gửi thẻ). — Không chặn.

## Hội thoại & quyền

### Q-01 — PROMPT nhắc "mục Lộ trình" nhưng không có mục đó.
**Giả định:** 3 giai đoạn — P1 backend lõi; P2 màn hình & tích hợp client; P3 vận hành & phát hành (xem BACKLOG). — Không chặn.

### Q-02 — Hội thoại Support: một cái cho mỗi người, hay mỗi người × ngữ cảnh? Sau khi Resolved thì sao?
**Giả định (khớp code Tech Lead `OpenSupportAsync`):** tái sử dụng hội thoại Support **đang Open** của người đó **cùng ngữ cảnh**; nếu không có (hoặc đã Resolved) → Giả định Q-13: Resolved được mở lại khi người dùng nhắn, nên thực tế mỗi người × ngữ cảnh có 1 hội thoại. Danh sách mobile chỉ hiện 1 dòng "Phòng Tốt Hỗ trợ" mỗi ngữ cảnh. — Không chặn.

### Q-03 — Admin A và admin B lần lượt "Nhắn tin mới" tới cùng chị Lan, cùng phòng: 1 hay 2 hội thoại?
PairKey dùng ParticipantId của từng admin → hiện sẽ ra 2 hội thoại, nhưng với người dùng cả hai đều là "Phòng Tốt Hỗ trợ" → trải nghiệm rối.
**ĐÃ TRẢ LỜI (quyết định #2, #13):** hội thoại admin mở là của chung đội admin; PairKey dùng định danh chung `"0:{targetId}:{ctxType}:{ctxId}"` (`PairKey.CreateForSupportTeam`) → mọi admin mở lại đúng 1 hội thoại. Đóng.

### Q-11 — `/sync` có trả cả tin bị **sửa trạng thái** (ẩn) sau mốc không?
Keyset theo Id chỉ trả tin mới; tin cũ bị ẩn trong lúc offline sẽ không cập nhật.
**Giả định:** P1 chỉ trả tin mới; client tải lại trang tin khi mở hội thoại nên vẫn thấy trạng thái ẩn. Cân nhắc P3 thêm `updatedSince`. — Không chặn.

### Q-12 — Hạn chế / cấm tài khoản: phạm vi, thời hạn, gỡ bỏ?
**Đã chốt một phần (quyết định #27):** `Restricted` = vẫn đọc, không gửi; `Banned` = không đọc/gửi/tải file (403 `participant_banned`), `forceLogout` + server ngắt mọi kết nối Hub. **Còn mở (giả định):** Áp cho **mọi participant cùng UserId**. Không có thời hạn tự hết; gỡ bằng `.../unrestrict` (endpoint mới, cần duyệt). Người bị hạn chế vẫn nhắn được Phòng Tốt Hỗ trợ? → Giả định: **được** (để khiếu nại). — Không chặn.

### Q-13 — Khác nhau giữa "Khóa" và "Đã xử lý"; có mở khoá không?
**Giả định:** Resolved: rời bộ lọc mặc định của admin, tự Open lại khi người dùng nhắn. Locked: không ai gửi được (kể cả admin), có tin hệ thống thông báo; admin mở khoá bằng `.../unlock` (endpoint mới). — Không chặn.

### Q-14 — Chặn có 2 chiều không? Có chặn được Phòng Tốt Hỗ trợ không?
**Giả định:** với hội thoại Direct, khi A chặn B thì **cả hai** không gửi được cho nhau (tránh A nhắn mà B không trả lời được); B nhận thông điệp trung tính. Không cho chặn Support/Admin (`cannot_block_support`). — Không chặn.

### Q-20 — Ô tìm kiếm "Tìm theo tên, tòa nhà..." gọi API nào?
API `GET /conversations` (mục 9) không có tham số tìm kiếm.
**Giả định:** thêm `q` (tìm theo DisplayName đối phương + ContextTitle; admin thêm SĐT, ContextId). — Không chặn.

### Q-21 — Tắt thông báo (`MutedUntil`) & lưu trữ (`IsArchived`) có UI không?
Mockup không có.
**Giả định:** ngoài phạm vi P1–P2; cột giữ nguyên; push tôn trọng `MutedUntil`; đếm chưa đọc vẫn tính. — Không chặn.

### Q-27 — "Hộp thư của tôi" của admin gồm gì; chưa đọc tính thế nào khi hộp thư dùng chung?
**Giả định:** gồm Support chưa phân công + Support giao cho tôi + Direct tôi là thành viên. Admin trả lời Support chưa phân công thì tự nhận. Chưa đọc tính theo từng admin thành viên; Support chưa phân công tính chưa đọc cho mọi admin (badge "Tin nhắn 4"). — Không chặn.

### Q-31 — Admin chỉ xem (giám sát) có phải ghi audit không?
**ĐÃ TRẢ LỜI (quyết định #30):** ghi `monitor_read` khi admin không phải thành viên đọc tin, tối đa 1 bản ghi / admin / hội thoại / giờ. Đóng.

## Kiểm duyệt

### Q-15 — "Báo cáo cuộc trò chuyện" (cấp hội thoại) lưu thế nào khi bảng `MessageReports` yêu cầu `MessageId`?
**Giả định:** ghi báo cáo vào tin gần nhất của đối phương; nếu đối phương chưa gửi tin nào → không cho báo cáo hội thoại (chỉ chặn). Phương án khác: cho `MessageId` NULL + thêm `ConversationId` (dba quyết). — Không chặn.

### Q-16 — Thiếu endpoint cho: danh sách "Bị gắn cờ", xử lý báo cáo, "Bỏ qua" cảnh báo, mở khoá, gỡ hạn chế, xoá device.
**Giả định:** thêm `GET /api/admin/flags`, `POST /api/admin/reports/{id}/resolve|reject`, `POST /api/admin/messages/{id}/unflag`, `POST /api/admin/conversations/{id}/unlock`, `POST /api/admin/participants/{id}/unrestrict`, `DELETE /api/devices/{token}`, `GET /api/admin/conversations/{id}/export`, `GET /api/admin/conversations/{id}/related`. solution-architect duyệt hợp đồng. — Không chặn.

### Q-17 — Tin bị gắn cờ có bị chặn gửi/ẩn tạm không?
**Giả định:** chỉ gắn cờ, vẫn gửi bình thường (tránh dương tính giả làm hỏng giao dịch); admin quyết định ẩn. — Không chặn.

### Q-18 — Danh sách từ ngữ xúc phạm & từ khoá giao dịch ngoài lấy ở đâu?
**Giả định:** cấu hình trong `appsettings` (`Moderation:*`) với danh sách khởi đầu nhỏ; nghiệp vụ/pháp chế cung cấp danh sách chính thức sau. — Không chặn.

## Giao diện & mockup

### Q-19 — MobileHost: mockup là nhóm 3 người (môi giới Tuấn, khách Hoàng Anh, chủ nhà), PROMPT bắt làm 1-1.
**Giả định:** làm 1-1 Broker↔Host; header là tên đối phương + ContextTitle; bỏ tin của khách khỏi seed hội thoại này; placeholder "Nhập tin nhắn..." thay "Nhắn cho nhóm..."; tin hệ thống đầu "Môi giới Tuấn đã tạo nhóm giao dịch" đổi thành "Môi giới Tuấn bắt đầu cuộc trò chuyện về P.402". Banner bảo vệ hiện ở mọi hội thoại Direct có ngữ cảnh. ui-fidelity-reviewer chấp nhận các khác biệt này. — Không chặn.

### Q-22 — Thông báo hàng loạt đến người dùng dưới dạng gì, tới ai?
Mockup Main có tin "Mã ưu đãi 500.000đ…" trong dòng "Phòng Tốt Hỗ trợ · Ưu đãi tải app".
**Giả định:** tạo tin trong hội thoại Support (ngữ cảnh/tiêu đề = tiêu đề broadcast) + push; chỉ gửi tới participant **đã có trong chat** (không quét toàn bộ user pfr-api); người bị Banned bỏ qua. — Không chặn.

### Q-23 — "Xuất lịch sử" định dạng gì, có kèm file không?
**Giả định:** CSV UTF-8 BOM, giờ Việt Nam, gồm tin đã ẩn; không kèm file đính kèm (chỉ tên file). — Không chặn.

### Q-24 — "Người liên quan" và dropdown "Gắn với phòng" lấy dữ liệu từ đâu?
**Giả định:** "Người liên quan" = participant có hội thoại cùng `ContextType/ContextId`; dropdown phòng = các ngữ cảnh phòng trong hội thoại của người nhận + phòng của chủ nhà từ pfr-api (nếu có). — Không chặn.

### Q-25 — Seed lệch giữa PROMPT và mockup.
PROMPT: Phạm Quốc Bảo là Broker. AdminChat có "Anh Quốc Bảo — Chủ nhà"; AdminNewMessage có "Phạm Quốc Bảo — Chủ nhà (BP Home Mỹ Đình)" và "Vũ Thanh Thu — Chủ nhà" (không có trong mục 14).
**Giả định:** "Phạm Quốc Bảo" có 2 participant (Broker và Host, cùng UserId — minh hoạ nhiều vai); thêm Host "Vũ Thanh Thu". "Anh Quốc Bảo" là cách gọi hiển thị của Host Phạm Quốc Bảo. — Không chặn.

### Q-26 — Nút soạn tin (bút) ở Main.png làm gì?
Customer chỉ được nhắn Broker hoặc Hỗ trợ; không có mockup màn chọn.
**Giả định:** mở sheet "Tin nhắn mới" gồm "Phòng Tốt Hỗ trợ" + các môi giới đã từng trao đổi; Broker thấy khách/chủ nhà đã trao đổi + Hỗ trợ. — Không chặn.

### Q-28 — Nút "Gọi": số điện thoại của ai được lộ?
Chat chỉ lưu SĐT che. `nav:call { phone }` cần số thật.
**Giả định:** server trả số thật chỉ khi gọi tới Broker hoặc Admin hotline (số tổng đài Phòng Tốt cho Support); Customer/Host không lộ số cho nhau qua chat; nút "Gọi" ẩn khi không có số. Số lấy từ pfr-api lúc bấm (endpoint `GET /api/conversations/{id}/call` — cần duyệt). — Không chặn (nút có thể ẩn ở P2).

### Q-29 — Menu admin "Tổng quan", "Thông báo", "Người dùng", "Quản lý phòng" thuộc phạm vi?
**Giả định:** chỉ làm "Tin nhắn", "Bị gắn cờ" (+ `/broadcasts`, `/templates`); các mục khác là link sang hệ thống admin hiện có (URL cấu hình). "Thông báo" = `/broadcasts`. — Không chặn.

### Q-30 — Không có mockup cho `/flags`, `/broadcasts`, `/templates`.
**Giả định:** tái dùng sidebar/khung AdminChat, bảng/danh sách đơn giản theo design token; ui-fidelity-reviewer chỉ chấm theo token, không chấm pixel. — Không chặn.

### Q-32 — `media:picked` trả `attachmentId`: native tự upload?
**Giả định:** native upload qua `/api/files` hoặc tus bằng token hiện tại rồi trả `attachmentId/key`; web chỉ gửi tin. Resize/xoá EXIF do native làm theo cùng thông số (1600px/0.8, thumbnail 320px). — Không chặn.

## Khác

### Q-33 — Người gửi có được sửa/thu hồi tin không?
Schema có `EditedAt`, `DeletedAt`, `DeletedBySender` nhưng PROMPT không có API/UI.
**Giả định:** ngoài phạm vi P1–P2; giữ cột. — Không chặn.

### Q-34 — Thời hạn lưu trữ tin nhắn/file?
**Giả định:** lưu vô thời hạn; không có job xoá dữ liệu cũ (trừ file mồ côi). Cần xác nhận theo chính sách bảo vệ dữ liệu cá nhân (Nghị định 13/2023). — Không chặn.

### Q-35 — Múi giờ hiển thị?
**Giả định:** lưu UTC, hiển thị Asia/Ho_Chi_Minh cho mọi người dùng (kể cả export). — Không chặn.
