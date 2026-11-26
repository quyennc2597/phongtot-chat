using FluentValidation;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Participants;

/// <summary>Người tham gia chat: ánh xạ JWT → ChatParticipants, tìm người nhận (admin).</summary>
public interface IParticipantService
{
    /// <summary>Upsert participant cho người dùng JWT (gọi khi request / kết nối Hub).</summary>
    Task<Result<Actor>> EnsureParticipantAsync(EnsureParticipantCommand command, CancellationToken ct);

    /// <summary>(Admin – "Nhắn tin mới") Tìm người nhận trong DB chat + pfr-api.</summary>
    Task<Result<IReadOnlyList<ParticipantDto>>> SearchAsync(Actor actor, SearchParticipantsQuery query, CancellationToken ct);
}

/// <inheritdoc cref="IParticipantService" />
public sealed partial class ParticipantService(
    IParticipantRepository participants,
    IUnitOfWork unitOfWork,
    IUserDirectory directory,
    IClock clock,
    IValidator<EnsureParticipantCommand> ensureValidator,
    IValidator<SearchParticipantsQuery> searchValidator) : IParticipantService
{
    /// <summary>Gọi pfr-api chỉ khi từ khóa đủ dài, tránh quét toàn bộ tài khoản.</summary>
    public const int MinRemoteKeywordLength = 2;
}
