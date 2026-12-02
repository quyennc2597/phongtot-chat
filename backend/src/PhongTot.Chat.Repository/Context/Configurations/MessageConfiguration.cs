using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PhongTot.Chat.Repository.Entities;
using PhongTot.Chat.Repository.Enums;

namespace PhongTot.Chat.Repository.Context.Configurations;

internal sealed class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        builder.ToTable("Messages", t =>
        {
            t.HasCheckConstraint("CK_Messages_Payload_IsJson", "[Payload] IS NULL OR ISJSON([Payload]) = 1");
            t.HasCheckConstraint("CK_Messages_Type", "[TypeId] BETWEEN 1 AND 9");
        });

        // PK NONCLUSTERED trên Id (tìm tin theo Id: báo cáo, ẩn tin, Full-Text KEY INDEX).
        // Dữ liệu vật lý xếp theo (ConversationId, Id) → đọc 30 tin của 1 hội thoại là 1 range scan liên tục.
        builder.HasKey(m => m.Id).HasName("PK_Messages").IsClustered(false);
        builder.Property(m => m.Id).UseIdentityColumn();

        builder.Property(m => m.ConversationId).IsRequired();
        builder.Property(m => m.ClientMsgId).IsRequired();
        builder.Property(m => m.TypeId).HasColumnType("tinyint").IsRequired();
        builder.Property(m => m.Content).HasMaxLength(Message.MaxContentLength);
        builder.Property(m => m.Payload).HasColumnType("nvarchar(max)");
        builder.Property(m => m.StatusId).HasColumnType("tinyint").HasDefaultValue(MessageStatus.Sent).HasSentinel((MessageStatus)0);
        builder.Property(m => m.FlagReason).HasMaxLength(100);
        builder.Property(m => m.CreatedDate).IsRequired();
        // Trả lời tin: không đặt FK (tin không bao giờ bị xoá cứng; Service kiểm tra cùng hội thoại) — tránh
        // khoá/thứ tự xoá trên bảng lớn nhất. Đọc trích dẫn bằng LEFT JOIN theo (ConversationId, Id) → seek CIX.
        builder.Property(m => m.ReplyToMessageId);
        builder.Ignore(m => m.IsVisible);

        builder.HasOne<Conversation>()
            .WithMany()
            .HasForeignKey(m => m.ConversationId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Messages_Conversations");

        builder.HasOne<ChatParticipant>()
            .WithMany()
            .HasForeignKey(m => m.SenderParticipantId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Messages_Sender");

        builder.HasIndex(m => new { m.ConversationId, m.Id })
            .IsClustered()
            .HasDatabaseName("CIX_Messages_Conv_Id");

        builder.HasIndex(m => new { m.ConversationId, m.ClientMsgId })
            .IsUnique()
            .HasDatabaseName("UX_Messages_Conv_ClientMsg");

        // Admin xem lịch sử tin của một tài khoản (hạn chế / xử lý báo cáo); cũng là index của FK người gửi.
        // Báo cáo theo khoảng ngày (D-038): lưu lượng tin, gắn cờ.
        builder.HasIndex(m => m.CreatedDate)
            .IncludeProperties(m => new { m.ConversationId, m.SenderParticipantId, m.TypeId, m.StatusId, m.IsDeleted })
            .HasDatabaseName("IX_Messages_CreatedDate");

        builder.HasIndex(m => m.SenderParticipantId)
            .HasFilter("[SenderParticipantId] IS NOT NULL")
            .HasDatabaseName("IX_Messages_Sender");
    }
}
