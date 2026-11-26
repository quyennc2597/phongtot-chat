using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PhongTot.Chat.Repository.Storage;
using PhongTot.Chat.Service.Abstractions;
using PhongTot.Chat.Service.Admin;
using PhongTot.Chat.Service.Common;

namespace PhongTot.Chat.Service.Files;

/// <summary>Tệp đính kèm: upload, kiểm tra quyền upload, URL tải / xem có chữ ký, phát file, dọn file mồ côi.</summary>
public interface IFileService
{
    /// <summary>Upload ảnh / file / video (multipart hoặc tus khi xong).</summary>
    Task<Result<UploadFileResult>> UploadAsync(Actor actor, UploadFileCommand command, CancellationToken ct);

    /// <summary>Kiểm tra quyền tải tệp lên hội thoại TRƯỚC khi ghi byte nào xuống đĩa.</summary>
    Task<Result<Unit>> AuthorizeUploadAsync(Actor actor, AuthorizeUploadQuery query, CancellationToken ct);

    Task<Result<DownloadUrlDto>> GetDownloadUrlAsync(Actor actor, GetDownloadUrlQuery query, CancellationToken ct);

    Task<Result<IReadOnlyDictionary<string, string>>> SignFileUrlsAsync(Actor actor, SignFileUrlsCommand command, CancellationToken ct);

    /// <summary>Phát file qua URL có chữ ký (người xem lấy từ chữ ký, không cần JWT).</summary>
    Task<Result<ServeFileResult>> ServeFileAsync(ServeFileQuery query, CancellationToken ct);

    /// <summary>Job: xoá Attachment Pending quá hạn. Trả về số tệp đã dọn.</summary>
    Task<int> CleanupOrphanFilesAsync(CleanupOrphanFilesCommand command, CancellationToken ct);
}

/// <inheritdoc cref="IFileService" />
public sealed partial class FileService(
    IConversationRepository conversations,
    IParticipantRepository participants,
    IAttachmentRepository attachments,
    IMessageRepository messages,
    IModerationRepository moderation,
    IUnitOfWork unitOfWork,
    IFileStorage storage,
    IFileUrlSigner signer,
    IClock clock,
    MonitorReadAuditor monitor,
    IOptions<FileOptions> options,
    ILogger<FileService> logger) : IFileService
{
    /// <summary>Số key tối đa mỗi lần ký.</summary>
    public const int MaxSignKeys = 100;

    /// <summary>Mỗi hội thoại khác nhau tốn một truy vấn kiểm tra quyền → giới hạn để tránh N+1 không chặn.</summary>
    public const int MaxSignConversations = 20;

    private readonly FileOptions _options = options.Value;
}
