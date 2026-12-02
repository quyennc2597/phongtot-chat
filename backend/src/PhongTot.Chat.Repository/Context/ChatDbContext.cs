using System.Linq.Expressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PhongTot.Chat.Repository.Auditing;
using PhongTot.Chat.Repository.Context.Configurations;
using PhongTot.Chat.Repository.Entities;
using PhongTot.Chat.Repository.Exceptions;

namespace PhongTot.Chat.Repository.Context;

/// <summary>
/// EF Core DbContext (schema <c>dbo</c>). CHỈ được dùng bên trong tầng Repository:
/// các <c>*RepositoryImpl</c> và <see cref="Repositories.UnitOfWork"/>. Tầng Service không thấy class này.
/// Mọi bảng kế thừa <see cref="AuditableEntity"/>: tự điền CreatedBy/CreatedDate/UpdatedBy/UpdatedDate, xoá = IsDeleted = 1.
/// </summary>
public sealed class ChatDbContext(DbContextOptions<ChatDbContext> options, AuditUser? auditUser = null) : DbContext(options)
{
    public const string Schema = "dbo";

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
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyAudit();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ApplyAudit();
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
        ConfigureAuditColumns(modelBuilder);
    }

    /// <summary>Cột kiểm toán chung cho mọi bảng + ẩn dòng đã xoá mềm (trừ Messages: tin thu hồi vẫn hiện "đã thu hồi").</summary>
    private static void ConfigureAuditColumns(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes().Where(t => typeof(AuditableEntity).IsAssignableFrom(t.ClrType)).ToList())
        {
            var entity = modelBuilder.Entity(entityType.ClrType);
            entity.Property(nameof(AuditableEntity.CreatedBy)).HasColumnType($"varchar({AuditableEntity.UserMaxLength})").IsUnicode(false).HasDefaultValue(AuditableEntity.SystemUser).IsRequired();
            // DATETIME không có precision: bỏ precision 3 của convention (nếu không EF sinh "datetime(3)" không hợp lệ).
            entity.Property(nameof(AuditableEntity.CreatedDate)).HasColumnType("datetime").HasDefaultValueSql("getdate()").IsRequired().Metadata.SetPrecision(null);
            entity.Property(nameof(AuditableEntity.UpdatedBy)).HasColumnType($"varchar({AuditableEntity.UserMaxLength})").IsUnicode(false).HasDefaultValue(AuditableEntity.SystemUser).IsRequired();
            entity.Property(nameof(AuditableEntity.UpdatedDate)).HasColumnType("datetime").HasDefaultValueSql("getdate()").IsRequired().Metadata.SetPrecision(null);
            entity.Property(nameof(AuditableEntity.IsDeleted)).HasDefaultValue(false).IsRequired();

            if (entityType.ClrType != typeof(Message))
            {
                var e = Expression.Parameter(entityType.ClrType, "e");
                var filter = Expression.Lambda(Expression.Not(Expression.Property(e, nameof(AuditableEntity.IsDeleted))), e);
                entity.HasQueryFilter(filter);
            }
        }
    }

    /// <summary>Điền người / thời điểm tạo-sửa; đổi xoá cứng (<c>Remove</c>) thành xoá mềm IsDeleted = 1.</summary>
    private void ApplyAudit()
    {
        var user = auditUser?.UserName ?? AuditableEntity.SystemUser;
        var now = DateTime.UtcNow;
        now = new DateTime(now.Ticks - (now.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);
        foreach (var entry in ChangeTracker.Entries<AuditableEntity>().ToList())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.StampCreated(user, now);
                    break;
                case EntityState.Modified:
                    entry.Entity.StampUpdated(user, now);
                    break;
                case EntityState.Deleted:
                    entry.State = EntityState.Modified;
                    entry.Entity.SoftDelete();
                    entry.Entity.StampUpdated(user, now);
                    break;
            }
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // DATETIME2(3) (cột kiểm toán: DATETIME) lưu giờ máy chủ; code dùng UTC, đọc ra luôn Kind=Utc (DbTime).
        configurationBuilder.Properties<DateTime>().HavePrecision(3).HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HavePrecision(3).HaveConversion<NullableUtcDateTimeConverter>();

        // Mặc định NVARCHAR (Unicode) cho chuỗi.
        configurationBuilder.Properties<string>().AreUnicode();
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation };
}
