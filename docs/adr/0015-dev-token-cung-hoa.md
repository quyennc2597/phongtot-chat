# ADR-0015: `/dev/token` cứng hoá + issuer dev riêng

- Trạng thái: Chấp nhận · Ngày: 2026-11-19 · Người quyết: Tech Lead (#26, security S-01 mức Cao) · Ghi: solution-architect

## Quyết định
`/dev/token` chỉ được map khi thoả **đồng thời** cả 4 điều kiện:
1. `IHostEnvironment.IsDevelopment()`;
2. `DevAuth:Enabled=true`;
3. `PhongTot:UseFake=true`;
4. khóa ký dev bắt đầu bằng `DEV-ONLY-`.

Token dev dùng issuer riêng `https://dev.chat.phongtot.local`. Issuer này chỉ được thêm vào `ValidIssuers` khi DevAuth bật, nên token dev không bao giờ hợp lệ với pfr-api và không lẫn với token thật.
Vận hành: compose mặc định `ASPNETCORE_ENVIRONMENT=Production`, cổng bind `127.0.0.1`; nginx có `location /dev/ { return 404; }`.

## Hệ quả
+ Cấu hình sai một điều kiện vẫn không mở cửa sau. − Dev phải bật đủ các cờ (ghi trong `scripts/dev.*`, `.env.example`).
