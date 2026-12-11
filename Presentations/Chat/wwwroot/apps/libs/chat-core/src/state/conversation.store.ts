import { ChatApiService, type ConversationListParams } from '../api/chat-api.service';
import { inject } from '../di';
import {
  type AdminAssignmentFilter,
  AppType,
  type ConversationFilterKey,
  type ConversationListItemDto,
  ConversationType,
  type MessageDto,
  MessageType,
  type PresenceEvent,
  type ReportReason,
  type StartConversationRequest,
} from '../models';
import { computed, signal } from '../reactivity';

/** Mới nhất lên đầu (LastMessageAt desc, rồi Id desc — khớp keyset của server). */
export function compareConversations(a: ConversationListItemDto, b: ConversationListItemDto): number {
  const ta = a.lastMessageAt ?? '';
  const tb = b.lastMessageAt ?? '';
  if (ta !== tb) {
    return ta < tb ? 1 : -1;
  }
  return a.id < b.id ? 1 : a.id > b.id ? -1 : 0;
}

/** Bỏ dấu tiếng Việt + chữ thường để tìm kiếm cục bộ. */
export function normalizeSearch(text: string): string {
  return text.normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLowerCase().trim();
}

/** Xem trước tin cuối cho danh sách: text → nội dung; ảnh → "[Ảnh]"... */
export function previewOf(msg: Pick<MessageDto, 'typeId' | 'content'>): string {
  switch (msg.typeId) {
    case MessageType.Text:
    case MessageType.System:
      return msg.content ?? '';
    case MessageType.Image:
      return '[Ảnh]';
    case MessageType.Video:
      return '[Video]';
    case MessageType.File:
      return '[Tệp]';
    case MessageType.Location:
      return '[Vị trí]';
    case MessageType.RoomCard:
      return '[Phòng]';
    case MessageType.Appointment:
      return '[Lịch xem phòng]';
    case MessageType.Deposit:
      return '[Phiếu đặt cọc]';
    case MessageType.Call:
      return msg.content?.trim() ? `[${msg.content.trim()}]` : '[Cuộc gọi nhỡ]';
    default:
      return '';
  }
}

/**
 * Store danh sách hội thoại (signals): list, filter, keyword, role (chip admin), unread, selectedId.
 * Tìm kiếm: lọc ngay trên dữ liệu đã tải (bỏ dấu) và đồng thời gọi server (`q`) khi người dùng dừng gõ.
 */
export class ConversationStore {
  private readonly api = inject(ChatApiService);
  private requestSeq = 0;

  private readonly items = signal<readonly ConversationListItemDto[]>([]);
  readonly filter = signal<ConversationFilterKey>('all');
  readonly role = signal<AppType | null>(null);
  /** (Admin) Chưa ai nhận / Của tôi / Của người khác — D-046. */
  readonly assigned = signal<AdminAssignmentFilter>('all');
  readonly keyword = signal('');
  readonly selectedId = signal<string | null>(null);
  readonly nextCursor = signal<string | null>(null);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  /** participantId đã bị chặn trong phiên này. */
  readonly blocked = signal<readonly number[]>([]);

  /** Toàn bộ hội thoại đã tải (đã sắp xếp). */
  readonly conversations = this.items.asReadonly();

  /** Danh sách đang hiển thị sau khi áp filter/role/keyword. */
  readonly visible = computed(() => {
    const f = this.filter();
    const role = this.role();
    const assigned = this.assigned();
    const kw = normalizeSearch(this.keyword());
    return this.items().filter((c) => {
      if (f === 'unread' && c.unreadCount <= 0) return false;
      if (f === 'support' && c.typeId !== ConversationType.Support && c.counterpart.appTypeId !== AppType.Admin) return false;
      if (role !== null && c.counterpart.appTypeId !== role) return false;
      if (assigned !== 'all' && c.assignment !== assigned) return false;
      if (kw) {
        const hay = normalizeSearch(
          `${c.counterpart.displayName} ${c.contextTitle ?? ''} ${c.counterpart.phoneMasked ?? ''} ${c.counterpart.phone ?? ''}`,
        );
        if (!hay.includes(kw)) return false;
      }
      return true;
    });
  });

  readonly selected = computed(() => {
    const id = this.selectedId();
    return id ? (this.items().find((c) => c.id === id) ?? null) : null;
  });

  /** Tổng tin chưa đọc (badge tab / app native). */
  readonly totalUnread = computed(() => this.items().reduce((sum, c) => sum + c.unreadCount, 0));
  /** Số hội thoại có tin chưa đọc ("Chưa đọc · 3"). */
  readonly unreadConversations = computed(() => this.items().filter((c) => c.unreadCount > 0).length);

  byId(id: string): ConversationListItemDto | undefined {
    return this.items().find((c) => c.id === id);
  }

  async load(): Promise<void> {
    const seq = ++this.requestSeq;
    this.loading.set(true);
    this.error.set(null);
    try {
      const page = await this.api.getConversations(this.listParams());
      if (seq !== this.requestSeq) return;
      // Chỉ thay toàn bộ khi tải danh sách đầy đủ; khi đang lọc thì gộp để số "Chưa đọc" / badge không bị sai.
      this.mergeAll(page.items, this.filter() === 'all' && this.role() === null && this.assigned() === 'all' && !this.keyword().trim());
      this.nextCursor.set(page.nextCursor ?? null);
    } catch (err: unknown) {
      if (seq === this.requestSeq) this.error.set('Không tải được danh sách hội thoại.');
      throw err;
    } finally {
      if (seq === this.requestSeq) this.loading.set(false);
    }
  }

  async loadMore(): Promise<void> {
    const cursor = this.nextCursor();
    if (!cursor || this.loading()) return;
    this.loading.set(true);
    try {
      const page = await this.api.getConversations({ ...this.listParams(), cursor });
      this.mergeAll(page.items, false);
      this.nextCursor.set(page.nextCursor ?? null);
    } finally {
      this.loading.set(false);
    }
  }

  setFilter(filter: ConversationFilterKey): void {
    if (this.filter() === filter) return;
    this.filter.set(filter);
    void this.load().catch(() => undefined);
  }

  /** (Admin) Lọc theo người đang xử lý. */
  setAssigned(assigned: AdminAssignmentFilter): void {
    if (this.assigned() === assigned) return;
    this.assigned.set(assigned);
    void this.load().catch(() => undefined);
  }

  private listParams(): ConversationListParams {
    return { filter: this.filter(), role: this.role(), q: this.keyword().trim() || null, assigned: this.assigned() };
  }

  setRole(role: AppType | null): void {
    if (this.role() === role) return;
    this.role.set(role);
    void this.load().catch(() => undefined);
  }

  /** Cập nhật từ khoá (lọc cục bộ ngay). Container tự debounce rồi gọi `load()` để hỏi server. */
  setKeyword(keyword: string): void {
    this.keyword.set(keyword);
  }

  select(id: string | null): void {
    this.selectedId.set(id);
  }

  /** Mở/tạo hội thoại 1-1 (POST /api/conversations) rồi chọn nó. */
  async open(req: StartConversationRequest): Promise<ConversationListItemDto> {
    const conv = await this.api.startConversation(req);
    this.upsert(conv);
    this.select(conv.id);
    return conv;
  }

  /** Ghi "Khách đang xem: <link>" vào hội thoại (tin hệ thống, đến qua Hub). Lỗi không chặn việc chat. */
  async notePageView(conversationId: string, url: string): Promise<void> {
    try {
      await this.api.notePageView(conversationId, url);
    } catch (err: unknown) {
      console.warn('[chat] ghi trang đang xem lỗi', err);
    }
  }

  /** Thêm/cập nhật 1 hội thoại (Hub `conversationUpdated`, kết quả open...). */
  upsert(conv: ConversationListItemDto): void {
    this.mergeAll([conv], false);
  }

  /** Tin mới đến: cập nhật preview, thời gian, unread (nếu không phải tin của mình và không đang mở), đưa lên đầu. */
  applyMessage(msg: MessageDto, isMine: boolean): void {
    const conv = this.byId(msg.conversationId);
    if (!conv) return;
    if (conv.lastMessageId !== null && conv.lastMessageId !== undefined && conv.lastMessageId >= msg.id) return;
    const open = this.selectedId() === msg.conversationId;
    this.upsert({
      ...conv,
      lastMessageId: msg.id,
      lastMessageAt: msg.createdAt,
      lastMessagePreview: previewOf(msg),
      lastMessageIsMine: isMine,
      unreadCount: isMine || open ? conv.unreadCount : conv.unreadCount + 1,
    });
  }

  /** Đã đọc hết (người dùng mở hội thoại). */
  markReadLocal(conversationId: string): void {
    const conv = this.byId(conversationId);
    if (conv && conv.unreadCount > 0) {
      this.upsert({ ...conv, unreadCount: 0 });
    }
  }

  applyPresence(evt: PresenceEvent): void {
    this.items.update((list) =>
      list.map((c) =>
        c.counterpart.participantId === evt.participantId && c.counterpart.isOnline !== evt.isOnline
          ? { ...c, counterpart: { ...c.counterpart, isOnline: evt.isOnline } }
          : c,
      ),
    );
  }

  /** Báo cáo tin (POST /api/messages/{id}/report). */
  async report(messageId: number, reason: ReportReason, note: string | null = null): Promise<void> {
    await this.api.reportMessage(messageId, reason, note);
  }

  /** Chặn người này (POST /api/blocks/{participantId}?conversationId=). */
  async block(participantId: number, conversationId: string): Promise<void> {
    await this.api.block(participantId, conversationId);
    this.blocked.update((ids) => (ids.includes(participantId) ? ids : [...ids, participantId]));
  }

  async unblock(participantId: number): Promise<void> {
    await this.api.unblock(participantId);
    this.blocked.update((ids) => ids.filter((x) => x !== participantId));
  }

  private mergeAll(incoming: readonly ConversationListItemDto[], replace: boolean): void {
    this.items.update((list) => {
      const map = new Map<string, ConversationListItemDto>(replace ? [] : list.map((c) => [c.id, c] as const));
      for (const c of incoming) {
        map.set(c.id, c);
      }
      return [...map.values()].sort(compareConversations);
    });
  }
}
