# ADR-0003: Liên thông pfr-api — dùng chung JWT, ánh xạ claim, AppType, IUserDirectory

- Trạng thái: Chấp nhận · Ngày: 2026-11-19 · Người quyết: người dùng + Tech Lead · Ghi: solution-architect
- Nguồn: khảo sát `D:\app\pfr-api` (chỉ đọc) trong `docs/handoff/20261119-tech-lead-briefing.md`

## Bối cảnh
Chat không có màn đăng nhập (PROMPT 5). Token thật do SSO Phòng Tốt cấp (`HdyConfig.UrlSSO + /User/Login`), pfr-api dùng HS256 và claim kiểu ASP.NET cũ (`nameid`, `given_name`, `roles`…), **không có** `sub`, `name`, `app` như PROMPT giả định.

## Quyết định
1. **JWT**: JwtBearer HS256, khóa = `Jwt:SigningKey` (env, cùng giá trị `Jwt:Key` của pfr-api), `ValidIssuer = ValidAudience = "https://phongtot.com"`, `MapInboundClaims = false`, **`ValidateLifetime = true`** (khác pfr-api), `ClockSkew` ≤ 1 phút. Cấu trúc config vẫn theo PROMPT (`Algorithm`, `Authority`, `Issuers[]`) để bật RS256/nhiều issuer sau — xem mục "Cần quyết" trong handoff.
2. **Ánh xạ claim** (ưu tiên trái → phải):
   - UserId = `sub` ?? `nameid`
   - DisplayName = `name` ?? `given_name` ?? `unique_name`
   - Avatar = `avatar`; Phone = `phone_number` ?? `mobile` (lưu dạng che `090•••• 812`)
   - Roles = `roles` (chuỗi JSON array, vd `["Agent"]`) ∪ các claim `role`
3. **AppType** (chuỗi pfr-api ↔ enum chat):

   | pfr-api | alias | Chat `AppType` | Role bắt buộc |
   |---|---|---|---|
   | `PFR` | `customer` | Customer = 1 | không (luôn được) |
   | `PFP` | `broker` | Broker = 2 | `Agent` |
   | `PFH` | `host` | Host = 3 | `Owner` |
   | `PFW` | `admin`, `work` | Admin = 4 | `Admin`/`Manager`/`Management`/`Salesman`/`Leader`/`Digman` |

   Thứ tự xác định: claim `app` (tin cậy, do SSO ký) → header `X-App-Type` (REST) / query `app` (Hub) — **server kiểm tra role** cho app đó, sai → 403 `app_not_allowed` → không có gì thì suy theo role như `Hdy.Core.Common.AppTypes.FromRoles` (Agent→Broker, Owner→Host, nhóm admin→Admin, còn lại→Customer). Policy `ChatAdmin` = AppType Admin sau ánh xạ.
4. **IUserDirectory** (Infrastructure, Typed HttpClient + `Microsoft.Extensions.Http.Resilience` + `IMemoryCache` 5 phút):
   - `GetProfileAsync` → `GET {PhongTot:ApiBaseUrl}/User/GetProfile?userName=…`; `SearchAsync` → `/User/SearchUser` hoặc `/User/Autocomplete`.
   - Header `Authorization: Bearer {PhongTot:ServiceToken}` (env).
   - Response `ReturnResult { IsSuccess, Message, Data }` parse lỏng bằng `JsonElement`, không phân biệt hoa thường; lỗi/timeout/IsSuccess=false → `null` (chat dùng snapshot trong `ChatParticipants`).
   - Chỉ gọi khi claim thiếu tên/avatar hoặc người nhận chưa từng vào chat. Không gọi trong vòng lặp.
   - Dev: `PhongTot:UseFake=true` → `FakeUserDirectory`, `FakeRoomCatalog`… dùng dữ liệu seed.
5. `IRoomCatalog` → `/Building/Detail?id=`, `/Building/SearchBuilding` cùng cơ chế.

## Sửa đổi sau (Tech Lead vòng 1)
- **D-023**: một scheme JwtBearer; `Jwt:Issuers[]` → `ValidIssuers`; `Algorithm` HS256 (`SigningKey`) hoặc RS256 (`Authority` JWKS). Issuer dev riêng chỉ thêm khi DevAuth bật (ADR-0015).
- **D-022**: lưu `ChatParticipants.UserName` (claim `unique_name`); `IUserDirectory.GetProfileAsync(userId, userName, ct)` — có userName gọi `/User/GetProfile?userName=`, không thì tra `Autocomplete`/`SearchUser`.
- **D-027**: `RoomInfo` có `BrokerUserName`/`HostUserName`; resolver tra ra `nameid` trước khi tạo participant.
- **ADR-0017**: AppType Admin chỉ cho role trong `Auth:AdminRoles` (mặc định `Admin`, `Manager`) — thay danh sách 6 role ở bảng mục 3.

## Hệ quả
+ Người dùng đăng nhập một lần cho cả hệ sinh thái; chat chịu được pfr-api chậm/lỗi.
− Chat phụ thuộc khóa đối xứng chung: lộ khóa ở một bên = giả mạo được token cả hai bên. Đổi khóa phải phối hợp với pfr-api.
− `GetProfile` nhận `userName` chứ không phải `UserId` — cần xác nhận tham số (xem handoff "Cần quyết").
