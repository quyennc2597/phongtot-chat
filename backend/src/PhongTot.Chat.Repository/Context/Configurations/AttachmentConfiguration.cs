using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PhongTot.Chat.Repository.Entities;

namespace PhongTot.Chat.Repository.Context.Configurations;

internal sealed class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
{
    public void Configure(EntityTypeBuilder<Attachment> builder)
    {
        builder.ToTable("Attachments", t => t.HasCheckConstraint("CK_Attachments_SizeBytes", "[SizeBytes] >= 0"));
        builder.HasKey(a => a.Id).HasName("PK_Attachments");
        builder.Property(a => a.Id).UseIdentityColumn();

        builder.Property(a => a.StorageKey).HasMaxLength(400).IsRequired();
        builder.Property(a => a.ThumbnailKey).HasMaxLength(400);
        builder.Property(a => a.ContentType).HasMaxLength(100).IsRequired();
        builder.Property(a => a.OriginalFileName).HasMaxLength(200);
        builder.Property(a => a.Sha256).HasColumnType("binary(32)").IsRequired();
        builder.Property(a => a.StatusId).HasColumnType("tinyint").IsRequired();
        builder.Property(a => a.CreatedDate).IsRequired();

        builder.HasOne<Conversation>()
            .WithMany()
            .HasForeignKey(a => a.ConversationId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Attachments_Conversations");

        builder.HasOne<Message>()
            .WithMany()
            .HasForeignKey(a => a.MessageId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Attachments_Messages");

        builder.HasOne<ChatParticipant>()
            .WithMany()
            .HasForeignKey(a => a.UploaderParticipantId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Attachments_Uploader");

        builder.HasIndex(a => a.StorageKey).IsUnique().HasDatabaseName("UX_Attachments_StorageKey");

        builder.HasIndex(a => a.ThumbnailKey)
            .IsUnique()
            .HasFilter("[ThumbnailKey] IS NOT NULL")
            .HasDatabaseName("UX_Attachments_ThumbnailKey");

        // "Ảnh và tệp đã gửi" của một hội thoại (mới nhất trước).
        builder.HasIndex(a => new { a.ConversationId, a.Id })
            .IsDescending(false, true)
            .HasDatabaseName("IX_Attachments_Conversation");

        builder.HasIndex(a => a.MessageId)
            .HasFilter("[MessageId] IS NOT NULL")
            .HasDatabaseName("IX_Attachments_Message");

        builder.HasIndex(a => a.UploaderParticipantId).HasDatabaseName("IX_Attachments_Uploader");

        // Job dọn file mồ côi (Pending quá 24h).
        builder.HasIndex(a => a.CreatedDate)
            .HasFilter("[StatusId] = 1")
            .HasDatabaseName("IX_Attachments_Pending");
    }
}
