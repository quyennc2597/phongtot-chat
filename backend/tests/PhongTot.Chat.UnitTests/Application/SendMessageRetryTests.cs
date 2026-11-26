using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PhongTot.Chat.Repository.Entities;
using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Repository.Repositories;
using PhongTot.Chat.Repository.ValueObjects;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Admin;
using PhongTot.Chat.Service.Messages;
using PhongTot.Chat.Service.Moderation;
using PhongTot.Chat.UnitTests.TestSupport;
using static PhongTot.Chat.UnitTests.TestSupport.Entities;

namespace PhongTot.Chat.UnitTests.Application;

/// <summary>
/// Hồi quy quyết định Tech Lead #17: execution strategy chạy lại lambda của <see cref="IUnitOfWork.ExecuteInTransactionAsync{T}"/>
/// sau lỗi tạm thời. Lần chạy 1 bị rollback → lần chạy 2 phải bắt đầu từ trạng thái đã commit (ClearTracking + tải lại),
/// nên UnreadCount của người nhận chỉ tăng 1, không phải 2. Dựng <see cref="MessageService"/> với repository giả lập.
/// </summary>
public sealed class SendMessageRetryTests
{
    private static readonly Guid _conversationId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private readonly ChatParticipant _customer = Participant(1, AppType.Customer);
    private readonly ChatParticipant _broker = Participant(2, AppType.Broker);

    [Fact]
    public async Task Retry_giua_transaction_khong_cong_UnreadCount_hai_lan()
    {
        var store = new RetryingStore(LoadCommitted, [_customer, _broker], attempts: 2);

        var result = await CreateService(store).SendAsync(ActorOf(_customer), new SendMessageCommand(_conversationId, Guid.NewGuid(), MessageType.Text, "Phòng còn không anh?", null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue(result.Error?.Code);
        store.Attempts.Should().Be(2, "giả lập execution strategy chạy lại lambda");
        store.SavedConversation.Should().NotBeNull();
        store.SavedConversation!.FindMember(_broker.Id)!.UnreadCount.Should().Be(1, "lần chạy lại không được cộng dồn lên aggregate của lần chạy trước");
        store.SavedConversation.FindMember(_customer.Id)!.UnreadCount.Should().Be(0);
        store.SavedConversation.LastMessageId.Should().Be(result.Value!.MessageId);
        store.ClearTrackingCalls.Should().BeGreaterThanOrEqualTo(2, "mỗi lần chạy lambda bắt đầu bằng ClearTracking()");
    }

    [Fact]
    public async Task Chay_mot_lan_UnreadCount_bang_1()
    {
        var store = new RetryingStore(LoadCommitted, [_customer, _broker], attempts: 1);
        var result = await CreateService(store).SendAsync(ActorOf(_broker), new SendMessageCommand(_conversationId, Guid.NewGuid(), MessageType.Text, "Còn em", null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        store.SavedConversation!.FindMember(_customer.Id)!.UnreadCount.Should().Be(1);
    }

    [Fact]
    public async Task Hoi_thoai_bi_khoa_giua_hai_lan_chay_thi_lan_chay_lai_kiem_tra_lai_policy()
    {
        var loads = 0;
        Conversation Load()
        {
            var c = LoadCommitted();
            if (++loads > 2)
            {
                c.Lock(); // admin khóa hội thoại trong lúc lần chạy đầu bị lỗi
            }

            return c;
        }

        var store = new RetryingStore(Load, [_customer, _broker], attempts: 2);
        var result = await CreateService(store).SendAsync(ActorOf(_customer), new SendMessageCommand(_conversationId, Guid.NewGuid(), MessageType.Text, "xin chào", null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be("conversation_locked");
    }

    // ------------------------------------------------------------ trả lời tin

    [Fact]
    public async Task Tra_loi_tin_cung_hoi_thoai_luu_ReplyToMessageId()
    {
        var store = new RetryingStore(LoadCommitted, [_customer, _broker], attempts: 1);
        store.Existing.Add(ExistingMessage(500, _conversationId, _broker.Id, "Phòng còn trống nhé"));

        var result = await CreateService(store).SendAsync(
            ActorOf(_customer),
            new SendMessageCommand(_conversationId, Guid.NewGuid(), MessageType.Text, "Vậy mai em qua xem", null, ReplyToMessageId: 500),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue(result.Error?.Code);
        store.Added.Should().ContainSingle().Which.ReplyToMessageId.Should().Be(500);
    }

    [Fact]
    public async Task Tra_loi_tin_cua_hoi_thoai_khac_bi_tu_choi_va_khong_luu()
    {
        var store = new RetryingStore(LoadCommitted, [_customer, _broker], attempts: 1);
        store.Existing.Add(ExistingMessage(777, Guid.NewGuid(), _broker.Id, "tin của hội thoại khác"));

        var result = await CreateService(store).SendAsync(
            ActorOf(_customer),
            new SendMessageCommand(_conversationId, Guid.NewGuid(), MessageType.Text, "trích dẫn lén", null, ReplyToMessageId: 777),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be("reply_not_found");
        store.Added.Should().BeEmpty();
    }

    [Fact]
    public async Task Tra_loi_tin_khong_ton_tai_bi_tu_choi()
    {
        var store = new RetryingStore(LoadCommitted, [_customer, _broker], attempts: 1);

        var result = await CreateService(store).SendAsync(
            ActorOf(_customer),
            new SendMessageCommand(_conversationId, Guid.NewGuid(), MessageType.Text, "?", null, ReplyToMessageId: 123456),
            CancellationToken.None);

        result.Error!.Code.Should().Be("reply_not_found");
    }

    private static Message ExistingMessage(long id, Guid conversationId, long senderId, string text)
    {
        var m = Message.Create(conversationId, senderId, Guid.NewGuid(), MessageType.Text, text, null, Now);
        SetId(m, id);
        return m;
    }

    private Conversation LoadCommitted()
    {
        // Trạng thái đã commit trong DB: hội thoại Customer↔Broker chưa có tin nào.
        var c = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);
        SetId(c, _conversationId);
        return c;
    }

    private static MessageService CreateService(RetryingStore store)
    {
        var clock = new FakeClock(Now);
        var attachments = Stub<IAttachmentRepository>.Create();
        return new MessageService(
            store.Conversations,
            store.Participants,
            store.Messages,
            attachments,
            store.Moderation,
            store,
            new PayloadNormalizer(attachments, Stub<IRoomCatalog>.Create(), Stub<IAppointmentGateway>.Create(), Stub<IDepositGateway>.Create()),
            new AutoModerator(Options.Create(new ModerationOptions())),
            Stub<IRealtimeNotifier>.Create(),
            Stub<IBackgroundJobs>.Create(),
            Stub<IPresenceTracker>.Create(),
            new MonitorReadAuditor(store, new AdminAuditWriter(Stub<IAdminRepository>.Create(), clock), new MonitorReadThrottle(), clock),
            clock,
            new SendMessageValidator(),
            NullLogger<MessageService>.Instance);
    }

    /// <summary>
    /// Giả lập ngữ nghĩa EF + execution strategy: entity được theo dõi tới khi ClearTracking; ExecuteInTransactionAsync chạy action
    /// <c>attempts</c> lần — các lần trước lần cuối coi như lỗi tạm thời lúc commit → rollback (không có gì được lưu).
    /// </summary>
    private sealed class RetryingStore : IUnitOfWork
    {
        private readonly Func<Conversation> _loadCommitted;
        private readonly int _attempts;
        private Conversation? _tracked;
        private long _nextMessageId = 1000;

        public RetryingStore(Func<Conversation> loadCommitted, IReadOnlyList<ChatParticipant> participants, int attempts)
        {
            _loadCommitted = loadCommitted;
            _attempts = attempts;
            Conversations = Fake<IConversationRepository>.Create(new Dictionary<string, Func<object?[], object?>>(StringComparer.Ordinal)
            {
                [nameof(IConversationRepository.GetByIdAsync)] = args => Task.FromResult(Track((Guid)args[0]!)),
            });
            Participants = Fake<IParticipantRepository>.Create(new Dictionary<string, Func<object?[], object?>>(StringComparer.Ordinal)
            {
                [nameof(IParticipantRepository.FindByIdAsync)] = args => Task.FromResult(participants.FirstOrDefault(p => p.Id == (long)args[0]!)),
            });
            Messages = Fake<IMessageRepository>.Create(new Dictionary<string, Func<object?[], object?>>(StringComparer.Ordinal)
            {
                [nameof(IMessageRepository.Add)] = args =>
                {
                    SetId(args[0]!, ++_nextMessageId);
                    Added.Add((Message)args[0]!);
                    return null;
                },
                [nameof(IMessageRepository.FindByIdAsync)] = args => Task.FromResult(Existing.Find(m => m.Id == (long)args[0]!)),
            });
            Moderation = Fake<IModerationRepository>.Create(new Dictionary<string, Func<object?[], object?>>(StringComparer.Ordinal)
            {
                [nameof(IModerationRepository.IsBlockedEitherWayAsync)] = _ => Task.FromResult(false),
            });
        }

        public IConversationRepository Conversations { get; }

        public IParticipantRepository Participants { get; }

        public IMessageRepository Messages { get; }

        public IModerationRepository Moderation { get; }

        /// <summary>Tin đã có trong DB (tra bằng FindByIdAsync — dùng cho trả lời tin).</summary>
        public List<Message> Existing { get; } = [];

        /// <summary>Tin được thêm qua IMessageRepository.Add.</summary>
        public List<Message> Added { get; } = [];

        public int Attempts { get; private set; }

        public int ClearTrackingCalls { get; private set; }

        public Conversation? SavedConversation { get; private set; }

        public Task SaveChangesAsync(CancellationToken ct)
        {
            SavedConversation = _tracked;
            return Task.CompletedTask;
        }

        public async Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct)
        {
            T result = default!;
            for (var i = 0; i < _attempts; i++)
            {
                Attempts++;
                result = await action(ct);
                if (i < _attempts - 1)
                {
                    // Lỗi tạm thời khi commit → rollback: DB giữ trạng thái cũ, nhưng EF vẫn giữ entity đã sửa trong bộ nhớ.
                    SavedConversation = null;
                }
            }

            return result;
        }

        public void ClearTracking()
        {
            ClearTrackingCalls++;
            _tracked = null;
        }

        private Conversation? Track(Guid id)
        {
            if (id != _conversationId)
            {
                return null;
            }

            _tracked ??= _loadCommitted();
            return _tracked;
        }
    }
}
