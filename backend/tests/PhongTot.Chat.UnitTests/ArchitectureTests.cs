using System.Reflection;
using System.Runtime.CompilerServices;
using NetArchTest.Rules;
using PhongTot.Chat.Repository.Context;
using PhongTot.Chat.Service.Policies;

namespace PhongTot.Chat.UnitTests;

/// <summary>
/// Luật kiến trúc 3 lớp kiểu pfr-api (ADR-0019, thay PROMPT 2A.1; PROMPT 15 #9, 16.3). PHẢI luôn xanh.
/// <code>
/// PhongTot.Chat.Api ──► PhongTot.Chat.Service ──► PhongTot.Chat.Repository
/// </code>
/// </summary>
public sealed class ArchitectureTests
{
    private const string RepositoryNs = "PhongTot.Chat.Repository";
    private const string ServiceNs = "PhongTot.Chat.Service";
    private const string ApiNs = "PhongTot.Chat.Api";
    private const string RepositoriesNs = "PhongTot.Chat.Repository.Repositories";

    private static readonly Assembly _repository = typeof(ChatDbContext).Assembly;
    private static readonly Assembly _service = typeof(ChatPolicy).Assembly;
    private static readonly Assembly _api = typeof(Program).Assembly;

    private static readonly string[] _dataAccess =
    [
        "Microsoft.EntityFrameworkCore",
        "Dapper",
        "Microsoft.Data.SqlClient",
        "System.Data.SqlClient",
    ];

    // ---------- Quy tắc 1: Repository không tham chiếu Service, Api ----------
    [Fact]
    public void Repository_khong_tham_chieu_Service_Api()
    {
        var result = Types.InAssembly(_repository)
            .ShouldNot()
            .HaveDependencyOnAny(ServiceNs, ApiNs, "Microsoft.AspNetCore")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(Failing(result));
        AssemblyRefs(_repository, ServiceNs, ApiNs).Should().BeEmpty();
    }

    // ---------- Quy tắc 2: Service không tham chiếu Api, SignalR, EF Core, Dapper, SqlClient ----------
    [Fact]
    public void Service_khong_tham_chieu_Api_SignalR_va_khong_truy_cap_du_lieu_truc_tiep()
    {
        var result = Types.InAssembly(_service)
            .ShouldNot()
            .HaveDependencyOnAny([ApiNs, "Microsoft.AspNetCore.SignalR", .. _dataAccess])
            .GetResult();

        result.IsSuccessful.Should().BeTrue(Failing(result));
        AssemblyRefs(_service, ApiNs, "Microsoft.AspNetCore.SignalR", "Dapper", "Microsoft.Data.SqlClient").Should().BeEmpty();
    }

    [Fact]
    public void Service_khong_dung_ChatDbContext_hay_SqlConnectionFactory()
    {
        // Ngoại lệ: composition root ChatServiceCollectionExtensions (đăng ký DI + MigrateAndSeedChatDatabaseAsync cho Program).
        var result = Types.InAssembly(_service)
            .That()
            .DoNotHaveName("ChatServiceCollectionExtensions")
            .ShouldNot()
            .HaveDependencyOnAny($"{RepositoryNs}.Context")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(Failing(result) + " — mọi truy cập dữ liệu đi qua I*Repository / IUnitOfWork");
    }

    // ---------- Quy tắc 3: Api không dùng ChatDbContext, Dapper, SqlClient, I*Repository, IUnitOfWork ----------
    [Fact]
    public void Api_khong_dung_DbContext_Dapper_SqlClient_Repository_UnitOfWork()
    {
        var result = Types.InAssembly(_api)
            .ShouldNot()
            .HaveDependencyOnAny([$"{RepositoryNs}.Context", RepositoriesNs, .. _dataAccess])
            .GetResult();

        result.IsSuccessful.Should().BeTrue(Failing(result));
        // Không kiểm assembly reference Microsoft.Data.SqlClient: AspNetCore.HealthChecks.SqlServer (AddSqlServer trong Program)
        // kéo theo reference ở metadata dù Api không dùng kiểu nào của SqlClient (kiểm ở mức type phía trên).
        AssemblyRefs(_api, "Dapper").Should().BeEmpty();
    }

    [Fact]
    public void Api_chi_tham_chieu_Service_khong_tham_chieu_truc_tiep_project_Repository()
    {
        // Api được dùng kiểu Entities/Enums/Models của Repository qua Service (tham chiếu bắc cầu), nhưng csproj chỉ tham chiếu Service.
        var csproj = File.ReadAllText(FindFile("src/PhongTot.Chat.Api/PhongTot.Chat.Api.csproj"));
        csproj.Should().Contain("PhongTot.Chat.Service.csproj");
        csproj.Should().NotContain("PhongTot.Chat.Repository.csproj");
    }

    // ---------- Quy tắc 4: đặt tên ----------
    [Fact]
    public void Class_trien_khai_interface_trong_Repositories_phai_ten_RepositoryImpl()
    {
        var offenders = _repository.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && t.Namespace == RepositoriesNs && !IsCompilerGenerated(t))
            .Where(t => t.Name is not ("UnitOfWork" or "RepositoryBase"))
            .Where(t => Array.Exists(t.GetInterfaces(), i => i.Namespace?.StartsWith(RepositoryNs, StringComparison.Ordinal) == true))
            .Where(t => !t.Name.EndsWith("RepositoryImpl", StringComparison.Ordinal))
            .Select(t => t.FullName)
            .ToList();

        offenders.Should().BeEmpty();
    }

    [Fact]
    public void Moi_IXRepository_co_dung_XRepositoryImpl()
    {
        var interfaces = _repository.GetTypes()
            .Where(t => t.IsInterface && t.Namespace == RepositoriesNs && t.Name.StartsWith('I') && t.Name.EndsWith("Repository", StringComparison.Ordinal))
            .ToList();

        interfaces.Should().NotBeEmpty();
        foreach (var i in interfaces)
        {
            var impls = _repository.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && i.IsAssignableFrom(t)).ToList();
            impls.Select(t => t.Name).Should().Equal([i.Name[1..] + "Impl"], $"{i.Name} phải có đúng một implementation tên {i.Name[1..]}Impl");
        }
    }

    [Fact]
    public void Class_nghiep_vu_trien_khai_IXService_phai_ten_Service()
    {
        var offenders = _service.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && !IsCompilerGenerated(t))
            .Where(t => Array.Exists(t.GetInterfaces(), IsBusinessInterface))
            .Where(t => !t.Name.EndsWith("Service", StringComparison.Ordinal))
            .Select(t => t.FullName)
            .ToList();

        offenders.Should().BeEmpty();
    }

    [Fact]
    public void Moi_IXService_co_dung_XService()
    {
        var interfaces = _service.GetTypes().Where(IsBusinessInterface).ToList();

        interfaces.Should().HaveCountGreaterThanOrEqualTo(10, "10 service theo ADR-0019");
        foreach (var i in interfaces)
        {
            var impls = _service.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && i.IsAssignableFrom(t)).ToList();
            impls.Select(t => t.Name).Should().Equal([i.Name[1..]], $"{i.Name} phải có đúng một implementation tên {i.Name[1..]}");
        }
    }

    [Fact]
    public void Khong_con_class_Handler_trong_Service()
    {
        var offenders = _service.GetTypes()
            .Where(t => t.IsClass && !IsCompilerGenerated(t) && t.Name.EndsWith("Handler", StringComparison.Ordinal))
            .Select(t => t.FullName)
            .ToList();

        offenders.Should().BeEmpty("ADR-0019: handler cũ đã gộp vào I<X>Service");
    }

    [Fact]
    public void Method_nghiep_vu_co_Actor_tra_Task_Result()
    {
        var offenders = _service.GetTypes()
            .Where(IsBusinessInterface)
            .SelectMany(i => i.GetMethods().Select(m => (i, m)))
            .Where(x => x.m.GetParameters() is [{ ParameterType.Name: "Actor" }, _, _])
            .Where(x => !(x.m.ReturnType.IsGenericType
                && x.m.ReturnType.GetGenericTypeDefinition() == typeof(Task<>)
                && x.m.ReturnType.GetGenericArguments()[0] is { IsGenericType: true } inner
                && inner.GetGenericTypeDefinition() == typeof(global::PhongTot.Chat.Service.Common.Result<>)
                && x.m.GetParameters()[^1].ParameterType == typeof(CancellationToken)))
            .Select(x => $"{x.i.Name}.{x.m.Name}")
            .ToList();

        offenders.Should().BeEmpty("use case (Actor, TCommand, CancellationToken) trả Result<T>; helper (Actor, ct) như GetMyConversationIdsAsync không tính");
    }

    [Fact]
    public void Entity_khong_co_setter_public()
    {
        var offenders = _repository.GetTypes()
            .Where(t => t.Namespace == $"{RepositoryNs}.Entities" && t.IsClass)
            .SelectMany(t => t.GetProperties(BindingFlags.Instance | BindingFlags.Public).Where(p => p.SetMethod is { IsPublic: true }).Select(p => $"{t.Name}.{p.Name}"))
            .ToList();

        offenders.Should().BeEmpty("entity giữ hành vi, thay đổi qua method");
    }

    private static bool IsBusinessInterface(Type t) =>
        t.IsInterface
        && t.Namespace?.StartsWith(ServiceNs, StringComparison.Ordinal) == true
        && t.Name.StartsWith('I')
        && t.Name.EndsWith("Service", StringComparison.Ordinal);

    private static bool IsCompilerGenerated(Type t) => t.IsDefined(typeof(CompilerGeneratedAttribute), false) || t.Name.Contains('<', StringComparison.Ordinal);

    private static List<string> AssemblyRefs(Assembly assembly, params string[] prefixes) =>
        assembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(n => Array.Exists(prefixes, p => n.StartsWith(p, StringComparison.Ordinal)))
            .ToList();

    private static string FindFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException(relative);
    }

    private static string Failing(TestResult result) =>
        "vi phạm: " + string.Join(", ", result.FailingTypeNames ?? []);
}
