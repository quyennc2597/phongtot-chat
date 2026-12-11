using System.Buffers;
using System.Security.Cryptography;
using Hdy.Domain.ValueObjects;
using Microsoft.Extensions.Options;

namespace Hdy.Repository.Storage;

/// <summary>
/// Lưu file trên ổ đĩa máy chủ. Key giữ nguyên khi chuyển MinIO (mc mirror).
/// - Ghi stream thẳng xuống đĩa (không buffer cả file), FileMode.CreateNew, SHA-256 tính trong lúc ghi.
/// - Vượt maxBytes → xoá file dở và ném <see cref="FileTooLargeException"/>.
/// - Chống path traversal: key phải qua <see cref="StorageKey.TryParse"/> VÀ đường dẫn đầy đủ phải nằm trong RootPath.
/// </summary>
public sealed class LocalDiskStorage : IFileStorage
{
    private const int BufferSize = 81920;
    private readonly string _root;
    private readonly string _rootWithSeparator;

    private readonly StoragePathCipher _paths;

    public LocalDiskStorage(IOptions<StorageOptions> options, StoragePathCipher paths)
    {
        _paths = paths;
        _root = Path.GetFullPath(options.Value.RootPath);
        _rootWithSeparator = _root.EndsWith(Path.DirectorySeparatorChar) ? _root : _root + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(_root);
    }

    public string RootPath => _root;

    public async Task<StoredFile> SaveAsync(string key, Stream content, long maxBytes, CancellationToken ct)
    {
        var path = Resolve(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long total = 0;
        try
        {
            await using (var file = new FileStream(path, new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,
                BufferSize = 0,
                Options = System.IO.FileOptions.Asynchronous | System.IO.FileOptions.SequentialScan,
            }))
            {
                int read;
                while ((read = await content.ReadAsync(buffer.AsMemory(0, BufferSize), ct)) > 0)
                {
                    total += read;
                    if (total > maxBytes)
                    {
                        throw new FileTooLargeException();
                    }

                    hash.AppendData(buffer, 0, read);
                    await file.WriteAsync(buffer.AsMemory(0, read), ct);
                }

                await file.FlushAsync(ct);
            }

            return new StoredFile(total, hash.GetHashAndReset());
        }
        catch
        {
            TryDelete(path);
            throw;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    public Task<Stream?> OpenReadAsync(string key, CancellationToken ct)
    {
        var path = Resolve(key);
        if (!File.Exists(path))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, System.IO.FileOptions.Asynchronous | System.IO.FileOptions.SequentialScan);
        return Task.FromResult<Stream?>(stream);
    }

    public Task DeleteAsync(string key, CancellationToken ct)
    {
        TryDelete(Resolve(key));
        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(string key, CancellationToken ct) => Task.FromResult(File.Exists(Resolve(key)));

    public string? TryGetPhysicalPath(string key) => Resolve(key);

    /// <summary>Đường dẫn tương đối trên đĩa (đã giải mã số điện thoại) — dùng cho X-Accel-Redirect.</summary>
    public string ToPhysicalKey(string key) => Resolve(key)[_rootWithSeparator.Length..].Replace(Path.DirectorySeparatorChar, '/');

    private string Resolve(string key)
    {
        if (!StorageKey.TryParse(key, out _))
        {
            throw new ArgumentException("Storage key không hợp lệ.", nameof(key));
        }

        var physical = _paths.ToPhysicalKey(key);
        var full = Path.GetFullPath(Path.Combine(_root, physical.Replace('/', Path.DirectorySeparatorChar)));
        if (!full.StartsWith(_rootWithSeparator, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
        {
            throw new ArgumentException("Storage key nằm ngoài thư mục gốc.", nameof(key));
        }

        return full;
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // File đang mở / đã bị xoá: job dọn dẹp sẽ xử lý sau.
        }
        catch (UnauthorizedAccessException)
        {
            // Không có quyền xoá: bỏ qua, không làm hỏng request.
        }
    }
}
