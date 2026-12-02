using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.IntegrationTests.Infrastructure;

/// <summary>Một người dùng test: JWT riêng, HttpClient có Authorization + X-App-Type, participant đã được tạo.</summary>
public sealed class ChatUser : IDisposable
{
    private readonly ChatApiFactory _factory;

    private ChatUser(ChatApiFactory factory, string userId, AppType app, string token)
    {
        _factory = factory;
        UserId = userId;
        App = app;
        Token = token;
        Http = factory.CreateClient();
        Http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        Http.DefaultRequestHeaders.Add("X-App-Type", AppCode);
    }

    public string UserId { get; }

    public AppType App { get; }

    public string AppCode => PhongTotApps.ToCode(App);

    public string Token { get; }

    public HttpClient Http { get; }

    public long ParticipantId { get; private set; }

    /// <summary>Tạo người dùng mới (UserId ngẫu nhiên) và gọi 1 request để API tự tạo ChatParticipant từ JWT.</summary>
    public static async Task<ChatUser> CreateAsync(ChatApiFactory factory, AppType app, TimeSpan? tokenLifetime = null)
    {
        var userId = $"it-{app}-{Guid.NewGuid():N}".ToLowerInvariant();
        var user = new ChatUser(factory, userId, app, TestTokens.Create(userId, app, $"IT {app}", tokenLifetime));
        var response = await user.Http.GetAsync(new Uri("/api/unread-count", UriKind.Relative));
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        user.ParticipantId = await factory.ParticipantIdAsync(userId, app);
        return user;
    }

    public Task<HttpResponseMessage> StartConversationAsync(long targetParticipantId) =>
        Http.PostAsJsonAsync("/api/conversations", new { targetParticipantId, contextTypeId = "none" });

    /// <summary>Mở hội thoại 1-1 (phải thành công) và trả Id.</summary>
    public async Task<Guid> OpenConversationWithAsync(ChatUser target)
    {
        var response = await StartConversationAsync(target.ParticipantId);
        var body = await response.Content.ReadAsStringAsync();
        response.IsSuccessStatusCode.Should().BeTrue(body);
        return JsonNode.Parse(body)!["data"]!["id"]!.GetValue<Guid>();
    }

    public Task<HttpResponseMessage> SendAsync(Guid conversationId, string content, Guid? clientMsgId = null) =>
        Http.PostAsJsonAsync($"/api/conversations/{conversationId}/messages", new { clientMsgId = clientMsgId ?? Guid.NewGuid(), typeId = "text", content });

    /// <summary>Gửi tin (phải thành công) và trả messageId.</summary>
    public async Task<long> SendOkAsync(Guid conversationId, string content, Guid? clientMsgId = null)
    {
        var response = await SendAsync(conversationId, content, clientMsgId);
        var body = await response.Content.ReadAsStringAsync();
        response.IsSuccessStatusCode.Should().BeTrue(body);
        return JsonNode.Parse(body)!["data"]!["messageId"]!.GetValue<long>();
    }

    /// <summary>Kết nối Hub qua TestServer (long polling; token qua AccessTokenProvider, app qua query như client thật).</summary>
    public HubConnection CreateHub() =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(_factory.Server.BaseAddress, $"hubs/chat?app={AppCode}"), o =>
            {
                o.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                o.Transports = HttpTransportType.LongPolling;
                o.AccessTokenProvider = () => Task.FromResult<string?>(Token);
            })
            .Build();

    public void Dispose() => Http.Dispose();
}

/// <summary>Đọc response theo mẫu chung ResponseDto { isSuccess, statusCode, errorCode, message, data, errors, traceId }.</summary>
public static class HttpAssertions
{
    public static async Task<string?> ProblemCodeAsync(this HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(body)?["errorCode"]?.GetValue<string>();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static async Task<JsonNode> JsonAsync(this HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        response.IsSuccessStatusCode.Should().BeTrue($"{(int)response.StatusCode}: {body}");
        var root = JsonNode.Parse(body)!;
        root["isSuccess"]!.GetValue<bool>().Should().BeTrue(body);
        return root["data"]!;
    }
}
