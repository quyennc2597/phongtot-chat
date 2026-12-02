using System.Text.Json.Nodes;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using PhongTot.Chat.IntegrationTests.Infrastructure;
using PhongTot.Chat.Repository.Enums;

namespace PhongTot.Chat.IntegrationTests;

/// <summary>US-062 (IT6) — token hết hạn thì Hub ngắt; realtime cơ bản (US-020, US-028).</summary>
[Collection(ApiCollection.Name)]
public sealed class HubTests(ChatApiFactory factory)
{
    /// <summary>
    /// Quyết định #34: giữ CloseOnAuthenticationExpiration (#29) → khi token hết hạn, server phát <c>forceLogout {reason:"token_expired"}</c>
    /// (nếu client còn gọi Hub) và/hoặc đóng kết nối. Test chấp nhận cả hai đường, bắt buộc: kết nối bị đóng, tin không lưu.
    /// </summary>
    [Fact]
    public async Task IT6_token_het_han_thi_forceLogout_hoac_ngat_ket_noi_va_khong_luu_tin()
    {
        using var customer = await ChatUser.CreateAsync(factory, AppType.Customer, tokenLifetime: TimeSpan.FromSeconds(4));
        using var broker = await ChatUser.CreateAsync(factory, AppType.Broker);
        var conv = await broker.OpenConversationWithAsync(customer);

        await using var hub = customer.CreateHub();
        var closed = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var forceLogout = new TaskCompletionSource<JsonObject>(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.Closed += ex =>
        {
            closed.TrySetResult(ex);
            return Task.CompletedTask;
        };
        hub.On<JsonObject>("forceLogout", e => forceLogout.TrySetResult(e));
        await hub.StartAsync();

        // Còn hạn: gọi được.
        await hub.InvokeAsync("Typing", conv);

        await Task.Delay(TimeSpan.FromSeconds(5));
        var clientMsgId = Guid.NewGuid();
        if (hub.State == HubConnectionState.Connected)
        {
            var act = () => hub.InvokeAsync<JsonObject>("SendMessage", new { conversationId = conv, clientMsgId, typeId = "text", content = "sau khi hết hạn" });
            var thrown = await act.Should().ThrowAsync<Exception>("token đã hết hạn thì không gửi được");
            if (thrown.Which is HubException hubError)
            {
                hubError.Message.Should().Contain("token_expired");
                (await forceLogout.Task.WaitAsync(TimeSpan.FromSeconds(5)))["reason"]!.GetValue<string>().Should().Be("token_expired");
            }
        }

        // Kết nối phải bị đóng phía server (quá 30 giây → TimeoutException).
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(30));
        hub.State.Should().Be(HubConnectionState.Disconnected);
        (await factory.ScalarAsync("SELECT COUNT(*) FROM chat.Messages WHERE ClientMsgId = @m", ("@m", clientMsgId))).Should().Be(0, "tin không được lưu");
    }

    [Fact]
    public async Task IT6_token_het_han_tu_truoc_thi_khong_ket_noi_duoc()
    {
        using var customer = await ChatUser.CreateAsync(factory, AppType.Customer);
        var expired = TestTokens.Create(customer.UserId, AppType.Customer, lifetime: TimeSpan.FromMinutes(-5));
        using var request = new HttpRequestMessage(HttpMethod.Post, "/hubs/chat/negotiate?negotiateVersion=1&app=PFR");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", expired);
        using var client = factory.CreateClient();

        var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Gui_qua_Hub_nguoi_nhan_nhan_realtime_su_kien_message()
    {
        using var customer = await ChatUser.CreateAsync(factory, AppType.Customer);
        using var broker = await ChatUser.CreateAsync(factory, AppType.Broker);
        var conv = await customer.OpenConversationWithAsync(broker);

        await using var brokerHub = broker.CreateHub();
        var received = new TaskCompletionSource<JsonObject>(TaskCreationOptions.RunContinuationsAsynchronously);
        brokerHub.On<JsonObject>("message", m => received.TrySetResult(m));
        await brokerHub.StartAsync();

        await using var customerHub = customer.CreateHub();
        await customerHub.StartAsync();
        var clientMsgId = Guid.NewGuid();
        var sent = await customerHub.InvokeAsync<JsonObject>("SendMessage", new { conversationId = conv, clientMsgId, typeId = "text", content = "Phòng còn không anh?" });

        // broker phải nhận sự kiện "message" (quá 10 giây → TimeoutException).
        var message = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        message["id"]!.GetValue<long>().Should().Be(sent["messageId"]!.GetValue<long>());
        message["clientMsgId"]!.GetValue<Guid>().Should().Be(clientMsgId);
        message["content"]!.GetValue<string>().Should().Be("Phòng còn không anh?");
    }

    [Fact]
    public async Task X_App_Type_khong_co_role_bi_403_app_not_allowed()
    {
        using var customer = await ChatUser.CreateAsync(factory, AppType.Customer);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/unread-count");
        request.Headers.Authorization = customer.Http.DefaultRequestHeaders.Authorization;
        request.Headers.Add("X-App-Type", "PFP");
        using var client = factory.CreateClient();

        var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Forbidden);
        (await response.ProblemCodeAsync()).Should().Be("app_not_allowed");
    }
}
