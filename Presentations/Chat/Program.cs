using System.Globalization;
using System.Net;
using System.Text.Json;
using Chat.Auth;
using Chat.Endpoints;
using Chat.Hosting;
using Chat.Hubs;
using Chat.Json;
using Chat.Middleware;
using Chat.Options;
using Chat.Realtime;
using Hangfire;
using Hangfire.Dashboard;
using Hdy.Repository;
using Hdy.Service;
using Hdy.Service.Abstractions;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.OpenApi.Models;
using OpenTelemetry.Metrics;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Events;

// Console Windows mặc định không phải UTF-8 → thông báo tiếng Việt bị vỡ dấu.
Console.OutputEncoding = System.Text.Encoding.UTF8;

var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;

// Hotline "Phòng Tốt Hỗ trợ": số người dùng thấy / gọi khi chat với admin.
Hdy.Dto.Models.SupportIdentity.Configure(configuration["Support:Phone"]);
RequiredConfiguration.EnsureValid(configuration, builder.Environment);

// ---- Log: Serilog, file theo ngày (giữ 30 ngày), Seq tuỳ chọn. KHÔNG log nội dung tin / token / query /hubs/chat. ----
builder.Host.UseSerilog((ctx, lc) =>
{
    var level = Enum.TryParse<LogEventLevel>(ctx.Configuration["Serilog:MinimumLevel:Default"], ignoreCase: true, out var parsed) ? parsed : LogEventLevel.Information;
    lc.MinimumLevel.Is(level)
        // Hosting log URL đầy đủ (kèm query access_token / sig) ở mức Information → chỉ cho Warning trở lên.
        .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
        .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
        .MinimumLevel.Override("System.Net.Http.HttpClient", LogEventLevel.Warning)
        .MinimumLevel.Override("Hangfire", LogEventLevel.Information)
        .Enrich.FromLogContext()
        .Enrich.WithProperty("App", "phongtot-chat-api")
        .WriteTo.Console(formatProvider: System.Globalization.CultureInfo.InvariantCulture)
        .WriteTo.File(
            ctx.Configuration["Serilog:FilePath"] ?? Path.Combine(ctx.HostingEnvironment.ContentRootPath, "logs", "chat-.log"),
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 30,
            formatProvider: System.Globalization.CultureInfo.InvariantCulture);
    var seqUrl = ctx.Configuration["Serilog:WriteTo:Seq:Args:serverUrl"] ?? ctx.Configuration["Serilog:SeqUrl"];
    if (!string.IsNullOrWhiteSpace(seqUrl))
    {
        lc.WriteTo.Seq(seqUrl);
    }
});

// ---- Tầng Business (gọi luôn tầng Data) — ADR-0019 ----
builder.Services.AddChatService(configuration, builder.Environment);

builder.Services.AddOptions<ApiStorageOptions>()
    .Bind(configuration.GetSection(ApiStorageOptions.SectionName))
    .PostConfigure(o =>
    {
        o.RootPath = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, o.RootPath));
        if (!string.IsNullOrWhiteSpace(o.TusTempPath))
        {
            o.TusTempPath = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, o.TusTempPath));
        }
    });

// ---- JSON: camelCase; enum GHI ra dạng SỐ, ĐỌC nhận số hoặc tên (quyết định #20) — REST và SignalR ----
static void ConfigureJson(JsonSerializerOptions o)
{
    o.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    o.Converters.Add(new NumericEnumConverterFactory());
}

builder.Services.ConfigureHttpJsonOptions(o => ConfigureJson(o.SerializerOptions));

// ---- Auth: JWT Phòng Tốt, policy ChatUser / ChatAdmin ----
builder.Services.AddChatAuthentication(configuration, builder.Environment);

// ---- Đăng nhập web: pfr-api /User/Login (tầng Service, PhongTot:LoginBaseUrl / ApiBaseUrl); dev chưa đặt LoginBaseUrl → tài khoản seed ----
builder.Services.AddScoped<WebLoginTokenIssuer>();
if (DevAuthOptions.IsActive(configuration, builder.Environment) && string.IsNullOrWhiteSpace(configuration["PhongTot:LoginBaseUrl"]))
{
    builder.Services.AddScoped<IPhongTotLogin, DevPhongTotLogin>();
}
else
{
    builder.Services.TryAddScoped<IPhongTotLogin, UnavailablePhongTotLogin>();
}

// ---- SignalR + realtime ----
builder.Services.AddSignalR(o =>
    {
        o.EnableDetailedErrors = builder.Environment.IsDevelopment();
        o.MaximumReceiveMessageSize = 64 * 1024;
    })
    .AddJsonProtocol(o => ConfigureJson(o.PayloadSerializerOptions));
builder.Services.AddSingleton<ConnectionRegistry>();
builder.Services.AddSingleton<HubSendRateLimiter>();
builder.Services.AddSingleton<ChatMetrics>();
builder.Services.AddScoped<IRealtimeNotifier, SignalRNotifier>();

// ---- HTTP: lỗi, rate limit, CORS ----
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ChatExceptionHandler>();
builder.Services.AddChatRateLimiting();
var allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()
    .WithExposedHeaders("Location", "Upload-Offset", "Upload-Length", "Tus-Resumable", "Tus-Version", "Tus-Max-Size", "Tus-Extension", "Upload-Expires", CorrelationIdMiddleware.HeaderName)));

// ---- Sau nginx: IP thật / scheme từ X-Forwarded-* (S-12). Chỉ tin proxy khai báo ở ForwardedHeaders:KnownProxies/KnownNetworks. ----
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    foreach (var proxy in configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [])
    {
        if (IPAddress.TryParse(proxy, out var ip))
        {
            o.KnownProxies.Add(ip);
        }
    }

    foreach (var network in configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [])
    {
        var parts = network.Split('/');
        if (parts.Length == 2 && IPAddress.TryParse(parts[0], out var prefix) && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var length))
        {
            o.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(prefix, length));
        }
    }
});

// ---- Health ----
var connectionString = configuration.GetConnectionString(RepositoryServiceCollectionExtensions.ConnectionStringName)!;
var health = builder.Services.AddHealthChecks()
    .AddSqlServer(connectionString, name: "sqlserver", tags: ["ready"])
    .AddCheck<StorageHealthCheck>("storage", HealthStatus.Degraded, ["ready"]);
if (configuration.GetValue("Hangfire:Enabled", true))
{
    health.AddHangfire(o => o.MinimumAvailableServers = 1, name: "hangfire", failureStatus: HealthStatus.Degraded, tags: ["ready"]);
}

// ---- Metrics (OpenTelemetry → /metrics), bật/tắt bằng Metrics:Enabled ----
var metricsEnabled = configuration.GetValue("Metrics:Enabled", false);
if (metricsEnabled)
{
    builder.Services.AddOpenTelemetry().WithMetrics(m => m
        .AddAspNetCoreInstrumentation()
        .AddMeter(ChatMetrics.MeterName)
        .AddPrometheusExporter());
}

// ---- OpenAPI: Swagger JSON tại /swagger/v1/swagger.json (NSwag sinh api-client) + Scalar ----
var swaggerEnabled = configuration.GetValue("Swagger:Enabled", builder.Environment.IsDevelopment());
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new OpenApiInfo { Title = "Phòng Tốt Chat API", Version = "v1" });
    o.CustomSchemaIds(SchemaId);
    var bearer = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" },
    };
    o.AddSecurityDefinition("Bearer", bearer);
    o.AddSecurityRequirement(new OpenApiSecurityRequirement { [bearer] = [] });
});

var app = builder.Build();

// ---- Development: DB trống → tạo schema từ entity + seed (không có EF migrations — D-039) ----
if (app.Environment.IsDevelopment() && configuration.GetValue("Database:CreateSchemaOnStartup", true))
{
    try
    {
        await app.Services.EnsureChatDatabaseAsync(seedDevData: configuration.GetValue("Database:SeedDevData", true), CancellationToken.None);
    }
    catch (Exception ex) when (ex is System.Data.Common.DbException or InvalidOperationException or TimeoutException)
    {
        Log.Error(ex, "Không tạo / seed được database (SQL Server chưa chạy?) — API vẫn khởi động");
    }
}

app.UseForwardedHeaders();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
// Mẫu response chung (D-036): lỗi không có body (401/403/404/405…) dưới /api, /dev cũng trả ResponseDto.
app.UseStatusCodePages(ApiStatusCodePages.WriteAsync);
// ADR-0020: giao diện chat-web (/) và admin (/admin/) chạy chung app. Đặt trước request logging để log không ngập file tĩnh.
app.UseChatFrontend();
app.UseSerilogRequestLogging(o =>
{
    // RequestPath không kèm query string → không lộ access_token (/hubs/chat) hay sig (/files).
    o.MessageTemplate = "HTTP {RequestMethod} {RequestPath} → {StatusCode} ({Elapsed:0} ms)";
    o.GetLevel = (ctx, _, ex) => ex is not null || ctx.Response.StatusCode >= 500 ? LogEventLevel.Error : LogEventLevel.Information;
});

if (swaggerEnabled)
{
    app.UseSwagger();
    app.MapScalarApiReference(o => o.OpenApiRoutePattern = "/swagger/{documentName}/swagger.json");
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = c => c.Tags.Contains("ready"),
    ResponseWriter = HealthResponseWriter.WriteAsync,
});

if (metricsEnabled)
{
    app.MapPrometheusScrapingEndpoint("/metrics");
}

if (configuration.GetValue("Hangfire:Enabled", true) && configuration.GetValue("Hangfire:DashboardEnabled", false))
{
    // Dashboard chỉ cho truy cập từ máy chủ (nginx chặn /hangfire từ ngoài).
    app.UseHangfireDashboard("/hangfire", new DashboardOptions { Authorization = [new LocalRequestsOnlyAuthorizationFilter()] });
}

app.Services.UseChatRecurringJobs();

// #29: đóng kết nối Hub khi token hết hạn (không chỉ kiểm tra lúc client gọi method).
app.MapHub<ChatHub>(ChatPolicies.HubPath, o => o.CloseOnAuthenticationExpiration = true);
app.MapConversationEndpoints();
app.MapAccountEndpoints();
app.MapFileEndpoints();
app.MapTusEndpoints();
app.MapAdminEndpoints();
app.MapAuthEndpoints();

// S-01 / #26: /dev/token chỉ khi Development + DevAuth:Enabled + PhongTot:UseFake + khóa "DEV-ONLY-…".
if (DevAuthOptions.IsActive(configuration, app.Environment))
{
    app.MapDevToken();
}
else if (configuration.GetValue("DevAuth:Enabled", false))
{
    Log.Warning("DevAuth:Enabled=true nhưng không đủ điều kiện (Development, PhongTot:UseFake, khóa DEV-ONLY-) → không bật /dev/token");
}

// Development: in rõ địa chỉ/port sau khi server đã lắng nghe (dễ thấy trong terminal VS Code).
if (app.Environment.IsDevelopment())
{
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        var addresses = app.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>()
            .Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()?.Addresses ?? [];
        var baseUrl = addresses.FirstOrDefault() ?? "http://localhost:5080";
        var banner =
            $"\n==================== PHONG TOT CHAT ĐÃ CHẠY ====================\n" +
            $"  Web chat    : {baseUrl}/\n" +
            $"  Admin       : {baseUrl}/admin/\n" +
            $"  API         : {baseUrl}/api\n" +
            $"  Tài liệu API: {baseUrl}/scalar/v1\n" +
            $"  OpenAPI JSON: {baseUrl}/swagger/v1/swagger.json\n" +
            $"  Hangfire    : {baseUrl}/hangfire\n" +
            $"  Dev token   : {baseUrl}/dev/token?userId=seed-customer-hoanganh&app=customer\n" +
            "  (Sửa giao diện có hot reload: ng serve chat-web 4200 / admin 4300)\n" +
            "====================================================================";
        Log.Information("{Banner:l}", banner);
    });
}

await app.RunAsync();

/// <summary>Cho WebApplicationFactory trong IntegrationTests.</summary>
public partial class Program
{
    protected Program()
    {
    }

    /// <summary>Tên schema OpenAPI = tên kiểu đầy đủ bỏ tiền tố namespace gốc (Hdy. / Chat.).</summary>
    private static string SchemaId(Type t)
    {
        var name = (t.FullName ?? t.Name).Replace('+', '.');
        foreach (var prefix in new[] { "Hdy.", "Chat." })
        {
            if (name.StartsWith(prefix, StringComparison.Ordinal))
            {
                return name[prefix.Length..];
            }
        }

        return name;
    }
}
