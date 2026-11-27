using System.Net;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using PhongTot.Chat.Api.Endpoints;
using PhongTot.Chat.Repository.Enums;
using PhongTot.Chat.Service.Common;
using PhongTot.Chat.Service.Integrations.PhongTot;

namespace PhongTot.Chat.UnitTests.Infrastructure;

/// <summary>Đăng nhập qua pfr-api /User/Login + quy tắc vai trò được chọn khi đăng nhập web.</summary>
public sealed class PfrLoginClientTests
{
    private sealed class StubHandler(string json, HttpStatusCode status) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }

    private static (PfrLoginClient Client, StubHandler Handler) Create(string json, HttpStatusCode status)
    {
        var handler = new StubHandler(json, status);
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://pfr.test/") };
        return (new PfrLoginClient(http, NullLogger<PfrLoginClient>.Instance), handler);
    }

    [Fact]
    public async Task Dang_nhap_dung_tra_token_va_goi_POST_User_Login_khong_kem_Firebase()
    {
        var (client, handler) = Create("""{"isSuccess":true,"message":null,"token":"jwt-abc"}""", HttpStatusCode.OK);

        var result = await client.LoginAsync("0912345678", "mat-khau", CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("jwt-abc");
        handler.Request!.Method.Should().Be(HttpMethod.Post);
        handler.Request.RequestUri!.AbsolutePath.Should().Be("/User/Login");
        handler.Body.Should().Contain("\"userName\":\"0912345678\"").And.NotContain("firebase", "không đăng ký thiết bị khi đăng nhập web");
    }

    [Fact]
    public async Task Sai_mat_khau_tra_invalid_credentials_kem_thong_bao_cua_Phong_Tot()
    {
        var (client, _) = Create("""{"IsSuccess":false,"Message":"Tài khoản đã bị khóa"}""", HttpStatusCode.BadRequest);

        var result = await client.LoginAsync("user", "x", CancellationToken.None);

        result.Error!.Code.Should().Be("invalid_credentials");
        result.Error.Message.Should().Be("Tài khoản đã bị khóa");
    }

    [Fact]
    public async Task Pfr_api_loi_500_tra_login_unavailable()
    {
        var (client, _) = Create("""{"IsSuccess":false,"Message":"Có lỗi xẩy ra"}""", HttpStatusCode.InternalServerError);

        var result = await client.LoginAsync("user", "x", CancellationToken.None);

        result.Error!.Code.Should().Be("login_unavailable");
        result.Error.Kind.Should().Be(ErrorKind.Unavailable);
    }

    [Fact]
    public void Tai_khoan_moi_gioi_kiem_chu_nha_duoc_chon_3_vai_tro_khong_co_admin()
    {
        var apps = AuthEndpoints.AllowedChatApps(new ClaimsPrincipal(new ClaimsIdentity()), ["Agent", "Owner"], ["Admin", "Manager"]);

        apps.Should().BeEquivalentTo([AppType.Customer, AppType.Broker, AppType.Host]);
    }

    [Fact]
    public void Role_Work_khong_thuoc_AdminRoles_khong_duoc_vao_admin()
    {
        AuthEndpoints.AllowedChatApps(new ClaimsPrincipal(new ClaimsIdentity()), ["Salesman"], ["Admin", "Manager"])
            .Should().NotContain(AppType.Admin);
        AuthEndpoints.AllowedChatApps(new ClaimsPrincipal(new ClaimsIdentity()), ["Manager"], ["Admin", "Manager"])
            .Should().Contain(AppType.Admin);
    }

    [Fact]
    public void Claim_app_do_SSO_cap_chi_cho_dung_app_do()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim("app", "PFH")]));

        AuthEndpoints.AllowedChatApps(user, ["Agent", "Owner"], ["Admin"]).Should().Equal(AppType.Host);
    }
}
