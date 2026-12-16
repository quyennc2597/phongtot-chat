using System.Text.Json;

namespace Hdy.Service.Common;

/// <summary>
/// Ánh xạ app/role giữa pfr-api và chat.
/// pfr-api: PFR (khách thuê) · PFP (Pro/môi giới) · PFH (chủ nhà) · PFW (Work/nội bộ).
/// Suy từ role giống <c>Hdy.Core.Common.AppTypes.FromRoles</c>: Agent→PFP, Owner→PFH, Admin|Manager|…→PFW, còn lại→PFR.
/// D-059: phía "chủ nhà" (PFH) gồm cả <c>F1</c> (chủ đầu tư) và <c>Management</c> (quản lý tòa nhà) — pfr-api <c>RoleUser</c>;
/// tòa nhà của các role này vẫn trả <c>HostUserName</c>.
/// </summary>
public static class PhongTotApps
{
    public const string Renter = "PFR";
    public const string Pro = "PFP";
    public const string Host = "PFH";
    public const string Work = "PFW";

    private static readonly string[] _workRoles = ["Admin", "Manager", "Salesman", "Leader", "Digman"];

    /// <summary>Role pfr-api được dùng app chủ nhà: chủ nhà, chủ đầu tư, quản lý tòa nhà (pfr-api <c>RoleUser</c> 2–4).</summary>
    private static readonly string[] _hostRoles = ["Owner", "F1", "Management"];

    /// <summary>Đọc "PFR|PFP|PFH|PFW" hoặc "customer|broker|host|admin|work" (không phân biệt hoa thường).</summary>
    public static AppType? Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim().ToUpperInvariant() switch
        {
            Renter or "CUSTOMER" or "RENTER" or "1" => AppType.Customer,
            Pro or "BROKER" or "PRO" or "AGENT" or "2" => AppType.Broker,
            Host or "HOST" or "OWNER" or "3" => AppType.Host,
            Work or "ADMIN" or "WORK" or "4" => AppType.Admin,
            _ => null,
        };
    }

    public static string ToCode(AppType app) => app switch
    {
        AppType.Broker => Pro,
        AppType.Host => Host,
        AppType.Admin => Work,
        _ => Renter,
    };

    /// <summary>App mặc định khi client không chỉ định (giống pfr-api AppTypes.FromRoles).</summary>
    public static AppType FromRoles(IReadOnlyCollection<string> roles)
    {
        if (Has(roles, "Agent"))
        {
            return AppType.Broker;
        }

        if (Array.Exists(_hostRoles, h => Has(roles, h)))
        {
            return AppType.Host;
        }

        return Array.Exists(_workRoles, w => Has(roles, w)) ? AppType.Admin : AppType.Customer;
    }

    /// <summary>Mọi app tài khoản được dùng. Customer luôn được (ai cũng có thể thuê phòng).</summary>
    public static IReadOnlyCollection<AppType> AllowedApps(IReadOnlyCollection<string> roles)
    {
        var apps = new List<AppType> { AppType.Customer };
        if (Has(roles, "Agent"))
        {
            apps.Add(AppType.Broker);
        }

        if (Array.Exists(_hostRoles, h => Has(roles, h)))
        {
            apps.Add(AppType.Host);
        }

        if (Array.Exists(_workRoles, w => Has(roles, w)))
        {
            apps.Add(AppType.Admin);
        }

        return apps;
    }

    public static bool IsAllowed(AppType app, IReadOnlyCollection<string> roles) => AllowedApps(roles).Contains(app);

    /// <summary>
    /// Đọc role từ claim: <c>roles</c> là chuỗi JSON array (vd. <c>["Agent"]</c>) theo pfr-api; <c>role</c> có thể lặp nhiều claim
    /// hoặc là một chuỗi đơn. Trả về danh sách gộp, không trùng.
    /// </summary>
    public static IReadOnlyCollection<string> ParseRoles(IEnumerable<string?> rawValues)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in rawValues)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            var value = raw.Trim();
            if (value.StartsWith('['))
            {
                try
                {
                    using var doc = JsonDocument.Parse(value);
                    foreach (var item in doc.RootElement.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                        {
                            result.Add(item.GetString()!.Trim());
                        }
                    }
                }
                catch (JsonException)
                {
                    // Bỏ qua giá trị hỏng: suy về Customer.
                }

                continue;
            }

            foreach (var part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                result.Add(part);
            }
        }

        return result;
    }

    private static bool Has(IReadOnlyCollection<string> roles, string name) =>
        roles.Any(r => string.Equals(r, name, StringComparison.OrdinalIgnoreCase));
}
