import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  type ElementRef,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import {
  BridgeFacade,
  ChatSession,
  ContextType,
  type ConversationListItemDto,
  ConversationRoomStore,
  ConversationStore,
  MessageStatus,
  MessageStore,
  formatClock,
  initialsOf,
  roleKind,
  roleLabel,
  toConversationHeaderView,
} from '@phongtot/chat-core';
import { ChatThreadComponent } from '@phongtot/chat-feature';
import {
  AvatarComponent,
  type ComposerTemplate,
  ContextBannerComponent,
  ConversationHeaderComponent,
  PtIconComponent,
} from '@phongtot/chat-ui';
import { AdminStore } from '../../core/admin.store';

interface FlaggedItem {
  messageId: number;
  sender: string;
  time: string;
  text: string;
  reason: string;
}

interface RelatedPerson {
  participantId: number;
  name: string;
  initials: string;
  role: ReturnType<typeof roleKind>;
  description: string;
  conversationId: string | null;
}

const WORK_WEB = 'https://work.phongtot.com';

/**
 * Khung chat admin (AdminChat.png): nhắn với tư cách "Phòng Tốt Hỗ trợ" (tin của mình hiện "Bạn · Thu Hà (Phòng Tốt Hỗ trợ)"),
 * banner ngữ cảnh, mẫu tin, cột phải (hồ sơ, nhắn riêng người liên quan, thao tác, phòng liên quan).
 * `readOnly` (route data, /monitor, /flags): giám sát chỉ đọc — tin bị gắn cờ có "Ẩn tin nhắn" / "Bỏ qua", nút "Xuất lịch sử".
 */
@Component({
  selector: 'pt-admin-conversation-page',
  imports: [AvatarComponent, PtIconComponent, ConversationHeaderComponent, ContextBannerComponent, ChatThreadComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './admin-conversation.page.html',
  styleUrl: './admin-conversation.page.scss',
})
export class AdminConversationPage {
  readonly id = input.required<string>();
  /** Từ route data: true ở /monitor/:id và /flags/:id. */
  readonly readOnly = input<boolean>(false);

  private readonly session = inject(ChatSession);
  private readonly conversations = inject(ConversationStore);
  private readonly messages = inject(MessageStore);
  private readonly bridge = inject(BridgeFacade);
  private readonly admin = inject(AdminStore);
  private readonly rooms = inject(ConversationRoomStore);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly notice = signal<string | null>(null);
  protected readonly busyFlag = signal<number | null>(null);
  protected readonly confirmRestrict = signal(false);
  /** Màn hẹp (<1280px): cột thông tin là ngăn trượt, mở bằng nút ⓘ. */
  protected readonly sideOpen = signal(false);

  protected readonly conv = computed<ConversationListItemDto | null>(() => this.admin.findConversation(this.id()));
  protected readonly cp = computed(() => this.conv()?.counterpart ?? null);
  protected readonly name = computed(() => this.cp()?.displayName ?? 'Đang tải…');
  protected readonly initials = computed(() => initialsOf(this.cp()?.displayName, this.cp()?.appType));
  protected readonly role = computed(() => roleKind(this.cp()?.appType));
  protected readonly roleText = computed(() => roleLabel(this.cp()?.appType, true));
  /** Header dùng chung: giám sát → "A ↔ B" + "Giám sát · chỉ đọc"; hộp thư → tên + nhãn vai trò + trạng thái. */
  protected readonly header = computed(() => toConversationHeaderView(this.conv(), { admin: true, monitor: this.readOnly() }));

  /** Tin đã "Ẩn"/"Bỏ qua" trong phiên → khung chat bỏ khung đỏ ngay. */
  protected readonly handledFlags = this.admin.handledFlags;

  protected readonly flagged = computed<FlaggedItem[]>(() => {
    const handled = this.admin.handledFlags();
    return this.messages
      .messagesOf(this.id())
      .filter((m) => m.flagReason && m.status === MessageStatus.Sent && m.id > 0 && !handled.includes(m.id))
      .map((m) => ({
        messageId: m.id,
        sender: m.senderDisplayName ?? '',
        time: formatClock(m.createdAt),
        text: m.content ?? '[Tệp đính kèm]',
        reason: m.flagReason ?? 'có thể giao dịch ngoài nền tảng',
      }));
  });

  protected readonly templates = computed<ComposerTemplate[]>(() =>
    this.admin.templatesFor(this.cp()?.appType).map((t) => ({ id: t.id, label: t.title, body: t.body })),
  );
  protected readonly placeholder = computed(() => `Nhắn cho ${this.cp()?.displayName ?? ''} với tư cách Phòng Tốt Hỗ trợ...`);

  /** Phòng liên quan — cùng nguồn với khung chat (ConversationRoomStore: pfr-api trực tiếp → thẻ phòng → ngữ cảnh). */
  protected readonly room = computed(() => this.rooms.roomOf(this.id(), this.conv()));

  /** "Nhắn riêng cho người liên quan": người ở các hội thoại khác cùng ngữ cảnh phòng. */
  protected readonly related = computed<RelatedPerson[]>(() => {
    const c = this.conv();
    if (!c?.contextId) return [];
    const seen = new Set<number>([c.counterpart.participantId]);
    const out: RelatedPerson[] = [];
    const push = (
      x: { participantId: number; displayName: string; appType: ConversationListItemDto['counterpart']['appType'] },
      convId: string | null,
    ): void => {
      if (seen.has(x.participantId)) return;
      seen.add(x.participantId);
      out.push({
        participantId: x.participantId,
        name: x.displayName,
        initials: initialsOf(x.displayName, x.appType),
        role: roleKind(x.appType),
        description: roleLabel(x.appType, true),
        conversationId: convId,
      });
    };
    if (c.secondParty) push(c.secondParty, null);
    for (const other of this.conversations.conversations()) {
      if (other.id !== c.id && other.contextId === c.contextId) push(other.counterpart, other.id);
    }
    return out.slice(0, 5);
  });

  constructor() {
    effect(() => {
      const id = this.id();
      const ro = this.readOnly();
      untracked(() => {
        this.confirmRestrict.set(false);
        this.sideOpen.set(false);
        if (ro) {
          // Đánh dấu giám sát TRƯỚC khi tải để hội thoại không lẫn vào "Hộp thư của tôi".
          this.session.watch(id).catch((err: unknown) => console.warn('[admin] JoinConversation lỗi', err));
        }
        void this.session.openConversation(id);
      });
    });
    inject(DestroyRef).onDestroy(() => this.conversations.select(null));
  }

  private readonly sideClose = viewChild<ElementRef<HTMLButtonElement>>('sideClose');

  /** Mở/đóng ngăn thông tin (màn hẹp). Khi mở, đưa focus vào ngăn để Esc / Tab dùng được ngay. */
  protected toggleSide(): void {
    const open = !this.sideOpen();
    this.sideOpen.set(open);
    if (open) {
      setTimeout(() => this.sideClose()?.nativeElement.focus(), 0);
    }
  }

  /** Màn hẹp: quay về danh sách (/inbox, /monitor hoặc /flags — route cha của :id). */
  protected backToList(): void {
    void this.router.navigate(['..'], { relativeTo: this.route });
  }

  // Gửi chữ / ảnh / tệp, trả lời, xem ảnh lớn, tải tệp, vị trí, "đang nhập", thẻ phòng: <pt-chat-thread> (libs/chat-feature).

  protected openRoomAdmin(roomId: string): void {
    window.open(`${WORK_WEB}/rooms/${encodeURIComponent(roomId)}`, '_blank', 'noopener');
  }

  protected openContextRoom(): void {
    const r = this.room();
    if (r) this.openRoomAdmin(r.roomId);
  }

  protected openDeposit(depositId: string): void {
    window.open(`${WORK_WEB}/deposits/${encodeURIComponent(depositId)}`, '_blank', 'noopener');
  }

  protected viewProfile(): void {
    const userId = this.cp()?.userId;
    if (userId) window.open(`${WORK_WEB}/users/${encodeURIComponent(userId)}`, '_blank', 'noopener');
  }

  protected call(): void {
    const phone = this.cp()?.phoneMasked;
    if (phone) this.bridge.call(phone);
    else this.flash('Không có số điện thoại.');
  }

  protected async resolve(): Promise<void> {
    try {
      await this.admin.resolve(this.id());
      this.flash('Đã đánh dấu đã xử lý.');
    } catch {
      this.flash('Thao tác thất bại.');
    }
  }

  protected async restrict(): Promise<void> {
    const cp = this.cp();
    if (!cp) return;
    try {
      await this.admin.restrict(cp.participantId);
      this.flash(`Đã hạn chế tài khoản ${cp.displayName}.`);
    } catch {
      this.flash('Hạn chế tài khoản thất bại.');
    }
    this.confirmRestrict.set(false);
  }

  protected transfer(): void {
    // Cần API danh sách nhân viên hỗ trợ (POST /api/admin/conversations/{id}/assign đã có client).
    this.flash('Chuyển cho nhân viên khác: cần danh sách nhân viên từ backend.');
  }

  protected async messageRelated(p: RelatedPerson): Promise<void> {
    if (p.conversationId) {
      await this.router.navigate(['/inbox', p.conversationId]);
      return;
    }
    const c = this.conv();
    try {
      const conv = await this.conversations.open({
        targetParticipantId: p.participantId,
        contextType: c?.contextType ?? ContextType.None,
        contextId: c?.contextId ?? null,
      });
      await this.router.navigate(['/inbox', conv.id]);
    } catch {
      this.flash('Không mở được hội thoại.');
    }
  }

  protected async hideFlag(messageId: number): Promise<void> {
    this.busyFlag.set(messageId);
    try {
      await this.admin.hideMessage(messageId);
    } catch {
      this.flash('Ẩn tin nhắn thất bại.');
    } finally {
      this.busyFlag.set(null);
    }
  }

  protected async dismissFlag(messageId: number): Promise<void> {
    this.busyFlag.set(messageId);
    try {
      await this.admin.dismissFlag(messageId);
    } catch {
      this.flash('Thao tác thất bại.');
    } finally {
      this.busyFlag.set(null);
    }
  }

  /** "Xuất lịch sử": tải JSON các tin đã tải (chỉ đọc, không gồm tệp). */
  protected exportHistory(): void {
    const data = this.messages.messagesOf(this.id()).map((m) => ({
      id: m.id,
      createdAt: m.createdAt,
      sender: m.senderDisplayName,
      type: m.type,
      content: m.content,
      status: m.status,
      flagReason: m.flagReason,
    }));
    const blob = new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `hoi-thoai-${this.id()}.json`;
    a.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }

  protected flash(text: string): void {
    this.notice.set(text);
    setTimeout(() => {
      if (this.notice() === text) this.notice.set(null);
    }, 3500);
  }
}
