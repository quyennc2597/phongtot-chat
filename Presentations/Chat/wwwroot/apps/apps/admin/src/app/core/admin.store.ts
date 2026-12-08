import {
  type AdminStartConversationRequest,
  type AppType,
  type BroadcastDto,
  type BroadcastRequest,
  ChatApiService,
  ContextType,
  type ConversationListItemDto,
  ConversationStore,
  type MessageTemplateDto,
  type MonitorCountsDto,
  type ParticipantDto,
  ParticipantStatus,
  type SaveTemplateRequest,
  TemplateKind,
  computed,
  inject,
  newClientMsgId,
  signal,
} from '@phongtot/chat-core';
import { AdminApiService, type MonitorParams, type SupportStaffDto } from './admin-api.service';

export interface RoomOption {
  roomId: string;
  title: string;
}

/** Store của app admin: số đếm, mẫu tin, danh sách giám sát, thao tác kiểm duyệt. */
export class AdminStore {
  private readonly api = inject(AdminApiService);
  private readonly conversations = inject(ConversationStore);
  private readonly chatApi = inject(ChatApiService);

  readonly counts = signal<MonitorCountsDto | null>(null);
  readonly templates = signal<readonly MessageTemplateDto[]>([]);
  readonly monitorItems = signal<readonly ConversationListItemDto[]>([]);
  readonly monitorCursor = signal<string | null>(null);
  readonly monitorLoading = signal(false);
  /** id tin đã được xử lý cờ (ẩn hoặc bỏ qua) trong phiên này. */
  readonly handledFlags = signal<readonly number[]>([]);

  /** Mẫu tin admin dùng khi chat (không gồm câu hỏi gợi ý / lời chào). */
  readonly activeTemplates = computed(() =>
    this.templates()
      .filter((t) => t.isActive && (t.typeId ?? TemplateKind.AdminReply) === TemplateKind.AdminReply)
      .slice()
      .sort((a, b) => a.sortOrder - b.sortOrder),
  );

  templatesFor(appType: AppType | null | undefined): MessageTemplateDto[] {
    return this.activeTemplates().filter(
      (t) => t.targetAppTypeId === null || t.targetAppTypeId === undefined || t.targetAppTypeId === appType,
    );
  }

  async loadCounts(): Promise<void> {
    try {
      this.counts.set(await this.api.counts());
    } catch (err: unknown) {
      console.warn('[admin] counts lỗi', err);
    }
  }

  /** Tải mẫu tin (kể cả mẫu tắt — trang /templates cần; composer/modal tự lọc `isActive`). */
  async loadTemplates(): Promise<void> {
    try {
      this.templates.set(await this.api.templates(true));
    } catch (err: unknown) {
      console.warn('[admin] templates lỗi', err);
    }
  }

  async saveTemplate(id: number | null, body: SaveTemplateRequest): Promise<void> {
    const saved = await (id === null ? this.api.createTemplate(body) : this.api.updateTemplate(id, body));
    this.templates.update((list) => (id === null ? [...list, saved] : list.map((t) => (t.id === id ? saved : t))));
  }

  async deleteTemplate(id: number): Promise<void> {
    await this.api.deleteTemplate(id);
    this.templates.update((list) => list.filter((t) => t.id !== id));
  }

  async loadMonitor(p: MonitorParams, append = false): Promise<void> {
    this.monitorLoading.set(true);
    try {
      const page = await this.api.monitor({ ...p, cursor: append ? this.monitorCursor() : null });
      this.monitorItems.update((list) => (append ? [...list, ...page.items] : page.items));
      this.monitorCursor.set(page.nextCursor ?? null);
    } finally {
      this.monitorLoading.set(false);
    }
  }

  /** "Nhắn tin mới": mở/tạo hội thoại 1-1 + gửi tin đầu tiên (server dùng lại hội thoại cũ nếu đã có). */
  async startConversation(req: Omit<AdminStartConversationRequest, 'clientMsgId'>): Promise<ConversationListItemDto> {
    const res = await this.api.startConversation({ ...req, clientMsgId: newClientMsgId() });
    const conv = res.conversation;
    this.conversations.upsert(conv);
    return conv;
  }

  /** Tìm người nhận cho "Nhắn tin mới" (GET /api/participants/search). */
  searchParticipants(appType: AppType, q: string): Promise<ParticipantDto[]> {
    return this.chatApi.searchParticipants(appType, q);
  }

  /**
   * Phòng đã từng trao đổi với người này (từ ngữ cảnh các hội thoại trong hộp thư) — nguồn cho dropdown "Gắn với phòng".
   * Backend chưa có API phòng theo người (M-08); modal cho nhập mã phòng khác.
   */
  knownRoomsOf(p: ParticipantDto): RoomOption[] {
    const out = new Map<string, RoomOption>();
    for (const c of this.conversations.conversations()) {
      const same =
        (p.participantId !== null && p.participantId !== undefined && c.counterpart.participantId === p.participantId) ||
        c.counterpart.userId === p.userId;
      if (same && c.contextTypeId === ContextType.Room && c.contextId && !out.has(c.contextId)) {
        out.set(c.contextId, { roomId: c.contextId, title: c.contextTitle ?? c.contextId });
      }
    }
    return [...out.values()];
  }

  /** Hội thoại theo id: hộp thư của tôi trước, rồi danh sách giám sát. */
  findConversation(id: string): ConversationListItemDto | null {
    return this.conversations.byId(id) ?? this.monitorItems().find((c) => c.id === id) ?? null;
  }

  async hideMessage(messageId: number): Promise<void> {
    await this.api.hideMessage(messageId, 'flagged');
    this.handledFlags.update((ids) => [...ids, messageId]);
  }

  async dismissFlag(messageId: number): Promise<void> {
    await this.api.dismissFlag(messageId);
    this.handledFlags.update((ids) => [...ids, messageId]);
  }

  /** Danh sách nhân viên hỗ trợ cho hộp thoại "Chuyển cho nhân viên khác" (D-047). */
  staff(): Promise<SupportStaffDto[]> {
    return this.api.staff();
  }

  /** Chuyển hội thoại cho nhân viên khác; Hub `conversationUpdated` cập nhật cho mọi admin. */
  async transfer(conversationId: string, to: SupportStaffDto): Promise<void> {
    await this.api.assign(conversationId, to.participantId);
    const conv = this.conversations.byId(conversationId);
    if (conv) {
      this.conversations.upsert({
        ...conv,
        assignedAdminParticipantId: to.participantId,
        assignment: to.isMe ? 'mine' : 'others',
        assignedAdminName: to.isMe ? null : to.displayName,
      });
    }
  }

  /** Nhận xử lý (kể cả nhận thay đồng nghiệp). Hub `conversationUpdated` sẽ cập nhật lại tên chính xác cho mọi admin. */
  async claim(conversationId: string): Promise<void> {
    await this.api.claim(conversationId);
    const conv = this.conversations.byId(conversationId);
    if (conv) {
      this.conversations.upsert({ ...conv, assignment: 'mine', assignedAdminName: null });
    }
  }

  async resolve(conversationId: string): Promise<void> {
    await this.api.resolve(conversationId);
  }

  /** Hạn chế tài khoản: không gửi được tin, vẫn đọc được; ngắt phiên để áp dụng ngay. */
  async restrict(participantId: number): Promise<void> {
    await this.api.restrict(participantId, { statusId: ParticipantStatus.Restricted, reason: null, forceLogout: true });
  }

  broadcast(body: BroadcastRequest): Promise<BroadcastDto> {
    return this.api.broadcast(body);
  }
}
