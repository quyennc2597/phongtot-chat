namespace PhongTot.Chat.Repository.Exceptions;

/// <summary>Mã lỗi nghiệp vụ dùng chung giữa Domain, Application và client.</summary>
public static class DomainErrors
{
    public const string ConversationLocked = "conversation_locked";
    public const string ParticipantRestricted = "participant_restricted";
    public const string NotAllowed = "not_allowed";
    public const string Blocked = "blocked";
    public const string NotFound = "not_found";
    public const string NotMember = "not_member";
    public const string InvalidPairKey = "invalid_pair_key";
    public const string InvalidContent = "invalid_content";
    public const string AlreadyHandled = "already_handled";
}
