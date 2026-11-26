using Microsoft.Data.SqlClient;

namespace PhongTot.Chat.Repository.Context;

/// <summary>Tạo <see cref="SqlConnection"/> đã mở cho phía đọc (Dapper). Connection pool do SqlClient quản lý.</summary>
public sealed class SqlConnectionFactory(string connectionString)
{
    public string ConnectionString { get; } = connectionString;

    public async Task<SqlConnection> OpenAsync(CancellationToken ct)
    {
        var connection = new SqlConnection(ConnectionString);
        try
        {
            await connection.OpenAsync(ct);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
