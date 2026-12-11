namespace Hdy.Service.Files;

public enum FileKind
{
    Image = 1,
    Video = 2,
    Document = 3,
}

public sealed record DetectedFile(string Extension, string ContentType, FileKind Kind);

/// <summary>
/// Nhận dạng định dạng THẬT bằng magic bytes (không tin Content-Type/đuôi file client gửi).
/// Chỉ cho phép: jpg, png, webp, heic, mp4, mov, pdf.
/// </summary>
public static class FileSignature
{
    public const int HeaderLength = 16;

    public static DetectedFile? Detect(ReadOnlySpan<byte> h)
    {
        if (h.Length >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF)
        {
            return new("jpg", "image/jpeg", FileKind.Image);
        }

        if (h.Length >= 8 && h[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
        {
            return new("png", "image/png", FileKind.Image);
        }

        if (h.Length >= 12 && h[..4].SequenceEqual("RIFF"u8) && h[8..12].SequenceEqual("WEBP"u8))
        {
            return new("webp", "image/webp", FileKind.Image);
        }

        if (h.Length >= 5 && h[..5].SequenceEqual("%PDF-"u8))
        {
            return new("pdf", "application/pdf", FileKind.Document);
        }

        // ISO BMFF: [size(4)] "ftyp" [brand(4)]
        if (h.Length >= 12 && h[4..8].SequenceEqual("ftyp"u8))
        {
            var brand = h[8..12];
            if (brand.SequenceEqual("heic"u8) || brand.SequenceEqual("heix"u8) || brand.SequenceEqual("mif1"u8) || brand.SequenceEqual("msf1"u8) || brand.SequenceEqual("hevc"u8))
            {
                return new("heic", "image/heic", FileKind.Image);
            }

            if (brand.SequenceEqual("qt  "u8))
            {
                return new("mov", "video/quicktime", FileKind.Video);
            }

            // S-08: chỉ nhận brand MP4 đã biết (chặn polyglot "????ftypXXXX…").
            return IsKnownMp4Brand(brand) ? new("mp4", "video/mp4", FileKind.Video) : null;
        }

        return null;
    }

    private static bool IsKnownMp4Brand(ReadOnlySpan<byte> brand) =>
        brand.SequenceEqual("isom"u8) || brand.SequenceEqual("iso2"u8) || brand.SequenceEqual("iso4"u8)
        || brand.SequenceEqual("iso5"u8) || brand.SequenceEqual("iso6"u8) || brand.SequenceEqual("mp41"u8)
        || brand.SequenceEqual("mp42"u8) || brand.SequenceEqual("avc1"u8) || brand.SequenceEqual("M4V "u8)
        || brand.SequenceEqual("M4VH"u8) || brand.SequenceEqual("MSNV"u8) || brand.SequenceEqual("dash"u8)
        || brand.SequenceEqual("3gp4"u8) || brand.SequenceEqual("3gp5"u8) || brand.SequenceEqual("3gp6"u8);
}

/// <summary>Stream đọc tiếp: phần header đã đọc để nhận dạng + phần còn lại của stream gốc. Không buffer toàn bộ file.</summary>
public sealed class PrefixedReadStream(byte[] prefix, int prefixLength, Stream inner) : Stream
{
    private int _position;

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        if (_position < prefixLength)
        {
            var n = Math.Min(buffer.Length, prefixLength - _position);
            prefix.AsSpan(_position, n).CopyTo(buffer);
            _position += n;
            return n;
        }

        return inner.Read(buffer);
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (_position < prefixLength)
        {
            var n = Math.Min(buffer.Length, prefixLength - _position);
            prefix.AsMemory(_position, n).CopyTo(buffer);
            _position += n;
            return n;
        }

        return await inner.ReadAsync(buffer, cancellationToken);
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override void Flush()
    {
        // Stream chỉ đọc.
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}


/// <summary>Cấu hình upload — appsettings "Files".</summary>
public sealed class FileOptions
{
    public const string SectionName = "Files";

    public long MaxImageBytes { get; set; } = 10L * 1024 * 1024;

    public long MaxFileBytes { get; set; } = 20L * 1024 * 1024;

    public long MaxVideoBytes { get; set; } = 100L * 1024 * 1024;

    public long MaxThumbnailBytes { get; set; } = 1L * 1024 * 1024;

    /// <summary>Số ảnh tối đa chọn/gửi trong một lần (web + app native). Client đọc qua <c>GET /api/files/limits</c>.</summary>
    public int MaxImagesPerPick { get; set; } = 9;

    public int SignedUrlMinutes { get; set; } = 15;

    public int OrphanHours { get; set; } = 24;

    public long MaxFor(FileKind kind) => kind switch
    {
        FileKind.Image => MaxImageBytes,
        FileKind.Video => MaxVideoBytes,
        _ => MaxFileBytes,
    };
}

/// <summary>Giới hạn upload trả cho client (<c>GET /api/files/limits</c>).</summary>
public sealed record FileLimitsDto(int MaxImagesPerPick, long MaxImageBytes, long MaxVideoBytes, long MaxFileBytes);
