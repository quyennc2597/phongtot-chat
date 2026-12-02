using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using PhongTot.Chat.Repository.Enums;

namespace PhongTot.Chat.Api.Auth;

public static class ChatPolicies
{
    /// <summary>Đã xác thực và token có định danh người dùng.</summary>
    public const string ChatUser = "ChatUser";

    /// <summary>App = Admin (PFW): claim app=PFW, hoặc X-App-Type=PFW/admin kèm role Work (Admin, Manager, …).</summary>
    public const string ChatAdmin = "ChatAdmin";

    public const string HubPath = "/hubs/chat";
}

public static class AuthSetup
{
    public static IServiceCollection AddChatAuthentication(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<DevAuthOptions>(configuration.GetSection(DevAuthOptions.SectionName));
        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.SectionName));
        services.Configure<GuestChatOptions>(configuration.GetSection(GuestChatOptions.SectionName));
        var adminRoles = (configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions()).EffectiveAdminRoles();
        var devAuth = DevAuthOptions.IsActive(configuration, environment);

        // S-07: ngoài Development KHÔNG cho chạy khi thiếu issuer/audience (tránh tắt kiểm tra im lặng).
        if (!environment.IsDevelopment() && (jwt.AllIssuers().Count == 0 || string.IsNullOrWhiteSpace(jwt.Audience)))
        {
            throw new InvalidOperationException("Thiếu Jwt:Issuer/Jwt:Issuers và Jwt:Audience — bắt buộc ngoài Development.");
        }

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(o =>
            {
                o.MapInboundClaims = false;
                var issuers = jwt.AllIssuers().ToList();
                if (devAuth)
                {
                    // Token /dev/token dùng issuer riêng → pfr-api (iss = phongtot.com) không chấp nhận (quyết định #26).
                    issuers.Add(configuration["DevAuth:Issuer"] ?? new DevAuthOptions().Issuer);
                }

                if (issuers.Count > 0 && !jwt.IsRs256 && !string.IsNullOrWhiteSpace(jwt.WebLoginIssuer))
                {
                    // Token chat tự cấp sau đăng nhập web (WebLoginTokenIssuer) — cùng khóa HS256.
                    // Chỉ thêm khi đã kiểm issuer (danh sách rỗng = không kiểm, token nào ký đúng khóa cũng nhận).
                    issuers.Add(jwt.WebLoginIssuer.Trim());
                }

                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = issuers.Count > 0,
                    ValidIssuers = issuers,
                    ValidateAudience = !string.IsNullOrWhiteSpace(jwt.Audience),
                    ValidAudience = jwt.Audience,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    ClockSkew = TimeSpan.FromSeconds(Math.Clamp(jwt.ClockSkewSeconds, 0, 300)),
                    NameClaimType = "unique_name",
                    RoleClaimType = "role",
                };

                if (jwt.IsRs256)
                {
                    o.Authority = jwt.Authority;
                    o.RequireHttpsMetadata = jwt.RequireHttpsMetadata;
                    o.TokenValidationParameters.ValidAlgorithms = [SecurityAlgorithms.RsaSha256];
                }
                else
                {
                    var key = Encoding.UTF8.GetBytes(jwt.SigningKey ?? string.Empty);
                    if (key.Length < 32)
                    {
                        throw new InvalidOperationException("Jwt:SigningKey (HS256) phải dài ít nhất 32 byte. Đặt bằng biến môi trường Jwt__SigningKey.");
                    }

                    o.TokenValidationParameters.ValidateIssuerSigningKey = true;
                    o.TokenValidationParameters.IssuerSigningKey = new SymmetricSecurityKey(key);
                    o.TokenValidationParameters.ValidAlgorithms = [SecurityAlgorithms.HmacSha256];
                }

                o.Events = new JwtBearerEvents
                {
                    // WebSocket/SSE không gửi được header → token ở query "access_token", CHỈ cho Hub.
                    OnMessageReceived = ctx =>
                    {
                        var token = ctx.Request.Query["access_token"].FirstOrDefault();
                        if (!string.IsNullOrEmpty(token) && ctx.HttpContext.Request.Path.StartsWithSegments(ChatPolicies.HubPath, StringComparison.OrdinalIgnoreCase))
                        {
                            ctx.Token = token;
                        }

                        return Task.CompletedTask;
                    },
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(ChatPolicies.ChatUser, p => p
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => ctx.User.HasClaim(c => c.Type is "sub" or "nameid")))
            .AddPolicy(ChatPolicies.ChatAdmin, p => p
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx =>
                {
                    var http = ctx.Resource as HttpContext;
                    var identity = ChatIdentityReader.Read(ctx.User, http, adminRoles);
                    return identity.IsSuccess && identity.Value!.AppTypeId == AppType.Admin;
                }));

        services.AddHttpContextAccessor();
        services.AddScoped<ActorResolver>();
        services.AddScoped<Service.Abstractions.ICurrentUser, HttpCurrentUser>();
        return services;
    }
}
