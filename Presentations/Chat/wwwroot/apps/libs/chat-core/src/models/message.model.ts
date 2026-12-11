import { type AppType, type MessageStatus, type MessageType } from './enums';

/** Khớp `MessageDto` (MessageDto.cs). `payload` là CHUỖI JSON (xem payloads.ts). */
export interface MessageDto {
  id: number;
  conversationId: string;
  clientMsgId: string;
  senderParticipantId?: number | null;
  senderDisplayName?: string | null;
  senderStaffName?: string | null;
  senderAppTypeId?: AppType | null;
  typeId: MessageType;
  content?: string | null;
  payload?: string | null;
  statusId: MessageStatus;
  flagReason?: string | null;
  createdAt: string;
  /** Tin được trả lời (trích dẫn). */
  replyTo?: MessageReplyDto | null;
}

/** Khớp `MessageReplyDto`: trích dẫn ngắn của tin được trả lời. `unavailable` = tin gốc đã bị ẩn/xoá. */
export interface MessageReplyDto {
  id: number;
  senderDisplayName?: string | null;
  typeId: MessageType;
  preview?: string | null;
  unavailable: boolean;
}

export interface MessagePage {
  items: MessageDto[];
  nextBefore?: number | null;
}

/** Khớp `SyncResult`. */
export interface SyncResult {
  messages: MessageDto[];
  hasMore: boolean;
  lastMessageId: number;
}

/** Tham số Hub `SendMessage`. */
export interface SendMessageRequest {
  conversationId: string;
  clientMsgId: string;
  typeId: MessageType;
  content: string | null;
  payload: string | null;
  /** Trả lời một tin cùng hội thoại. */
  replyToMessageId?: number | null;
}

/** Khớp `SendMessageResult`. */
export interface SendMessageResult {
  messageId: number;
  clientMsgId: string;
  createdAt: string;
  duplicate?: boolean;
}

export interface UnreadCountDto {
  /** Tối đa 100 (server không đếm quá) — 100 nghĩa là "99+". */
  count: number;
  /** Chuỗi badge: "0" … "99" hoặc "99+". */
  label?: string;
}

/** Trạng thái phía client của một tin (optimistic UI). */
export type LocalSendState = 'sending' | 'failed' | 'sent';

/**
 * Tin trong store: DTO server (nếu đã có) + trạng thái cục bộ.
 * Khoá duy nhất là `clientMsgId` (ghép optimistic ↔ server).
 */
export interface ChatMessage {
  clientMsgId: string;
  /** 0 khi chưa được server xác nhận. */
  id: number;
  conversationId: string;
  senderParticipantId: number | null;
  senderDisplayName: string | null;
  senderStaffName: string | null;
  senderAppType: AppType | null;
  type: MessageType;
  content: string | null;
  payload: string | null;
  status: MessageStatus;
  flagReason: string | null;
  createdAt: string;
  local: LocalSendState;
  /** true nếu tin do người dùng hiện tại tạo trên thiết bị này. */
  localOrigin: boolean;
  /** 0–100 khi đang upload tệp đính kèm. */
  uploadProgress: number | null;
  /** URL blob: xem trước ảnh/video trước khi upload xong. */
  localPreviewUrl: string | null;
  /** Mô tả lỗi để hiển thị (vd "Gửi lỗi – Thử lại"). */
  error: string | null;
  /** Tin được trả lời (từ server, hoặc gắn sẵn khi gửi để hiện ngay). */
  replyTo: MessageReplyDto | null;
}

/** Sự kiện Hub `read`. */
export interface ReadEvent {
  conversationId: string;
  participantId: number;
  lastMessageId: number;
}

/** Sự kiện Hub `typing`. */
export interface TypingEvent {
  conversationId: string;
  participantId: number;
  displayName: string;
}

/** Sự kiện Hub `presence` (quyết định #21: backend đổi trường thành `isOnline`; `online` là tên cũ, vẫn đọc để tương thích). */
export interface PresenceEvent {
  participantId: number;
  isOnline: boolean;
}

export interface RawPresenceEvent {
  participantId: number;
  isOnline?: boolean;
  online?: boolean;
}

/** Sự kiện Hub `conversationUpdated`: CHỈ có id (DTO danh sách phụ thuộc người xem) → client tự tải lại. */
export interface ConversationUpdatedEvent {
  conversationId: string;
}

/** Sự kiện Hub `forceLogout`. `reason` vd "token_expired", "banned", "restricted". */
export interface ForceLogoutEvent {
  reason?: string | null;
}
