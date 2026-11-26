using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PhongTot.Chat.Repository.Context.Configurations;
using PhongTot.Chat.Repository.Entities;
using PhongTot.Chat.Repository.Exceptions;

namespace PhongTot.Chat.Repository.Context;

/// <summary>
/// EF Core DbContext (schema <c>chat</c>). CHỈ được dùng bên trong tầng Repository:
/// các <c>*RepositoryImpl</c> và <see cref="Repositories.UnitOfWork"/>. Tầng Service không thấy class này.
/// </summary>
public sealed class ChatDbContext(DbContextOptions<ChatDbContext> options) : DbContext(options)
{
    public const string Schema = "chat";

    /// <summary>Collation của database (mục 6 PROMPT): tiếng Việt, không phân biệt hoa thường, UTF-8, hỗ trợ ký tự bổ sung.</summary>
    public const string DatabaseCollation = "Vietnamese_100_CI_AS_SC_UTF8";

    // SQL Server: 2601 = trùng unique index, 2627 = trùng unique/PK constraint.
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    public DbSet<ChatParticipant> Participants => Set<ChatParticipant>();

    public DbSet<Conversation> Conversations => Set<Conversation>();

    public DbSet<ConversationMember> ConversationMembers => Set<ConversationMember>();

    public DbSet<Message> Messages => Set<Message>();

    public DbSet<Attachment> Attachments => Set<Attachment>();

    public DbSet<UserBlock> UserBlocks => Set<UserBlock>();

    public DbSet<MessageReport> MessageReports => Set<MessageReport>();

    public DbSet<DeviceToken> DeviceTokens => Set<DeviceToken>();

    public DbSet<MessageTemplate> MessageTemplates => Set<MessageTemplate>();

    public DbSet<Broadcast> Broadcasts => Set<Broadcast>();

    public DbSet<AdminAuditLog> AdminAuditLogs => Set<AdminAuditLog>();

    /// <summary>Mọi đường lưu (kể cả DevSeeder) đều đổi lỗi trùng unique index thành <see cref="UniqueConstraintViolationException"/>.</summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            throw new UniqueConstraintViolationException("Vi phạm ràng buộc duy nhất khi lưu dữ liệu chat.", ex);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.UseCollation(DatabaseCollation);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ChatDbContext).Assembly, t => string.Equals(t.Namespace, typeof(ParticipantConfiguration).Namespace, StringComparison.Ordinal));
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // DATETIME2(3) UTC cho mọi DateTime; đọc ra luôn Kind=Utc.
        configurationBuilder.Properties<DateTime>().HavePrecision(3).HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HavePrecision(3).HaveConversion<NullableUtcDateTimeConverter>();

        // Mặc định NVARCHAR (Unicode) cho chuỗi.
        configurationBuilder.Properties<string>().AreUnicode();
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation };
}
