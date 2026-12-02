using System.Reflection;
using PhongTot.Chat.Repository.Entities;
using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.UnitTests.TestSupport;

/// <summary>Tạo entity Domain cho unit test. Id do DB sinh (private setter) → gán bằng reflection.</summary>
internal static class Entities
{
    public static readonly DateTime Now = new(2026, 11, 19, 8, 0, 0, DateTimeKind.Utc);

    public static ChatParticipant Participant(long id, AppType app, ParticipantStatus status = ParticipantStatus.Active, string? name = null)
    {
        var p = ChatParticipant.Create($"user-{id}", $"login{id}", app, name ?? $"Người {id}", null, null, Now);
        SetId(p, id);
        switch (status)
        {
            case ParticipantStatus.Restricted:
                p.Restrict();
                break;
            case ParticipantStatus.Banned:
                p.Ban();
                break;
        }

        return p;
    }

    public static Actor ActorOf(ChatParticipant p) => new(p.Id, p.UserId, p.AppTypeId, p.DisplayName, p.StatusId);

    public static Message Text(Conversation c, ChatParticipant sender, string content = "Xin chào", long? id = null)
    {
        var m = Message.Create(c.Id, sender.Id, Guid.NewGuid(), MessageType.Text, content, null, Now);
        if (id is { } value)
        {
            SetId(m, value);
        }

        return m;
    }

    public static void SetId(object entity, object id) => SetProperty(entity, "Id", id);

    public static void SetProperty(object entity, string name, object? value)
    {
        var prop = entity.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"Không có thuộc tính {name}.");
        prop.SetValue(entity, value);
    }
}
