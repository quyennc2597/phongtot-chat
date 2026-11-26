import { type AppType, type ContextType, type ParticipantStatus } from './enums';
import { type ConversationListItemDto } from './conversation.model';
import { type SendMessageResult } from './message.model';

/** Khớp `ParticipantDto` (ParticipantDto.cs). `participantId` null nếu người đó chưa từng vào chat. */
export interface ParticipantDto {
  participantId?: number | null;
  userId: string;
  appType: AppType;
  displayName: string;
  avatarUrl?: string | null;
  phoneMasked?: string | null;
  description?: string | null;
  status: ParticipantStatus;
}

/** Khớp `MonitorCountsDto` (AdminDtos.cs). */
export interface MonitorCountsDto {
  myInbox: number;
  myInboxUnread: number;
  monitored: number;
  flagged: number;
  openReports: number;
}

/** Khớp `MessageTemplateDto`. */
export interface MessageTemplateDto {
  id: number;
  title: string;
  body: string;
  targetAppType?: AppType | null;
  isActive: boolean;
  sortOrder: number;
}

export interface SaveTemplateRequest {
  title: string;
  body: string;
  targetAppType: AppType | null;
  isActive: boolean;
  sortOrder: number;
}

/** Body `POST /api/admin/conversations` (AdminStartConversationCommand). */
export interface AdminStartConversationRequest {
  targetParticipantId?: number | null;
  targetUserId?: string | null;
  targetAppType?: AppType | null;
  contextType: ContextType;
  contextId?: string | null;
  firstMessage?: string | null;
  clientMsgId?: string | null;
}

/** Kết quả `POST /api/admin/conversations` (AdminStartConversationResult): 201 tạo mới, 200 dùng lại. */
export interface AdminStartConversationResult {
  conversation: ConversationListItemDto;
  created: boolean;
  firstMessage?: SendMessageResult | null;
}

/** Body `POST /api/admin/broadcasts` (CreateBroadcastCommand): `targets` ≥ 1 nhóm, `scheduledAt` ISO UTC (có Z). */
export interface BroadcastRequest {
  title: string;
  body: string;
  targets: AppType[];
  scheduledAt: string | null;
}

/** Khớp `BroadcastDto`. `status`: 1 Scheduled, 2 Sending, 3 Sent, 4 Failed. */
export interface BroadcastDto {
  id: number;
  title: string;
  status: number;
  scheduledAt: string;
  sentCount: number;
}

/** Body `POST /api/admin/participants/{id}/restrict` (RestrictRequest). */
export interface RestrictRequest {
  status: ParticipantStatus;
  reason: string | null;
  forceLogout: boolean;
}

/** Khớp `ParticipantStateDto`. */
export interface ParticipantStateDto {
  participantId: number;
  status: ParticipantStatus;
}

export interface UploadFileResult {
  attachmentId: number;
  key: string;
  thumbKey?: string | null;
  contentType: string;
  sizeBytes: number;
  url: string;
  thumbUrl?: string | null;
}

/** Khớp `TusUploadResult` (GET /api/files/tus-result/{fileId}). */
export interface TusUploadResult {
  fileId: string;
  result?: UploadFileResult | null;
  errorCode?: string | null;
  errorMessage?: string | null;
}

export interface DownloadUrlDto {
  url: string;
  fileName: string;
  mime: string;
  sizeBytes: number;
  expiresAt: string;
}
