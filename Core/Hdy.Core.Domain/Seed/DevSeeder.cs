using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Hdy.Common.Enums;
using Hdy.Domain.Context;
using Hdy.Domain.Entities;
using Hdy.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Hdy.Domain.Seed;

/// <summary>
/// Dữ liệu mẫu cho môi trường Development — đúng tên và nội dung 6 mockup (PROMPT mục 14).
/// Idempotent: đã có participant "seed-*" thì bỏ qua. KHÔNG gọi ở Production.
/// Bảng UserId ↔ người: docs/DATA_MODEL.md (dùng với /dev/token).
/// </summary>
public static class DevSeeder
{
    public const string SeedUserPrefix = "seed-";

    /// <summary>Giờ Việt Nam (UTC+7, không có giờ mùa hè) — mockup ghi giờ địa phương.</summary>
    private static readonly TimeSpan _vietnamOffset = TimeSpan.FromHours(7);

    /// <summary>Giữ nguyên chữ tiếng Việt trong Payload JSON (không escape) cho dễ đọc khi debug.</summary>
    private static readonly JsonSerializerOptions _payloadJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// Development / integration test: DB trống → tạo schema từ entity (EnsureCreated; KHÔNG có EF migrations — D-039),
    /// rồi seed (nếu <paramref name="seedDevData"/>). DB đã có bảng thì giữ nguyên — thay đổi schema chạy script dbchanglog/.
    /// </summary>
    public static async Task InitializeChatDatabaseAsync(this IServiceProvider services, bool seedDevData, CancellationToken ct)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ChatDbContext>();
        await db.Database.EnsureCreatedAsync(ct);
        if (seedDevData)
        {
            var clock = scope.ServiceProvider.GetService<TimeProvider>() ?? TimeProvider.System;
            await SeedAsync(db, clock.GetUtcNow().UtcDateTime, ct);
        }
    }

    /// <summary>
    /// Câu hỏi gợi ý mặc định (trước đây viết cứng ở web chat) — chạy cả với DB đã seed từ trước; bỏ qua nếu đã có câu hỏi gợi ý.
    /// Admin sửa / thêm ở trang "Mẫu tin" → tab "Câu hỏi gợi ý".
    /// </summary>
    private static async Task SeedQuickQuestionsAsync(ChatDbContext db, CancellationToken ct)
    {
        if (!await db.MessageTemplates.AnyAsync(t => t.TypeId == TemplateKind.QuickQuestion, ct))
        {
            string[] customer = ["Còn phòng trống không ạ?", "Giá điện nước?", "Có chỗ để xe không?", "Đặt cọc"];
            for (var i = 0; i < customer.Length; i++)
            {
                db.MessageTemplates.Add(MessageTemplate.Create(customer[i], customer[i], AppType.Customer, i + 1, TemplateKind.QuickQuestion));
            }
        }

        // Lời chào mặc định (bên chào = TargetAppTypeId); {ten} = tên người mở chat.
        if (!await db.MessageTemplates.AnyAsync(t => t.TypeId == TemplateKind.Greeting && t.OwnerParticipantId == null, ct))
        {
            db.MessageTemplates.AddRange(
                MessageTemplate.Create("Phòng Tốt Hỗ trợ", "Chào {ten}! Phòng Tốt Hỗ trợ có thể giúp gì cho bạn? Bạn cứ nhắn câu hỏi, nhân viên sẽ trả lời sớm nhất.", AppType.Admin, 1, TemplateKind.Greeting),
                MessageTemplate.Create("Môi giới", "Chào {ten}, cảm ơn bạn đã quan tâm phòng. Bạn cần mình tư vấn thêm gì không ạ?", AppType.Broker, 2, TemplateKind.Greeting),
                MessageTemplate.Create("Chủ nhà", "Chào {ten}, mình là chủ nhà. Bạn cần hỏi gì về phòng cứ nhắn mình nhé.", AppType.Host, 3, TemplateKind.Greeting));
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>Seed dữ liệu mẫu. Trả về false nếu đã seed trước đó.</summary>
    public static async Task<bool> SeedAsync(ChatDbContext db, DateTime utcNow, CancellationToken ct)
    {
        await SeedQuickQuestionsAsync(db, ct);
        if (await db.Participants.AnyAsync(p => p.UserId.StartsWith(SeedUserPrefix), ct))
        {
            return false;
        }

        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(
            async token =>
            {
                db.ChangeTracker.Clear();
                await using var tx = await db.Database.BeginTransactionAsync(token);
                var scenario = new Scenario(db, utcNow);
                await scenario.RunAsync(token);
                await tx.CommitAsync(token);
            },
            ct);
        return true;
    }

    private sealed class Scenario(ChatDbContext db, DateTime utcNow)
    {
        private const string Suha = "Suha Home Phú Mỹ - Nam Từ Liêm";
        private const string SuhaP402 = "Suha Home Phú Mỹ · P.402";
        private const string FriendsTeam = "Friends Team Quan Nhân - Thanh Xuân";
        private const string TaHome = "TA Home Trần Điền - Thanh Xuân";
        private const string BpHome = "BP Home Mỹ Đình - Nam Từ Liêm";
        private const string RoomP402 = "suha-phu-my-p402";

        private readonly Dictionary<Guid, List<Message>> _messages = [];

        /// <summary>
        /// "Hôm nay" của kịch bản (ngày VN). Nếu seed trước 17:05 giờ VN thì lùi về hôm qua
        /// để không có tin nào ở tương lai (tin muộn nhất trong mockup là 16:59).
        /// </summary>
        private readonly DateTime _today = ComputeAnchorDay(utcNow);

        public async Task RunAsync(CancellationToken ct)
        {
            // ---- Participants (PROMPT mục 14) ----
            var tuan = Person("seed-broker-tuan", "tuan.broker", AppType.Broker, "Nguyễn Minh Tuấn", "0912345678");
            var thuHaBroker = Person("seed-broker-thuha", "thuha.broker", AppType.Broker, "Trần Thu Hà", "0987654321");
            var nam = Person("seed-broker-nam", "nam.broker", AppType.Broker, "Lê Văn Nam", "0905111222");
            var baoBroker = Person("seed-quocbao", "quocbao", AppType.Broker, "Phạm Quốc Bảo", "0861234431");
            var hoangAnh = Person("seed-customer-hoanganh", "hoanganh", AppType.Customer, "Hoàng Anh", "0977000111");
            var ngocMai = Person("seed-customer-ngocmai", "ngocmai", AppType.Customer, "Ngọc Mai", "0966000222");
            var ducHuy = Person("seed-customer-duchuy", "duchuy", AppType.Customer, "Đức Huy", "0355000333");
            var lan = Person("seed-host-lan", "lan.host", AppType.Host, "Nguyễn Thị Lan", "0901234812");
            var baoHost = Person("seed-quocbao", "quocbao", AppType.Host, "Phạm Quốc Bảo", "0861234431");
            Person("seed-host-thanhthu", "thanhthu.host", AppType.Host, "Vũ Thanh Thu", "0941234270");
            var staff = Person("seed-admin-thuha", "thuha.admin", AppType.Admin, "Thu Hà", null);

            // Nhân viên hỗ trợ thứ hai: kiểm thử hội thoại "của chung đội admin" (#2/#13) từ góc nhìn admin khác.
            Person("seed-admin-minhanh", "minhanh.admin", AppType.Admin, "Minh Anh", null);
            await db.SaveChangesAsync(ct);

            await SeedCustomerInboxAsync(tuan, thuHaBroker, nam, baoBroker, hoangAnh, staff, ct);
            await SeedHostDealAsync(tuan, lan, ct);
            await SeedAdminInboxAsync(tuan, thuHaBroker, hoangAnh, ngocMai, lan, baoHost, staff, ct);
            await SeedFlaggedAsync(nam, baoBroker, ngocMai, ducHuy, ct);

            // ---- Mẫu tin admin (mục 6.1) ----
            db.MessageTemplates.AddRange(
                MessageTemplate.Create(
                    "Nhắc đặt cọc qua app",
                    "Chào anh/chị, để được bảo vệ quyền lợi khi có tranh chấp, anh/chị vui lòng đặt cọc và thanh toán qua app Phòng Tốt, không chuyển khoản trực tiếp cho cá nhân nhé.",
                    null,
                    1),
                MessageTemplate.Create(
                    "Yêu cầu xác minh giấy tờ",
                    "Chào anh/chị, Phòng Tốt cần xác minh giấy tờ (CCCD và giấy tờ chứng minh quyền cho thuê) để hoàn tất hồ sơ. Anh/chị vui lòng tải lên trong mục Tài khoản giúp em nhé.",
                    null,
                    2),
                MessageTemplate.Create(
                    "Cập nhật chính sách",
                    "Phòng Tốt cập nhật chính sách đặt cọc và hoàn cọc mới. Anh/chị xem chi tiết trong mục Chính sách của app nhé.",
                    null,
                    3));
            await db.SaveChangesAsync(ct);
        }

        /// <summary>Main.png + WebChat.png: hộp thư của khách Hoàng Anh.</summary>
        private async Task SeedCustomerInboxAsync(
            ChatParticipant tuan, ChatParticipant thuHa, ChatParticipant nam, ChatParticipant bao, ChatParticipant hoangAnh, ChatParticipant staff, CancellationToken ct)
        {
            // 1. Nguyễn Minh Tuấn — Suha Home Phú Mỹ (MobileChat.png / WebChat.png).
            var c1 = await DirectAsync(tuan, hoangAnh, ConversationContext.Of(ContextType.Room, RoomP402, Suha), At(0, 16, 20), ct);
            await SayAsync(c1, tuan, "Chào anh, em là Tuấn bên Phòng Tốt. Em thấy anh quan tâm phòng ở Suha Home Phú Mỹ ạ?", At(0, 16, 21), ct);
            await SayAsync(c1, hoangAnh, "Đúng rồi em. Phòng còn trống không, anh muốn xem trong hôm nay.", At(0, 16, 25), ct);
            for (var i = 1; i <= 5; i++)
            {
                await MediaAsync(c1, tuan, MessageType.Image, "image/jpeg", "jpg", $"anh-phong-{i}.jpg", 1600, 1200, null, At(0, 16, 38), ct);
            }

            await SayAsync(c1, hoangAnh, "Ok em, 17h30 anh qua nhé", At(0, 16, 39), ct);
            await CardAsync(
                c1,
                tuan,
                MessageType.Appointment,
                new JsonObject
                {
                    ["appointmentId"] = "seed-apt-p402",
                    ["time"] = At(0, 17, 30).ToString("O", CultureInfo.InvariantCulture),
                    ["place"] = "Suha Home Phú Mỹ, P.402",
                    ["status"] = "confirmed",
                    ["roomId"] = RoomP402,
                },
                At(0, 16, 40),
                ct);
            await SayAsync(c1, tuan, "Chiều nay 17h30 anh qua xem được nhé", At(0, 16, 40), ct);
            ReadState(c1, tuan, 0);
            ReadState(c1, hoangAnh, 2);

            // 2. Phòng Tốt Hỗ trợ — "Ưu đãi tải app" (hội thoại Support).
            var c2 = await SupportAsync(hoangAnh, new ConversationContext(ContextType.None, null, "Ưu đãi tải app"), At(0, 15, 5), ct);
            await SayAsync(c2, hoangAnh, "Mình vừa tải app, làm sao để nhận ưu đãi ạ?", At(0, 15, 5), ct);
            Join(c2, staff, At(0, 15, 12));
            await SayAsync(c2, staff, "Mã ưu đãi 500.000đ của bạn đã được kích hoạt, áp dụng khi đặt cọc qua app Phòng Tốt nhé!", At(0, 15, 12), ct);
            ReadState(c2, staff, 0);
            ReadState(c2, hoangAnh, 1);

            // 3. Trần Thu Hà — Friends Team Quan Nhân (Hôm qua).
            var c3 = await DirectAsync(thuHa, hoangAnh, ConversationContext.Of(ContextType.Building, "friends-team-quan-nhan", FriendsTeam), At(-1, 9, 0), ct);
            await SayAsync(c3, thuHa, "Chào anh, bên em còn phòng tầng 4 ở Friends Team Quan Nhân, anh có muốn xem thêm ảnh không ạ?", At(-1, 9, 2), ct);
            await SayAsync(c3, hoangAnh, "Em gửi anh thêm ảnh phòng tầng 4 nhé", At(-1, 9, 10), ct);
            ReadState(c3, thuHa, 0);
            ReadState(c3, hoangAnh, 0);

            // 4. Lê Văn Nam — TA Home Trần Điền (T5).
            var thursday = LastThursdayOffset();
            var c4 = await DirectAsync(nam, hoangAnh, ConversationContext.Of(ContextType.Building, "ta-home-tran-dien", TaHome), At(thursday, 10, 0), ct);
            await SayAsync(c4, hoangAnh, "Hợp đồng bên mình chuẩn bị xong chưa em?", At(thursday, 10, 5), ct);
            await SayAsync(c4, nam, "Hợp đồng đã sẵn sàng, anh xem và xác nhận giúp em nhé.", At(thursday, 10, 30), ct);
            ReadState(c4, nam, 0);
            ReadState(c4, hoangAnh, 0);

            // 5. Phạm Quốc Bảo — BP Home Mỹ Đình (28/10): 3 ảnh.
            var oct28 = Oct28Offset();
            var c5 = await DirectAsync(bao, hoangAnh, ConversationContext.Of(ContextType.Building, "bp-home-my-dinh", BpHome), At(oct28, 14, 0), ct);
            for (var i = 1; i <= 3; i++)
            {
                await MediaAsync(c5, bao, MessageType.Image, "image/jpeg", "jpg", $"bp-home-{i}.jpg", 1600, 1200, null, At(oct28, 14, 2), ct);
            }

            ReadState(c5, bao, 0);
            ReadState(c5, hoangAnh, 0);
        }

        /// <summary>MobileHost.png: giao dịch P.402 — làm thành 1-1 Môi giới ↔ Chủ nhà (không có nhóm).</summary>
        private async Task SeedHostDealAsync(ChatParticipant tuan, ChatParticipant lan, CancellationToken ct)
        {
            var c = await DirectAsync(tuan, lan, ConversationContext.Of(ContextType.Room, RoomP402, "Giao dịch P.402 · Suha Home Phú Mỹ"), At(0, 16, 30), ct);
            await SystemAsync(c, "Môi giới Tuấn đã tạo cuộc trò chuyện giao dịch", At(0, 16, 30), ct);
            await SayAsync(c, tuan, "Chị Lan ơi, khách muốn xem P.402 lúc 17:30 hôm nay. Chị xác nhận giúp em nhé.", At(0, 16, 31), ct);
            await CardAsync(
                c,
                tuan,
                MessageType.Appointment,
                new JsonObject
                {
                    ["appointmentId"] = "seed-apt-p402-request",
                    ["time"] = At(0, 17, 30).ToString("O", CultureInfo.InvariantCulture),
                    ["place"] = "Suha Home Phú Mỹ, P.402 · 1 khách",
                    ["status"] = "pending",
                    ["roomId"] = RoomP402,
                },
                At(0, 16, 31),
                ct);
            await SayAsync(c, tuan, "Khách Hoàng Anh hỏi: Phòng có cho nuôi mèo không chị?", At(0, 16, 33), ct);
            await SayAsync(c, lan, "Được em, mèo nhỏ thì ok. Chị gửi em video phòng nhé.", At(0, 16, 35), ct);
            await MediaAsync(c, lan, MessageType.Video, "video/mp4", "mp4", "video-p402.mp4", 1280, 720, 42, At(0, 16, 36), ct);

            // Tin bị gắn cờ (PROMPT mục 14) → hội thoại xuất hiện ở "Bị gắn cờ" của admin.
            await SayAsync(c, tuan, "Vậy em chuyển khoản tiền cọc trực tiếp cho chị nhé, khách gửi em rồi ạ.", At(0, 16, 50), ct, "off_platform_payment");
            ReadState(c, tuan, 0);
            ReadState(c, lan, 0);
        }

        /// <summary>AdminChat.png: "Hộp thư của tôi" của nhân viên Thu Hà (Phòng Tốt Hỗ trợ).</summary>
        private async Task SeedAdminInboxAsync(
            ChatParticipant tuan,
            ChatParticipant thuHaBroker,
            ChatParticipant hoangAnh,
            ChatParticipant ngocMai,
            ChatParticipant lan,
            ChatParticipant baoHost,
            ChatParticipant staff,
            CancellationToken ct)
        {
            // Chị Lan (Chủ nhà) — P.402, có phiếu đặt cọc.
            var withLan = await DirectAsync(staff, lan, ConversationContext.Of(ContextType.Room, RoomP402, SuhaP402), At(0, 16, 55), ct);
            await SystemAsync(withLan, "Phòng Tốt Hỗ trợ bắt đầu cuộc trò chuyện", At(0, 16, 55), ct);
            await SayAsync(withLan, staff, "Chào chị Lan, em là Thu Hà bên Phòng Tốt Hỗ trợ. Hệ thống ghi nhận khách vừa đề nghị chuyển tiền cọc phòng P.402 trực tiếp cho chị.", At(0, 16, 55), ct);
            await SayAsync(withLan, staff, "Để cả hai bên được bảo vệ khi có tranh chấp, chị giúp em nhận cọc qua Phòng Tốt nhé. Em gửi chị phiếu đặt cọc bên dưới ạ.", At(0, 16, 56), ct);
            await CardAsync(
                withLan,
                staff,
                MessageType.Deposit,
                new JsonObject
                {
                    ["depositId"] = "seed-dep-p402",
                    ["roomTitle"] = "P.402",
                    ["amount"] = 3_500_000,
                    ["status"] = "waiting_host",
                    ["customerName"] = "Hoàng Anh",
                },
                At(0, 16, 56),
                ct);
            await SayAsync(withLan, lan, "Ok em, chị chưa gửi số tài khoản đâu. Chị sẽ hướng dẫn khách cọc qua app.", At(0, 16, 58), ct);
            await SayAsync(withLan, staff, "Cảm ơn chị nhiều ạ! Em cũng đã nhắn khách để hướng dẫn đặt cọc qua app.", At(0, 16, 59), ct);
            ReadState(withLan, staff, 0);
            ReadState(withLan, lan, 0);

            // Hoàng Anh (Khách) — P.402, 1 chưa đọc.
            var withHa = await DirectAsync(staff, hoangAnh, ConversationContext.Of(ContextType.Room, RoomP402, "Khách thuê · P.402"), At(0, 16, 56), ct);
            await SayAsync(withHa, staff, "Chào anh Hoàng Anh, em là Thu Hà bên Phòng Tốt Hỗ trợ. Để được bảo vệ quyền lợi, anh vui lòng đặt cọc phòng P.402 qua app Phòng Tốt nhé.", At(0, 16, 56), ct);
            await SayAsync(withHa, hoangAnh, "Dạ em hiểu rồi, em sẽ cọc qua app ạ", At(0, 16, 57), ct);
            ReadState(withHa, staff, 1);
            ReadState(withHa, hoangAnh, 0);

            // Nguyễn Minh Tuấn (Môi giới) — Suha Home Phú Mỹ, 1 chưa đọc.
            var withTuan = await DirectAsync(staff, tuan, ConversationContext.Of(ContextType.Building, "suha-home-phu-my", Suha), At(0, 16, 55), ct);
            await SayAsync(withTuan, staff, "Anh Tuấn ơi, anh nhắc khách P.402 đặt cọc qua app giúp em nhé, không nhận chuyển khoản trực tiếp ạ.", At(0, 16, 55), ct);
            await SayAsync(withTuan, tuan, "Em đã nhắc khách rồi ạ, cảm ơn chị.", At(0, 16, 56), ct);
            ReadState(withTuan, staff, 1);
            ReadState(withTuan, tuan, 0);

            // Ngọc Mai (Khách) — Support "Ưu đãi tải app" chưa gán: 2 chưa đọc (admin chưa là thành viên).
            var mai = await SupportAsync(ngocMai, new ConversationContext(ContextType.None, null, "Ưu đãi tải app"), At(0, 15, 57), ct);
            await SayAsync(mai, ngocMai, "Chào Phòng Tốt, mình đã tải app hôm qua.", At(0, 15, 57), ct);
            await SayAsync(mai, ngocMai, "Mình chưa nhận được mã ưu đãi", At(0, 15, 58), ct);
            ReadState(mai, ngocMai, 0);

            // Phạm Quốc Bảo (Chủ nhà) — BP Home Mỹ Đình (Hôm qua).
            var withBao = await DirectAsync(staff, baoHost, ConversationContext.Of(ContextType.Building, "bp-home-my-dinh", "BP Home Mỹ Đình"), At(-1, 11, 0), ct);
            await SayAsync(withBao, staff, "Phòng Tốt cập nhật chính sách đặt cọc và hoàn cọc mới, anh xem chi tiết trong mục Chính sách của app nhé.", At(-1, 11, 0), ct);
            ReadState(withBao, staff, 0);
            ReadState(withBao, baoHost, 0);

            // Trần Thu Hà (Môi giới) — Friends Team Quan Nhân (T5).
            var thursday = LastThursdayOffset();
            var withThuHa = await DirectAsync(staff, thuHaBroker, ConversationContext.Of(ContextType.Building, "friends-team-quan-nhan", "Friends Team Quan Nhân"), At(thursday, 15, 0), ct);
            await SayAsync(withThuHa, thuHaBroker, "Chị ơi hồ sơ môi giới của em đã duyệt chưa ạ?", At(thursday, 14, 50), ct);
            await SayAsync(withThuHa, staff, "Hồ sơ môi giới của chị đã được duyệt, chị có thể đăng tin ngay trên Phòng Tốt for Pro nhé.", At(thursday, 15, 0), ct);
            ReadState(withThuHa, staff, 0);
            ReadState(withThuHa, thuHaBroker, 0);
        }

        /// <summary>Thêm 2 hội thoại bị gắn cờ cho tab "Giám sát" (badge "Bị gắn cờ · 3").</summary>
        private async Task SeedFlaggedAsync(ChatParticipant nam, ChatParticipant bao, ChatParticipant ngocMai, ChatParticipant ducHuy, CancellationToken ct)
        {
            var huy = await DirectAsync(ducHuy, nam, ConversationContext.Of(ContextType.Building, "ta-home-tran-dien", TaHome), At(0, 11, 0), ct);
            await SayAsync(huy, ducHuy, "Anh ơi phòng 301 còn không ạ?", At(0, 11, 0), ct);
            await SayAsync(huy, nam, "Còn em nhé, em qua xem lúc nào cũng được.", At(0, 11, 5), ct);
            await SayAsync(huy, ducHuy, "Anh cho em số tài khoản, em đặt cọc ngoài cho nhanh nhé.", At(0, 11, 8), ct, "off_platform_payment");
            ReadState(huy, ducHuy, 0);
            ReadState(huy, nam, 1);

            var mai = await DirectAsync(ngocMai, bao, ConversationContext.Of(ContextType.Building, "bp-home-my-dinh", BpHome), At(-1, 20, 0), ct);
            await SayAsync(mai, ngocMai, "Phòng tầng 2 giá bao nhiêu vậy anh?", At(-1, 20, 0), ct);
            await SayAsync(mai, bao, "Phòng 3,2 triệu em ạ. Em chuyển khoản riêng cho anh để giữ phòng nhé.", At(-1, 20, 3), ct, "off_platform_payment");
            ReadState(mai, ngocMai, 0);
            ReadState(mai, bao, 0);
        }

        // ---- Helpers ----

        private ChatParticipant Person(string userId, string userName, AppType appType, string name, string? phone)
        {
            var participant = ChatParticipant.Create(userId, userName, appType, name, null, phone, utcNow);
            db.Participants.Add(participant);
            return participant;
        }

        private async Task<Conversation> DirectAsync(ChatParticipant creator, ChatParticipant target, ConversationContext context, DateTime at, CancellationToken ct)
        {
            var conversation = Conversation.StartDirect(creator, target, context, at);
            db.Conversations.Add(conversation);
            await db.SaveChangesAsync(ct);
            _messages[conversation.Id] = [];
            return conversation;
        }

        private async Task<Conversation> SupportAsync(ChatParticipant requester, ConversationContext context, DateTime at, CancellationToken ct)
        {
            var conversation = Conversation.StartSupport(requester, context, at);
            db.Conversations.Add(conversation);
            await db.SaveChangesAsync(ct);
            _messages[conversation.Id] = [];
            return conversation;
        }

        private static void Join(Conversation conversation, ChatParticipant admin, DateTime at)
        {
            conversation.EnsureMember(admin.Id, at);
            conversation.AssignTo(admin.Id);
        }

        private Task SayAsync(Conversation c, ChatParticipant sender, string text, DateTime at, CancellationToken ct, string? flag = null)
        {
            var message = Message.Create(c.Id, sender.Id, Guid.NewGuid(), MessageType.Text, text, null, at);
            if (flag is not null)
            {
                message.Flag(flag);
            }

            return PersistAsync(c, message, sender, ct);
        }

        private Task CardAsync(Conversation c, ChatParticipant sender, MessageType type, JsonObject payload, DateTime at, CancellationToken ct) =>
            PersistAsync(c, Message.Create(c.Id, sender.Id, Guid.NewGuid(), type, null, payload.ToJsonString(_payloadJson), at), sender, ct);

        private Task SystemAsync(Conversation c, string text, DateTime at, CancellationToken ct) =>
            PersistAsync(c, Message.CreateSystem(c.Id, text, at), null, ct);

        private async Task MediaAsync(
            Conversation c, ChatParticipant sender, MessageType type, string contentType, string ext, string fileName, int width, int height, int? durationSec, DateTime at, CancellationToken ct)
        {
            // File vật lý KHÔNG tồn tại (seed chỉ tạo bản ghi) → tải về sẽ 404; UI hiện placeholder.
            var key = StorageKey.Build(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"id{sender.Id}"), c.Id, at, Guid.NewGuid(), ext);
            var sha = SHA256.HashData(Encoding.UTF8.GetBytes(key.Value));
            var attachment = Attachment.CreatePending(c.Id, sender.Id, key, contentType, fileName, 250_000, sha, at);
            attachment.SetMediaInfo(width, height, durationSec, null);
            db.Attachments.Add(attachment);
            await db.SaveChangesAsync(ct);

            var payload = new JsonObject
            {
                ["attachmentId"] = attachment.Id,
                ["key"] = attachment.StorageKey,
                ["thumbKey"] = null,
                ["w"] = attachment.Width,
                ["h"] = attachment.Height,
                ["durationSec"] = attachment.DurationSec,
                ["size"] = attachment.SizeBytes,
                ["mime"] = attachment.ContentType,
                ["fileName"] = attachment.OriginalFileName,
            };
            var message = Message.Create(c.Id, sender.Id, Guid.NewGuid(), type, null, payload.ToJsonString(_payloadJson), at);
            await PersistAsync(c, message, sender, ct);
            attachment.AttachTo(message, sender.Id);
            await db.SaveChangesAsync(ct);
        }

        /// <summary>Đi đúng luồng domain như SendMessage: AddMessage → INSERT → OnMessagePersisted.</summary>
        private async Task PersistAsync(Conversation c, Message message, ChatParticipant? sender, CancellationToken ct)
        {
            c.AddMessage(message, sender);
            db.Messages.Add(message);
            await db.SaveChangesAsync(ct);
            c.OnMessagePersisted(message);
            await db.SaveChangesAsync(ct);
            _messages[c.Id].Add(message);
        }

        /// <summary>Đặt con trỏ đã đọc sao cho còn đúng <paramref name="unread"/> tin (của người khác) chưa đọc.</summary>
        private void ReadState(Conversation c, ChatParticipant participant, int unread)
        {
            var member = c.FindMember(participant.Id) ?? throw new InvalidOperationException("Seed: participant không phải thành viên.");
            var all = _messages[c.Id];
            var fromOthers = all.Where(m => m.SenderParticipantId != participant.Id).OrderByDescending(m => m.Id).ToList();
            long lastRead;
            if (unread <= 0 || fromOthers.Count == 0)
            {
                lastRead = all.Count == 0 ? 0 : all.Max(m => m.Id);
                unread = 0;
            }
            else
            {
                unread = Math.Min(unread, fromOthers.Count);
                var boundary = fromOthers[unread - 1].Id;
                lastRead = all.Where(m => m.Id < boundary).Select(m => m.Id).DefaultIfEmpty(0).Max();
            }

            // MarkRead chỉ tăng con trỏ (người gửi đã ở tin mới nhất của mình) và đặt lại bộ đếm = unread.
            member.MarkRead(lastRead, unread);
        }

        /// <summary>Thời điểm UTC ứng với giờ VN hh:mm của ngày (_today + dayOffset).</summary>
        private DateTime At(int dayOffset, int hour, int minute) =>
            DateTime.SpecifyKind(_today.AddDays(dayOffset).AddHours(hour).AddMinutes(minute) - _vietnamOffset, DateTimeKind.Utc);

        /// <summary>Số ngày lùi về thứ Năm gần nhất (ít nhất 2 ngày trước để khác "Hôm qua").</summary>
        private int LastThursdayOffset()
        {
            var offset = -2;
            while (_today.AddDays(offset).DayOfWeek != DayOfWeek.Thursday)
            {
                offset--;
            }

            return offset;
        }

        /// <summary>Số ngày lùi về 28/10 gần nhất (trước thứ Năm ở trên; nếu quá gần thì 7 ngày trước đó).</summary>
        private int Oct28Offset()
        {
            var year = _today.Month > 10 || (_today.Month == 10 && _today.Day > 28) ? _today.Year : _today.Year - 1;
            var offset = (int)(new DateTime(year, 10, 28, 0, 0, 0, DateTimeKind.Unspecified) - _today).TotalDays;
            return offset > LastThursdayOffset() ? LastThursdayOffset() - 7 : offset;
        }

        private static DateTime ComputeAnchorDay(DateTime utcNow)
        {
            var vnNow = DateTime.SpecifyKind(utcNow, DateTimeKind.Unspecified) + _vietnamOffset;
            return vnNow.TimeOfDay >= new TimeSpan(17, 5, 0) ? vnNow.Date : vnNow.Date.AddDays(-1);
        }
    }
}
