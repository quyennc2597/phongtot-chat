# Team AI "Phòng Tốt Chat"

Mô hình như một phòng phát triển phần mềm: 1 trưởng nhóm điều phối + 10 vị trí chuyên môn + 3 vị trí kiểm duyệt độc lập.

```
                    Tech Lead điều phối  (/build-phongtot-chat — phiên Claude chính)
                                   │
   ┌──────────── Phân tích & Kiến trúc ───────────┐
   product-analyst (BA)      solution-architect
                                   │
   ┌──────────────────── Xây dựng ───────────────────────────────┐
   dba-sqlserver   backend-dotnet   frontend-angular   mobile-integration   devops-engineer
                                   │
   ┌──────────── Kiểm thử & Kiểm duyệt (độc lập, chỉ báo cáo) ───┐
   qa-test-engineer   code-reviewer   security-reviewer   ui-fidelity-reviewer
```

## Vai trò & vùng sở hữu (chỉ chủ sở hữu được sửa)

| Agent | Vai trò | Sở hữu | Ra quyết định |
|---|---|---|---|
| product-analyst | Business Analyst | `docs/BACKLOG.md`, `GLOSSARY.md`, `OPEN_QUESTIONS.md` | Phạm vi story, tiêu chí chấp nhận |
| solution-architect | Kiến trúc sư | `AGENTS.md`, `CLAUDE.md`, `.cursor/rules/**`, `*.sln`, khung `*.csproj`, `nx.json`, `project.json`, `docs/ARCHITECTURE.md`, `docs/adr/**`, Abstractions | Thư viện mới, ranh giới lớp |
| dba-sqlserver | DBA | `Infrastructure/Persistence/**`, `Infrastructure/ReadDb/**`, `docs/DATA_MODEL.md`, `docs/sql/**` | Schema, index, migration |
| backend-dotnet | Backend Dev | `Core/**`, `Business/**`, `Presentations/Chat/**` (trừ `wwwroot/apps`) (trừ phần trên) | Hiện thực use case |
| frontend-angular | Frontend Dev | `Presentations/Chat/wwwroot/apps/apps/**`, `libs/{design-tokens,chat-ui,chat-core}/**` | Hiện thực UI |
| mobile-integration | Mobile Integration | `libs/pt-bridge/**`, `docs/MOBILE_INTEGRATION.md`, `samples/react-native/**` | Hợp đồng bridge |
| devops-engineer | DevOps | cấu hình gốc repo, `.github/**`, `deploy/**`, `scripts/**`, `tools/**`, `docs/OPERATIONS.md`, `docs/AI_TOOLING.md` | CI, môi trường |
| qa-test-engineer | QA | `tests/**`, `Presentations/Chat/wwwroot/apps/e2e/**`, `tests/visual/**`, `docs/TEST_PLAN.md`, `docs/bugs/**` | Đạt/không đạt theo tiêu chí |
| code-reviewer | Reviewer | `docs/reviews/code-*` (chỉ đọc code) | Duyệt / yêu cầu sửa |
| security-reviewer | AppSec | `docs/reviews/security-*` (chỉ đọc code) | Chặn phát hành nếu có lỗi Cao |
| ui-fidelity-reviewer | Designer QA | `docs/reviews/ui-*` (chỉ đọc code) | Đạt/không đạt so với mockup |

## Quy trình một story

```
BA viết story ─► (Architect duyệt nếu đụng kiến trúc) ─► DBA (nếu đụng schema)
   ─► Backend + QA viết test song song ─► Frontend ─► Mobile (nếu có bridge)
   ─► QA chạy test ─► Code / Security / UI review song song ─► sửa (≤3 vòng) ─► Xong
```

## Giao tiếp giữa các agent
- Mỗi agent kết thúc bằng `docs/handoff/<yyyyMMdd>-<agent>[-<story>].md`: **Đã làm · File thay đổi · Lệnh đã chạy & kết quả · Việc còn lại · Cần ai làm gì**.
- Lỗi → `docs/bugs/<id>.md`; review → `docs/reviews/*`; quyết định → `docs/adr/*`.
- Không agent nào được "lặng lẽ" sửa vùng của agent khác.

## MCP mỗi vai trò dùng
| MCP | Ai dùng |
|---|---|
| angular-cli | frontend-angular, solution-architect |
| microsoft-learn | backend-dotnet, dba-sqlserver, solution-architect |
| figma | frontend-angular, ui-fidelity-reviewer |
| playwright | frontend-angular, qa-test-engineer, ui-fidelity-reviewer |
| sql-dev (chỉ đọc, chỉ DB dev) | dba-sqlserver, qa-test-engineer |
