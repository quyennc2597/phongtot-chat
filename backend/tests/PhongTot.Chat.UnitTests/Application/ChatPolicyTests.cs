using PhongTot.Chat.Repository.Entities;
using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Repository.ValueObjects;
using PhongTot.Chat.Service.Policies;
using static PhongTot.Chat.UnitTests.TestSupport.Entities;

namespace PhongTot.Chat.UnitTests.Application;

public sealed class ChatPolicyTests
{
    private readonly ChatParticipant _customer = Participant(1, AppType.Customer);
    private readonly ChatParticipant _broker = Participant(2, AppType.Broker);
    private readonly ChatParticipant _host = Participant(3, AppType.Host);
    private readonly ChatParticipant _admin = Participant(9, AppType.Admin);
    private readonly ChatParticipant _admin2 = Participant(10, AppType.Admin);

    /// <summary>Ma trận PROMPT mục 4 — đủ 16 ô (Direct). Cột Admin = hộp thư hỗ trợ, không phải Direct.</summary>
    [Theory]
    [InlineData(AppType.Customer, AppType.Customer, false)]
    [InlineData(AppType.Customer, AppType.Broker, true)]
    [InlineData(AppType.Customer, AppType.Host, false)]
    [InlineData(AppType.Customer, AppType.Admin, false)]
    [InlineData(AppType.Broker, AppType.Customer, true)]
    [InlineData(AppType.Broker, AppType.Broker, false)]
    [InlineData(AppType.Broker, AppType.Host, true)]
    [InlineData(AppType.Broker, AppType.Admin, false)]
    [InlineData(AppType.Host, AppType.Customer, false)]
    [InlineData(AppType.Host, AppType.Broker, true)]
    [InlineData(AppType.Host, AppType.Host, false)]
    [InlineData(AppType.Host, AppType.Admin, false)]
    [InlineData(AppType.Admin, AppType.Customer, true)]
    [InlineData(AppType.Admin, AppType.Broker, true)]
    [InlineData(AppType.Admin, AppType.Host, true)]
    [InlineData(AppType.Admin, AppType.Admin, false)]
    public void CanStartDirect_ma_tran_16_o(AppType sender, AppType target, bool expected)
    {
        ChatPolicy.CanStartDirect(sender, target).Should().Be(expected);
    }

    [Theory]
    [InlineData(AppType.Customer, true)]
    [InlineData(AppType.Broker, true)]
    [InlineData(AppType.Host, true)]
    [InlineData(AppType.Admin, false)]
    public void CanStartSupport_cot_Admin_cua_ma_tran(AppType sender, bool expected)
    {
        ChatPolicy.CanStartSupport(sender).Should().Be(expected);
    }

    [Fact]
    public void CheckStartDirect_customer_host_bi_tu_choi_voi_thong_bao_huong_dan()
    {
        var error = ChatPolicy.CheckStartDirect(_customer, _host);
        error!.Code.Should().Be("policy_denied");
        error.Message.Should().Contain("môi giới");
        ChatPolicy.CheckStartDirect(_host, _customer)!.Code.Should().Be("policy_denied");
    }

    [Fact]
    public void CheckStartDirect_khong_nhan_cho_chinh_minh()
    {
        ChatPolicy.CheckStartDirect(_broker, _broker)!.Code.Should().Be("self_conversation");
    }

    [Fact]
    public void CheckStartDirect_nguoi_gui_bi_han_che_hoac_nguoi_nhan_bi_khoa()
    {
        ChatPolicy.CheckStartDirect(Participant(1, AppType.Customer, ParticipantStatus.Restricted), _broker)!.Code.Should().Be("participant_restricted");
        ChatPolicy.CheckStartDirect(_customer, Participant(2, AppType.Broker, ParticipantStatus.Banned))!.Code.Should().Be("target_unavailable");
        ChatPolicy.CheckStartDirect(_customer, Participant(2, AppType.Broker, ParticipantStatus.Restricted)).Should().BeNull("người nhận bị hạn chế vẫn nhận được tin");
        ChatPolicy.CheckStartDirect(_admin, _host).Should().BeNull();
    }

    [Fact]
    public void CanRead_thanh_vien_hoac_admin_giam_sat()
    {
        var c = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);
        ChatPolicy.CanRead(ActorOf(_customer), c).Should().BeTrue();
        ChatPolicy.CanRead(ActorOf(_admin), c).Should().BeTrue();
        ChatPolicy.CanRead(ActorOf(_host), c).Should().BeFalse();
    }

    [Fact]
    public void CheckSend_thanh_vien_binh_thuong_duoc_gui()
    {
        var c = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);
        ChatPolicy.CheckSend(ActorOf(_customer), _customer, c).Should().BeNull();
    }

    [Fact]
    public void CheckSend_admin_giam_sat_khong_gui_duoc_vao_Customer_Broker()
    {
        var c = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);
        ChatPolicy.CanSend(ActorOf(_admin), c).Should().BeFalse();
        ChatPolicy.CheckSend(ActorOf(_admin), _admin, c)!.Code.Should().Be("policy_denied");
    }

    [Fact]
    public void CheckSend_nguoi_ngoai_bi_tu_choi()
    {
        var c = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);
        ChatPolicy.CheckSend(ActorOf(_host), _host, c)!.Code.Should().Be("policy_denied");
    }

    [Fact]
    public void CheckSend_admin_gui_duoc_vao_Support_va_Direct_cua_chung_doi_admin()
    {
        var support = Conversation.StartSupport(_customer, ConversationContext.None, Now);
        ChatPolicy.CheckSend(ActorOf(_admin), _admin, support).Should().BeNull();

        var shared = Conversation.StartDirect(_admin, _host, ConversationContext.None, Now);
        ChatPolicy.CheckSend(ActorOf(_admin), _admin, shared).Should().BeNull();
        ChatPolicy.CheckSend(ActorOf(_admin2), _admin2, shared).Should().BeNull("quyết định #2: hội thoại admin mở là của chung đội admin");
    }

    [Fact]
    public void CheckSend_hoi_thoai_bi_khoa()
    {
        var c = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);
        c.Lock();
        ChatPolicy.CheckSend(ActorOf(_customer), _customer, c)!.Code.Should().Be("conversation_locked");
    }

    [Fact]
    public void CheckSend_nguoi_gui_bi_han_che()
    {
        var sender = Participant(1, AppType.Customer, ParticipantStatus.Restricted);
        var c = Conversation.StartDirect(sender, _broker, ConversationContext.None, Now);
        ChatPolicy.CheckSend(ActorOf(sender), sender, c)!.Code.Should().Be("participant_restricted");
    }

    [Fact]
    public void CheckSend_uu_tien_policy_denied_truoc_locked()
    {
        var c = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);
        c.Lock();
        ChatPolicy.CheckSend(ActorOf(_host), _host, c)!.Code.Should().Be("policy_denied");
    }

    [Fact]
    public void CanReport_thanh_vien_bao_cao_tin_cua_nguoi_khac()
    {
        var c = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);
        var fromBroker = Text(c, _broker);
        var mine = Text(c, _customer);
        var system = Message.CreateSystem(c.Id, "Hệ thống", Now);
        var other = Conversation.StartDirect(_broker, _host, ConversationContext.None, Now);
        var otherMessage = Text(other, _host);

        ChatPolicy.CanReport(ActorOf(_customer), c, fromBroker).Should().BeTrue();
        ChatPolicy.CanReport(ActorOf(_customer), c, mine).Should().BeFalse();
        ChatPolicy.CanReport(ActorOf(_customer), c, system).Should().BeFalse();
        ChatPolicy.CanReport(ActorOf(_host), c, fromBroker).Should().BeFalse();
        ChatPolicy.CanReport(ActorOf(_customer), c, otherMessage).Should().BeFalse();
    }

    [Fact]
    public void CanBlock_chi_trong_Direct_chung_va_khong_chan_admin()
    {
        var direct = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);
        ChatPolicy.CanBlock(ActorOf(_customer), _broker, direct).Should().BeTrue();
        ChatPolicy.CanBlock(ActorOf(_customer), _customer, direct).Should().BeFalse();
        ChatPolicy.CanBlock(ActorOf(_customer), _host, direct).Should().BeFalse();
        ChatPolicy.CanBlock(ActorOf(_host), _broker, direct).Should().BeFalse();

        var shared = Conversation.StartDirect(_admin, _customer, ConversationContext.None, Now);
        ChatPolicy.CanBlock(ActorOf(_customer), _admin, shared).Should().BeFalse();

        var support = Conversation.StartSupport(_customer, ConversationContext.None, Now);
        support.EnsureMember(_admin.Id, Now);
        ChatPolicy.CanBlock(ActorOf(_customer), _admin, support).Should().BeFalse();
    }

    /// <summary>Quyết định #27 (S-02): Banned không đọc, không gửi; Restricted vẫn đọc nhưng không gửi.</summary>
    [Fact]
    public void Banned_khong_doc_khong_gui_Restricted_van_doc()
    {
        var banned = Participant(1, AppType.Customer, ParticipantStatus.Banned);
        var restricted = Participant(1, AppType.Customer, ParticipantStatus.Restricted);
        var c = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);

        ChatPolicy.CanRead(ActorOf(banned), c).Should().BeFalse();
        ChatPolicy.CanSend(ActorOf(banned), c).Should().BeFalse();
        ChatPolicy.CheckSend(ActorOf(banned), banned, c)!.Code.Should().Be("policy_denied");
        ChatPolicy.CanRead(ActorOf(restricted), c).Should().BeTrue();
        ChatPolicy.CheckSend(ActorOf(restricted), restricted, c)!.Code.Should().Be("participant_restricted");

        var bannedAdmin = Participant(9, AppType.Admin, ParticipantStatus.Banned);
        ChatPolicy.CanRead(ActorOf(bannedAdmin), c).Should().BeFalse("admin bị cấm cũng mất quyền giám sát");
    }

    [Fact]
    public void CanModerate_CanMonitor_chi_admin()
    {
        ChatPolicy.CanModerate(ActorOf(_admin)).Should().BeTrue();
        ChatPolicy.CanMonitor(ActorOf(_admin)).Should().BeTrue();
        foreach (var p in new[] { _customer, _broker, _host })
        {
            ChatPolicy.CanModerate(ActorOf(p)).Should().BeFalse();
            ChatPolicy.CanMonitor(ActorOf(p)).Should().BeFalse();
        }
    }
}
