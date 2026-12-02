using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Repository.Models;
using PhongTot.Chat.Repository.Repositories;
using PhongTot.Chat.Service.Admin.Reports;
using PhongTot.Chat.Service.Common;
using PhongTot.Chat.UnitTests.TestSupport;
using static PhongTot.Chat.UnitTests.TestSupport.Entities;

namespace PhongTot.Chat.UnitTests.Application;

/// <summary>Báo cáo admin (D-038): quyền, kiểm tra khoảng ngày, cách tính thời gian phản hồi.</summary>
public sealed class ReportServiceTests
{
    private static readonly DateTime _now = new(2026, 12, 2, 3, 0, 0, DateTimeKind.Utc);
    private readonly FakeReports _repo = new();
    private readonly ReportService _service;

    public ReportServiceTests() => _service = new ReportService(_repo, new FakeClock(_now));

    private static Actor Admin => ActorOf(Participant(9, AppType.Admin));

    [Fact]
    public async Task Khong_phai_admin_bi_tu_choi()
    {
        var result = await _service.GetSupportAsync(ActorOf(Participant(1, AppType.Customer)), new ReportPeriodQuery(null, null), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error!.Code.Should().Be("admin_only");
    }

    [Fact]
    public async Task Khoang_ngay_nguoc_hoac_qua_dai_bi_tu_choi()
    {
        var reversed = await _service.GetMessageVolumeAsync(Admin, new ReportPeriodQuery(new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 1)), CancellationToken.None);
        reversed.Error!.Code.Should().Be("invalid_period");

        var tooLong = await _service.GetMessageVolumeAsync(Admin, new ReportPeriodQuery(new DateOnly(2025, 1, 1), new DateOnly(2026, 12, 1)), CancellationToken.None);
        tooLong.Error!.Code.Should().Be("period_too_long");
    }

    [Fact]
    public async Task Mac_dinh_30_ngay_gom_ca_hom_nay_tinh_toi_dau_ngay_hom_sau()
    {
        await _service.GetMessageVolumeAsync(Admin, new ReportPeriodQuery(null, new DateOnly(2026, 11, 30)), CancellationToken.None);
        _repo.LastFrom.Should().Be(new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Unspecified));
        _repo.LastTo.Should().Be(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Unspecified));
    }

    [Fact]
    public async Task Ho_tro_tinh_trung_vi_ty_le_va_theo_tung_admin()
    {
        _repo.Support =
        [
            new SupportFirstReplyRow { ConversationId = Guid.NewGuid(), AgentParticipantId = 9, FirstReplyMinutes = 2 },
            new SupportFirstReplyRow { ConversationId = Guid.NewGuid(), AgentParticipantId = 9, FirstReplyMinutes = 4 },
            new SupportFirstReplyRow { ConversationId = Guid.NewGuid(), AgentParticipantId = 10, FirstReplyMinutes = 90 },
            new SupportFirstReplyRow { ConversationId = Guid.NewGuid(), AgentParticipantId = null, FirstReplyMinutes = null },
        ];
        _repo.Agents =
        [
            new SupportAgentActivityRow { ParticipantId = 9, DisplayName = "Thu Hà", MessagesSent = 12, Resolved = 2 },
            new SupportAgentActivityRow { ParticipantId = 10, DisplayName = "Quốc Bảo", MessagesSent = 3, Resolved = 0 },
        ];

        var report = (await _service.GetSupportAsync(Admin, new ReportPeriodQuery(null, null), CancellationToken.None)).Value!;

        report.Conversations.Should().Be(4);
        report.Replied.Should().Be(3);
        report.Unreplied.Should().Be(1);
        report.MedianFirstReplyMinutes.Should().Be(4);
        report.AvgFirstReplyMinutes.Should().Be(32);
        report.RepliedWithin5MinutesPercent.Should().Be(50);
        report.RepliedWithin1HourPercent.Should().Be(50);
        report.Resolved.Should().Be(2);
        report.Agents.Should().HaveCount(2);
        report.Agents[0].Should().Be(new SupportAgentRow(9, "Thu Hà", 2, 3, 12, 2));
        report.Agents[1].FirstReplies.Should().Be(1);
    }

    [Fact]
    public async Task Moi_gioi_tinh_ty_le_tra_loi_va_thoi_gian_trung_binh_co_trong_so()
    {
        _repo.Responders =
        [
            new ResponderRow { ParticipantId = 2, DisplayName = "Tuấn", AppTypeId = AppType.Broker, Received = 4, Replied = 3, AvgFirstReplyMinutes = 10 },
            new ResponderRow { ParticipantId = 3, DisplayName = "Lan", AppTypeId = AppType.Host, Received = 1, Replied = 1, AvgFirstReplyMinutes = 50 },
        ];

        var report = (await _service.GetRespondersAsync(Admin, new ReportPeriodQuery(null, null), CancellationToken.None)).Value!;

        report.Received.Should().Be(5);
        report.Replied.Should().Be(4);
        report.ReplyRatePercent.Should().Be(80);
        report.AvgFirstReplyMinutes.Should().Be(20);
        report.Rows[0].Unreplied.Should().Be(1);
        report.Rows[0].ReplyRatePercent.Should().Be(75);
    }

    private sealed class FakeReports : IReportRepository
    {
        public DateTime LastFrom { get; private set; }

        public DateTime LastTo { get; private set; }

        public IReadOnlyList<SupportFirstReplyRow> Support { get; set; } = [];

        public IReadOnlyList<SupportAgentActivityRow> Agents { get; set; } = [];

        public IReadOnlyList<ResponderRow> Responders { get; set; } = [];

        public Task<MessageVolumeReport> GetMessageVolumeAsync(DateTime from, DateTime to, CancellationToken ct)
        {
            (LastFrom, LastTo) = (from, to);
            return Task.FromResult(new MessageVolumeReport(new MessageVolumeTotals(), [], []));
        }

        public Task<IReadOnlyList<SupportFirstReplyRow>> GetSupportFirstRepliesAsync(DateTime from, DateTime to, CancellationToken ct) => Task.FromResult(Support);

        public Task<IReadOnlyList<SupportAgentActivityRow>> GetSupportAgentActivityAsync(DateTime from, DateTime to, CancellationToken ct) => Task.FromResult(Agents);

        public Task<IReadOnlyList<ResponderRow>> GetRespondersAsync(DateTime from, DateTime to, int take, CancellationToken ct) => Task.FromResult(Responders);

        public Task<BacklogReport> GetBacklogAsync(int minWaitMinutes, int take, CancellationToken ct) =>
            Task.FromResult(new BacklogReport(new BacklogSummary(), []));

        public Task<ModerationReport> GetModerationAsync(DateTime from, DateTime to, CancellationToken ct) =>
            Task.FromResult(new ModerationReport(new ModerationTotals(), [], [], [], []));
    }
}
