using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using PhongTot.Chat.IntegrationTests.Infrastructure;
using PhongTot.Chat.Repository.Context;
using PhongTot.Chat.Repository.Enums;

namespace PhongTot.Chat.IntegrationTests;

/// <summary>Hồi quy sau refactor 3 lớp (handoff 20261120-backend-3layer mục 4).</summary>
[Collection(ApiCollection.Name)]
public sealed class RegressionTests(ChatApiFactory factory)
{
    private const string AdminSharedMigration = "20261120085302_AddConversationsAdminSharedIndex";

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

    [Fact]
    public async Task Migration_AddConversationsAdminSharedIndex_da_ap_va_tao_index()
    {
        (await factory.ScalarAsync(
            "SELECT COUNT(*) FROM chat.__EFMigrationsHistory WHERE MigrationId = @m",
            ("@m", AdminSharedMigration))).Should().Be(1);

        (await factory.ScalarAsync(
            "SELECT COUNT(*) FROM sys.indexes WHERE name = N'IX_Conversations_AdminShared' AND object_id = OBJECT_ID(N'chat.Conversations')"))
            .Should().Be(1);

        var pending = await factory.WithServiceAsync<ChatDbContext, IReadOnlyList<string>>(async db => (await db.Database.GetPendingMigrationsAsync()).ToList());
        pending.Should().BeEmpty();
    }

    /// <summary>Tương đương <c>dotnet ef migrations has-pending-model-changes</c>: model hiện tại khớp snapshot của migration cuối.</summary>
    [Fact]
    public async Task Model_khong_con_thay_doi_chua_co_migration()
    {
        var differences = await factory.WithServiceAsync<ChatDbContext, IReadOnlyList<string>>(db =>
        {
            var snapshot = db.GetService<IMigrationsAssembly>().ModelSnapshot?.Model
                ?? throw new InvalidOperationException("Không có ModelSnapshot.");
            if (snapshot is IMutableModel mutable)
            {
                snapshot = mutable.FinalizeModel();
            }

            snapshot = db.GetService<IModelRuntimeInitializer>().Initialize(snapshot);
            var diffs = db.GetService<IMigrationsModelDiffer>()
                .GetDifferences(snapshot.GetRelationalModel(), db.GetService<IDesignTimeModel>().Model.GetRelationalModel());
            return Task.FromResult<IReadOnlyList<string>>(diffs.Select(d => d.ToString() ?? d.GetType().Name).ToList());
        });

        differences.Should().BeEmpty("mọi thay đổi model phải có migration");
    }
}
