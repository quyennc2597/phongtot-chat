using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using PhongTot.Chat.Api.Auth;
using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.UnitTests.Api;

public sealed class PhongTotAppsTests
{
    [Theory]
    [InlineData("PFR", AppType.Customer)]
    [InlineData("pfr", AppType.Customer)]
    [InlineData("customer", AppType.Customer)]
    [InlineData("PFP", AppType.Broker)]
    [InlineData("broker", AppType.Broker)]
    [InlineData(" PFH ", AppType.Host)]
    [InlineData("host", AppType.Host)]
    [InlineData("PFW", AppType.Admin)]
    [InlineData("admin", AppType.Admin)]
    public void Parse_ma_app_pfr_api_va_ten_vai_tro(string value, AppType expected)
    {
        PhongTotApps.Parse(value).Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("PFX")]
    [InlineData("superadmin")]
    public void Parse_gia_tri_la_thi_null(string? value)
    {
        PhongTotApps.Parse(value).Should().BeNull();
    }

    [Theory]
    [InlineData(new string[0], AppType.Customer)]
    [InlineData(new[] { "Agent" }, AppType.Broker)]
    [InlineData(new[] { "owner" }, AppType.Host)]
    [InlineData(new[] { "Owner", "Agent" }, AppType.Broker)]
    [InlineData(new[] { "Admin" }, AppType.Admin)]
    [InlineData(new[] { "Manager" }, AppType.Admin)]
    [InlineData(new[] { "Management" }, AppType.Admin)]
    [InlineData(new[] { "Salesman" }, AppType.Admin)]
    [InlineData(new[] { "Leader" }, AppType.Admin)]
    [InlineData(new[] { "Digman" }, AppType.Admin)]
    [InlineData(new[] { "Renter" }, AppType.Customer)]
    public void FromRoles_giong_pfr_api(string[] roles, AppType expected)
    {
        PhongTotApps.FromRoles(roles).Should().Be(expected);
    }

    [Fact]
    public void AllowedApps_customer_luon_duoc()
    {
        PhongTotApps.AllowedApps([]).Should().BeEquivalentTo([AppType.Customer]);
        PhongTotApps.AllowedApps(["Agent", "Owner", "Admin"]).Should().BeEquivalentTo([AppType.Customer, AppType.Broker, AppType.Host, AppType.Admin]);
        PhongTotApps.IsAllowed(AppType.Admin, ["Agent"]).Should().BeFalse();
    }

    [Fact]
    public void ParseRoles_doc_JSON_array_chuoi_phay_va_bo_qua_gia_tri_hong()
    {
        PhongTotApps.ParseRoles(["[\"Agent\",\"Owner\"]"]).Should().BeEquivalentTo("Agent", "Owner");
        PhongTotApps.ParseRoles(["Admin, Manager", "agent", null, " "]).Should().BeEquivalentTo("Admin", "Manager", "agent");
        PhongTotApps.ParseRoles(["[\"Agent\",", "[1,2]"]).Should().BeEmpty();
        PhongTotApps.ParseRoles(["[\"Agent\"]", "Agent"]).Should().HaveCount(1, "gộp không phân biệt hoa thường");
    }

    [Theory]
    [InlineData(AppType.Customer, "PFR")]
    [InlineData(AppType.Broker, "PFP")]
    [InlineData(AppType.Host, "PFH")]
    [InlineData(AppType.Admin, "PFW")]
    public void ToCode(AppType app, string code)
    {
        PhongTotApps.ToCode(app).Should().Be(code);
    }
}

/// <summary>Ánh xạ claim pfr-api → ChatIdentity (ADR-0003, AGENTS.md mục 2).</summary>
public sealed class ChatIdentityReaderTests
{
    private static ClaimsPrincipal Principal(params (string Type, string Value)[] claims) =>
        new(new ClaimsIdentity(claims.Select(c => new Claim(c.Type, c.Value)), "Bearer", "unique_name", "role"));

    private static DefaultHttpContext Http(string? header = null, string? query = null)
    {
        var http = new DefaultHttpContext();
        if (header is not null)
        {
            http.Request.Headers[ChatIdentityReader.AppHeader] = header;
        }

        if (query is not null)
        {
            http.Request.QueryString = new QueryString($"?app={query}");
        }

        return http;
    }

    [Fact]
    public void Token_pfr_api_that_nameid_given_name_roles_JSON()
    {
        var user = Principal(
            ("nameid", "1024"),
            ("unique_name", "tuan.broker"),
            ("given_name", "Nguyễn Minh Tuấn"),
            ("roles", "[\"Agent\"]"),
            ("role", "Agent"),
            ("avatar", "https://cdn/a.png"),
            ("phone_number", "0912345678"),
            ("exp", "1795000000"));

        var result = ChatIdentityReader.Read(user, Http());

        result.IsSuccess.Should().BeTrue();
        var id = result.Value!;
        id.UserId.Should().Be("1024");
        id.UserName.Should().Be("tuan.broker");
        id.DisplayName.Should().Be("Nguyễn Minh Tuấn");
        id.AppTypeId.Should().Be(AppType.Broker, "không có claim app / header → suy từ role như pfr-api");
        id.AvatarUrl.Should().Be("https://cdn/a.png");
        id.Phone.Should().Be("0912345678");
        id.ExpiresAtUnix.Should().Be(1795000000);
    }

    [Fact]
    public void Sub_uu_tien_hon_nameid_name_uu_tien_hon_given_name()
    {
        var id = ChatIdentityReader.Read(Principal(("sub", "s-1"), ("nameid", "n-1"), ("name", "Tên"), ("given_name", "Given")), null).Value!;
        id.UserId.Should().Be("s-1");
        id.DisplayName.Should().Be("Tên");
    }

    [Fact]
    public void Ten_lui_ve_unique_name_va_mobile()
    {
        var id = ChatIdentityReader.Read(Principal(("nameid", "7"), ("unique_name", "lan.host"), ("mobile", "0901234812")), null).Value!;
        id.DisplayName.Should().Be("lan.host");
        id.Phone.Should().Be("0901234812");
        id.AppTypeId.Should().Be(AppType.Customer);
    }

    [Fact]
    public void Chua_xac_thuc_hoac_thieu_dinh_danh_bi_tu_choi()
    {
        ChatIdentityReader.Read(new ClaimsPrincipal(new ClaimsIdentity()), null).Error!.Code.Should().Be("unauthenticated");
        ChatIdentityReader.Read(Principal(("unique_name", "x")), null).Error!.Code.Should().Be("invalid_identity");
        ChatIdentityReader.Read(Principal(("nameid", new string('9', 65))), null).Error!.Code.Should().Be("invalid_identity");
    }

    [Theory]
    [InlineData("PFP", "[\"Agent\"]", AppType.Broker)]
    [InlineData("broker", "[\"Agent\"]", AppType.Broker)]
    [InlineData("PFH", "[\"Owner\"]", AppType.Host)]
    [InlineData("PFW", "[\"Manager\"]", AppType.Admin)]
    [InlineData("PFR", "[\"Agent\"]", AppType.Customer)]
    [InlineData("customer", "[]", AppType.Customer)]
    public void Header_X_App_Type_co_role_tuong_ung_thi_duoc(string header, string roles, AppType expected)
    {
        var result = ChatIdentityReader.Read(Principal(("nameid", "1"), ("roles", roles)), Http(header));
        result.IsSuccess.Should().BeTrue();
        result.Value!.AppTypeId.Should().Be(expected);
    }

    [Theory]
    [InlineData("PFW", "[\"Agent\"]")]
    [InlineData("admin", "[]")]
    [InlineData("PFP", "[\"Owner\"]")]
    [InlineData("PFH", "[]")]
    public void Header_X_App_Type_khong_co_role_thi_403_app_not_allowed(string header, string roles)
    {
        var result = ChatIdentityReader.Read(Principal(("nameid", "1"), ("roles", roles)), Http(header));
        result.Error!.Code.Should().Be("app_not_allowed");
        result.Error.Kind.Should().Be(ErrorKind.Forbidden);
    }

    /// <summary>Quyết định #28 (S-03): chỉ role trong Auth:AdminRoles (mặc định Admin, Manager) được dùng app Admin.</summary>
    [Theory]
    [InlineData("[\"Salesman\"]")]
    [InlineData("[\"Leader\"]")]
    [InlineData("[\"Digman\"]")]
    [InlineData("[\"Management\"]")]
    public void Role_Work_khong_phai_admin_chat_bi_tu_choi_PFW_va_suy_ve_Customer(string roles)
    {
        var user = Principal(("nameid", "1"), ("roles", roles));
        ChatIdentityReader.Read(user, Http("PFW")).Error!.Code.Should().Be("app_not_allowed");
        ChatIdentityReader.Read(user, Http()).Value!.AppTypeId.Should().Be(AppType.Customer);
    }

    [Fact]
    public void AdminRoles_cau_hinh_duoc()
    {
        var user = Principal(("nameid", "1"), ("roles", "[\"Salesman\"]"));
        ChatIdentityReader.Read(user, Http("PFW"), ["Salesman"]).Value!.AppTypeId.Should().Be(AppType.Admin);
        ChatIdentityReader.Read(Principal(("nameid", "1"), ("roles", "[\"Admin\"]")), Http("PFW"), ["Manager"]).Error!.Code.Should().Be("app_not_allowed");
    }

    [Fact]
    public void Header_X_App_Type_la_thi_invalid_app()
    {
        ChatIdentityReader.Read(Principal(("nameid", "1")), Http("PFX")).Error!.Code.Should().Be("invalid_app");
    }

    [Fact]
    public void Query_app_cho_Hub_va_header_uu_tien_hon_query()
    {
        var owner = Principal(("nameid", "1"), ("roles", "[\"Owner\",\"Agent\"]"));
        ChatIdentityReader.Read(owner, Http(query: "PFH")).Value!.AppTypeId.Should().Be(AppType.Host);
        ChatIdentityReader.Read(owner, Http(header: "PFP", query: "PFH")).Value!.AppTypeId.Should().Be(AppType.Broker);
    }

    [Fact]
    public void Claim_app_do_SSO_cap_duoc_tin_cay_va_bo_qua_header()
    {
        var user = Principal(("nameid", "1"), ("app", "PFW"));
        ChatIdentityReader.Read(user, Http("PFR")).Value!.AppTypeId.Should().Be(AppType.Admin);
        ChatIdentityReader.Read(Principal(("nameid", "1"), ("app", "XYZ")), null).Error!.Code.Should().Be("invalid_app");
    }

    [Fact]
    public void Role_lap_nhieu_claim()
    {
        var user = Principal(("nameid", "1"), ("role", "Agent"), ("role", "Admin"));
        var id = ChatIdentityReader.Read(user, Http("PFW")).Value!;
        id.AppTypeId.Should().Be(AppType.Admin);
        id.Roles.Should().BeEquivalentTo("Agent", "Admin");
    }
}
