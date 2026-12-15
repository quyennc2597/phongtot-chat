import { ChatApiService } from '../api/chat-api.service';
import { BridgeFacade } from '../bridge/bridge.facade';
import { inject } from '../di';
import { type DownloadUrlDto, type MessageDto } from '../models';
import { effect, signal } from '../reactivity';
import { ConversationStore } from '../state/conversation.store';
import { MessageStore } from '../state/message.store';
import { isMine } from '../view/view-mappers';
import { ChatHubService, type HubEvent } from './chat-hub.service';

/**
 * Điều phối phiên chat: nối sự kiện ChatHubService → ConversationStore/MessageStore (luồng một chiều),
 * gửi lại hàng đợi offline khi kết nối (lại), đồng bộ badge chưa đọc sang app native.
 * Expose các signal tổng hợp theo PROMPT 11: `conversations`, `messagesByConv`, `connectionState`.
 * Singleton sống cùng app: đăng ký hub + effect một lần, không huỷ.
 */
export class ChatSession {
  private readonly hub = inject(ChatHubService);
  private readonly conversationsStore = inject(ConversationStore);
  private readonly messageStore = inject(MessageStore);
  private readonly bridge = inject(BridgeFacade);
  private readonly api = inject(ChatApiService);
  private started = false;

  /** conversationId → có được gửi tin không (ChatPolicy phía server: bị chặn, bị khoá...). */
  readonly canSend = signal<Readonly<Record<string, boolean>>>({});

  readonly conversations = this.conversationsStore.conversations;
  readonly messagesByConv = this.messageStore.messagesByConv;
  readonly connectionState = this.hub.connectionState;

  constructor() {
    this.hub.on((e) => this.handle(e));

    // Badge chưa đọc cho app native (WebView) — PROMPT 1: native lấy qua bridge `unread:count`.
    effect(() => {
      this.bridge.setUnreadBadge(this.conversationsStore.totalUnread());
    });

    // Hội thoại đang mở + app đang hiện → báo server (đang xem thì không push; ẩn / chạy nền / ở màn khác thì push).
    effect(() => {
      const selected = this.conversationsStore.selectedId();
      this.hub.setViewing(this.bridge.appActive() ? selected : null);
    });

    // App quay lại foreground → lấy tin bị lỡ.
    effect(() => {
      if (this.bridge.foregroundTick() > 0) {
        void this.hub.resync();
      }
    });
  }

  /** Gọi 1 lần khi app khởi động (sau khi có cấu hình). */
  async start(): Promise<void> {
    if (this.started) {
      return;
    }
    this.started = true;
    try {
      await this.conversationsStore.load();
      for (const c of this.conversationsStore.conversations()) {
        this.hub.noteMessageId(c.lastMessageId);
      }
    } catch (err: unknown) {
      console.warn('[chat] tải danh sách hội thoại lỗi', err);
    }
    await this.hub.connect();
  }

  /** Mở 1 hội thoại: chọn, tải chi tiết (read state, canSend), tải tin, đánh dấu đã đọc. */
  async openConversation(conversationId: string): Promise<void> {
    this.conversationsStore.select(conversationId);
    const detailTask = this.api
      .getConversation(conversationId)
      .then((d) => {
        if (!this.watched.has(conversationId) || this.conversationsStore.byId(conversationId)) {
          this.conversationsStore.upsert(d.conversation);
        }
        this.messageStore.setReadStates(conversationId, d.readStates);
        if (d.viewerParticipantId) this.messageStore.viewerId.set(d.viewerParticipantId);
        this.canSend.update((all) => ({ ...all, [conversationId]: d.canSend }));
      })
      .catch((err: unknown) => console.warn('[chat] tải chi tiết hội thoại lỗi', err));
    await Promise.all([
      detailTask,
      this.messageStore.load(conversationId).catch((err: unknown) => console.warn('[chat] tải tin lỗi', err)),
    ]);
    await this.markRead(conversationId);
  }

  /** Đánh dấu đã đọc tới tin mới nhất của hội thoại (gọi khi mở và khi có tin mới trong lúc đang mở). */
  async markRead(conversationId: string): Promise<void> {
    const items = this.messageStore.messagesOf(conversationId);
    let lastId = 0;
    for (const m of items) {
      if (m.id > lastId) lastId = m.id;
    }
    const conv = this.conversationsStore.byId(conversationId);
    if (!conv && this.watched.has(conversationId)) {
      return; // giám sát chỉ đọc: không đánh dấu đã đọc thay người khác
    }
    if (lastId === 0 || (conv && conv.unreadCount === 0 && this.lastMarked.get(conversationId) === lastId)) {
      return;
    }
    this.lastMarked.set(conversationId, lastId);
    this.conversationsStore.markReadLocal(conversationId);
    try {
      await this.hub.markRead(conversationId, lastId);
    } catch (err: unknown) {
      console.warn('[chat] markRead lỗi', err);
    }
  }

  /** URL tải có chữ ký (15 phút) cho tệp đính kèm. */
  getDownloadUrl(attachmentId: number): Promise<DownloadUrlDto> {
    return this.api.getDownloadUrl(attachmentId);
  }

  private readonly lastMarked = new Map<string, number>();

  private readonly refreshTimers = new Map<string, ReturnType<typeof setTimeout>>();
  /** Hội thoại admin đang giám sát (không phải thành viên). */
  private readonly watched = new Set<string>();

  /** Admin giám sát: JoinConversation + đánh dấu để không lẫn vào hộp thư. */
  async watch(conversationId: string): Promise<void> {
    this.watched.add(conversationId);
    await this.hub.joinConversation(conversationId);
  }

  /**
   * `conversationUpdated` chỉ mang id (DTO danh sách phụ thuộc người xem) → tải lại `GET /api/conversations/{id}`.
   * Khử dội 300ms theo id: nhiều sự kiện liên tiếp (gửi + đọc) chỉ gọi API một lần.
   */
  private scheduleRefresh(conversationId: string): void {
    if (this.watched.has(conversationId) && !this.conversationsStore.byId(conversationId)) {
      return; // admin giám sát: không đưa hội thoại của người khác vào hộp thư
    }
    const pending = this.refreshTimers.get(conversationId);
    if (pending) {
      clearTimeout(pending);
    }
    this.refreshTimers.set(
      conversationId,
      setTimeout(() => {
        this.refreshTimers.delete(conversationId);
        void this.refreshConversation(conversationId);
      }, 300),
    );
  }

  /** Tải lại 1 hội thoại và cập nhật danh sách (+ read state, canSend). */
  async refreshConversation(conversationId: string): Promise<void> {
    try {
      const d = await this.api.getConversation(conversationId);
      if (!d?.conversation?.id) {
        return;
      }
      if (!this.watched.has(conversationId) || this.conversationsStore.byId(conversationId)) {
        this.conversationsStore.upsert(d.conversation);
      }
      this.messageStore.setReadStates(conversationId, d.readStates ?? []);
      if (d.viewerParticipantId) this.messageStore.viewerId.set(d.viewerParticipantId);
      this.canSend.update((all) => ({ ...all, [conversationId]: d.canSend }));
      this.hub.noteMessageId(d.conversation.lastMessageId);
    } catch (err: unknown) {
      console.warn('[chat] tải lại hội thoại lỗi', err);
    }
  }

  private isVisible(): boolean {
    return typeof document === 'undefined' || document.visibilityState !== 'hidden';
  }

  private handle(e: HubEvent): void {
    switch (e.type) {
      case 'message':
        this.onMessage(e.message);
        break;
      case 'messageUpdated':
        this.messageStore.applyUpdated(e.message);
        break;
      case 'read':
        this.messageStore.applyRead(e.event);
        break;
      case 'typing':
        this.messageStore.applyTyping(e.event);
        break;
      case 'conversationUpdated':
        this.scheduleRefresh(e.conversationId);
        break;
      case 'presence':
        this.conversationsStore.applyPresence(e.event);
        break;
      case 'synced':
        for (const m of e.result.messages) {
          this.onMessage(m);
        }
        break;
      case 'connected':
        void this.messageStore.flushOutbox();
        // Kết nối mới không còn group giám sát cũ → tham gia lại.
        for (const id of this.watched) {
          this.hub.joinConversation(id).catch((err: unknown) => console.warn('[chat] JoinConversation lỗi', err));
        }
        if (e.reconnected) {
          void this.conversationsStore.load().catch(() => undefined);
        }
        break;
      case 'forceLogout':
        break;
    }
  }

  private onMessage(m: MessageDto): void {
    const conv = this.conversationsStore.byId(m.conversationId) ?? null;
    const local = this.messageStore.messagesOf(m.conversationId).find((x) => x.clientMsgId === m.clientMsgId);
    this.messageStore.applyServerMessage(m);
    const merged = this.messageStore.messagesOf(m.conversationId).find((x) => x.clientMsgId === m.clientMsgId);
    const mine = local?.localOrigin === true || (merged ? isMine(merged, conv) : false);
    if (conv) {
      this.conversationsStore.applyMessage(m, mine);
      if (!mine && this.conversationsStore.selectedId() === m.conversationId && this.isVisible()) {
        void this.markRead(m.conversationId);
      }
    } else if (!this.watched.has(m.conversationId)) {
      // Hội thoại mới chưa có trong danh sách → tải hội thoại đó.
      this.scheduleRefresh(m.conversationId);
    }
  }
}
