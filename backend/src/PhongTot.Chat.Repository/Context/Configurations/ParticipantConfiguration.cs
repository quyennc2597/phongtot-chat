using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PhongTot.Chat.Repository.Entities;
using PhongTot.Chat.Repository.Enums;

namespace PhongTot.Chat.Repository.Context.Configurations;

internal sealed class ParticipantConfiguration : IEntityTypeConfiguration<ChatParticipant>
{
    public void Configure(EntityTypeBuilder<ChatParticipant> builder)
    {
        builder.ToTable("ChatParticipants");
        builder.HasKey(p => p.Id).HasName("PK_ChatParticipants");
        builder.Property(p => p.Id).UseIdentityColumn();

        builder.Property(p => p.UserId).HasMaxLength(64).IsRequired();
        builder.Property(p => p.UserName).HasMaxLength(100);
        builder.Property(p => p.AppType).HasColumnType("tinyint").IsRequired();
        builder.Property(p => p.DisplayName).HasMaxLength(150).IsRequired();
        builder.Property(p => p.AvatarUrl).HasMaxLength(500);
        builder.Property(p => p.PhoneMasked).HasMaxLength(20);
        builder.Property(p => p.Status).HasColumnType("tinyint").HasDefaultValue(ParticipantStatus.Active).HasSentinel((ParticipantStatus)0);
        builder.Property(p => p.LastSeenAt);
        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Ignore(p => p.IsAdmin);

        builder.HasIndex(p => new { p.UserId, p.AppType }).IsUnique().HasDatabaseName("UX_Participants_User_App");

        // Tìm người nhận theo loại (admin "Nhắn tin mới", broadcast keyset theo Id).
        builder.HasIndex(p => new { p.AppType, p.Id })
            .IncludeProperties(p => new { p.DisplayName, p.Status })
            .HasDatabaseName("IX_Participants_AppType");

        builder.ToTable(t => t.HasCheckConstraint("CK_ChatParticipants_AppType", "[AppType] BETWEEN 1 AND 4"));
    }
}
