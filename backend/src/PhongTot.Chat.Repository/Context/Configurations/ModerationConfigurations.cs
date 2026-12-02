using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PhongTot.Chat.Repository.Entities;
using PhongTot.Chat.Repository.Enums;

namespace PhongTot.Chat.Repository.Context.Configurations;

internal sealed class UserBlockConfiguration : IEntityTypeConfiguration<UserBlock>
{
    public void Configure(EntityTypeBuilder<UserBlock> builder)
    {
        builder.ToTable("UserBlocks", t => t.HasCheckConstraint("CK_UserBlocks_NotSelf", "[BlockerParticipantId] <> [BlockedParticipantId]"));
        builder.HasKey(b => new { b.BlockerParticipantId, b.BlockedParticipantId }).HasName("PK_UserBlocks");
        builder.Property(b => b.CreatedDate).IsRequired();

        builder.HasOne<ChatParticipant>()
            .WithMany()
            .HasForeignKey(b => b.BlockerParticipantId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_UserBlocks_Blocker");

        builder.HasOne<ChatParticipant>()
            .WithMany()
            .HasForeignKey(b => b.BlockedParticipantId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_UserBlocks_Blocked");

        // Chiều ngược (ai đã chặn tôi) cho IsBlockedEitherWayAsync.
        builder.HasIndex(b => new { b.BlockedParticipantId, b.BlockerParticipantId }).HasDatabaseName("IX_UserBlocks_Blocked");
    }
}

internal sealed class MessageReportConfiguration : IEntityTypeConfiguration<MessageReport>
{
    public void Configure(EntityTypeBuilder<MessageReport> builder)
    {
        builder.ToTable("MessageReports");
        builder.HasKey(r => r.Id).HasName("PK_MessageReports");
        builder.Property(r => r.Id).UseIdentityColumn();
        builder.Property(r => r.Reason).HasColumnType("tinyint").IsRequired();
        builder.Property(r => r.Note).HasMaxLength(500);
        builder.Property(r => r.StatusId).HasColumnType("tinyint").HasDefaultValue(ReportStatus.Open).HasSentinel((ReportStatus)0);
        builder.Property(r => r.CreatedDate).IsRequired();

        builder.HasOne<Message>()
            .WithMany()
            .HasForeignKey(r => r.MessageId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_MessageReports_Messages");

        builder.HasOne<ChatParticipant>()
            .WithMany()
            .HasForeignKey(r => r.ReporterParticipantId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_MessageReports_Reporter");

        builder.HasOne<ChatParticipant>()
            .WithMany()
            .HasForeignKey(r => r.HandledByParticipantId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_MessageReports_HandledBy");

        // Một người chỉ báo cáo một tin một lần.
        builder.HasIndex(r => new { r.MessageId, r.ReporterParticipantId }).IsUnique().HasDatabaseName("UX_MessageReports_Message_Reporter");
        builder.HasIndex(r => r.ReporterParticipantId).HasDatabaseName("IX_MessageReports_Reporter");
        builder.HasIndex(r => r.HandledByParticipantId).HasFilter("[HandledByParticipantId] IS NOT NULL").HasDatabaseName("IX_MessageReports_HandledBy");

        // Hàng đợi báo cáo đang mở cho admin.
        builder.HasIndex(r => new { r.StatusId, r.CreatedDate }).HasFilter("[StatusId] = 1").HasDatabaseName("IX_MessageReports_Open");
    }
}

internal sealed class DeviceTokenConfiguration : IEntityTypeConfiguration<DeviceToken>
{
    public void Configure(EntityTypeBuilder<DeviceToken> builder)
    {
        builder.ToTable("DeviceTokens");
        builder.HasKey(d => d.Id).HasName("PK_DeviceTokens");
        builder.Property(d => d.Id).UseIdentityColumn();
        builder.Property(d => d.Platform).HasColumnType("tinyint").IsRequired();
        builder.Property(d => d.Token).HasMaxLength(400).IsRequired();
        builder.Property(d => d.AppVersion).HasMaxLength(50);
        builder.Property(d => d.LastSeenAt).IsRequired();

        builder.HasOne<ChatParticipant>()
            .WithMany()
            .HasForeignKey(d => d.ParticipantId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_DeviceTokens_Participants");

        // Lọc IsDeleted = 0: token đã gỡ (xoá mềm) không chặn đăng ký lại cùng token.
        builder.HasIndex(d => d.Token).IsUnique().HasFilter("[IsDeleted] = 0").HasDatabaseName("UX_DeviceTokens_Token");
        builder.HasIndex(d => d.ParticipantId).IncludeProperties(d => d.Token).HasDatabaseName("IX_DeviceTokens_Participant");
    }
}

internal sealed class MessageTemplateConfiguration : IEntityTypeConfiguration<MessageTemplate>
{
    public void Configure(EntityTypeBuilder<MessageTemplate> builder)
    {
        builder.ToTable("MessageTemplates");
        builder.HasKey(t => t.Id).HasName("PK_MessageTemplates");
        builder.Property(t => t.Id).UseIdentityColumn();
        builder.Property(t => t.Title).HasMaxLength(100).IsRequired();
        builder.Property(t => t.Body).HasMaxLength(2000).IsRequired();
        builder.Property(t => t.TargetAppTypeId).HasColumnType("tinyint");
        builder.Property(t => t.IsActive).IsRequired();
        builder.Property(t => t.SortOrder).HasDefaultValue(0);
        // Default DB chỉ để điền dòng cũ khi migrate; EF luôn ghi giá trị TypeId của entity.
        builder.Property(t => t.TypeId).HasColumnType("tinyint").HasDefaultValue(TemplateKind.AdminReply).ValueGeneratedNever().IsRequired();
        builder.Property(t => t.OwnerParticipantId);
        builder.HasIndex(t => new { t.TypeId, t.OwnerParticipantId }).HasDatabaseName("IX_MessageTemplates_Kind_Owner");
    }
}

internal sealed class BroadcastConfiguration : IEntityTypeConfiguration<Broadcast>
{
    public void Configure(EntityTypeBuilder<Broadcast> builder)
    {
        builder.ToTable("Broadcasts");
        builder.HasKey(b => b.Id).HasName("PK_Broadcasts");
        builder.Property(b => b.Id).UseIdentityColumn();
        builder.Property(b => b.Title).HasMaxLength(200).IsRequired();
        builder.Property(b => b.Body).HasMaxLength(2000).IsRequired();
        builder.Property(b => b.TargetAppTypeIds).HasMaxLength(50).IsRequired();
        builder.Property(b => b.ScheduledAt).IsRequired();
        builder.Property(b => b.StatusId).HasColumnType("tinyint").HasDefaultValue(BroadcastStatus.Scheduled).HasSentinel((BroadcastStatus)0);
        builder.Property(b => b.SentCount).HasDefaultValue(0);

        builder.HasOne<ChatParticipant>()
            .WithMany()
            .HasForeignKey(b => b.CreatedByAdmin)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Broadcasts_CreatedByAdmin");

        builder.HasIndex(b => b.CreatedByAdmin).HasDatabaseName("IX_Broadcasts_CreatedByAdmin");
        builder.HasIndex(b => new { b.StatusId, b.ScheduledAt }).HasDatabaseName("IX_Broadcasts_Status_ScheduledAt");
    }
}

internal sealed class AdminAuditLogConfiguration : IEntityTypeConfiguration<AdminAuditLog>
{
    public void Configure(EntityTypeBuilder<AdminAuditLog> builder)
    {
        builder.ToTable("AdminAuditLogs", t => t.HasCheckConstraint("CK_AdminAuditLogs_Data_IsJson", "[Data] IS NULL OR ISJSON([Data]) = 1"));
        builder.HasKey(a => a.Id).HasName("PK_AdminAuditLogs");
        builder.Property(a => a.Id).UseIdentityColumn();
        builder.Property(a => a.Action).HasMaxLength(50).IsRequired();
        builder.Property(a => a.TargetType).HasMaxLength(50).IsRequired();
        builder.Property(a => a.TargetId).HasMaxLength(64).IsRequired();
        builder.Property(a => a.Data).HasColumnType("nvarchar(max)");
        builder.Property(a => a.CreatedDate).IsRequired();

        builder.HasOne<ChatParticipant>()
            .WithMany()
            .HasForeignKey(a => a.AdminParticipantId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_AdminAuditLogs_Admin");

        builder.HasIndex(a => new { a.AdminParticipantId, a.CreatedDate }).HasDatabaseName("IX_AdminAuditLogs_Admin");
        builder.HasIndex(a => new { a.TargetType, a.TargetId, a.CreatedDate }).HasDatabaseName("IX_AdminAuditLogs_Target");
    }
}
