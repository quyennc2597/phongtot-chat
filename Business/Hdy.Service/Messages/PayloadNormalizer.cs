using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Hdy.Service.Abstractions;
using Hdy.Service.Common;

namespace Hdy.Service.Messages;

/// <summary>
/// Chuẩn hoá Payload theo loại tin (PROMPT 6.2). KHÔNG tin dữ liệu client gửi lên:
/// - Image/Video/File: lấy key, kích thước từ bản ghi Attachment của chính người gửi.
/// - RoomCard/Appointment/Deposit: chụp lại (snapshot) tên, giá, trạng thái từ pfr-api để vẫn hiển thị khi API lỗi.
/// </summary>
public sealed class PayloadNormalizer(IAttachmentRepository attachments, IRoomCatalog rooms, IAppointmentGateway appointments, IDepositGateway deposits)
{
    public const int MaxPayloadLength = 8000;

    public async Task<Result<NormalizedPayload>> NormalizeAsync(Actor actor, Guid conversationId, MessageType type, string? payload, CancellationToken ct)
    {
        if (type == MessageType.Text)
        {
            return new NormalizedPayload(null, null);
        }

        if (string.IsNullOrWhiteSpace(payload) || payload.Length > MaxPayloadLength)
        {
            return Error.Validation("invalid_payload", "Payload không hợp lệ.");
        }

        JsonObject json;
        try
        {
            json = JsonNode.Parse(payload) as JsonObject ?? throw new JsonException();
        }
        catch (JsonException)
        {
            return Error.Validation("invalid_payload", "Payload phải là JSON object.");
        }

        return type switch
        {
            MessageType.Image or MessageType.Video or MessageType.File => await NormalizeAttachmentAsync(actor, conversationId, type, json, ct),
            MessageType.Location => NormalizeLocation(json),
            MessageType.RoomCard => await NormalizeRoomAsync(json, ct),
            MessageType.Appointment => await NormalizeAppointmentAsync(json, ct),
            MessageType.Deposit => await NormalizeDepositAsync(json, ct),
            // Cuộc gọi: nội dung do server đặt, bỏ qua mọi trường client gửi (không nhận số điện thoại / thời lượng giả).
            MessageType.Call => new NormalizedPayload(CallPayload, null),
            _ => Error.Validation("invalid_type", "Loại tin không hỗ trợ."),
        };
    }

    private async Task<Result<NormalizedPayload>> NormalizeAttachmentAsync(Actor actor, Guid conversationId, MessageType type, JsonObject json, CancellationToken ct)
    {
        var attachmentId = json["attachmentId"]?.GetValueKind() == JsonValueKind.Number ? json["attachmentId"]!.GetValue<long>() : 0;
        var attachment = attachmentId > 0 ? await attachments.FindByIdAsync(attachmentId, ct) : null;
        if (attachment is null
            || attachment.UploaderParticipantId != actor.ParticipantId
            || attachment.ConversationId != conversationId
            || attachment.StatusId != AttachmentStatus.Pending)
        {
            return Error.Validation("invalid_attachment", "Tệp đính kèm không hợp lệ.");
        }

        var isVideo = attachment.ContentType.StartsWith("video/", StringComparison.Ordinal);
        var isImage = attachment.ContentType.StartsWith("image/", StringComparison.Ordinal);
        if ((type == MessageType.Image && !isImage) || (type == MessageType.Video && !isVideo))
        {
            return Error.Validation("invalid_attachment", "Loại tệp không khớp loại tin.");
        }

        var normalized = new JsonObject
        {
            ["attachmentId"] = attachment.Id,
            ["key"] = attachment.StorageKey,
            ["thumbKey"] = attachment.ThumbnailKey,
            ["w"] = attachment.Width,
            ["h"] = attachment.Height,
            ["durationSec"] = attachment.DurationSec,
            ["size"] = attachment.SizeBytes,
            ["mime"] = attachment.ContentType,
            ["fileName"] = attachment.OriginalFileName,
        };
        return new NormalizedPayload(normalized.ToJsonString(), attachment);
    }

    private const string CallPayload = "{\"status\":\"missed\"}";

    private static Result<NormalizedPayload> NormalizeLocation(JsonObject json)
    {
        var lat = ReadDouble(json, "lat");
        var lng = ReadDouble(json, "lng");
        if (lat is null or < -90 or > 90 || lng is null or < -180 or > 180)
        {
            return Error.Validation("invalid_location", "Toạ độ không hợp lệ.");
        }

        var source = ReadString(json, "source");
        var normalized = new JsonObject
        {
            ["lat"] = lat,
            ["lng"] = lng,
            ["accuracy"] = ReadDouble(json, "accuracy"),
            ["address"] = Truncate(ReadString(json, "address"), 300),
            ["source"] = source is "room" or "gps" or "manual" ? source : "manual",
        };
        return new NormalizedPayload(normalized.ToJsonString(), null);
    }

    private async Task<Result<NormalizedPayload>> NormalizeRoomAsync(JsonObject json, CancellationToken ct)
    {
        var roomId = json["roomId"]?.ToString();
        if (string.IsNullOrWhiteSpace(roomId))
        {
            return Error.Validation("invalid_room", "Thiếu roomId.");
        }

        var room = await rooms.GetRoomAsync(roomId, ct);
        if (room is null)
        {
            return Error.Validation("invalid_room", "Không tìm thấy phòng.");
        }

        var normalized = new JsonObject
        {
            ["roomId"] = room.Id,
            ["buildingId"] = room.BuildingId,
            ["buildingName"] = room.BuildingName,
            ["roomTitle"] = room.RoomTitle,
            ["address"] = room.Address,
            ["priceFrom"] = room.PriceFrom,
            ["availableRooms"] = room.AvailableRooms,
            ["thumbUrl"] = room.ThumbUrl,
            ["tags"] = new JsonArray(room.Tags.Select(t => (JsonNode?)JsonValue.Create(t)).ToArray()),
        };
        return new NormalizedPayload(normalized.ToJsonString(), null);
    }

    private async Task<Result<NormalizedPayload>> NormalizeAppointmentAsync(JsonObject json, CancellationToken ct)
    {
        var id = json["appointmentId"]?.ToString();
        var appointment = string.IsNullOrWhiteSpace(id) ? null : await appointments.GetAppointmentAsync(id, ct);
        if (appointment is null)
        {
            return Error.Validation("invalid_appointment", "Không tìm thấy lịch hẹn.");
        }

        var normalized = new JsonObject
        {
            ["appointmentId"] = appointment.Id,
            ["time"] = appointment.Time.ToString("O", CultureInfo.InvariantCulture),
            ["place"] = appointment.Place,
            ["status"] = appointment.StatusId,
            ["roomId"] = appointment.RoomId,
        };
        return new NormalizedPayload(normalized.ToJsonString(), null);
    }

    private async Task<Result<NormalizedPayload>> NormalizeDepositAsync(JsonObject json, CancellationToken ct)
    {
        var id = json["depositId"]?.ToString();
        var deposit = string.IsNullOrWhiteSpace(id) ? null : await deposits.GetDepositAsync(id, ct);
        if (deposit is null)
        {
            return Error.Validation("invalid_deposit", "Không tìm thấy phiếu cọc.");
        }

        var normalized = new JsonObject
        {
            ["depositId"] = deposit.Id,
            ["roomTitle"] = deposit.RoomTitle,
            ["amount"] = deposit.Amount,
            ["status"] = deposit.StatusId,
            ["customerName"] = deposit.CustomerName,
        };
        return new NormalizedPayload(normalized.ToJsonString(), null);
    }

    /// <summary>S-11: chỉ đọc khi đúng kiểu chuỗi (số/object → null thay vì ném InvalidOperationException → 500).</summary>
    private static string? ReadString(JsonObject json, string name) =>
        json[name]?.GetValueKind() == JsonValueKind.String ? json[name]!.GetValue<string>() : null;

    private static double? ReadDouble(JsonObject json, string name) =>
        json[name]?.GetValueKind() == JsonValueKind.Number ? json[name]!.GetValue<double>() : null;

    private static string? Truncate(string? value, int max)
    {
        if (value is null || value.Length <= max)
        {
            return value;
        }

        return value[..max];
    }
}

public sealed record NormalizedPayload(string? Payload, Attachment? Attachment);
