using Hdy.Common.Enums;
using Hdy.Repository.Repositories;
using Hdy.Service;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;

namespace Chat.IntegrationTests.Infrastructure;

/// <summary>
/// API thật (WebApplicationFactory) + SQL Server thật (<see cref="TestDatabase"/>) + thư mục storage tạm.
/// Dùng chung cho cả assembly (collection "api"); mỗi test tự tạo người dùng ngẫu nhiên nên không giẫm dữ liệu nhau.
/// </summary>
public sealed class ChatApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static readonly string FileSigningKey = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));

    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "phongtot-chat-it", Guid.NewGuid().ToString("N"));
    private Dictionary<string, string?> _settings = new(StringComparer.Ordinal);
    private TestDatabase? _database;

    public TestDatabase Database => _database ?? throw new InvalidOperationException("Chưa khởi tạo database.");

    public string StorageRoot => Path.Combine(_tempRoot, "files");

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync();
        Directory.CreateDirectory(StorageRoot);
        _settings = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["ConnectionStrings:ChatDb"] = _database.ConnectionString,
            ["Jwt:Algorithm"] = "HS256",
            ["Jwt:Issuer"] = TestTokens.Issuer,
            ["Jwt:Audience"] = TestTokens.Issuer,
            ["Jwt:SigningKey"] = TestTokens.SigningKey,
            ["Files:UrlSigningKey"] = FileSigningKey,
            ["PhongTot:UseFake"] = "true",
            // User-secrets của máy dev có thể bật phòng thật (pfr-api) → test phải luôn dùng dữ liệu giả.
            ["PhongTot:UseRealRoomCatalog"] = "false",
            ["Hangfire:Enabled"] = "false",
            ["Hangfire:DashboardEnabled"] = "false",
            ["Database:MigrateOnStartup"] = "false",
            ["Database:SeedDevData"] = "false",
            ["Storage:RootPath"] = StorageRoot,
            ["Storage:TusTempPath"] = Path.Combine(_tempRoot, "tus-temp"),
            ["Storage:UseXAccelRedirect"] = "false",
            ["Metrics:Enabled"] = "false",
            ["Swagger:Enabled"] = "false",
            ["Serilog:MinimumLevel:Default"] = "Warning",
            ["Serilog:FilePath"] = Path.Combine(_tempRoot, "logs", "chat-.log"),
        };

        // Program.cs đọc cấu hình TRƯỚC builder.Build() (AddChatPersistence, health check) → đặt cả biến môi trường
        // (nguồn có độ ưu tiên cao hơn appsettings.*.json) để chắc chắn ghi đè chuỗi kết nối Development.
        foreach (var (key, value) in _settings)
        {
            Environment.SetEnvironmentVariable(key.Replace(":", "__", StringComparison.Ordinal), value);
        }

        // Khởi động host rồi migrate DB tạm (lỗi SQL nổi lên thay vì bị Program nuốt).
        _ = Server;
        await Services.EnsureChatDatabaseAsync(seedDevData: false, CancellationToken.None);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        foreach (var key in _settings.Keys)
        {
            Environment.SetEnvironmentVariable(key.Replace(":", "__", StringComparison.Ordinal), null);
        }

        if (_database is not null)
        {
            await _database.DisposeAsync();
        }

        try
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
        catch (IOException)
        {
            // Log Serilog có thể còn giữ file; thư mục nằm trong %TEMP%.
        }
        catch (UnauthorizedAccessException)
        {
            // Như trên.
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        foreach (var (key, value) in _settings)
        {
            builder.UseSetting(key, value);
        }
    }

    /// <summary>Chạy thao tác trên repository trong scope mới (không dùng lại entity đã theo dõi).</summary>
    public async Task<T> WithScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    public async Task<T> WithServiceAsync<TService, T>(Func<TService, Task<T>> action)
        where TService : notnull
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public Task<long> ParticipantIdAsync(string userId, AppType app) =>
        WithServiceAsync<IParticipantRepository, long>(async repo => (await repo.FindByUserAsync(userId, app, CancellationToken.None))?.Id
            ?? throw new InvalidOperationException($"Chưa có participant {userId}/{app}."));

    /// <summary>SELECT COUNT/scalar có tham số trực tiếp trên DB tạm (kiểm tra dữ liệu sau test).</summary>
    public async Task<long> ScalarAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new SqlConnection(Database.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        var result = await command.ExecuteScalarAsync();
        return result is null or DBNull ? 0 : Convert.ToInt64(result, System.Globalization.CultureInfo.InvariantCulture);
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ChatApiFactory>
{
    public const string Name = "api";
}
