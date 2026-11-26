using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Repository.Exceptions;
using PhongTot.Chat.Repository.ValueObjects;
using PhongTot.Chat.Service.Files;

namespace PhongTot.Chat.UnitTests.Domain;

public sealed class PairKeyTests
{
    private static readonly ConversationContext _room = ConversationContext.Of(ContextType.Room, "suha-p402", "Suha · P402");

    [Fact]
    public void Create_khong_phu_thuoc_thu_tu_nguoi_mo()
    {
        PairKey.Create(7, 3, _room).Should().Be(PairKey.Create(3, 7, _room));
        PairKey.Create(7, 3, _room).Value.Should().Be("3:7:1:suha-p402");
    }

    [Fact]
    public void Create_khac_ngu_canh_thi_khac_khoa()
    {
        PairKey.Create(3, 7, _room).Should().NotBe(PairKey.Create(3, 7, ConversationContext.None));
        PairKey.Create(3, 7, ConversationContext.None).Value.Should().Be("3:7:0:");
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(5, 0)]
    [InlineData(-1, 5)]
    [InlineData(5, 5)]
    public void Create_tu_choi_participant_khong_hop_le(long a, long b)
    {
        var act = () => PairKey.Create(a, b, _room);
        act.Should().Throw<DomainException>().Which.Code.Should().Be(DomainErrors.InvalidPairKey);
    }

    [Fact]
    public void CreateForSupportTeam_dung_dinh_danh_chung_doi_ho_tro()
    {
        // Quyết định #13: "0:{targetId}:{ctxType}:{ctxId}" — mọi admin mở cùng người + ngữ cảnh ra cùng khóa.
        PairKey.CreateForSupportTeam(42, _room).Value.Should().Be("0:42:1:suha-p402");
        PairKey.CreateForSupportTeam(42, ConversationContext.None).Value.Should().Be("0:42:0:");
    }

    [Fact]
    public void CreateForSupportTeam_khong_trung_khoa_cua_cap_nguoi_dung()
    {
        // Admin id 1 mở với người 42 KHÔNG được trùng với hội thoại giữa participant 1 và 42 của người dùng thường.
        PairKey.CreateForSupportTeam(42, _room).Should().NotBe(PairKey.Create(1, 42, _room));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void CreateForSupportTeam_tu_choi_target_khong_hop_le(long target)
    {
        var act = () => PairKey.CreateForSupportTeam(target, _room);
        act.Should().Throw<DomainException>().Which.Code.Should().Be(DomainErrors.InvalidPairKey);
    }
}

public sealed class StorageKeyTests
{
    private static readonly Guid _conversation = Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e");

    [Fact]
    public void Build_dung_dinh_dang_va_TryParse_doc_lai_duoc()
    {
        var at = new DateTime(2026, 11, 19, 3, 4, 5, DateTimeKind.Utc);
        var file = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
        var key = StorageKey.Build(_conversation, at, file, ".JPG");

        key.Value.Should().Be($"chat/2026/11/19/{_conversation:N}/{file:N}_{new DateTimeOffset(at).ToUnixTimeMilliseconds()}.jpg");
        StorageKey.TryParse(key.Value, out var parsed).Should().BeTrue();
        parsed.Should().Be(key);
        FileKeyParser.TryGetConversationId(key.Value, out var conv).Should().BeTrue();
        conv.Should().Be(_conversation);
    }

    [Theory]
    [InlineData("exe/x")]
    [InlineData("")]
    [InlineData("toolong")]
    [InlineData("j.pg")]
    public void Build_tu_choi_phan_mo_rong_xau(string ext)
    {
        var act = () => StorageKey.Build(_conversation, DateTime.UtcNow, Guid.NewGuid(), ext);
        act.Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("chat/../appsettings.json")]
    [InlineData("chat/2026/11/19/../../../../etc/passwd")]
    [InlineData("chat/2026/11/19/x/..")]
    [InlineData("chat\\2026\\x.jpg")]
    [InlineData("chat/2026/11/19/a\\..\\b.jpg")]
    [InlineData("/chat/2026/11/19/a/b.jpg")]
    [InlineData("files/2026/11/19/a/b.jpg")]
    [InlineData("chat/2026/11/19/%2e%2e/b.jpg")]
    [InlineData("chat/2026/11/19/a/b.jpg?x=1")]
    [InlineData("chat/2026/11/19/a/b c.jpg")]
    [InlineData("chat/2026/11/19/a/ảnh.jpg")]
    [InlineData("chat/2026/11/19/a/b.jpg\0.png")]
    [InlineData("C:/Windows/win.ini")]
    public void TryParse_chong_path_traversal_va_ky_tu_la(string? raw)
    {
        StorageKey.TryParse(raw, out var key).Should().BeFalse();
        key.Should().Be(default(StorageKey));
    }

    [Fact]
    public void TryParse_tu_choi_key_qua_dai()
    {
        StorageKey.TryParse("chat/" + new string('a', 400), out _).Should().BeFalse();
    }

    [Theory]
    [InlineData("chat/2026/11/19/notaguid/b.jpg")]
    [InlineData("chat/2026/11/19/b.jpg")]
    public void FileKeyParser_tu_choi_key_khong_co_conversationId(string key)
    {
        FileKeyParser.TryGetConversationId(key, out _).Should().BeFalse();
    }
}

public sealed class ConversationContextTests
{
    [Fact]
    public void None_khong_can_id()
    {
        ConversationContext.Of(ContextType.None, "x").Should().Be(ConversationContext.None);
    }

    [Fact]
    public void Co_loai_ma_thieu_id_thi_nem()
    {
        var act = () => ConversationContext.Of(ContextType.Room, " ");
        act.Should().Throw<DomainException>().Which.Code.Should().Be(DomainErrors.InvalidContent);
    }
}
