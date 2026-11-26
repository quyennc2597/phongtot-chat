# ADR-0001: Modular monolith + Clean Architecture 4 lớp + CQRS nhẹ

- Trạng thái: Chấp nhận · Ngày: 2026-11-19 · Người quyết: solution-architect (theo PROMPT 2A)

## Bối cảnh
Chat 1-1 cho 4 app, 1 máy chủ, đội nhỏ. Cần chạy đơn giản nhưng tách được khi lớn.

## Quyết định
- 1 dịch vụ ASP.NET Core; 4 project `Domain` ← `Application` ← `Infrastructure`/`Api`; Application chia thư mục theo tính năng.
- CQRS nhẹ: ghi qua `IChatDbContext` (EF Core, transaction), đọc qua `IReadDb` (Dapper, DTO trực tiếp, keyset).
- Không MediatR: handler là class thường hậu tố `Handler`, `HandleAsync(Actor, TCommand, ct)` → `Result<T>`; DI quét assembly.
- Ranh giới được kiểm tra bằng NetArchTest (`ArchitectureTests`) trong CI.

## Hệ quả
+ Ít hạ tầng, dễ debug, test kiến trúc giữ kỷ luật. Tách module thành dịch vụ sau chỉ cần di chuyển thư mục + port.
− Hai đường dữ liệu (EF + Dapper) phải giữ đồng bộ ánh xạ cột; DBA sở hữu cả hai.
