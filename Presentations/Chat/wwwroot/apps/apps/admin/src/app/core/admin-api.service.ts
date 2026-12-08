import {
  type AdminStartConversationRequest,
  type AdminStartConversationResult,
  type BroadcastDto,
  type BroadcastRequest,
  ChatHttp,
  type ConversationPage,
  type MessageTemplateDto,
  type MonitorCountsDto,
  type ParticipantStateDto,
  type RestrictRequest,
  type SaveTemplateRequest,
  inject,
} from '@phongtot/chat-core';
import type { BacklogReport, MessageVolumeReport, ModerationReport, ReportPeriod, ResponderReport, SupportReport } from './report.models';

/** Khớp `SupportStaffDto` (AdminDtos.cs) — nhân viên hỗ trợ để chuyển hội thoại (D-047). */
export interface SupportStaffDto {
  participantId: number;
  displayName: string;
  avatarUrl?: string | null;
  /** Số hội thoại Hỗ trợ đang mở giao cho người này. */
  openAssigned: number;
  isOnline: boolean;
  isMe: boolean;
}

export interface MonitorParams {
  flagged?: boolean | null;
  /** Cặp vai trò, vd "1-2" (Khách↔Môi giới), "2-3" (Môi giới↔Chủ nhà). */
  pair?: string | null;
  q?: string | null;
  cursor?: string | null;
}

/**
 * REST riêng của admin (PROMPT 9, scope:admin — không dùng trong chat-web).
 * Khớp `Presentations/Chat/Endpoints/AdminEndpoints.cs` (quyết định #21: backend là chuẩn).
 * `messages/{id}/dismiss-flag` backend đang bổ sung (H-06).
 * HTTP qua `ChatHttp` của chat-core (tự ghép apiBaseUrl, gắn token + X-App-Type, thử lại khi 401) — trả Promise.
 * TODO(api-client): thay bằng client NSwag khi `npm run gen:api` chạy được.
 */
export class AdminApiService {
  private readonly http = inject(ChatHttp);
  private readonly base = '/api/admin';

  monitor(p: MonitorParams): Promise<ConversationPage> {
    const params = { flagged: p.flagged ?? null, pair: p.pair || null, q: p.q || null, cursor: p.cursor || null };
    return this.http.get<ConversationPage>(`${this.base}/monitor/conversations`, { params });
  }

  /** Số đếm cho thanh trên / sidebar (GET /api/admin/counts). */
  counts(): Promise<MonitorCountsDto> {
    return this.http.get<MonitorCountsDto>(`${this.base}/counts`);
  }

  /** 201 tạo mới / 200 dùng lại hội thoại 1-1 cũ; trả `{ conversation, created, firstMessage }`. */
  startConversation(body: AdminStartConversationRequest): Promise<AdminStartConversationResult> {
    return this.http.post<AdminStartConversationResult>(`${this.base}/conversations`, body);
  }

  hideMessage(messageId: number, reason: string | null): Promise<unknown> {
    return this.http.post<unknown>(`${this.base}/messages/${messageId}/hide`, { reason });
  }

  /** "Bỏ qua" cảnh báo tự động (backend bổ sung theo H-06). */
  dismissFlag(messageId: number): Promise<unknown> {
    return this.http.post<unknown>(`${this.base}/messages/${messageId}/dismiss-flag`, {});
  }

  resolve(conversationId: string): Promise<unknown> {
    return this.http.post<unknown>(`${this.base}/conversations/${encodeURIComponent(conversationId)}/resolve`, {});
  }

  lock(conversationId: string): Promise<unknown> {
    return this.http.post<unknown>(`${this.base}/conversations/${encodeURIComponent(conversationId)}/lock`, {});
  }

  /** Nhân viên hỗ trợ (admin đã từng vào chat), đang trực tuyến lên trước — D-047. */
  staff(): Promise<SupportStaffDto[]> {
    return this.http.get<SupportStaffDto[]>(`${this.base}/staff`);
  }

  /** Nhận xử lý hội thoại hỗ trợ về mình (D-046) — server giao cho người gọi khi không truyền adminParticipantId. */
  claim(conversationId: string): Promise<unknown> {
    return this.http.post<unknown>(`${this.base}/conversations/${encodeURIComponent(conversationId)}/assign`, {});
  }

  assign(conversationId: string, adminParticipantId: number): Promise<unknown> {
    return this.http.post<unknown>(`${this.base}/conversations/${encodeURIComponent(conversationId)}/assign`, { adminParticipantId });
  }

  restrict(participantId: number, body: RestrictRequest): Promise<ParticipantStateDto> {
    return this.http.post<ParticipantStateDto>(`${this.base}/participants/${participantId}/restrict`, body);
  }

  /**
   * Mẫu tin admin + câu hỏi gợi ý + lời chào mặc định (`typeId=all`, không gồm mẫu cá nhân của môi giới).
   * Mặc định chỉ mẫu đang dùng; trang quản lý mẫu tin cần `includeInactive=true`.
   */
  templates(includeInactive = false): Promise<MessageTemplateDto[]> {
    const params = { typeId: 'all', includeInactive: includeInactive ? 'true' : null };
    return this.http.get<MessageTemplateDto[]>(`${this.base}/templates`, { params });
  }

  createTemplate(body: SaveTemplateRequest): Promise<MessageTemplateDto> {
    return this.http.post<MessageTemplateDto>(`${this.base}/templates`, body);
  }

  updateTemplate(id: number, body: SaveTemplateRequest): Promise<MessageTemplateDto> {
    return this.http.put<MessageTemplateDto>(`${this.base}/templates/${id}`, body);
  }

  deleteTemplate(id: number): Promise<void> {
    return this.http.delete(`${this.base}/templates/${id}`);
  }

  broadcast(body: BroadcastRequest): Promise<BroadcastDto> {
    return this.http.post<BroadcastDto>(`${this.base}/broadcasts`, body);
  }

  // ---- Báo cáo quản lý tin nhắn (GET /api/admin/stats/*, D-038)
  statsMessages(p: ReportPeriod): Promise<MessageVolumeReport> {
    return this.http.get<MessageVolumeReport>(`${this.base}/stats/messages`, { params: { from: p.from, to: p.to } });
  }

  statsSupport(p: ReportPeriod): Promise<SupportReport> {
    return this.http.get<SupportReport>(`${this.base}/stats/support`, { params: { from: p.from, to: p.to } });
  }

  statsResponders(p: ReportPeriod): Promise<ResponderReport> {
    return this.http.get<ResponderReport>(`${this.base}/stats/responders`, { params: { from: p.from, to: p.to } });
  }

  statsBacklog(minWaitMinutes: number): Promise<BacklogReport> {
    return this.http.get<BacklogReport>(`${this.base}/stats/backlog`, { params: { minWaitMinutes, limit: 200 } });
  }

  statsModeration(p: ReportPeriod): Promise<ModerationReport> {
    return this.http.get<ModerationReport>(`${this.base}/stats/moderation`, { params: { from: p.from, to: p.to } });
  }
}
