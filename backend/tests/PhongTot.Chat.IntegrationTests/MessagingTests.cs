using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using PhongTot.Chat.IntegrationTests.Infrastructure;
using PhongTot.Chat.Repository.Entities;
using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Repository.Repositories;

namespace PhongTot.Chat.IntegrationTests;

/// <summary>US-057 (IT1), US-060 (IT4), US-061 (IT5), quyết định #17 (unread không cộng 2 lần).</summary>
[Collection(ApiCollection.Name)]
public sealed class MessagingTests(ChatApiFactory factory)
{
    private Task<long> CountMessagesAsync(Guid conversationId) =>
        factory.ScalarAsync("SELECT COUNT(*) FROM chat.Messages WHERE ConversationId = @c", ("@c", conversationId));

    private Task<long> UnreadAsync(Guid conversationId, long participantId) =>
        factory.ScalarAsync("SELECT UnreadCount FROM chat.ConversationMembers WHERE ConversationId = @c AND ParticipantId = @p", ("@c", conversationId), ("@p", participantId));

    // ---------- IT1 / US-057 ----------
    [Fact]
    public async Task IT1_gui_trung_ClientMsgId_tuan_tu_chi_tao_1_tin()
    {
        using var customer = await ChatUser.CreateAsync(factory, AppType.Customer);
        using var broker = await ChatUser.CreateAsync(factory, AppType.Broker);
        var conv = await customer.OpenConversationWithAsync(broker);
        var clientMsgId = Guid.NewGuid();

        var first = await (await customer.SendAsync(conv, "Phòng còn không anh?", clientMsgId)).JsonAsync();
        var second = await (await customer.SendAsync(conv, "Phòng còn không anh?", clientMsgId)).JsonAsync();

        second["messageId"]!.GetValue<long>().Should().Be(first["messageId"]!.GetValue<long>());
        first["duplicate"]!.GetValue<bool>().Should().BeFalse();
        second["duplicate"]!.GetValue<bool>().Should().BeTrue();
        (await CountMessagesAsync(conv)).Should().Be(1);
        (await UnreadAsync(conv, broker.ParticipantId)).Should().Be(1, "gửi lại không tăng UnreadCount");
    }

    [Fact]
    public async Task IT1_gui_trung_ClientMsgId_song_song_chi_tao_1_tin()
    {
        using var customer = await ChatUser.CreateAsync(factory, AppType.Customer);
        using var broker = await ChatUser.CreateAsync(factory, AppType.Broker);
        var conv = await customer.OpenConversationWithAsync(broker);
        var clientMsgId = Guid.NewGuid();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => customer.SendAsync(conv, "Gửi song song", clientMsgId)));

        var bodies = new List<string>();
        foreach (var r in responses)
        {
            bodies.Add($"{(int)r.StatusCode} {await r.Content.ReadAsStringAsync()}");
        }

        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.OK, string.Join(" | ", bodies));
        var ids = new List<long>();
        foreach (var r in responses)
        {
            ids.Add((await r.Content.ReadFromJsonAsync<System.Text.Json.Nodes.JsonObject>())!["data"]!["messageId"]!.GetValue<long>());
        }

        ids.Distinct().Should().ContainSingle("mọi lần gửi trả cùng messageId");
        (await CountMessagesAsync(conv)).Should().Be(1);
        (await UnreadAsync(conv, broker.ParticipantId)).Should().Be(1);
    }

    [Fact]
    public async Task IT1_gui_trung_ClientMsgId_qua_Hub_va_REST_chi_tao_1_tin()
    {
        using var customer = await ChatUser.CreateAsync(factory, AppType.Customer);
        using var broker = await ChatUser.CreateAsync(factory, AppType.Broker);
        var conv = await customer.OpenConversationWithAsync(broker);
        var clientMsgId = Guid.NewGuid();

        await using var hub = customer.CreateHub();
        await hub.StartAsync();
        var viaHub = await hub.InvokeAsync<System.Text.Json.Nodes.JsonObject>("SendMessage", new { conversationId = conv, clientMsgId, typeId = "text", content = "qua hub" });
        var viaRest = await customer.SendOkAsync(conv, "qua hub", clientMsgId);

        viaRest.Should().Be(viaHub["messageId"]!.GetValue<long>());
        (await CountMessagesAsync(conv)).Should().Be(1);
    }

    [Fact]
    public async Task ClientMsgId_rong_bi_400()
    {
        using var customer = await ChatUser.CreateAsync(factory, AppType.Customer);
        using var broker = await ChatUser.CreateAsync(factory, AppType.Broker);
        var conv = await customer.OpenConversationWithAsync(broker);

        var response = await customer.SendAsync(conv, "x", Guid.Empty);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ---------- Quyết định #17 ----------
    [Fact]
    public async Task Unread_count_tang_dung_1_moi_tin_va_ve_0_khi_doc()
    {
        using var customer = await ChatUser.CreateAsync(factory, AppType.Customer);
        using var broker = await ChatUser.CreateAsync(factory, AppType.Broker);
        var conv = await customer.OpenConversationWithAsync(broker);

        await customer.SendOkAsync(conv, "tin 1");
        var last = await customer.SendOkAsync(conv, "tin 2");

        (await UnreadAsync(conv, broker.ParticipantId)).Should().Be(2);
        (await UnreadAsync(conv, customer.ParticipantId)).Should().Be(0);
        var badge = await (await broker.Http.GetAsync(new Uri("/api/unread-count", UriKind.Relative))).JsonAsync();
        badge["count"]!.GetValue<int>().Should().Be(2);

        var read = await broker.Http.PostAsJsonAsync($"/api/conversations/{conv}/read", new { lastMessageId = last });
        read.StatusCode.Should().Be(HttpStatusCode.OK);
        (await UnreadAsync(conv, broker.ParticipantId)).Should().Be(0);
    }

    // ---------- IT4 / US-060 ----------
    [Fact]
    public async Task IT4_bi_chan_thi_khong_gui_duoc_REST_va_Hub_bo_chan_thi_gui_duoc()
    {
        using var customer = await ChatUser.CreateAsync(factory, AppType.Customer);
        using var broker = await ChatUser.CreateAsync(factory, AppType.Broker);
        var conv = await customer.OpenConversationWithAsync(broker);
        await broker.SendOkAsync(conv, "Chào chị");

        var block = await customer.Http.PostAsync(new Uri($"/api/blocks/{broker.ParticipantId}?conversationId={conv}", UriKind.Relative), null);
        block.IsSuccessStatusCode.Should().BeTrue(await block.Content.ReadAsStringAsync());
        var before = await CountMessagesAsync(conv);

        // REST
        var rest = await broker.SendAsync(conv, "Chị ơi");
        rest.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await rest.ProblemCodeAsync()).Should().Be("blocked");

        // Hub
        await using (var hub = broker.CreateHub())
        {
            await hub.StartAsync();
            var act = () => hub.InvokeAsync<object>("SendMessage", new { conversationId = conv, clientMsgId = Guid.NewGuid(), typeId = "text", content = "qua hub" });
            (await act.Should().ThrowAsync<HubException>()).Which.Message.Should().Contain("blocked");
        }

        // Người chặn cũng không gửi được cho người bị chặn (chặn hai chiều).
        (await (await customer.SendAsync(conv, "x")).ProblemCodeAsync()).Should().Be("blocked");
        (await CountMessagesAsync(conv)).Should().Be(before, "không lưu tin nào khi bị chặn");

        var unblock = await customer.Http.DeleteAsync(new Uri($"/api/blocks/{broker.ParticipantId}", UriKind.Relative));
        unblock.IsSuccessStatusCode.Should().BeTrue(await unblock.Content.ReadAsStringAsync());
        await broker.SendOkAsync(conv, "Gửi lại được rồi");
        (await CountMessagesAsync(conv)).Should().Be(before + 1);
    }

    [Fact]
    public async Task IT4_khong_chan_duoc_nguoi_khong_cung_hoi_thoai()
    {
        using var customer = await ChatUser.CreateAsync(factory, AppType.Customer);
        using var broker = await ChatUser.CreateAsync(factory, AppType.Broker);
        using var stranger = await ChatUser.CreateAsync(factory, AppType.Broker);
        var conv = await customer.OpenConversationWithAsync(broker);

        var block = await customer.Http.PostAsync(new Uri($"/api/blocks/{stranger.ParticipantId}?conversationId={conv}", UriKind.Relative), null);
        block.IsSuccessStatusCode.Should().BeFalse();
    }

    // ---------- IT5 / US-061 ----------
    [Fact]
    public async Task IT5_sync_tra_du_tin_bi_lo_tang_dan_va_khong_lo_tin_hoi_thoai_khac()
    {
        using var me = await ChatUser.CreateAsync(factory, AppType.Customer);
        using var broker1 = await ChatUser.CreateAsync(factory, AppType.Broker);
        using var broker2 = await ChatUser.CreateAsync(factory, AppType.Broker);
        using var otherCustomer = await ChatUser.CreateAsync(factory, AppType.Customer);
        using var broker3 = await ChatUser.CreateAsync(factory, AppType.Broker);
        var conv1 = await me.OpenConversationWithAsync(broker1);
        var conv2 = await me.OpenConversationWithAsync(broker2);
        var foreign = await otherCustomer.OpenConversationWithAsync(broker3);

        var n = await me.SendOkAsync(conv1, "đã nhận tới đây");

        // Mất mạng: 3 tin mới ở 2 hội thoại của tôi + 1 tin ở hội thoại không liên quan.
        var m1 = await broker1.SendOkAsync(conv1, "tin lỡ 1");
        var m2 = await broker2.SendOkAsync(conv2, "tin lỡ 2");
        await broker3.SendOkAsync(foreign, "không phải của tôi");
        var m3 = await broker1.SendOkAsync(conv1, "tin lỡ 3");

        var sync = await (await me.Http.GetAsync(new Uri($"/api/sync?sinceMessageId={n}", UriKind.Relative))).JsonAsync();
        var ids = sync["messages"]!.AsArray().Select(x => x!["id"]!.GetValue<long>()).ToList();

        ids.Should().Equal(m1, m2, m3);
        sync["hasMore"]!.GetValue<bool>().Should().BeFalse();
        sync["lastMessageId"]!.GetValue<long>().Should().Be(m3);
    }

    [Fact]
    public async Task IT5_sync_qua_500_tin_tra_500_va_hasMore()
    {
        using var me = await ChatUser.CreateAsync(factory, AppType.Customer);
        using var broker = await ChatUser.CreateAsync(factory, AppType.Broker);
        var conv = await me.OpenConversationWithAsync(broker);

        // 501 tin lỡ: chèn thẳng qua IChatDbContext (REST bị giới hạn 20 tin/10 giây).
        await factory.WithScopeAsync(async sp =>
        {
            var repo = sp.GetRequiredService<IMessageRepository>();
            for (var i = 0; i < 501; i++)
            {
                repo.Add(Message.Create(conv, broker.ParticipantId, Guid.NewGuid(), MessageType.Text, $"tin {i}", null, DateTime.UtcNow));
            }

            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync(CancellationToken.None);
            return 0;
        });

        var page1 = await (await me.Http.GetAsync(new Uri("/api/sync?sinceMessageId=0", UriKind.Relative))).JsonAsync();
        var items1 = page1["messages"]!.AsArray().Select(x => x!["id"]!.GetValue<long>()).ToList();
        items1.Should().HaveCount(500).And.BeInAscendingOrder();
        page1["hasMore"]!.GetValue<bool>().Should().BeTrue();

        var page2 = await (await me.Http.GetAsync(new Uri($"/api/sync?sinceMessageId={page1["lastMessageId"]}", UriKind.Relative))).JsonAsync();
        page2["messages"]!.AsArray().Should().ContainSingle();
        page2["hasMore"]!.GetValue<bool>().Should().BeFalse();
    }

    [Fact]
    public async Task IT5_sinceMessageId_am_bi_400()
    {
        using var me = await ChatUser.CreateAsync(factory, AppType.Customer);
        var response = await me.Http.GetAsync(new Uri("/api/sync?sinceMessageId=-1", UriKind.Relative));
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
