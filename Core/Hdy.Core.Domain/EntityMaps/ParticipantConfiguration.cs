using Hdy.Common.Enums;
using Hdy.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hdy.Domain.EntityMaps;

internal sealed class ParticipantConfiguration : IEntityTypeConfiguration<ChatParticipant>
{
    public void Configure(EntityTypeBuilder<ChatParticipant> builder)
    {
        builder.ToTable("ChatParticipants");
        builder.HasKey(p => p.Id).HasName("PK_ChatParticipants");
        builder.Property(p => p.Id).UseIdentityColumn();

        builder.Property(p => p.UserId).HasMaxLength(64).IsRequired();
        builder.Property(p => p.UserName).HasMaxLength(100);
        builder.Property(p => p.AppTypeId).HasColumnType("tinyint").IsRequired();
        builder.Property(p => p.DisplayName).HasMaxLength(150).IsRequired();
        builder.Property(p => p.AvatarUrl).HasMaxLength(500);
        builder.Property(p => p.PhoneMasked).HasMaxLength(20);
        builder.Property(p => p.Phone).HasMaxLength(20);
        builder.Property(p => p.StatusId).HasColumnType("tinyint").HasDefaultValue(ParticipantStatus.Active).HasSentinel((ParticipantStatus)0);
        builder.Property(p => p.LastSeenAt);
        builder.Property(p => p.CreatedDate).IsRequired();
        builder.Ignore(p => p.IsAdmin);

        builder.HasIndex(p => new { p.UserId, p.AppTypeId }).IsUnique().HasDatabaseName("UX_Participants_User_App");

        // Tìm người nhận theo loại (admin "Nhắn tin mới", broadcast keyset theo Id).
        builder.HasIndex(p => new { p.AppTypeId, p.Id })
            .IncludeProperties(p => new { p.DisplayName, p.StatusId })
            .HasDatabaseName("IX_Participants_AppType");

        builder.ToTable(t => t.HasCheckConstraint("CK_ChatParticipants_AppType", "[AppTypeId] BETWEEN 1 AND 4"));
    }
}
