using System.Security.Cryptography;

namespace PhongTot.Chat.Repository.ValueObjects;

/// <summary>
/// GUID tăng dần theo thứ tự sắp xếp của SQL Server (6 byte cuối là thời gian),
/// tương đương NEWSEQUENTIALID() nhưng sinh được ở ứng dụng để biết Id trước khi INSERT
/// (cần cho StorageKey và cho realtime). Tránh phân mảnh clustered index.
/// </summary>
public static class SequentialGuid
{
    public static Guid Create(DateTime utcNow)
    {
        Span<byte> bytes = stackalloc byte[16];
        RandomNumberGenerator.Fill(bytes[..10]);

        // Độ phân giải 1/300 giây như kiểu datetime của SQL Server, đủ để tăng dần.
        var ms = new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
        Span<byte> time = stackalloc byte[8];
        System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(time, ms);
        time[2..].CopyTo(bytes[10..]);
        return new Guid(bytes);
    }
}
