using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PhongTot.Chat.Repository.Auditing;
using PhongTot.Chat.Repository.Context;
using PhongTot.Chat.Repository.Repositories;

namespace PhongTot.Chat.Repository;

/// <summary>Đăng ký tầng Data: DbContext, kết nối Dapper, UnitOfWork và các *RepositoryImpl.</summary>
public static class RepositoryServiceCollectionExtensions
{
    /// <summary>Tên connection string trong cấu hình (<c>ConnectionStrings:ChatDb</c>).</summary>
    public const string ConnectionStringName = "ChatDb";

    public static IServiceCollection AddChatRepository(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException($"Thiếu cấu hình ConnectionStrings:{ConnectionStringName}.");
        }

        services.AddScoped<AuditUser>();
        services.AddDbContext<ChatDbContext>(options => options.UseSqlServer(connectionString, ConfigureSqlServer));
        services.AddSingleton(new SqlConnectionFactory(connectionString));

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IParticipantRepository, ParticipantRepositoryImpl>();
        services.AddScoped<IConversationRepository, ConversationRepositoryImpl>();
        services.AddScoped<IMessageRepository, MessageRepositoryImpl>();
        services.AddScoped<IAttachmentRepository, AttachmentRepositoryImpl>();
        services.AddScoped<IModerationRepository, ModerationRepositoryImpl>();
        services.AddScoped<IDeviceRepository, DeviceRepositoryImpl>();
        services.AddScoped<IAdminRepository, AdminRepositoryImpl>();
        services.AddScoped<IReportRepository, ReportRepositoryImpl>();
        return services;
    }

    /// <summary>Cấu hình SQL Server dùng chung cho runtime và design-time.</summary>
    internal static void ConfigureSqlServer(SqlServerDbContextOptionsBuilder sql)
    {
        sql.MigrationsAssembly(typeof(ChatDbContext).Assembly.GetName().Name);
        sql.MigrationsHistoryTable("__EFMigrationsHistory", ChatDbContext.Schema);
        sql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorNumbersToAdd: null);
        sql.CommandTimeout(30);
    }
}
