# Bộ "phòng ban AI" dựng project Phòng Tốt Chat (Claude Code)

## Cài đặt
1. Giải nén gói này: thư mục `phongtot-chat/` đã có sẵn `PROMPT_PhongTot_Chat.md`, ảnh mockup + sơ đồ trong `design/`, `.claude/` (11 agent + lệnh điều phối) và `docs/TEAM.md`.
2. `git init` trong thư mục `phongtot-chat/`, mở Claude Code tại đó. Kiểm tra `/agents` thấy đủ 11 agent.
3. (Khuyến nghị) chạy giai đoạn 0 trước để devops tạo `.mcp.json` và kiến trúc sư tạo `AGENTS.md`, rồi khởi động lại Claude Code để nạp MCP.

## Chạy
- Toàn bộ: `/build-phongtot-chat all`
- Từng giai đoạn: `/build-phongtot-chat 0` → `1` → … → `8`
- Một story cụ thể: `/build-phongtot-chat 3 US-012,US-013`
- Gọi riêng một agent: "dùng agent security-reviewer review thư mục backend/src/PhongTot.Chat.Api"

## Lưu ý
- Subagent của Claude Code không tự gọi được subagent khác — phiên chính (Tech Lead) là người điều phối, đúng như lệnh `/build-phongtot-chat`.
- 3 reviewer chỉ có quyền đọc + ghi báo cáo, không sửa code — để đảm bảo kiểm duyệt độc lập.
- Có thể đổi `model:` trong từng file agent (vd. `opus` cho solution-architect/security-reviewer, `sonnet` cho dev) tùy ngân sách.
