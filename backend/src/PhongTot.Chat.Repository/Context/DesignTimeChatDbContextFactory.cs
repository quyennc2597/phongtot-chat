using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PhongTot.Chat.Repository.Context;

/// <summary>
/// Dùng cho <c>dotnet ef migrations ...</c> (không cần khởi động Api).
/// Chuỗi kết nối lấy từ biến môi trường <c>ConnectionStrings__ChatDb</c>, mặc định LocalDB dev.
/// </summary>
public sealed class DesignTimeChatDbContextFactory : IDesignTimeDbContextFactory<ChatDbContext>
{
    private const string FallbackConnectionString =
        "Server=(localdb)\\MSSQLLocalDB;Database=PhongTotChat;Trusted_Connection=True;TrustServerCertificate=True";

    public ChatDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__ChatDb");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = FallbackConnectionString;
        }

        var options = new DbContextOptionsBuilder<ChatDbContext>()
            .UseSqlServer(connectionString, RepositoryServiceCollectionExtensions.ConfigureSqlServer)
            .Options;
        return new ChatDbContext(options);
    }
}
