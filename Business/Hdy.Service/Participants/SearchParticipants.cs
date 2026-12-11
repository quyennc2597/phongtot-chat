using System.Globalization;
using FluentValidation;
using Hdy.Service.Admin;
using Hdy.Service.Common;

namespace Hdy.Service.Participants;

/// <summary>
/// (Admin – "Nhắn tin mới") Tìm người nhận: DB chat (người đã từng vào chat) + pfr-api (người chưa từng vào chat).
/// Gộp theo (UserId, AppType); bản ghi local được ưu tiên vì có ParticipantId.
/// </summary>
public sealed record SearchParticipantsQuery(AppType? AppTypeId, string? Q, int Limit = 20);

public sealed class SearchParticipantsValidator : AbstractValidator<SearchParticipantsQuery>
{
    public SearchParticipantsValidator()
    {
        RuleFor(x => x.AppTypeId).Must(t => t is null || RoleProfiles.IsEndUser(t))
            .WithMessage("Chỉ tìm Khách thuê, Môi giới hoặc Chủ nhà.");
        RuleFor(x => x.Q).MaximumLength(100);
        RuleFor(x => x.Limit).InclusiveBetween(1, 50);
    }
}

public sealed partial class ParticipantService
{
    private static readonly IReadOnlyList<AppType> _searchableApps = RoleProfiles.EndUserApps;

    public async Task<Result<IReadOnlyList<ParticipantDto>>> SearchAsync(Actor actor, SearchParticipantsQuery query, CancellationToken ct)
    {
        if (AdminGuard.CheckMonitor(actor) is { } denied)
        {
            return denied;
        }

        if (await searchValidator.CheckAsync(query, ct) is { } invalid)
        {
            return invalid;
        }

        var keyword = string.IsNullOrWhiteSpace(query.Q) ? null : query.Q.Trim();
        var local = await participants.SearchAsync(query.AppTypeId, keyword, query.Limit, ct);
        var merged = local.Where(p => p.AppTypeId != AppType.Admin).ToList();
        var seen = new HashSet<string>(merged.Select(Key), StringComparer.Ordinal);

        if (keyword is { Length: >= MinRemoteKeywordLength } && merged.Count < query.Limit)
        {
            var apps = query.AppTypeId is { } single ? [single] : _searchableApps;
            foreach (var app in apps)
            {
                var remote = await directory.SearchAsync(app, keyword, query.Limit, ct);
                foreach (var profile in remote)
                {
                    var dto = new ParticipantDto
                    {
                        ParticipantId = null,
                        UserId = profile.UserId,
                        UserName = profile.UserName,
                        AppTypeId = app,
                        DisplayName = profile.DisplayName,
                        AvatarUrl = profile.AvatarUrl,
                        PhoneMasked = string.IsNullOrWhiteSpace(profile.Phone) ? null : ChatParticipant.MaskPhone(profile.Phone),
                        Phone = ChatParticipant.NormalizePhone(profile.Phone),
                        Description = profile.Description,
                    };
                    if (seen.Add(Key(dto)))
                    {
                        merged.Add(dto);
                    }
                }
            }
        }

        return merged.Take(query.Limit).ToList();
    }

    private static string Key(ParticipantDto p) => string.Create(CultureInfo.InvariantCulture, $"{p.UserId}|{(byte)p.AppTypeId}");
}
