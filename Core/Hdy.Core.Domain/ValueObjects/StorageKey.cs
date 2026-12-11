using System.Globalization;

namespace Hdy.Domain.ValueObjects;

/// <summary>
/// Khóa lưu file, phân theo người gửi:
/// chat/users/{owner}/{yyyy}/{MM}/{dd}/{conversationId:N}/{guid:N}_{epochMs}.{ext} (UTC).
/// {owner} = số điện thoại ĐÃ MÃ HOÁ ("p…", thư mục thật trên đĩa là số điện thoại) hoặc "id{participantId}"
/// — xem Hdy.Repository.Storage.StoragePathCipher.
/// Key cũ (trước khi phân theo người dùng) vẫn đọc được: chat/{yyyy}/{MM}/{dd}/{conversationId:N}/{file}.
/// Không chứa tên gốc của người dùng → không bị path traversal.
/// </summary>
public readonly record struct StorageKey
{
    private StorageKey(string value) => Value = value;

    public string Value { get; }

    public const string UsersSegment = "users";

    public static StorageKey Build(string owner, Guid conversationId, DateTime utcNow, Guid fileId, string extension)
    {
        if (string.IsNullOrEmpty(owner) || owner.Length > 40 || !owner.All(char.IsAsciiLetterOrDigit))
        {
            throw new Exceptions.DomainException(Exceptions.DomainErrors.InvalidContent, "Người tải lên không hợp lệ.");
        }

        var ext = extension.TrimStart('.').ToLowerInvariant();
        if (ext.Length is 0 or > 5 || !ext.All(char.IsAsciiLetterOrDigit))
        {
            throw new Exceptions.DomainException(Exceptions.DomainErrors.InvalidContent, "Phần mở rộng file không hợp lệ.");
        }

        var epochMs = new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
        var value = string.Create(
            CultureInfo.InvariantCulture,
            $"chat/{UsersSegment}/{owner}/{utcNow:yyyy}/{utcNow:MM}/{utcNow:dd}/{conversationId:N}/{fileId:N}_{epochMs}.{ext}");
        return new StorageKey(value);
    }

    /// <summary>Khôi phục key từ chuỗi đã lưu, kiểm tra không có ".." hay ký tự lạ.</summary>
    public static bool TryParse(string? raw, out StorageKey key)
    {
        key = default;
        if (string.IsNullOrWhiteSpace(raw) || raw.Length > 400 || !raw.StartsWith("chat/", StringComparison.Ordinal))
        {
            return false;
        }

        if (raw.Contains("..", StringComparison.Ordinal) || raw.Contains('\\', StringComparison.Ordinal))
        {
            return false;
        }

        if (!raw.All(c => char.IsAsciiLetterOrDigit(c) || c is '/' or '_' or '.' or '-'))
        {
            return false;
        }

        key = new StorageKey(raw);
        return true;
    }

    public override string ToString() => Value;
}
