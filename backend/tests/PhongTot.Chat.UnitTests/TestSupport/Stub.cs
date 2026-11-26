using System.Reflection;

namespace PhongTot.Chat.UnitTests.TestSupport;

/// <summary>
/// Stub tối giản cho interface (không thêm thư viện mock): mọi method trả giá trị mặc định
/// (Task hoàn tất, Task&lt;T&gt; với default(T)). Dùng cho phụ thuộc mà test không quan tâm.
/// </summary>
public class Stub<T> : DispatchProxy
    where T : class
{
    public static T Create() => Create<T, Stub<T>>();

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        var type = targetMethod!.ReturnType;
        if (type == typeof(void))
        {
            return null;
        }

        if (type == typeof(Task))
        {
            return Task.CompletedTask;
        }

        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>))
        {
            var inner = type.GetGenericArguments()[0];
            var fromResult = typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(inner);
            return fromResult.Invoke(null, [DefaultOf(inner)]);
        }

        return DefaultOf(type);
    }

    private static object? DefaultOf(Type type) => type.IsValueType ? Activator.CreateInstance(type) : null;
}

/// <summary>
/// Fake cho interface: method có trong <c>handlers</c> (theo tên) chạy handler; còn lại trả mặc định như <see cref="Stub{T}"/>.
/// Không thêm thư viện mock (xem AGENTS.md mục 7).
/// </summary>
public class Fake<T> : Stub<T>
    where T : class
{
    private IDictionary<string, Func<object?[], object?>> _handlers = new Dictionary<string, Func<object?[], object?>>(StringComparer.Ordinal);

    public static T Create(IDictionary<string, Func<object?[], object?>> handlers)
    {
        var proxy = Create<T, Fake<T>>();
        ((Fake<T>)(object)proxy)._handlers = handlers;
        return proxy;
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
        _handlers.TryGetValue(targetMethod!.Name, out var handler) ? handler(args ?? []) : base.Invoke(targetMethod, args);
}

/// <summary>Đồng hồ cố định / tua được.</summary>
public sealed class FakeClock(DateTime utcNow) : global::PhongTot.Chat.Service.Abstractions.IClock
{
    public DateTime UtcNow { get; set; } = utcNow;
}
