using Hdy.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hdy.Domain.EntityMaps;

internal sealed class ConversationMemberConfiguration : IEntityTypeConfiguration<ConversationMember>
{
    public void Configure(EntityTypeBuilder<ConversationMember> builder)
    {
        builder.ToTable("ConversationMembers");
        builder.HasKey(m => new { m.ConversationId, m.ParticipantId }).HasName("PK_ConversationMembers");

        builder.Property(m => m.LastReadMessageId).HasDefaultValue(0L);
        builder.Property(m => m.UnreadCount).HasDefaultValue(0);
        builder.Property(m => m.IsArchived).HasDefaultValue(false);
        builder.Property(m => m.JoinedAt).IsRequired();

        builder.HasOne<ChatParticipant>()
            .WithMany()
            .HasForeignKey(m => m.ParticipantId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_ConversationMembers_Participants");

        // "Hội thoại của tôi", tổng chưa đọc, /sync: seek theo ParticipantId, không cần lookup.
        builder.HasIndex(m => m.ParticipantId)
            .IncludeProperties(m => new { m.ConversationId, m.UnreadCount, m.LastReadMessageId, m.IsArchived })
            .HasDatabaseName("IX_Members_Participant");
    }
}
