using System.Security.Claims;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using PhongTot.Chat.Repository.Auditing;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Participants;

namespace PhongTot.Chat.Api.Auth;

/// <summary>
/// JWT → <see cref="Actor"/>: đọc claim, rồi upsert ChatParticipants qua <see cref="IParticipantService.EnsureParticipantAsync"/>.
/// Kết quả cache 5 phút theo (UserId, AppType) để không ghi DB mỗi request.
/// </summary>
public sealed class ActorResolver(IParticipantService participants, IMemoryCache cache, IOptions<AuthOptions> auth, AuditUser auditUser)
{
    public static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(5);

    /// <summary>Xoá Actor đã cache của participant (gọi khi hạn chế / cấm → lần sau đọc lại trạng thái từ DB).</summary>
    public static void Evict(IMemoryCache cache, long participantId)
    {
        if (cache.TryGetValue(IndexKey(participantId), out string? key) && key is not null)
        {
            cache.Remove(key);
        }

        cache.Remove(IndexKey(participantId));
    }

    private static string IndexKey(long participantId) => $"actor-pid:{participantId}";

    public async Task<Result<Actor>> ResolveAsync(ClaimsPrincipal user, HttpContext? http, CancellationToken ct)
    {
        var identity = ChatIdentityReader.Read(user, http, auth.Value.EffectiveAdminRoles());
        if (!identity.IsSuccess)
        {
            return identity.Error!;
        }

        var id = identity.Value!;

        // Người thao tác ghi vào CreatedBy / UpdatedBy của mọi bảng trong request / lời gọi hub này.
        auditUser.Set(id.UserName ?? id.UserId);
        var key = $"actor:{(byte)id.AppTypeId}:{id.UserId}";
        if (cache.TryGetValue(key, out Actor? cached) && cached is not null)
        {
            return cached;
        }

        var result = await participants.EnsureParticipantAsync(new EnsureParticipantCommand(id.UserId, id.UserName, id.AppTypeId, id.DisplayName, id.AvatarUrl, id.Phone), ct);
        if (result.IsSuccess)
        {
            cache.Set(key, result.Value!, CacheTtl);
            cache.Set(IndexKey(result.Value!.ParticipantId), key, CacheTtl);
        }

        return result;
    }
}

/// <summary>Lỗi xác thực / ánh xạ người dùng — ExceptionHandler đổi thành 401/403 ProblemDetails.</summary>
public sealed class ChatAuthException : Exception
{
    public ChatAuthException()
        : this(Error.Forbidden("unauthenticated", "Chưa đăng nhập."))
    {
    }

    public ChatAuthException(string message)
        : this(Error.Forbidden("unauthenticated", message))
    {
    }

    public ChatAuthException(string message, Exception innerException)
        : base(message, innerException)
    {
        Error = Error.Forbidden("unauthenticated", message);
    }

    public ChatAuthException(Error error)
        : base(error.Message)
    {
        Error = error;
    }

    public Error Error { get; }
}

/// <summary>ICurrentUser cho request HTTP. Cache trong HttpContext.Items cho các lần gọi lặp trong cùng request.</summary>
public sealed class HttpCurrentUser(IHttpContextAccessor accessor, ActorResolver resolver) : ICurrentUser
{
    private const string ItemKey = "chat.actor";

    public async Task<Actor> GetActorAsync(CancellationToken ct)
    {
        var http = accessor.HttpContext ?? throw new ChatAuthException();
        if (http.Items.TryGetValue(ItemKey, out var existing) && existing is Actor actor)
        {
            return actor;
        }

        var result = await resolver.ResolveAsync(http.User, http, ct);
        if (!result.IsSuccess)
        {
            throw new ChatAuthException(result.Error!);
        }

        http.Items[ItemKey] = result.Value!;
        return result.Value!;
    }
}
