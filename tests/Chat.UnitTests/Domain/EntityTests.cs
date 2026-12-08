using Hdy.Common.Enums;
using Hdy.Domain.Entities;
using Hdy.Domain.Exceptions;
using Hdy.Domain.ValueObjects;
using static Chat.UnitTests.TestSupport.Entities;

namespace Chat.UnitTests.Domain;

public sealed class ConversationTests
{
    private readonly ChatParticipant _customer = Participant(1, AppType.Customer);
    private readonly ChatParticipant _broker = Participant(2, AppType.Broker);
    private readonly ChatParticipant _admin = Participant(9, AppType.Admin);
    private readonly ChatParticipant _admin2 = Participant(10, AppType.Admin);

    [Fact]
    public void StartDirect_tao_dung_hai_thanh_vien_va_PairKey()
    {
        var c = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);

        c.TypeId.Should().Be(ConversationType.Direct);
        c.Members.Select(m => m.ParticipantId).Should().BeEquivalentTo([1L, 2L]);
        c.PairKey.Should().Be("1:2:0:");
        c.IsAdminShared.Should().BeFalse();
        c.AssignedAdminParticipantId.Should().BeNull();
    }

    [Fact]
    public void StartDirect_do_admin_mo_dung_khoa_doi_ho_tro_va_la_cua_chung()
    {
        var c = Conversation.StartDirect(_admin, _customer, ConversationContext.None, Now);

        c.PairKey.Should().Be("0:1:0:");
        c.AssignedAdminParticipantId.Should().Be(9);
        c.IsAdminShared.Should().BeTrue();
    }

    [Fact]
    public void StartDirect_voi_target_admin_thi_nem()
    {
        var act = () => Conversation.StartDirect(_customer, _admin, ConversationContext.None, Now);
        act.Should().Throw<DomainException>().Which.Code.Should().Be(DomainErrors.NotAllowed);
    }

    [Fact]
    public void SwitchSupportContext_doi_sang_phong_khach_vua_xem()
    {
        var support = Conversation.StartSupport(_customer, ConversationContext.Of(ContextType.Building, "4415", "Timehouse"), Now);

        support.SwitchSupportContext(ConversationContext.Of(ContextType.Room, "15899", "Timehouse · 301")).Should().BeTrue();
        support.ContextTypeId.Should().Be(ContextType.Room);
        support.ContextId.Should().Be("15899");
        support.ContextTitle.Should().Be("Timehouse · 301");

        support.SwitchSupportContext(ConversationContext.Of(ContextType.Room, "15899", "Timehouse · 301")).Should().BeFalse();
        support.SwitchSupportContext(ConversationContext.None).Should().BeFalse();
        support.ContextId.Should().Be("15899");
    }

    [Fact]
    public void StartSupport_admin_khong_tu_mo()
    {
        var act = () => Conversation.StartSupport(_admin, ConversationContext.None, Now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void AddMessage_tang_unread_cho_nguoi_khac_dung_1_lan_va_cap_nhat_preview()
    {
        var c = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);
        var m = Text(c, _customer, "Phòng còn không anh?", id: 100);

        c.AddMessage(m, _customer);

        c.FindMember(2)!.UnreadCount.Should().Be(1);
        c.FindMember(1)!.UnreadCount.Should().Be(0);
        c.LastMessagePreview.Should().Be("Phòng còn không anh?");
        c.LastMessageAt.Should().Be(Now);
        c.LastMessageId.Should().BeNull("LastMessageId chỉ cập nhật sau khi INSERT (OnMessagePersisted)");
    }

    [Fact]
    public void OnMessagePersisted_cap_nhat_LastMessageId_va_con_tro_doc_cua_nguoi_gui()
    {
        var c = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);
        var reply = Text(c, _broker, "Còn em", id: 50);
        c.AddMessage(reply, _broker);
        c.OnMessagePersisted(reply);
        c.FindMember(1)!.UnreadCount.Should().Be(1);

        var m = Text(c, _customer, id: 51);
        c.AddMessage(m, _customer);
        c.OnMessagePersisted(m);

        c.LastMessageId.Should().Be(51);
        c.FindMember(1)!.LastReadMessageId.Should().Be(51);
        c.FindMember(1)!.UnreadCount.Should().Be(0, "người gửi đã đọc mọi tin tới tin mình vừa gửi");
        c.FindMember(2)!.UnreadCount.Should().Be(1);
    }

    [Fact]
    public void OnMessagePersisted_khong_lui_LastMessageId()
    {
        var c = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);
        c.OnMessagePersisted(Text(c, _customer, id: 80));
        c.OnMessagePersisted(Text(c, _customer, id: 70));
        c.LastMessageId.Should().Be(80);
    }

    [Fact]
    public void AddMessage_vao_hoi_thoai_khoa_thi_nem_tru_tin_he_thong()
    {
        var c = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);
        c.Lock();

        var act = () => c.AddMessage(Text(c, _customer), _customer);
        act.Should().Throw<DomainException>().Which.Code.Should().Be(DomainErrors.ConversationLocked);

        var sys = () => c.AddMessage(Message.CreateSystem(c.Id, "Cuộc trò chuyện đã bị khóa", Now), null);
        sys.Should().NotThrow();
    }

    [Theory]
    [InlineData(ParticipantStatus.Restricted)]
    [InlineData(ParticipantStatus.Banned)]
    public void AddMessage_nguoi_gui_bi_han_che_thi_nem(ParticipantStatus status)
    {
        var restricted = Participant(1, AppType.Customer, status);
        var c = Conversation.StartDirect(restricted, _broker, ConversationContext.None, Now);

        var act = () => c.AddMessage(Text(c, restricted), restricted);
        act.Should().Throw<DomainException>().Which.Code.Should().Be(DomainErrors.ParticipantRestricted);
    }

    [Fact]
    public void AddMessage_nguoi_ngoai_thi_nem()
    {
        var c = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);
        var outsider = Participant(3, AppType.Broker);

        var act = () => c.AddMessage(Text(c, outsider), outsider);
        act.Should().Throw<DomainException>().Which.Code.Should().Be(DomainErrors.NotMember);
    }

    [Fact]
    public void AddMessage_admin_giam_sat_khong_gui_duoc_vao_Customer_Broker()
    {
        var c = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);

        var act = () => c.AddMessage(Text(c, _admin), _admin);
        act.Should().Throw<DomainException>().Which.Code.Should().Be(DomainErrors.NotMember);
    }

    [Fact]
    public void AddMessage_admin_khac_gui_vao_hoi_thoai_cua_chung_khong_them_thanh_vien()
    {
        // Quyết định #2: Direct do admin mở là của chung đội admin; admin khác gửi được nhưng Direct giữ đúng 2 thành viên.
        var c = Conversation.StartDirect(_admin, _customer, ConversationContext.None, Now);

        c.AddMessage(Text(c, _admin2), _admin2);

        c.Members.Should().HaveCount(2);
        c.IsMember(_admin2.Id).Should().BeFalse();
        c.FindMember(_customer.Id)!.UnreadCount.Should().Be(1);
        c.FindMember(_admin.Id)!.UnreadCount.Should().Be(1, "admin mở hội thoại vẫn thấy tin của đồng nghiệp là chưa đọc");
    }

    [Fact]
    public void AddMessage_nguoi_dung_mo_lai_hoi_thoai_da_xu_ly_admin_thi_khong()
    {
        var support = Conversation.StartSupport(_customer, ConversationContext.None, Now);
        support.Resolve();
        support.EnsureMember(_admin.Id, Now);
        support.AddMessage(Text(support, _admin), _admin);
        support.StatusId.Should().Be(ConversationStatus.Resolved);

        support.AddMessage(Text(support, _customer), _customer);
        support.StatusId.Should().Be(ConversationStatus.Open);
    }

    [Fact]
    public void AddMessage_tin_bi_gan_co_thi_hoi_thoai_bi_gan_co()
    {
        var c = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);
        var m = Text(c, _broker, "chuyển khoản riêng nhé");
        m.Flag("off_platform_payment");

        c.AddMessage(m, _broker);

        c.IsFlagged.Should().BeTrue();
        c.Unflag();
        c.IsFlagged.Should().BeFalse();
    }

    [Fact]
    public void EnsureMember_Direct_khong_them_duoc_Support_them_duoc_va_khong_trung()
    {
        var direct = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);
        var act = () => direct.EnsureMember(_admin.Id, Now);
        act.Should().Throw<DomainException>().Which.Code.Should().Be(DomainErrors.NotMember);

        var support = Conversation.StartSupport(_customer, ConversationContext.None, Now);
        support.EnsureMember(_admin.Id, Now);
        support.EnsureMember(_admin.Id, Now);
        support.Members.Should().HaveCount(2);
    }

    [Fact]
    public void MarkRead_khong_lui_con_tro_va_khong_am()
    {
        var c = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);
        var member = c.FindMember(2)!;

        member.MarkRead(10, 3).Should().BeTrue();
        member.MarkRead(5, -4).Should().BeTrue();
        member.LastReadMessageId.Should().Be(10);
        member.UnreadCount.Should().Be(0);
        member.MarkRead(10, 0).Should().BeFalse();
    }
}

public sealed class MessageTests
{
    private readonly ChatParticipant _customer = Participant(1, AppType.Customer);
    private readonly ChatParticipant _broker = Participant(2, AppType.Broker);
    private readonly ChatParticipant _admin = Participant(9, AppType.Admin);

    [Fact]
    public void Hide_chi_admin_va_chi_mot_lan()
    {
        var c = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);
        var m = Text(c, _customer);

        var byUser = () => m.Hide(_broker, Now);
        byUser.Should().Throw<DomainException>().Which.Code.Should().Be(DomainErrors.NotAllowed);

        m.Hide(_admin, Now);
        m.StatusId.Should().Be(MessageStatus.HiddenByAdmin);
        m.IsVisible.Should().BeFalse();
        m.IsDeleted.Should().BeFalse("ẩn bởi admin khác thu hồi; UpdatedBy/UpdatedDate do DbContext điền khi lưu");

        var again = () => m.Hide(_admin, Now);
        again.Should().Throw<DomainException>().Which.Code.Should().Be(DomainErrors.AlreadyHandled);
    }

    [Fact]
    public void DeleteBySender_chi_nguoi_gui()
    {
        var c = Conversation.StartDirect(_customer, _broker, ConversationContext.None, Now);
        var m = Text(c, _customer);

        var act = () => m.DeleteBySender(_broker.Id, Now);
        act.Should().Throw<DomainException>();
        m.DeleteBySender(_customer.Id, Now);
        m.StatusId.Should().Be(MessageStatus.DeletedBySender);
        m.IsDeleted.Should().BeTrue();
    }

    [Fact]
    public void Create_kiem_tra_dau_vao()
    {
        var conv = Guid.NewGuid();
        FluentActions.Invoking(() => Message.Create(conv, 1, Guid.Empty, MessageType.Text, "a", null, Now)).Should().Throw<DomainException>();
        FluentActions.Invoking(() => Message.Create(conv, 1, Guid.NewGuid(), MessageType.System, "a", null, Now)).Should().Throw<DomainException>();
        FluentActions.Invoking(() => Message.Create(conv, 1, Guid.NewGuid(), MessageType.Text, "   ", null, Now)).Should().Throw<DomainException>();
        FluentActions.Invoking(() => Message.Create(conv, 1, Guid.NewGuid(), MessageType.Text, new string('a', Message.MaxContentLength + 1), null, Now)).Should().Throw<DomainException>();
        FluentActions.Invoking(() => Message.Create(conv, 1, Guid.NewGuid(), MessageType.Image, null, null, Now)).Should().Throw<DomainException>();

        var ok = Message.Create(conv, 1, Guid.NewGuid(), MessageType.Text, "  xin chào  ", null, Now);
        ok.Content.Should().Be("xin chào");
    }

    [Theory]
    [InlineData(MessageType.Image, "[Ảnh]")]
    [InlineData(MessageType.Video, "[Video]")]
    [InlineData(MessageType.File, "[Tệp]")]
    [InlineData(MessageType.Location, "[Vị trí]")]
    [InlineData(MessageType.RoomCard, "[Thẻ phòng]")]
    [InlineData(MessageType.Appointment, "[Lịch hẹn]")]
    [InlineData(MessageType.Deposit, "[Phiếu đặt cọc]")]
    public void BuildPreview_theo_loai_tin(MessageType type, string expected)
    {
        Message.Create(Guid.NewGuid(), 1, Guid.NewGuid(), type, null, "{}", Now).BuildPreview().Should().Be(expected);
    }

    [Fact]
    public void BuildPreview_cat_200_ky_tu()
    {
        Message.Create(Guid.NewGuid(), 1, Guid.NewGuid(), MessageType.Text, new string('x', 500), null, Now).BuildPreview().Should().HaveLength(200);
    }
}

public sealed class ChatParticipantTests
{
    [Theory]
    [InlineData("0901234812", "090•••• 812")]
    [InlineData("090 123 4812", "090•••• 812")]
    [InlineData("+84 901-234-812", "849•••• 812")]
    [InlineData("123456", "•••")]
    [InlineData("abc", "•••")]
    public void MaskPhone_che_so_dien_thoai(string phone, string expected)
    {
        ChatParticipant.MaskPhone(phone).Should().Be(expected);
    }

    [Fact]
    public void Create_che_so_va_khong_luu_so_that()
    {
        var p = ChatParticipant.Create("u1", "lan.host", AppType.Host, "Nguyễn Thị Lan", null, "0901234812", Now);
        p.PhoneMasked.Should().Be("090•••• 812");
        p.UserName.Should().Be("lan.host");
    }

    [Fact]
    public void UserName_cat_100_ky_tu_va_bo_qua_gia_tri_rong()
    {
        var p = ChatParticipant.Create("u1", new string('a', 150), AppType.Customer, null, null, null, Now);
        p.UserName.Should().HaveLength(100);
        p.DisplayName.Should().Be("Người dùng Phòng Tốt");

        p.UpdateProfile("  ", null, null, null).Should().BeFalse();
        p.UserName.Should().HaveLength(100);
        p.UpdateProfile("moi", "Tên mới", null, null).Should().BeTrue();
        p.UserName.Should().Be("moi");
        p.DisplayName.Should().Be("Tên mới");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Create_tu_choi_UserId_rong(string userId)
    {
        var act = () => ChatParticipant.Create(userId, null, AppType.Customer, null, null, null, Now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Create_tu_choi_UserId_qua_64()
    {
        var act = () => ChatParticipant.Create(new string('1', 65), null, AppType.Customer, null, null, null, Now);
        act.Should().Throw<DomainException>();
    }
}
