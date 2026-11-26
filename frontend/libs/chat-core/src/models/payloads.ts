import { MessageType } from './enums';

/** Payload Image/Video/File sau khi server chuẩn hoá (PayloadNormalizer.cs). */
export interface AttachmentPayload {
  attachmentId: number;
  key: string;
  thumbKey?: string | null;
  w?: number | null;
  h?: number | null;
  durationSec?: number | null;
  size?: number | null;
  mime?: string | null;
  fileName?: string | null;
}

export interface LocationPayload {
  lat: number;
  lng: number;
  accuracy?: number | null;
  address?: string | null;
  source?: 'room' | 'gps' | 'manual';
}

export interface RoomCardPayload {
  roomId: string;
  buildingId?: string | null;
  buildingName: string;
  roomTitle?: string | null;
  address?: string | null;
  priceFrom?: number | null;
  availableRooms?: number | null;
  thumbUrl?: string | null;
  /** Tag nổi bật của phòng ("Nội thất hiện đại", "Vị trí trung tâm") — cần backend thêm vào snapshot thẻ phòng. */
  tags?: string[] | null;
}

export interface AppointmentPayload {
  appointmentId: string;
  time: string;
  place: string;
  /** Chuỗi trạng thái từ pfr-api, vd "confirmed", "requested". */
  status: string;
  roomId?: string | null;
}

export interface DepositPayload {
  depositId: string;
  roomTitle: string;
  amount: number;
  /** vd "pending_host", "confirmed", "paid". */
  status: string;
  customerName?: string | null;
}

export type ParsedPayload =
  | { kind: 'none' }
  | { kind: 'attachment'; data: AttachmentPayload }
  | { kind: 'location'; data: LocationPayload }
  | { kind: 'room'; data: RoomCardPayload }
  | { kind: 'appointment'; data: AppointmentPayload }
  | { kind: 'deposit'; data: DepositPayload };

function isRecord(v: unknown): v is Record<string, unknown> {
  return typeof v === 'object' && v !== null && !Array.isArray(v);
}

/** Parse chuỗi JSON payload theo loại tin. Sai định dạng → `{ kind: 'none' }` (không ném lỗi). */
export function parsePayload(type: MessageType, payload: string | null | undefined): ParsedPayload {
  if (!payload) {
    return { kind: 'none' };
  }
  let json: unknown;
  try {
    json = JSON.parse(payload);
  } catch {
    return { kind: 'none' };
  }
  if (!isRecord(json)) {
    return { kind: 'none' };
  }
  switch (type) {
    case MessageType.Image:
    case MessageType.Video:
    case MessageType.File:
      return typeof json['key'] === 'string' ? { kind: 'attachment', data: json as unknown as AttachmentPayload } : { kind: 'none' };
    case MessageType.Location:
      return typeof json['lat'] === 'number' && typeof json['lng'] === 'number'
        ? { kind: 'location', data: json as unknown as LocationPayload }
        : { kind: 'none' };
    case MessageType.RoomCard:
      return json['roomId'] !== undefined ? { kind: 'room', data: json as unknown as RoomCardPayload } : { kind: 'none' };
    case MessageType.Appointment:
      return json['appointmentId'] !== undefined ? { kind: 'appointment', data: json as unknown as AppointmentPayload } : { kind: 'none' };
    case MessageType.Deposit:
      return json['depositId'] !== undefined ? { kind: 'deposit', data: json as unknown as DepositPayload } : { kind: 'none' };
    default:
      return { kind: 'none' };
  }
}
