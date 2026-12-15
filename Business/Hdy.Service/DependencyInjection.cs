using FirebaseAdmin;
using FluentValidation;
using Google.Apis.Auth.OAuth2;
using Hangfire;
using Hangfire.SqlServer;
using Hdy.Repository;
using Hdy.Repository.Storage;
using Hdy.Service.Abstractions;
using Hdy.Service.Admin;
using Hdy.Service.Admin.Templates;
using Hdy.Service.Conversations;
using Hdy.Service.Devices;
using Hdy.Service.Files;
using Hdy.Service.Integrations.Jobs;
using Hdy.Service.Integrations.PhongTot;
using Hdy.Service.Integrations.Push;
using Hdy.Service.Integrations.Realtime;
using Hdy.Service.Integrations.Storage;
using Hdy.Service.Integrations.Time;
using Hdy.Service.Messages;
using Hdy.Service.Moderation;
using Hdy.Service.Notifications;
using Hdy.Service.Participants;
using Hdy.Service.Templates;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using FileOptions = Hdy.Service.Files.FileOptions;

namespace Hdy.Service;

/// <summary>
/// Đăng ký tầng Business (ADR-0019): tầng Data (<c>AddChatRepository</c>), các <c>I*Service</c>, helper, validator, Options
/// và tích hợp ngoài (file, push, presence, pfr-api, Hangfire).
/// </summary>
public static class ChatServiceCollectionExtensions
{
    public static IServiceCollection AddChatService(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddChatRepository(configuration);

        AddBusiness(services, configuration);

        services.AddMemoryCache();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IPresenceTracker, InMemoryPresenceTracker>();

        AddStorage(services, configuration, environment);
        AddPush(services, configuration);
        AddPhongTot(services, configuration);
        AddJobs(services, configuration);
        return services;
    }

    private static void AddBusiness(IServiceCollection services, IConfiguration configuration)
    {
        // Mỗi nghiệp vụ một I<X>Service (kiểu pfr-api). Endpoint / Hub / job inject interface.
        services.AddScoped<IParticipantService, ParticipantService>();
        services.AddScoped<IConversationService, ConversationService>();
        services.AddScoped<IMessageService, MessageService>();
        services.AddScoped<IFileService, FileService>();
        services.AddScoped<IModerationService, ModerationService>();
        services.AddScoped<IDeviceService, DeviceService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IAdminService, AdminService>();
        services.AddScoped<ISupportStaffService, SupportStaffService>();
        services.AddScoped<ITemplateService, TemplateService>();
        services.AddScoped<IMyTemplateService, MyTemplateService>();
        services.AddScoped<IBroadcastService, BroadcastService>();
        services.AddScoped<Admin.Reports.IReportService, Admin.Reports.ReportService>();

        // Helper dùng chung giữa các service.
        services.AddScoped<ConversationOpener>();
        services.AddScoped<ParticipantResolver>();
        services.AddScoped<PayloadNormalizer>();
        services.AddScoped<PushDispatcher>();
        services.AddScoped<AdminAuditWriter>();
        services.AddScoped<MonitorReadAuditor>();
        services.AddSingleton<MonitorReadThrottle>();
        services.AddSingleton<AutoModerator>();

        services.AddValidatorsFromAssembly(typeof(ChatServiceCollectionExtensions).Assembly, ServiceLifetime.Singleton, includeInternalTypes: false);

        services.Configure<ModerationOptions>(configuration.GetSection(ModerationOptions.SectionName));
        services.Configure<FileOptions>(configuration.GetSection(FileOptions.SectionName));
    }

    private static void AddStorage(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddOptions<StorageOptions>()
            .Bind(configuration.GetSection(StorageOptions.SectionName))
            .PostConfigure(o =>
            {
                // Đường dẫn tương đối tính từ ContentRoot (vẫn nằm ngoài wwwroot).
                if (!Path.IsPathRooted(o.RootPath))
                {
                    o.RootPath = Path.GetFullPath(Path.Combine(environment.ContentRootPath, o.RootPath));
                }

                o.TusTempPath = string.IsNullOrWhiteSpace(o.TusTempPath)
                    ? Path.Combine(Path.GetDirectoryName(o.RootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) ?? o.RootPath, "tus-temp")
                    : Path.GetFullPath(Path.Combine(environment.ContentRootPath, o.TusTempPath));
            });
        services.AddOptions<FileSigningOptions>()
            .Bind(configuration.GetSection(FileOptions.SectionName))
            .Validate(o => System.Text.Encoding.UTF8.GetByteCount(o.UrlSigningKey ?? string.Empty) >= HmacFileUrlSigner.MinKeyBytes, "Files:UrlSigningKey phải ≥ 32 byte.")
            .ValidateOnStart();
        services.AddOptions<StorageOptions>()
            .Validate(o => string.IsNullOrEmpty(o.PathKey) || o.PathKey.Length >= 16, "Storage:PathKey phải ≥ 16 ký tự (hoặc để trống).")
            .ValidateOnStart();
        services.AddSingleton<StoragePathCipher>();
        services.AddSingleton<LocalDiskStorage>();
        services.AddSingleton<IFileStorage>(sp => sp.GetRequiredService<LocalDiskStorage>());
        services.AddSingleton<IFileUrlSigner, HmacFileUrlSigner>();
    }

    private static void AddPush(IServiceCollection services, IConfiguration configuration)
    {
        AddPfrPush(services, configuration);
        var firebase = configuration.GetSection(FirebaseOptions.SectionName).Get<FirebaseOptions>() ?? new FirebaseOptions();
        if (!firebase.IsConfigured)
        {
            services.AddSingleton<IPushSender, NoopPushSender>();
            return;
        }

        services.AddSingleton(_ => FirebaseApp.DefaultInstance ?? FirebaseApp.Create(new AppOptions
        {
            Credential = string.IsNullOrWhiteSpace(firebase.CredentialsJson)
                ? GoogleCredential.FromFile(firebase.CredentialsPath!)
                : GoogleCredential.FromJson(firebase.CredentialsJson),
            ProjectId = firebase.ProjectId,
        }));
        services.AddSingleton<IPushSender, FcmPushSender>();
    }

    /// <summary>
    /// <c>PhongTot:UsePfrPush</c> = true → PushDispatcher nhờ pfr-api gửi push (pfr giữ token FCM theo app).
    /// Bắt buộc https (trừ localhost) và InternalKey ≥ 32 ký tự hoặc ServiceToken vì khóa đi trong header. Không retry tự động
    /// (POST gửi lại có thể làm người nhận nhận trùng) — job Hangfire thử lại khi không lô nào thành công.
    /// </summary>
    private static void AddPfrPush(IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(PhongTotOptions.SectionName).Get<PhongTotOptions>() ?? new PhongTotOptions();
        if (!options.UsePfrPush)
        {
            return;
        }

        if (!Uri.TryCreate(options.ApiBaseUrl, UriKind.Absolute, out var baseUri))
        {
            throw new InvalidOperationException("PhongTot:UsePfrPush = true nhưng thiếu PhongTot:ApiBaseUrl.");
        }

        if (!string.Equals(baseUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) && !baseUri.IsLoopback)
        {
            throw new InvalidOperationException("PhongTot:ApiBaseUrl phải là https khi bật UsePfrPush (khóa nội bộ đi trong header).");
        }

        var hasKey = !string.IsNullOrWhiteSpace(options.InternalKey);
        if (hasKey ? options.InternalKey.Trim().Length < 32 : string.IsNullOrWhiteSpace(options.ServiceToken))
        {
            throw new InvalidOperationException("PhongTot:UsePfrPush = true cần PhongTot:InternalKey ≥ 32 ký tự hoặc PhongTot:ServiceToken (đặt bằng biến môi trường).");
        }

        services.AddHttpClient<IUserPushSender, PfrPushSender>(http =>
        {
            http.BaseAddress = baseUri;
            http.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 2, 30));
        });
    }

    private static void AddPhongTot(IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(PhongTotOptions.SectionName);
        services.Configure<PhongTotOptions>(section);
        var options = section.Get<PhongTotOptions>() ?? new PhongTotOptions();
        AddPfrLogin(services, options);

        if (options.UseFake)
        {
            services.AddScoped<IUserDirectory, FakeUserDirectory>();
            services.AddSingleton<IAppointmentGateway, FakeAppointmentGateway>();
            services.AddSingleton<IDepositGateway, FakeDepositGateway>();
            if (options.UseRealRoomCatalog)
            {
                // Dev lai: người dùng giả + phòng thật từ pfr-api.
                AddPfrApiClient(services, options);
                services.AddScoped<IRoomCatalog, PfrRoomCatalog>();
            }
            else
            {
                services.AddSingleton<IRoomCatalog, FakeRoomCatalog>();
            }

            return;
        }

        AddPfrApiClient(services, options);
        services.AddScoped<IUserDirectory, PfrUserDirectory>();
        services.AddScoped<IRoomCatalog, PfrRoomCatalog>();
        services.AddSingleton<IAppointmentGateway, PfrAppointmentGateway>();
        services.AddSingleton<IDepositGateway, PfrDepositGateway>();
    }

    /// <summary>
    /// Đăng nhập web qua pfr-api <c>/User/Login</c>: <c>PhongTot:LoginBaseUrl</c>, không có thì <c>ApiBaseUrl</c> (khi không dùng dữ liệu giả).
    /// Client riêng: không gửi ServiceToken, KHÔNG retry (mỗi lần bấm "Đăng nhập" chỉ gọi pfr-api một lần). Không có URL → Api tự chọn
    /// (dev: tài khoản seed; khác: báo chưa cấu hình).
    /// </summary>
    private static void AddPfrLogin(IServiceCollection services, PhongTotOptions options)
    {
        string? raw = options.LoginBaseUrl;
        if (string.IsNullOrWhiteSpace(raw) && !options.UseFake)
        {
            raw = options.ApiBaseUrl;
        }

        if (!Uri.TryCreate(raw, UriKind.Absolute, out var baseUri))
        {
            return;
        }

        if (!string.Equals(baseUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) && !baseUri.IsLoopback)
        {
            throw new InvalidOperationException("PhongTot:LoginBaseUrl phải là https (mật khẩu đi qua kết nối này).");
        }

        services.AddHttpClient<IPhongTotLogin, PfrLoginClient>(http =>
        {
            http.BaseAddress = baseUri; // gốc domain pfr-api, vd. https://pfr.phongtot.com
            http.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 2, 60));
        });
    }

    private static void AddPfrApiClient(IServiceCollection services, PhongTotOptions options)
    {
        if (!Uri.TryCreate(options.ApiBaseUrl, UriKind.Absolute, out var baseUri))
        {
            throw new InvalidOperationException("Thiếu PhongTot:ApiBaseUrl (hoặc đặt PhongTot:UseFake=true khi dev).");
        }

        // Không có ServiceToken → chuyển tiếp token pfr-api của người đang chat (PfrCallerTokenForwarder).
        services.AddHttpContextAccessor();
        services.AddTransient<PfrCallerTokenForwarder>();
        services.AddHttpClient<PfrApiClient>((sp, http) =>
            {
                var o = sp.GetRequiredService<IOptions<PhongTotOptions>>().Value;
                http.BaseAddress = baseUri;
                if (!string.IsNullOrWhiteSpace(o.ServiceToken))
                {
                    http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", o.ServiceToken);
                }
            })
            .AddHttpMessageHandler<PfrCallerTokenForwarder>()
            .AddStandardResilienceHandler(r =>
            {
                var seconds = Math.Clamp(options.TimeoutSeconds, 2, 60);
                r.AttemptTimeout.Timeout = TimeSpan.FromSeconds(seconds);
                r.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(seconds * 3);
                r.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(Math.Max(30, seconds * 2 * 2));
                r.Retry.MaxRetryAttempts = 2;
            });
    }

    private static void AddJobs(IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(HangfireOptions.SectionName);
        services.Configure<HangfireOptions>(section);
        var options = section.Get<HangfireOptions>() ?? new HangfireOptions();
        services.AddScoped<ChatJobs>();

        if (!options.Enabled)
        {
            services.AddSingleton<IBackgroundJobs, InProcessBackgroundJobs>();
            return;
        }

        var connectionString = configuration.GetConnectionString(RepositoryServiceCollectionExtensions.ConnectionStringName);
        services.AddHangfire(h => h
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseSqlServerStorage(connectionString, new SqlServerStorageOptions
            {
                SchemaName = options.SchemaName,
                PrepareSchemaIfNecessary = true,
                QueuePollInterval = TimeSpan.FromSeconds(5),
            }));
        services.AddHangfireServer(s => s.WorkerCount = Math.Clamp(options.WorkerCount, 1, 20));
        services.AddSingleton<IBackgroundJobs, HangfireBackgroundJobs>();
    }

    /// <summary>Development: migrate + seed DB qua tầng Data (Api không chạm DbContext).</summary>
    public static Task EnsureChatDatabaseAsync(this IServiceProvider services, bool seedDevData, CancellationToken ct) =>
        Hdy.Domain.Seed.DevSeeder.InitializeChatDatabaseAsync(services, seedDevData, ct);

    /// <summary>Đăng ký job định kỳ (gọi sau khi app build). Không làm gì khi Hangfire tắt.</summary>
    public static void UseChatRecurringJobs(this IServiceProvider services)
    {
        var options = services.GetRequiredService<IOptions<HangfireOptions>>().Value;
        if (!options.Enabled)
        {
            return;
        }

        services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<ChatJobs>(
            ChatJobs.CleanupJobId,
            j => j.CleanupOrphanFilesAsync(CancellationToken.None),
            options.CleanupCron);
    }
}
