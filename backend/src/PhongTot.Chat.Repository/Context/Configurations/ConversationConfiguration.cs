using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PhongTot.Chat.Repository.Entities;
using PhongTot.Chat.Repository.Enums;

namespace PhongTot.Chat.Repository.Context.Configurations;

internal sealed class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.ToTable("Conversations", t =>
        {
            t.HasCheckConstraint("CK_Conversations_Type", "[Type] IN (1, 2)");
            t.HasCheckConstraint("CK_Conversations_PairKey", "([Type] = 1 AND [PairKey] IS NOT NULL) OR ([Type] = 2 AND [PairKey] IS NULL)");
        });

        builder.HasKey(c => c.Id).HasName("PK_Conversations");

        // Ứng dụng sinh SequentialGuid (cần Id trước khi INSERT để dựng StorageKey / phát realtime),
        // DEFAULT NEWSEQUENTIALID() giữ cho INSERT tay/script cũng tăng dần.
        builder.Property(c => c.Id).ValueGeneratedNever().HasDefaultValueSql("NEWSEQUENTIALID()");

        builder.Property(c => c.Type).HasColumnType("tinyint").IsRequired();
        builder.Property(c => c.PairKey).HasMaxLength(120);
        builder.Property(c => c.ContextType).HasColumnType("tinyint").HasDefaultValue(ContextType.None).IsRequired();
        builder.Property(c => c.ContextId).HasMaxLength(64);
        builder.Property(c => c.ContextTitle).HasMaxLength(200);
        builder.Property(c => c.Status).HasColumnType("tinyint").HasDefaultValue(ConversationStatus.Open).HasSentinel((ConversationStatus)0);
        builder.Property(c => c.LastMessagePreview).HasMaxLength(200);
        builder.Property(c => c.IsFlagged).HasDefaultValue(false);
        builder.Property(c => c.CreatedAt).IsRequired();

        builder.HasOne<ChatParticipant>()
            .WithMany()
            .HasForeignKey(c => c.CreatedByParticipantId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Conversations_CreatedBy");

        builder.HasOne<ChatParticipant>()
            .WithMany()
            .HasForeignKey(c => c.AssignedAdminParticipantId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Conversations_AssignedAdmin");

        builder.HasMany(c => c.Members)
            .WithOne()
            .HasForeignKey(m => m.ConversationId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_ConversationMembers_Conversations");

        builder.Navigation(c => c.Members)
            .HasField("_members")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(c => c.PairKey)
            .IsUnique()
            .HasFilter("[PairKey] IS NOT NULL")
            .HasDatabaseName("UX_Conversations_PairKey");

        // Giám sát toàn hệ thống (admin): keyset ORDER BY LastMessageAt DESC, Id DESC.
        // Index cùng cột với IX_Conversations_AdminShared → phải đặt tên ở HasIndex (EF phân biệt index theo tên, không theo cột).
        builder.HasIndex(c => new { c.LastMessageAt, c.Id }, "IX_Conversations_LastMessageAt")
            .IsDescending(true, true);

        // Tab "Bị gắn cờ": chỉ vài phần trăm hội thoại → filtered index rất nhỏ.
        builder.HasIndex(c => new { c.IsFlagged, c.LastMessageAt, c.Id })
            .IsDescending(false, true, true)
            .HasFilter("[IsFlagged] = 1")
            .HasDatabaseName("IX_Conversations_Flagged");

        // Hộp thư hỗ trợ của admin: Support chưa gán / gán cho tôi.
        builder.HasIndex(c => new { c.AssignedAdminParticipantId, c.LastMessageAt, c.Id })
            .IsDescending(false, true, true)
            .HasFilter("[Type] = 2")
            .HasDatabaseName("IX_Conversations_Support_Assigned");

        // Hộp thư admin: Direct do admin mở là của chung đội (quyết định #2/#13) — mọi admin đều thấy.
        builder.HasIndex(c => new { c.LastMessageAt, c.Id }, "IX_Conversations_AdminShared")
            .IsDescending(true, true)
            .HasFilter("[Type] = 1 AND [AssignedAdminParticipantId] IS NOT NULL");

        // Tìm hội thoại hỗ trợ đang mở của người dùng (FindOpenSupportConversationAsync), thay index FK mặc định.
        builder.HasIndex(c => new { c.CreatedByParticipantId, c.Type, c.ContextType })
            .HasDatabaseName("IX_Conversations_CreatedBy");
    }
}
