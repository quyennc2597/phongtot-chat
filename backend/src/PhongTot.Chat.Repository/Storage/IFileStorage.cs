namespace PhongTot.Chat.Repository.Storage;

/// <summary>Lưu file. Hiện tại LocalDiskStorage, sau này MinioStorage — giữ nguyên key.</summary>
public interface IFileStorage
{
    /// <summary>Ghi stream xuống storage (FileMode.CreateNew), trả về số byte và SHA-256 tính trong lúc ghi.</summary>
    Task<StoredFile> SaveAsync(string key, Stream content, long maxBytes, CancellationToken ct);

    Task<Stream?> OpenReadAsync(string key, CancellationToken ct);

    Task DeleteAsync(string key, CancellationToken ct);

    Task<bool> ExistsAsync(string key, CancellationToken ct);

    /// <summary>Đường dẫn vật lý nếu storage là ổ đĩa (để dùng PhysicalFile/Range). NULL nếu không áp dụng.</summary>
    string? TryGetPhysicalPath(string key);
}

public sealed record StoredFile(long SizeBytes, byte[] Sha256);

/// <summary>File vượt quá giới hạn kích thước (storage ném khi đang ghi, đã xoá phần dở dang).</summary>
public sealed class FileTooLargeException : Exception
{
    public FileTooLargeException()
        : base("File quá lớn.")
    {
    }

    public FileTooLargeException(string message)
        : base(message)
    {
    }

    public FileTooLargeException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
