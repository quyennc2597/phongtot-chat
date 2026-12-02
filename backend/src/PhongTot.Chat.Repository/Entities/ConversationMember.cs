namespace PhongTot.Chat.Repository.Entities;

/// <summary>Thành viên của hội thoại, giữ con trỏ đã đọc và bộ đếm chưa đọc.</summary>
public sealed class ConversationMember : AuditableEntity
{
    private ConversationMember()
    {
    }

    public Guid ConversationId { get; private set; }

    public long ParticipantId { get; private set; }

    public long LastReadMessageId { get; private set; }

    public int UnreadCount { get; private set; }

    public DateTime? MutedUntil { get; private set; }

    public bool IsArchived { get; private set; }

    public DateTime JoinedAt { get; private set; }

    internal static ConversationMember Create(long participantId, DateTime utcNow) =>
        new() { ParticipantId = participantId, JoinedAt = utcNow };

    internal void IncrementUnread()
    {
        UnreadCount++;
        IsArchived = false;
    }

    internal void MarkSent(long messageId)
    {
        LastReadMessageId = Math.Max(LastReadMessageId, messageId);
        UnreadCount = 0;
    }

    /// <summary>Đánh dấu đã đọc tới <paramref name="messageId"/>; <paramref name="remainingUnread"/> là số tin mới hơn còn lại.</summary>
    public bool MarkRead(long messageId, int remainingUnread)
    {
        var newLastRead = Math.Max(LastReadMessageId, messageId);
        var newUnread = Math.Max(0, remainingUnread);
        if (newLastRead == LastReadMessageId && newUnread == UnreadCount)
        {
            return false;
        }

        LastReadMessageId = newLastRead;
        UnreadCount = newUnread;
        return true;
    }

    public void Mute(DateTime? untilUtc) => MutedUntil = untilUtc;

    public bool IsMuted(DateTime utcNow) => MutedUntil.HasValue && MutedUntil.Value > utcNow;

    public void Archive() => IsArchived = true;
}
