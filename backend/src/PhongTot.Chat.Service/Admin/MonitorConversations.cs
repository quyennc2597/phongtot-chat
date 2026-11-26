using FluentValidation;
using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Conversations;

namespace PhongTot.Chat.Service.Admin;

/// <summary>
/// (Admin) Giám sát chỉ đọc mọi hội thoại Customer↔Broker và Broker↔Host. Keyset theo (LastMessageAt, Id).
/// <paramref name="Pair"/>: "1-2" (Khách↔Môi giới) hoặc "2-3" (Môi giới↔Chủ nhà); null = tất cả.
/// </summary>
public sealed record MonitorConversationsQuery(bool? Flagged, string? Pair, string? Keyword, string? Cursor, int Limit = 30);

public sealed class MonitorConversationsValidator : AbstractValidator<MonitorConversationsQuery>
{
    public MonitorConversationsValidator()
    {
        RuleFor(x => x.Pair).Must(p => p is null or "1-2" or "2-3").WithMessage("pair chỉ nhận 1-2 hoặc 2-3.");
        RuleFor(x => x.Keyword).MaximumLength(100);
        RuleFor(x => x.Cursor).MaximumLength(100);
        RuleFor(x => x.Limit).InclusiveBetween(1, 100);
    }
}

public sealed partial class AdminService
{
    public async Task<Result<ConversationPage>> MonitorConversationsAsync(Actor actor, MonitorConversationsQuery query, CancellationToken ct)
    {
        if (AdminGuard.CheckMonitor(actor) is { } denied)
        {
            return denied;
        }

        if (await monitorValidator.CheckAsync(query, ct) is { } invalid)
        {
            return invalid;
        }

        if (!ConversationCursor.TryDecode(query.Cursor, out var cursorAt, out var cursorId))
        {
            return Error.Validation("invalid_cursor", "Cursor không hợp lệ.");
        }

        var keyword = string.IsNullOrWhiteSpace(query.Keyword) ? null : query.Keyword.Trim();
        var items = await conversations.GetMonitorListAsync(
            new MonitorQuery(query.Flagged, query.Pair, keyword, cursorAt, cursorId, query.Limit + 1),
            ct);
        var page = items.Take(query.Limit).ToList();
        var next = items.Count > query.Limit ? ConversationCursor.Encode(page[^1]) : null;
        return new ConversationPage(page, next);
    }
}

/// <summary>
/// (Admin) Mở xem một hội thoại không phải của mình (Hub JoinConversation / màn giám sát).
/// Ghi audit "conversation.view" vì đây là truy cập dữ liệu riêng tư của người dùng.
/// </summary>
public sealed record WatchConversationCommand(Guid ConversationId);

public sealed partial class AdminService
{
    public async Task<Result<Unit>> WatchConversationAsync(Actor actor, WatchConversationCommand command, CancellationToken ct)
    {
        if (AdminGuard.CheckMonitor(actor) is { } denied)
        {
            return denied;
        }

        var conversation = command.ConversationId == Guid.Empty ? null : await conversations.GetByIdAsync(command.ConversationId, ct);
        if (conversation is null)
        {
            return Error.NotFound("Không tìm thấy cuộc trò chuyện.");
        }

        if (!conversation.IsMember(actor.ParticipantId))
        {
            audit.Record(actor, AdminActions.ViewConversation, AuditTargets.Conversation, conversation.Id.ToString("D"));
            await unitOfWork.SaveChangesAsync(ct);
        }

        return Unit.Value;
    }
}
