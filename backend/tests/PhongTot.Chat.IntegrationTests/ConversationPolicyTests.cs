using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using PhongTot.Chat.IntegrationTests.Infrastructure;
using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Repository.ValueObjects;

namespace PhongTot.Chat.IntegrationTests;

/// <summary>US-058 (IT2), US-059 (IT3), quyết định #2/#13 (hội thoại admin của chung đội), admin giám sát chỉ đọc.</summary>
[Collection(ApiCollection.Name)]
public sealed class ConversationPolicyTests(ChatApiFactory factory)
{
    private static Task<HttpResponseMessage> AdminStartAsync(ChatUser admin, long target, string? firstMessage = "Chào anh/chị, Phòng Tốt Hỗ trợ xin nghe") =>
        admin.Http.PostAsJsonAsync("/api/admin/conversations", new { targetParticipantId = target, contextTypeId = "none", firstMessage, clientMsgId = Guid.NewGuid() });

    // ---------- IT2 / US-058 ----------
    [Fact]
    public async Task IT2_Customer_khong_tao_duoc_hoi_thoai_voi_Host()
    {
        using var customer = await ChatUser.CreateAsync(factory, AppType.Customer);
        using var host = await ChatUser.CreateAsync(factory, AppType.Host);

        var response = await customer.StartConversationAsync(host.ParticipantId);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await response.ProblemCodeAsync()).Should().Be("policy_denied");
        var pairKey = PairKey.Create(customer.ParticipantId, host.ParticipantId, ConversationContext.None).Value;
        (await factory.ScalarAsync("SELECT COUNT(*) FROM chat.Conversations WHERE PairKey = @k", ("@k", pairKey))).Should().Be(0);
        (await factory.ScalarAsync(
            "SELECT COUNT(*) FROM chat.ConversationMembers WHERE ParticipantId IN (@a, @b)",
            ("@a", customer.ParticipantId),
            ("@b", host.ParticipantId))).Should().Be(0, "không có bản ghi hội thoại mới");
    }

    [Fact]
    public async Task IT2_Host_cung_khong_tao_duoc_hoi_thoai_voi_Customer()
    {
        using var customer = await ChatUser.CreateAsync(factory, AppType.Customer);
        using var host = await ChatUser.CreateAsync(factory, AppType.Host);

        var response = await host.StartConversationAsync(customer.ParticipantId);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await response.ProblemCodeAsync()).Should().Be("policy_denied");
    }

    [Theory]
    [InlineData(AppType.Customer, AppType.Customer)]
    [InlineData(AppType.Broker, AppType.Broker)]
    [InlineData(AppType.Host, AppType.Host)]
    public async Task IT2_cung_vai_tro_khong_nhan_1_1(AppType a, AppType b)
    {
        using var userA = await ChatUser.CreateAsync(factory, a);
        using var userB = await ChatUser.CreateAsync(factory, b);
        var response = await userA.StartConversationAsync(userB.ParticipantId);
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(AppType.Customer, AppType.Broker)]
    [InlineData(AppType.Broker, AppType.Customer)]
    [InlineData(AppType.Broker, AppType.Host)]
    [InlineData(AppType.Host, AppType.Broker)]
    public async Task Cap_duoc_phep_mo_duoc_va_mo_lai_ra_cung_hoi_thoai(AppType a, AppType b)
    {
        using var userA = await ChatUser.CreateAsync(factory, a);
        using var userB = await ChatUser.CreateAsync(factory, b);

        var first = await userA.OpenConversationWithAsync(userB);
        var again = await userB.OpenConversationWithAsync(userA);

        again.Should().Be(first, "PairKey không phụ thuộc ai mở trước");
    }

    [Fact]
    public async Task Nguoi_dung_khong_goi_duoc_API_admin()
    {
        using var customer = await ChatUser.CreateAsync(factory, AppType.Customer);
        using var broker = await ChatUser.CreateAsync(factory, AppType.Broker);

        var response = await AdminStartAsync(customer, broker.ParticipantId);
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Khai man X-App-Type = PFW khi không có role Work.
        using var spoof = new HttpRequestMessage(HttpMethod.Get, "/api/admin/counts");
        spoof.Headers.Authorization = customer.Http.DefaultRequestHeaders.Authorization;
        spoof.Headers.Add("X-App-Type", "PFW");
        using var raw = factory.CreateClient();
        (await raw.SendAsync(spoof)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // ---------- IT3 / US-059 ----------
    [Theory]
    [InlineData(AppType.Customer)]
    [InlineData(AppType.Broker)]
    [InlineData(AppType.Host)]
    public async Task IT3_Admin_tao_duoc_hoi_thoai_voi_ca_3_vai_tro_co_tin_dau_va_audit(AppType role)
    {
        using var admin = await ChatUser.CreateAsync(factory, AppType.Admin);
        using var target = await ChatUser.CreateAsync(factory, role);

        var result = await (await AdminStartAsync(admin, target.ParticipantId)).JsonAsync();

        var conversationId = result["conversation"]!["id"]!.GetValue<Guid>();
        result["created"]!.GetValue<bool>().Should().BeTrue();
        result["firstMessage"]!["messageId"]!.GetValue<long>().Should().BePositive();
        (await factory.ScalarAsync("SELECT COUNT(*) FROM chat.Messages WHERE ConversationId = @c", ("@c", conversationId))).Should().Be(1);
        (await factory.ScalarAsync(
            "SELECT COUNT(*) FROM chat.AdminAuditLogs WHERE AdminParticipantId = @a AND TargetId = @t",
            ("@a", admin.ParticipantId),
            ("@t", conversationId.ToString("D")))).Should().BeGreaterThan(0, "mọi thao tác admin ghi AdminAuditLogs");

        // Người nhận thấy hội thoại và tin; đếm chưa đọc = 1.
        var unread = await (await target.Http.GetAsync(new Uri("/api/unread-count", UriKind.Relative))).JsonAsync();
        unread["count"]!.GetValue<int>().Should().Be(1);

        // Gọi lại lần 2 → cùng hội thoại.
        var again = await (await AdminStartAsync(admin, target.ParticipantId, firstMessage: null)).JsonAsync();
        again["conversation"]!["id"]!.GetValue<Guid>().Should().Be(conversationId);
        again["created"]!.GetValue<bool>().Should().BeFalse();
    }

    /// <summary>Quyết định #23 (BUG-004): tạo mới → 201 Created, dùng lại hội thoại cũ → 200.</summary>
    [Fact]
    public async Task IT3_Admin_tao_moi_tra_201_dung_lai_tra_200()
    {
        using var admin = await ChatUser.CreateAsync(factory, AppType.Admin);
        using var target = await ChatUser.CreateAsync(factory, AppType.Host);

        var created = await AdminStartAsync(admin, target.ParticipantId);
        created.StatusCode.Should().Be(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());

        var reused = await AdminStartAsync(admin, target.ParticipantId, firstMessage: null);
        reused.StatusCode.Should().Be(HttpStatusCode.OK, await reused.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task IT3_Quyet_dinh_13_hai_admin_khac_nhau_dung_lai_cung_hoi_thoai()
    {
        using var admin1 = await ChatUser.CreateAsync(factory, AppType.Admin);
        using var admin2 = await ChatUser.CreateAsync(factory, AppType.Admin);
        using var host = await ChatUser.CreateAsync(factory, AppType.Host);

        var first = await (await AdminStartAsync(admin1, host.ParticipantId)).JsonAsync();
        var second = await (await AdminStartAsync(admin2, host.ParticipantId)).JsonAsync();

        var id = first["conversation"]!["id"]!.GetValue<Guid>();
        second["conversation"]!["id"]!.GetValue<Guid>().Should().Be(id);
        second["created"]!.GetValue<bool>().Should().BeFalse();
        second["firstMessage"]!["messageId"]!.GetValue<long>().Should().BePositive("admin 2 gửi được vào hội thoại của chung đội");
        (await factory.ScalarAsync("SELECT COUNT(*) FROM chat.ConversationMembers WHERE ConversationId = @c", ("@c", id)))
            .Should().Be(2, "Direct giữ đúng 2 thành viên (quyết định #2)");
        (await factory.ScalarAsync("SELECT COUNT(*) FROM chat.Conversations WHERE PairKey = @k", ("@k", $"0:{host.ParticipantId}:0:")))
            .Should().Be(1);
    }

    [Fact]
    public async Task Admin_khong_mo_1_1_voi_admin()
    {
        using var admin1 = await ChatUser.CreateAsync(factory, AppType.Admin);
        using var admin2 = await ChatUser.CreateAsync(factory, AppType.Admin);

        var response = await AdminStartAsync(admin1, admin2.ParticipantId);
        response.IsSuccessStatusCode.Should().BeFalse();
    }

    // ---------- Admin giám sát Customer↔Broker: chỉ đọc ----------
    [Fact]
    public async Task Admin_giam_sat_doc_duoc_nhung_khong_gui_duoc_vao_Customer_Broker()
    {
        using var customer = await ChatUser.CreateAsync(factory, AppType.Customer);
        using var broker = await ChatUser.CreateAsync(factory, AppType.Broker);
        using var admin = await ChatUser.CreateAsync(factory, AppType.Admin);
        var conv = await customer.OpenConversationWithAsync(broker);
        await customer.SendOkAsync(conv, "Phòng còn không anh?");

        var messages = await (await admin.Http.GetAsync(new Uri($"/api/conversations/{conv}/messages", UriKind.Relative))).JsonAsync();
        messages["items"]!.AsArray().Should().ContainSingle("admin giám sát đọc được");

        var rest = await admin.SendAsync(conv, "Admin chen vào");
        rest.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await rest.ProblemCodeAsync()).Should().Be("policy_denied");

        await using (var hub = admin.CreateHub())
        {
            await hub.StartAsync();
            var act = () => hub.InvokeAsync<JsonObject>("SendMessage", new { conversationId = conv, clientMsgId = Guid.NewGuid(), typeId = "text", content = "qua hub" });
            (await act.Should().ThrowAsync<HubException>()).Which.Message.Should().Contain("policy_denied");
        }

        (await factory.ScalarAsync("SELECT COUNT(*) FROM chat.Messages WHERE ConversationId = @c", ("@c", conv))).Should().Be(1);
        (await factory.ScalarAsync("SELECT COUNT(*) FROM chat.ConversationMembers WHERE ConversationId = @c", ("@c", conv))).Should().Be(2);
    }

    /// <summary>Quyết định #27 (S-02): bị cấm → mọi request chat 403 participant_banned (kể cả khi actor đang được cache); bị hạn chế → đọc được, không gửi được.</summary>
    [Fact]
    public async Task Bi_cam_thi_403_participant_banned_bi_han_che_van_doc_nhung_khong_gui()
    {
        using var admin = await ChatUser.CreateAsync(factory, AppType.Admin);
        using var customer = await ChatUser.CreateAsync(factory, AppType.Customer);
        using var broker = await ChatUser.CreateAsync(factory, AppType.Broker);
        var conv = await customer.OpenConversationWithAsync(broker);
        await broker.SendOkAsync(conv, "Chào chị");

        var restrict = await admin.Http.PostAsJsonAsync($"/api/admin/participants/{customer.ParticipantId}/restrict", new { statusId = "restricted", reason = "IT" });
        restrict.IsSuccessStatusCode.Should().BeTrue(await restrict.Content.ReadAsStringAsync());
        (await customer.Http.GetAsync(new Uri($"/api/conversations/{conv}/messages", UriKind.Relative))).StatusCode.Should().Be(HttpStatusCode.OK);
        var send = await customer.SendAsync(conv, "vẫn gửi?");
        send.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await send.ProblemCodeAsync()).Should().Be("participant_restricted");

        var ban = await admin.Http.PostAsJsonAsync($"/api/admin/participants/{customer.ParticipantId}/restrict", new { statusId = "banned", reason = "IT" });
        ban.IsSuccessStatusCode.Should().BeTrue(await ban.Content.ReadAsStringAsync());
        var read = await customer.Http.GetAsync(new Uri($"/api/conversations/{conv}/messages", UriKind.Relative));
        read.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await read.ProblemCodeAsync()).Should().Be("participant_banned");
    }

    [Fact]
    public async Task Nguoi_ngoai_khong_doc_duoc_hoi_thoai()
    {
        using var customer = await ChatUser.CreateAsync(factory, AppType.Customer);
        using var broker = await ChatUser.CreateAsync(factory, AppType.Broker);
        using var outsider = await ChatUser.CreateAsync(factory, AppType.Broker);
        var conv = await customer.OpenConversationWithAsync(broker);
        await customer.SendOkAsync(conv, "riêng tư");

        (await outsider.Http.GetAsync(new Uri($"/api/conversations/{conv}/messages", UriKind.Relative))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await outsider.SendAsync(conv, "chen ngang")).IsSuccessStatusCode.Should().BeFalse();
    }
}
