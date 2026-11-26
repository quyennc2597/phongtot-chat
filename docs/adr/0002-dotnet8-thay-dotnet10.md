# ADR-0002: Backend dùng .NET 8 thay vì .NET 10

- Trạng thái: Chấp nhận (ghi đè PROMPT mục 1) · Ngày: 2026-11-19 · Người quyết: **người dùng** (Tech Lead truyền đạt) · Ghi: solution-architect
- Liên quan: `docs/DECISIONS.md` D-001, `Directory.Build.props`, `Directory.Packages.props`

## Bối cảnh
PROMPT yêu cầu .NET 10 và cấm .NET 8 vì .NET 8 hết hỗ trợ 10/11/2026. Người dùng yêu cầu rõ dùng **.NET 8** để đồng bộ với pfr-api (ASP.NET Core 8): cùng runtime trên máy chủ, cùng phiên bản `Microsoft.AspNetCore.Authentication.JwtBearer`/`System.IdentityModel.Tokens.Jwt`, đội vận hành chỉ quản một runtime.

## Quyết định
- `TargetFramework=net8.0`, `LangVersion=12.0` đặt **duy nhất** trong `Directory.Build.props`. Cấm khai báo trong csproj.
- Mọi gói Microsoft.* ghim bản 8.x trong `Directory.Packages.props` (EF Core 8.0.11, JwtBearer 8.0.11, Http.Resilience 8.10…).
- Không dùng API chỉ có ở .NET 9/10 (vd. `Microsoft.AspNetCore.OpenApi` sinh document, `HybridCache`, `Lock` type, `params Span`) — OpenAPI dùng Swashbuckle.
- Máy dev có SDK 11 và runtime .NET 8.0.34 (D-020 — briefing ban đầu ghi sai là chỉ có runtime 10): build/chạy net8.0 trực tiếp, không cần `DOTNET_ROLL_FORWARD`.

## Rủi ro
| Rủi ro | Mức | Giảm thiểu |
|---|---|---|
| **.NET 8 hết hỗ trợ (EOL) 10/11/2026** — hôm nay đã quá hạn: không còn bản vá bảo mật cho runtime/ASP.NET Core 8 | **Cao** | Theo dõi CVE; đặt hạn nâng cấp cùng pfr-api; không dùng API ngoài net8 để nâng cấp không phải sửa code |
| `dotnet list package --vulnerable` báo lỗi gói 8.x không còn bản vá | Trung bình | CI vẫn chạy; nếu có lỗ hổng Cao không vá được → kích hoạt nâng cấp ngay |
| SDK local (11) khác SDK CI (8) → khác cảnh báo analyzer | Thấp | `global.json` + CI dùng SDK 8 làm chuẩn |

## Đường nâng cấp (1 dòng + gói)
1. `Directory.Build.props`: `<TargetFramework>net10.0</TargetFramework>` (và `LangVersion` 14 hoặc bỏ dòng).
2. `Directory.Packages.props`: nâng `Microsoft.EntityFrameworkCore.*`, `Microsoft.AspNetCore.*`, `Microsoft.Extensions.*` lên 10.x; `global.json` SDK 10.
3. Chạy lại "Định nghĩa XONG" (AGENTS.md mục 6), sửa cảnh báo analyzer mới. Không cần đổi mã nghiệp vụ.

## Hệ quả
+ Đồng bộ với pfr-api, triển khai cùng máy chủ hiện có.
− Chạy trên runtime hết hỗ trợ; nợ kỹ thuật có hạn — cần người dùng xác nhận kế hoạch nâng cấp (xem handoff).
