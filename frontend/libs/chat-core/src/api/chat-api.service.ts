import { HttpClient, type HttpEvent, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { type Observable } from 'rxjs';
import { CHAT_CONFIG } from '../config/chat-config';
import {
  type AppType,
  type ConversationDetailDto,
  type ConversationGreetingDto,
  type ConversationFilterKey,
  type ConversationListItemDto,
  type ConversationPage,
  type ConversationRoomDto,
  type DownloadUrlDto,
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

export interface ConversationListParams {
  cursor?: string | null;
  filter?: ConversationFilterKey;
  role?: AppType | null;
  q?: string | null;
  limit?: number;
}

/**
 * Client REST của chat (PROMPT 9). Model tự định nghĩa trong `chat-core/models`.
 * TODO(api-client): khi `npm run gen:api` chạy được → thay thân các method bằng client NSwag
 * trong `@phongtot/api-client`, GIỮ NGUYÊN chữ ký công khai để store không phải sửa.
 */
@Injectable({ providedIn: 'root' })
export class ChatApiService {
  private readonly http = inject(HttpClient);
  private readonly base = `${inject(CHAT_CONFIG).apiBaseUrl}/api`;

  getConversations(p: ConversationListParams = {}): Observable<ConversationPage> {
    let params = new HttpParams().set('filter', p.filter ?? 'all').set('limit', String(p.limit ?? 30));
    if (p.cursor) params = params.set('cursor', p.cursor);
    if (p.role !== null && p.role !== undefined) params = params.set('role', String(p.role));
    if (p.q) params = params.set('q', p.q);
    return this.http.get<ConversationPage>(`${this.base}/conversations`, { params });
  }

  getConversation(id: string): Observable<ConversationDetailDto> {
    return this.http.get<ConversationDetailDto>(`${this.base}/conversations/${encodeURIComponent(id)}`);
  }

  /** Phòng / tòa nhà của hội thoại, lấy trực tiếp từ pfr-api (404 nếu chưa gắn phòng hoặc pfr-api không trả). */
  getConversationRoom(id: string): Observable<ConversationRoomDto> {
    return this.http.get<ConversationRoomDto>(`${this.base}/conversations/${encodeURIComponent(id)}/room`);
  }

  startConversation(body: StartConversationRequest): Observable<ConversationListItemDto> {
    return this.http.post<ConversationListItemDto>(`${this.base}/conversations`, body);
  }

  getMessages(conversationId: string, before: number | null, limit = 30): Observable<MessagePage> {
    let params = new HttpParams().set('limit', String(limit));
    if (before !== null) params = params.set('before', String(before));
    return this.http.get<MessagePage>(`${this.base}/conversations/${encodeURIComponent(conversationId)}/messages`, { params });
  }

  markRead(conversationId: string, lastMessageId: number): Observable<unknown> {
    return this.http.post(`${this.base}/conversations/${encodeURIComponent(conversationId)}/read`, { lastMessageId });
  }

  getUnreadCount(): Observable<UnreadCountDto> {
    return this.http.get<UnreadCountDto>(`${this.base}/unread-count`);
  }

  sync(sinceMessageId: number): Observable<SyncResult> {
    return this.http.get<SyncResult>(`${this.base}/sync`, { params: new HttpParams().set('sinceMessageId', String(sinceMessageId)) });
  }

  /** Upload ảnh/file nhỏ (multipart). Trả HttpEvent để hiện tiến trình. */
  uploadFile(form: FormData): Observable<HttpEvent<UploadFileResult>> {
    return this.http.post<UploadFileResult>(`${this.base}/files`, form, { reportProgress: true, observe: 'events' });
  }

  /** Ký hàng loạt URL xem cho key ảnh/thumbnail (SignFileUrlsHandler). Trả map key → URL. */
  signFileUrls(keys: readonly string[]): Observable<Record<string, string>> {
    return this.http.post<Record<string, string>>(`${this.base}/files/sign`, { keys });
  }

  getDownloadUrl(attachmentId: number): Observable<DownloadUrlDto> {
    return this.http.get<DownloadUrlDto>(`${this.base}/files/${attachmentId}/download-url`);
  }

  reportMessage(messageId: number, reason: ReportReason, note: string | null): Observable<unknown> {
    return this.http.post(`${this.base}/messages/${messageId}/report`, { reason, note });
  }

  /** Chặn — backend bắt buộc query `conversationId` (hội thoại Direct chung của hai người). */
  block(participantId: number, conversationId: string): Observable<unknown> {
    const params = new HttpParams().set('conversationId', conversationId);
    return this.http.post(`${this.base}/blocks/${participantId}`, {}, { params });
  }

  unblock(participantId: number): Observable<unknown> {
    return this.http.delete(`${this.base}/blocks/${participantId}`);
  }

  registerDevice(token: string, platform: number): Observable<unknown> {
    return this.http.post(`${this.base}/devices`, { token, platform });
  }

  searchParticipants(appType: AppType, q: string): Observable<ParticipantDto[]> {
    const params = new HttpParams().set('appType', String(appType)).set('q', q);
    return this.http.get<ParticipantDto[]>(`${this.base}/participants/search`, { params });
  }

  // ---------------------------------------------------------------- tin soạn sẵn (ADR-0025)

  /** Câu hỏi gợi ý cho vai trò hiện tại + mẫu tin cá nhân (môi giới / chủ nhà). */
  getMyTemplates(): Observable<MyTemplatesDto> {
    return this.http.get<MyTemplatesDto>(`${this.base}/templates/mine`);
  }

  createMyTemplate(body: SaveMyTemplateRequest): Observable<MessageTemplateDto> {
    return this.http.post<MessageTemplateDto>(`${this.base}/templates/mine`, body);
  }

  updateMyTemplate(id: number, body: SaveMyTemplateRequest): Observable<MessageTemplateDto> {
    return this.http.put<MessageTemplateDto>(`${this.base}/templates/mine/${id}`, body);
  }

  deleteMyTemplate(id: number): Observable<unknown> {
    return this.http.delete(`${this.base}/templates/mine/${id}`);
  }

  /** Lời chào riêng (rỗng = dùng mặc định của admin). */
  saveMyGreeting(text: string): Observable<unknown> {
    return this.http.put(`${this.base}/templates/mine/greeting`, { text });
  }

  getConversationGreeting(conversationId: string): Observable<ConversationGreetingDto> {
    return this.http.get<ConversationGreetingDto>(`${this.base}/conversations/${encodeURIComponent(conversationId)}/greeting`);
  }

  /** Kết quả xử lý file sau khi tus upload xong (404 khi server đang xử lý / hết hạn). */
  getTusResult(fileId: string): Observable<TusUploadResult> {
    return this.http.get<TusUploadResult>(`${this.base}/files/tus-result/${encodeURIComponent(fileId)}`);
  }

  /** URL cho tus (upload video). */
  get tusEndpoint(): string {
    return `${this.base}/files/tus`;
  }
}
