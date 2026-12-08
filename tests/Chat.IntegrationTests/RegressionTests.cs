using System.Net;
using Chat.IntegrationTests.Infrastructure;
using Hdy.Common.Enums;

namespace Chat.IntegrationTests;

/// <summary>Hồi quy sau refactor 3 lớp (handoff 20261120-backend-3layer mục 4).</summary>
[Collection(ApiCollection.Name)]
public sealed class RegressionTests(ChatApiFactory factory)
{
    /// <summary>Trước đây SQL ghép chuỗi sinh "ANDNOT EXISTS" → GET /api/admin/counts trả 503 database_unavailable.</summary>
    [Fact]
    public async Task Admin_counts_tra_200_va_dem_dung()
    {
        using var admin = await ChatUser.CreateAsync(factory, AppType.Admin);
        using var customer = await ChatUser.CreateAsync(factory, AppType.Customer);
        using var broker = await ChatUser.CreateAsync(factory, AppType.Broker);

        var before = await (await admin.Http.GetAsync(new Uri("/api/admin/counts", UriKind.Relative))).JsonAsync();

        // Thêm 1 hội thoại Customer↔Broker có tin bị gắn cờ → Monitored +1, Flagged +1.
        var conv = await customer.OpenConversationWithAsync(broker);
        await broker.SendOkAsync(conv, "Chị chuyển khoản riêng cho em nhé");

        var response = await admin.Http.GetAsync(new Uri("/api/admin/counts", UriKind.Relative));
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var after = await response.JsonAsync();

        foreach (var field in new[] { "myInbox", "myInboxUnread", "monitored", "flagged", "openReports" })
        {
            after[field]!.GetValue<int>().Should().BeGreaterThanOrEqualTo(0, field);
        }

        after["monitored"]!.GetValue<int>().Should().BeGreaterThan(before["monitored"]!.GetValue<int>());
        after["flagged"]!.GetValue<int>().Should().BeGreaterThan(before["flagged"]!.GetValue<int>());
    }

    /// <summary>
    /// Index lọc hội thoại admin dùng chung (trước là migration AddConversationsAdminSharedIndex). ADR-0028 bỏ EF migrations:
    /// DB test tạo bằng EnsureCreated từ model → index phải có trong model. (Bỏ test ModelSnapshot vì không còn migration để so.)
    /// </summary>
    [Fact]
    public async Task Index_AdminShared_co_trong_DB()
    {
        (await factory.ScalarAsync(
            "SELECT COUNT(*) FROM sys.indexes WHERE name = N'IX_Conversations_AdminShared' AND object_id = OBJECT_ID(N'dbo.Conversations')"))
            .Should().Be(1);
    }
}
