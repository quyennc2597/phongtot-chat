using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Hdy.Domain.ValueObjects;
using Microsoft.Extensions.Options;

namespace Hdy.Repository.Storage;

/// <summary>
/// Thư mục lưu file theo người gửi = SỐ ĐIỆN THOẠI, nhưng key / đường dẫn xem gửi cho client KHÔNG lộ số:
///  - key (client thấy):   chat/users/p{32 hex}/yyyy/MM/dd/{conversationId:N}/{file}  — p… = AES(số điện thoại);
///  - đường dẫn trên đĩa:  chat/users/{số điện thoại}/yyyy/MM/dd/{conversationId:N}/{file}.
/// Người chưa có số điện thoại (hoặc chưa cấu hình <see cref="StorageOptions.PathKey"/>) → thư mục "id{participantId}".
/// Mã hoá tất định (cùng số → cùng thư mục), giải mã bằng khoá máy chủ — KHÔNG đổi PathKey sau khi đã có file.
/// </summary>
public sealed class StoragePathCipher
{
    private const char EncryptedPrefix = 'p';
    private const int BlockSize = 16;
    private const int MaxDigits = BlockSize - 1;
    private readonly byte[]? _key;

    public StoragePathCipher(IOptions<StorageOptions> options)
    {
        var raw = options.Value.PathKey;
        _key = string.IsNullOrEmpty(raw) ? null : SHA256.HashData(Encoding.UTF8.GetBytes(raw));
    }

    /// <summary>true khi đã cấu hình PathKey → thư mục theo số điện thoại.</summary>
    public bool Enabled => _key is not null;

    /// <summary>Đoạn "người gửi" trong key: số điện thoại đã mã hoá, hoặc "id{participantId}".</summary>
    public string OwnerSegment(long participantId, string? phoneDigits)
    {
        if (_key is null || phoneDigits is null || phoneDigits.Length is < 7 or > MaxDigits || !phoneDigits.All(char.IsAsciiDigit))
        {
            return string.Create(CultureInfo.InvariantCulture, $"id{participantId}");
        }

        var block = new byte[BlockSize];
        block[0] = (byte)phoneDigits.Length;
        Encoding.ASCII.GetBytes(phoneDigits, block.AsSpan(1));
        using var aes = Aes.Create();
        aes.Key = _key;
        return EncryptedPrefix + Convert.ToHexString(aes.EncryptEcb(block, PaddingMode.None)).ToLowerInvariant();
    }

    /// <summary>Key (client) → đường dẫn tương đối trên đĩa: thay "p{hex}" bằng số điện thoại. Key khác giữ nguyên.</summary>
    public string ToPhysicalKey(string key)
    {
        var parts = key.Split('/');
        if (parts.Length != 8 || !string.Equals(parts[1], StorageKey.UsersSegment, StringComparison.Ordinal)
            || parts[2].Length != 1 + (BlockSize * 2) || parts[2][0] != EncryptedPrefix)
        {
            return key;
        }

        parts[2] = DecryptPhone(parts[2].AsSpan(1)) ?? throw new ArgumentException("Storage key không hợp lệ.", nameof(key));
        return string.Join('/', parts);
    }

    private string? DecryptPhone(ReadOnlySpan<char> hex)
    {
        if (_key is null)
        {
            return null;
        }

        byte[] cipher;
        try
        {
            cipher = Convert.FromHexString(hex);
        }
        catch (FormatException)
        {
            return null;
        }

        using var aes = Aes.Create();
        aes.Key = _key;
        var block = aes.DecryptEcb(cipher, PaddingMode.None);
        var length = block[0];
        if (length is < 7 or > MaxDigits)
        {
            return null;
        }

        for (var i = 1; i < BlockSize; i++)
        {
            var isDigit = block[i] is >= (byte)'0' and <= (byte)'9';
            if (i <= length ? !isDigit : block[i] != 0)
            {
                return null; // sai khoá / bị sửa
            }
        }

        return Encoding.ASCII.GetString(block, 1, length);
    }
}
