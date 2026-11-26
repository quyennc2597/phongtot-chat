using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace PhongTot.Chat.IntegrationTests.Infrastructure;

/// <summary>
/// Database SQL Server tạm cho integration test, tên ngẫu nhiên, xoá khi xong. Thứ tự chọn máy chủ:
/// 1. Biến môi trường <c>CHAT_TEST_SQL</c> (connection string tới một SQL Server có quyền CREATE DATABASE);
/// 2. SQL Server Express cục bộ <c>.\SQLEXPRESS</c> (Windows Authentication) nếu kết nối được;
/// 3. Testcontainers MsSql (cần Docker — nhánh CI dùng).
/// </summary>
public sealed class TestDatabase : IAsyncDisposable
{
    public const string EnvironmentVariable = "CHAT_TEST_SQL";
    /// <summary>Ảnh SQL Server cho Testcontainers (CI) — cùng ảnh với service container trong .github/workflows/ci.yml.</summary>
    public const string MsSqlImage = "mcr.microsoft.com/mssql/server:2022-latest";

    private const string LocalExpress = @"Server=.\SQLEXPRESS;Integrated Security=True;TrustServerCertificate=True;Encrypt=False;Connect Timeout=5";

    private readonly MsSqlContainer? _container;
    private readonly string _serverConnectionString;

    private TestDatabase(string serverConnectionString, string source, MsSqlContainer? container)
    {
        _serverConnectionString = serverConnectionString;
        _container = container;
        Source = source;
        Name = $"PhongTotChat_IT_{Guid.NewGuid():N}";
        ConnectionString = new SqlConnectionStringBuilder(serverConnectionString)
        {
            InitialCatalog = Name,
            MultipleActiveResultSets = false,
            ConnectTimeout = 30,
        }.ConnectionString;
    }

    public string Name { get; }

    /// <summary>Connection string tới database tạm (EF migration tạo database ở lần chạy đầu).</summary>
    public string ConnectionString { get; }

    /// <summary>Nguồn máy chủ đang dùng (để ghi vào log test).</summary>
    public string Source { get; }

    public static async Task<TestDatabase> CreateAsync()
    {
        var fromEnv = Environment.GetEnvironmentVariable(EnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(fromEnv))
        {
            return new TestDatabase(fromEnv, EnvironmentVariable, null);
        }

        if (OperatingSystem.IsWindows() && await CanConnectAsync(LocalExpress))
        {
            return new TestDatabase(LocalExpress, @".\SQLEXPRESS", null);
        }

        var container = new MsSqlBuilder(MsSqlImage).Build();
        await container.StartAsync();
        return new TestDatabase(container.GetConnectionString(), "Testcontainers MsSql", container);
    }

    public async ValueTask DisposeAsync()
    {
        SqlConnection.ClearAllPools();
        try
        {
            var master = new SqlConnectionStringBuilder(_serverConnectionString) { InitialCatalog = "master" }.ConnectionString;
            await using var connection = new SqlConnection(master);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                IF DB_ID(@name) IS NOT NULL
                BEGIN
                    DECLARE @sql nvarchar(max) =
                        N'ALTER DATABASE ' + QUOTENAME(@name) + N' SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE ' + QUOTENAME(@name) + N';';
                    EXEC (@sql);
                END
                """;
            command.Parameters.AddWithValue("@name", Name);
            await command.ExecuteNonQueryAsync();
        }
        finally
        {
            if (_container is not null)
            {
                await _container.DisposeAsync();
            }
        }
    }

    private static async Task<bool> CanConnectAsync(string connectionString)
    {
        try
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();
            return true;
        }
        catch (SqlException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
