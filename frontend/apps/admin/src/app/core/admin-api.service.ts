import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import {
  type AdminStartConversationRequest,
  type AdminStartConversationResult,
  type BroadcastDto,
  type BroadcastRequest,
  CHAT_CONFIG,
  type ConversationPage,
  type MessageTemplateDto,
  type MonitorCountsDto,
  type ParticipantStateDto,
  type RestrictRequest,
  type SaveTemplateRequest,
} from '@phongtot/chat-core';
import { type Observable } from 'rxjs';

export interface MonitorParams {
  flagged?: boolean | null;
  /** Cặp vai trò, vd "1-2" (Khách↔Môi giới), "2-3" (Môi giới↔Chủ nhà). */
  pair?: string | null;
  q?: string | null;
  cursor?: string | null;
}

/**
 * REST riêng của admin (PROMPT 9, scope:admin — không dùng trong chat-web).
 * Khớp `backend/src/PhongTot.Chat.Api/Endpoints/AdminEndpoints.cs` (quyết định #21: backend là chuẩn).
 * `messages/{id}/dismiss-flag` backend đang bổ sung (H-06).
 * TODO(api-client): thay bằng client NSwag khi `npm run gen:api` chạy được.
 */
@Injectable({ providedIn: 'root' })
export class AdminApiService {
  private readonly http = inject(HttpClient);
  private readonly base = `${inject(CHAT_CONFIG).apiBaseUrl}/api/admin`;

  monitor(p: MonitorParams): Observable<ConversationPage> {
    let params = new HttpParams();
    if (p.flagged !== null && p.flagged !== undefined) params = params.set('flagged', String(p.flagged));
    if (p.pair) params = params.set('pair', p.pair);
    if (p.q) params = params.set('q', p.q);
    if (p.cursor) params = params.set('cursor', p.cursor);
    return this.http.get<ConversationPage>(`${this.base}/monitor/conversations`, { params });
  }

  /** Số đếm cho thanh trên / sidebar (GET /api/admin/counts). */
  counts(): Observable<MonitorCountsDto> {
    return this.http.get<MonitorCountsDto>(`${this.base}/counts`);
  }

  /** 201 tạo mới / 200 dùng lại hội thoại 1-1 cũ; trả `{ conversation, created, firstMessage }`. */
  startConversation(body: AdminStartConversationRequest): Observable<AdminStartConversationResult> {
    return this.http.post<AdminStartConversationResult>(`${this.base}/conversations`, body);
  }

  hideMessage(messageId: number, reason: string | null): Observable<unknown> {
    return this.http.post(`${this.base}/messages/${messageId}/hide`, { reason });
  }

  /** "Bỏ qua" cảnh báo tự động (backend bổ sung theo H-06). */
  dismissFlag(messageId: number): Observable<unknown> {
    return this.http.post(`${this.base}/messages/${messageId}/dismiss-flag`, {});
  }

  resolve(conversationId: string): Observable<unknown> {
    return this.http.post(`${this.base}/conversations/${encodeURIComponent(conversationId)}/resolve`, {});
  }

  lock(conversationId: string): Observable<unknown> {
    return this.http.post(`${this.base}/conversations/${encodeURIComponent(conversationId)}/lock`, {});
  }

  assign(conversationId: string, adminParticipantId: number): Observable<unknown> {
    return this.http.post(`${this.base}/conversations/${encodeURIComponent(conversationId)}/assign`, { adminParticipantId });
  }

  restrict(participantId: number, body: RestrictRequest): Observable<ParticipantStateDto> {
    return this.http.post<ParticipantStateDto>(`${this.base}/participants/${participantId}/restrict`, body);
  }

  /**
   * Mẫu tin admin + câu hỏi gợi ý + lời chào mặc định (`kind=all`, không gồm mẫu cá nhân của môi giới).
   * Mặc định chỉ mẫu đang dùng; trang quản lý mẫu tin cần `includeInactive=true`.
   */
  templates(includeInactive = false): Observable<MessageTemplateDto[]> {
    let params = new HttpParams().set('kind', 'all');
    if (includeInactive) params = params.set('includeInactive', 'true');
    return this.http.get<MessageTemplateDto[]>(`${this.base}/templates`, { params });
  }

  createTemplate(body: SaveTemplateRequest): Observable<MessageTemplateDto> {
    return this.http.post<MessageTemplateDto>(`${this.base}/templates`, body);
  }

  updateTemplate(id: number, body: SaveTemplateRequest): Observable<MessageTemplateDto> {
    return this.http.put<MessageTemplateDto>(`${this.base}/templates/${id}`, body);
  }

  broadcast(body: BroadcastRequest): Observable<BroadcastDto> {
    return this.http.post<BroadcastDto>(`${this.base}/broadcasts`, body);
  }
}
