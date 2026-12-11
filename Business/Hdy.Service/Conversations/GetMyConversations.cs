using System.Globalization;
using System.Text;
using FluentValidation;
using Hdy.Service.Common;

namespace Hdy.Service.Conversations;

/// <summary>Danh sách hội thoại của tôi, keyset theo (LastMessageAt, Id). Admin: "Hộp thư của tôi" (+ lọc theo người đang xử lý, D-046).</summary>
public sealed record GetMyConversationsQuery(
    string? Cursor,
    ConversationFilter Filter,
    AppType? Role,
    string? Keyword,
    int Limit = 30,
    AdminAssignment Assignment = AdminAssignment.All);

public sealed class GetMyConversationsValidator : AbstractValidator<GetMyConversationsQuery>
{
    public GetMyConversationsValidator()
    {
        RuleFor(x => x.Limit).InclusiveBetween(1, 100);
        RuleFor(x => x.Keyword).MaximumLength(100);
        RuleFor(x => x.Cursor).MaximumLength(100);
    }
}

public sealed partial class ConversationService
{
    public async Task<Result<ConversationPage>> GetMyAsync(Actor actor, GetMyConversationsQuery query, CancellationToken ct)
    {
        var validation = await listValidator.ValidateAsync(query, ct);
        if (!validation.IsValid)
        {
            return Error.Validation("validation", validation.Errors[0].ErrorMessage);
        }

        if (!ConversationCursor.TryDecode(query.Cursor, out var cursorAt, out var cursorId))
        {
            return Error.Validation("invalid_cursor", "Cursor không hợp lệ.");
        }

        var items = await conversations.GetListAsync(
            new ConversationListQuery(
                actor.ParticipantId,
                actor.IsAdmin,
                query.Filter,
                query.Role,
                query.Keyword,
                cursorAt,
                cursorId,
                query.Limit + 1,
                actor.IsAdmin ? query.Assignment : AdminAssignment.All,
                actor.SeesFullPhone),
            ct);

        var page = items.Take(query.Limit).Select(i => i with { Counterpart = WithPresence(i.Counterpart) }).ToList();
        var next = items.Count > query.Limit ? ConversationCursor.Encode(page[^1]) : null;
        return new ConversationPage(page, next);
    }

    private CounterpartDto WithPresence(CounterpartDto c) =>
        c.ParticipantId > 0 ? c with { IsOnline = presence.IsOnline(c.ParticipantId) } : c with { IsOnline = true };
}

/// <summary>Cursor mờ: base64("{ticks}|{id}").</summary>
public static class ConversationCursor
{
    public static string? Encode(ConversationListItemDto last) =>
        last.LastMessageAt is null
            ? null
            : Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{last.LastMessageAt.Value.Ticks}|{last.Id:N}")));

    public static bool TryDecode(string? cursor, out DateTime? at, out Guid? id)
    {
        at = null;
        id = null;
        if (string.IsNullOrWhiteSpace(cursor))
        {
            return true;
        }

        try
        {
            var parts = Encoding.UTF8.GetString(Convert.FromBase64String(cursor)).Split('|');
            if (parts.Length == 2
                && long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
                && Guid.TryParseExact(parts[1], "N", out var parsed)
                && ticks is > 0 and < 3155378975999999999)
            {
                at = new DateTime(ticks, DateTimeKind.Utc);
                id = parsed;
                return true;
            }
        }
        catch (FormatException)
        {
            return false;
        }

        return false;
    }
}
