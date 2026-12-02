using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Policies;

namespace PhongTot.Chat.Service.Moderation;

/// <summary>
/// Chặn người khác (menu "…" → Chặn người này). Người bị chặn không gửi được tin cho người chặn.
/// <paramref name="ConversationId"/>: hội thoại Direct chung của hai người (ChatPolicy.CanBlock).
/// </summary>
public sealed record BlockUserCommand(long ParticipantId, Guid ConversationId);

/// <summary>Bỏ chặn.</summary>
public sealed record UnblockUserCommand(long ParticipantId);

public sealed record BlockStateDto(long ParticipantId, bool Blocked);

public sealed partial class ModerationService
{
    public async Task<Result<BlockStateDto>> BlockAsync(Actor actor, BlockUserCommand command, CancellationToken ct)
    {
        if (command.ParticipantId <= 0 || command.ParticipantId == actor.ParticipantId)
        {
            return Error.Validation("validation", "Người cần chặn không hợp lệ.");
        }

        var target = await participants.FindByIdAsync(command.ParticipantId, ct);
        if (target is null)
        {
            return Error.NotFound("Không tìm thấy người dùng.");
        }

        if (target.IsAdmin)
        {
            return Error.Validation("cannot_block_support", "Không thể chặn Phòng Tốt Hỗ trợ.");
        }

        var shared = command.ConversationId == Guid.Empty ? null : await conversations.GetByIdAsync(command.ConversationId, ct);
        if (shared is null || !ChatPolicy.CanBlock(actor, target, shared))
        {
            return Error.Forbidden("policy_denied", "Chỉ chặn được người đang nhắn tin 1-1 với bạn.");
        }

        var existing = await moderation.FindBlockIncludingDeletedAsync(actor.ParticipantId, target.Id, ct);
        if (existing is { IsDeleted: true })
        {
            // Đã bỏ chặn trước đó (xoá mềm) → khôi phục dòng cũ thay vì thêm mới (khoá chính trùng).
            existing.Restore();
            await unitOfWork.SaveChangesAsync(ct);
        }
        else if (existing is null)
        {
            moderation.AddBlock(UserBlock.Create(actor.ParticipantId, target.Id, clock.UtcNow));
            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (UniqueConstraintViolationException)
            {
                // Bấm chặn hai lần cùng lúc: bản ghi đã tồn tại → coi như thành công.
                unitOfWork.ClearTracking();
            }
        }

        return new BlockStateDto(target.Id, Blocked: true);
    }

    public async Task<Result<BlockStateDto>> UnblockAsync(Actor actor, UnblockUserCommand command, CancellationToken ct)
    {
        if (command.ParticipantId <= 0)
        {
            return Error.Validation("validation", "Người cần bỏ chặn không hợp lệ.");
        }

        var block = await moderation.FindBlockAsync(actor.ParticipantId, command.ParticipantId, ct);
        if (block is not null)
        {
            moderation.RemoveBlock(block);
            await unitOfWork.SaveChangesAsync(ct);
        }

        return new BlockStateDto(command.ParticipantId, Blocked: false);
    }
}
