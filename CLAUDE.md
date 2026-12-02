# CLAUDE.md

**Đọc và tuân theo `AGENTS.md`** — đó là nguồn quy tắc duy nhất của repo. File này chỉ bổ sung lệnh và cách điều phối.

- Đặc tả: `PROMPT_PhongTot_Chat.md` · Quyết định ghi đè đặc tả: `docs/DECISIONS.md`, `docs/adr/` (vd. **.NET 8** thay .NET 10)
- Kiến trúc: `docs/ARCHITECTURE.md` · Team & vùng sở hữu: `docs/TEAM.md` · Bàn giao: `docs/handoff/`

## Cấu trúc (kiểu cp-pt — D-039, ADR-0028)

`Chat.sln`: `Core/Hdy.Core.{Common,Domain,Dto,Repository}` · `Business/Hdy.Service` · `Presentations/Chat` (web + `wwwroot/apps` = mã nguồn Vue) · `tests/Chat.*`.
Thay đổi DB: script SQL viết tay trong `dbchanglog/` (không EF migrations) — `docs/database/README.md`.

## Lệnh build / test

```bash
export PATH="/c/Program Files/dotnet:$PATH"   # máy dev: dotnet không có trong PATH

dotnet build Chat.sln -warnaserror
dotnet format Chat.sln --verify-no-changes
dotnet test Chat.sln                           # integration test cần Docker
dotnet run --project Presentations/Chat

cd Presentations/Chat/wwwroot/apps && npm run lint && npm run typecheck && npm test && npm run build && npm run stylelint   # Vue 3 + Vite (ADR-0026)
cd Presentations/Chat/wwwroot/apps && npm run gen:api                 # sinh lại libs/api-client (NSwag, env OPENAPI_URL) — không sửa tay
```

## Gọi team

- Toàn bộ quy trình: `/build-phongtot-chat all`
- Một giai đoạn: `/build-phongtot-chat 0` … `8`
- Một story: `/build-phongtot-chat 3 US-012,US-013`
- Một agent riêng: "dùng agent `<tên>` …" (danh sách trong `.claude/agents/`)

Không commit git khi người dùng chưa yêu cầu. Không sửa `D:\app\pfr-api`.
