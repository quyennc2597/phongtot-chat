import { type AppType, type ContextType, type ParticipantStatus } from './enums';
import { type ConversationListItemDto } from './conversation.model';
import { type SendMessageResult } from './message.model';

/** Khớp `ParticipantDto` (ParticipantDto.cs). `participantId` null nếu người đó chưa từng vào chat. */
export interface ParticipantDto {
  participantId?: number | null;
  userId: string;
  appTypeId: AppType;
  displayName: string;
  avatarUrl?: string | null;
  phoneMasked?: string | null;
  /** Số đầy đủ — chỉ server trả cho admin. */
  phone?: string | null;
  description?: string | null;
  statusId: ParticipantStatus;
}

/** Khớp `MonitorCountsDto` (AdminDtos.cs). */
export interface MonitorCountsDto {
  myInbox: number;
  myInboxUnread: number;
  monitored: number;
  flagged: number;
  openReports: number;
}

/** Loại mẫu tin: 1 mẫu tin admin · 2 câu hỏi gợi ý (chip) · 3 mẫu tin cá nhân (môi giới / chủ nhà) · 4 lời chào mở đầu. */
export const TemplateKind = { AdminReply: 1, QuickQuestion: 2, Personal: 3, Greeting: 4 } as const;
export type TemplateKind = (typeof TemplateKind)[keyof typeof TemplateKind];

/** Khớp `MessageTemplateDto`. */
export interface MessageTemplateDto {
  id: number;
  title: string;
  body: string;
  /** AdminReply: loại NGƯỜI NHẬN · QuickQuestion: vai trò NGƯỜI THẤY · null = mọi vai trò. */
  targetAppTypeId?: AppType | null;
  isActive: boolean;
  sortOrder: number;
  typeId?: TemplateKind;
}

export interface SaveTemplateRequest {
  title: string;
  body: string;
  targetAppTypeId: AppType | null;
  isActive: boolean;
  sortOrder: number;
  typeId?: TemplateKind;
}

/** `GET /api/templates/mine`: câu hỏi gợi ý cho vai trò của mình + mẫu tin cá nhân (môi giới / chủ nhà). */
export interface MyTemplatesDto {
  quickQuestions: string[];
  templates: MessageTemplateDto[];
  canManage: boolean;
  /** Lời chào riêng (môi giới / chủ nhà); null = dùng lời chào mặc định của admin. */
  greeting?: string | null;
}

/** `GET /api/conversations/{id}/greeting`: lời chào của bên kia (không lưu thành tin). text null = không có. */
export interface ConversationGreetingDto {
  text: string | null;
  senderName: string | null;
}

export interface SaveMyTemplateRequest {
  title: string;
  body: string;
  sortOrder?: number;
}

/** Body `POST /api/admin/conversations` (AdminStartConversationCommand). */
export interface AdminStartConversationRequest {
  targetParticipantId?: number | null;
  targetUserId?: string | null;
  targetAppTypeId?: AppType | null;
  contextTypeId: ContextType;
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
  statusId: number;
  scheduledAt: string;
  sentCount: number;
}

/** Body `POST /api/admin/participants/{id}/restrict` (RestrictRequest). */
export interface RestrictRequest {
  statusId: ParticipantStatus;
  reason: string | null;
  forceLogout: boolean;
}

/** Khớp `ParticipantStateDto`. */
export interface ParticipantStateDto {
  participantId: number;
  statusId: ParticipantStatus;
}

/** `GET /api/files/limits` — giới hạn upload cấu hình ở appsettings "Files". */
export interface FileLimitsDto {
  maxImagesPerPick: number;
  maxImageBytes: number;
  maxVideoBytes: number;
  maxFileBytes: number;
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
