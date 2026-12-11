import { inject } from '../di';
import {
  type AdminAssignmentFilter,
  type AppType,
  type ConversationDetailDto,
  type ConversationGreetingDto,
  type ConversationFilterKey,
  type ConversationListItemDto,
  type ConversationPage,
  type ConversationRoomDto,
  type DownloadUrlDto,
  type FileLimitsDto,
  type MessagePage,
  type MessageTemplateDto,
  type MyTemplatesDto,
  type ParticipantDto,
  type SaveMyTemplateRequest,
  type ReportReason,
  type StartConversationRequest,
  type SyncResult,
  type TusUploadResult,
  type UnreadCountDto,
  type UploadFileResult,
} from '../models';
import { ChatHttp } from './chat-http';

export interface ConversationListParams {
  cursor?: string | null;
  filter?: ConversationFilterKey;
  role?: AppType | null;
  q?: string | null;
  limit?: number;
  /** (Admin) lọc theo người đang xử lý — D-046. */
  assigned?: AdminAssignmentFilter;
}

/**
 * Client REST của chat (PROMPT 9). Model tự định nghĩa trong `chat-core/models`.
 * TODO(api-client): khi `npm run gen:api` chạy được → thay thân các method bằng client NSwag
 * trong `@phongtot/api-client`, GIỮ NGUYÊN chữ ký công khai để store không phải sửa.
 * Mọi method trả Promise (ADR-0026); lỗi HTTP → `HttpError`.
 */
export class ChatApiService {
  private readonly http = inject(ChatHttp);
  /** Đường dẫn gốc; ChatHttp tự ghép `apiBaseUrl`. */
  private readonly base = '/api';

  getConversations(p: ConversationListParams = {}): Promise<ConversationPage> {
    const params = {
      filter: p.filter ?? 'all',
      limit: p.limit ?? 30,
      cursor: p.cursor || null,
      role: p.role ?? null,
      q: p.q || null,
      assigned: p.assigned && p.assigned !== 'all' ? p.assigned : null,
    };
    return this.http.get<ConversationPage>(`${this.base}/conversations`, { params });
  }

  getConversation(id: string): Promise<ConversationDetailDto> {
    return this.http.get<ConversationDetailDto>(`${this.base}/conversations/${encodeURIComponent(id)}`);
  }

  /** Phòng / tòa nhà của hội thoại, lấy trực tiếp từ pfr-api (404 nếu chưa gắn phòng hoặc pfr-api không trả). */
  getConversationRoom(id: string): Promise<ConversationRoomDto> {
    return this.http.get<ConversationRoomDto>(`${this.base}/conversations/${encodeURIComponent(id)}/room`);
  }

  startConversation(body: StartConversationRequest): Promise<ConversationListItemDto> {
    return this.http.post<ConversationListItemDto>(`${this.base}/conversations`, body);
  }

  getMessages(conversationId: string, before: number | null, limit = 30): Promise<MessagePage> {
    const params = { limit, before };
    return this.http.get<MessagePage>(`${this.base}/conversations/${encodeURIComponent(conversationId)}/messages`, { params });
  }

  markRead(conversationId: string, lastMessageId: number): Promise<unknown> {
    return this.http.post(`${this.base}/conversations/${encodeURIComponent(conversationId)}/read`, { lastMessageId });
  }

  /** Khách mở chat từ trang phongtot.com → server thêm tin hệ thống "Khách đang xem: …" (bỏ qua nếu trùng tin cuối). */
  notePageView(conversationId: string, url: string): Promise<boolean> {
    return this.http.post<boolean>(`${this.base}/conversations/${encodeURIComponent(conversationId)}/page-view`, { url });
  }

  getUnreadCount(): Promise<UnreadCountDto> {
    return this.http.get<UnreadCountDto>(`${this.base}/unread-count`);
  }

  sync(sinceMessageId: number): Promise<SyncResult> {
    return this.http.get<SyncResult>(`${this.base}/sync`, { params: { sinceMessageId } });
  }

  /** Upload ảnh/file nhỏ (multipart, XMLHttpRequest). `onProgress` nhận 0..100 khi đang gửi. */
  uploadFile(form: FormData, onProgress?: (percent: number) => void): Promise<UploadFileResult> {
    return this.http.upload<UploadFileResult>(`${this.base}/files`, form, { onProgress });
  }

  /** Ký hàng loạt URL xem cho key ảnh/thumbnail (SignFileUrlsHandler). Trả map key → URL. */
  signFileUrls(keys: readonly string[]): Promise<Record<string, string>> {
    return this.http.post<Record<string, string>>(`${this.base}/files/sign`, { keys });
  }

  getDownloadUrl(attachmentId: number): Promise<DownloadUrlDto> {
    return this.http.get<DownloadUrlDto>(`${this.base}/files/${attachmentId}/download-url`);
  }

  reportMessage(messageId: number, reason: ReportReason, note: string | null): Promise<unknown> {
    return this.http.post(`${this.base}/messages/${messageId}/report`, { reason, note });
  }

  /** Chặn — backend bắt buộc query `conversationId` (hội thoại Direct chung của hai người). */
  block(participantId: number, conversationId: string): Promise<unknown> {
    return this.http.post(`${this.base}/blocks/${participantId}`, {}, { params: { conversationId } });
  }

  unblock(participantId: number): Promise<unknown> {
    return this.http.delete(`${this.base}/blocks/${participantId}`);
  }

  registerDevice(token: string, platform: number): Promise<unknown> {
    return this.http.post(`${this.base}/devices`, { token, platform });
  }

  searchParticipants(appType: AppType, q: string): Promise<ParticipantDto[]> {
    return this.http.get<ParticipantDto[]>(`${this.base}/participants/search`, { params: { appTypeId: appType, q } });
  }

  // ---------------------------------------------------------------- tin soạn sẵn (ADR-0025)

  /** Giới hạn upload (số ảnh mỗi lần chọn, dung lượng) từ appsettings "Files". */
  getFileLimits(): Promise<FileLimitsDto> {
    return this.http.get<FileLimitsDto>(`${this.base}/files/limits`);
  }

  /** Câu hỏi gợi ý cho vai trò hiện tại + mẫu tin cá nhân (môi giới / chủ nhà). */
  getMyTemplates(): Promise<MyTemplatesDto> {
    return this.http.get<MyTemplatesDto>(`${this.base}/templates/mine`);
  }

  createMyTemplate(body: SaveMyTemplateRequest): Promise<MessageTemplateDto> {
    return this.http.post<MessageTemplateDto>(`${this.base}/templates/mine`, body);
  }

  updateMyTemplate(id: number, body: SaveMyTemplateRequest): Promise<MessageTemplateDto> {
    return this.http.put<MessageTemplateDto>(`${this.base}/templates/mine/${id}`, body);
  }

  deleteMyTemplate(id: number): Promise<unknown> {
    return this.http.delete(`${this.base}/templates/mine/${id}`);
  }

  /** Lời chào riêng (rỗng = dùng mặc định của admin). */
  saveMyGreeting(text: string): Promise<unknown> {
    return this.http.put(`${this.base}/templates/mine/greeting`, { text });
  }

  getConversationGreeting(conversationId: string): Promise<ConversationGreetingDto> {
    return this.http.get<ConversationGreetingDto>(`${this.base}/conversations/${encodeURIComponent(conversationId)}/greeting`);
  }

  /** Kết quả xử lý file sau khi tus upload xong (404 khi server đang xử lý / hết hạn). */
  getTusResult(fileId: string): Promise<TusUploadResult> {
    return this.http.get<TusUploadResult>(`${this.base}/files/tus-result/${encodeURIComponent(fileId)}`);
  }

  /** URL cho tus (upload video). */
  get tusEndpoint(): string {
    return this.http.buildUrl(`${this.base}/files/tus`);
  }
}
