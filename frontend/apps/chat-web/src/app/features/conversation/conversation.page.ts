import { A11yModule } from '@angular/cdk/a11y';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { Router } from '@angular/router';
import {
  AppType,
  BridgeFacade,
  ChatSession,
  ConversationRoomStore,
  ConversationStatus,
  ConversationStore,
  MessageStore,
  ReportReason,
  TemplateStore,
  collectMedia,
  toConversationHeaderView,
} from '@phongtot/chat-core';
import { ChatThreadComponent } from '@phongtot/chat-feature';
import { ContextBannerComponent, ConversationHeaderComponent, PtIconComponent, RoomCardComponent } from '@phongtot/chat-ui';
import { LAUNCH_OPTIONS_TOKEN } from '../../core/launch-token';
import { LayoutService } from '../../core/layout.service';
import { RoomPanelComponent } from './room-panel.component';

interface ReasonOption {
  value: ReportReason;
  label: string;
}

/**
 * Container hội thoại 1-1 (MobileChat.png, MobileHost.png, cột giữa + cột phải WebChat.png).
 * Chỉ ghép store + UI: đọc signal → input(); output() → gọi store/bridge.
 */
@Component({
  selector: 'pt-conversation-page',
  imports: [
    A11yModule,
    ConversationHeaderComponent,
    PtIconComponent,
    RoomCardComponent,
    ContextBannerComponent,
    RoomPanelComponent,
    ChatThreadComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './conversation.page.html',
  styleUrl: './conversation.page.scss',
})
export class ConversationPage {
  /** Tham số route `c/:id` (withComponentInputBinding). */
  readonly id = input.required<string>();

  private readonly session = inject(ChatSession);
  private readonly conversations = inject(ConversationStore);
  private readonly messages = inject(MessageStore);
  private readonly bridge = inject(BridgeFacade);
  private readonly rooms = inject(ConversationRoomStore);
  private readonly templateStore = inject(TemplateStore);
  private readonly router = inject(Router);
  private readonly launch = inject(LAUNCH_OPTIONS_TOKEN);
  protected readonly layout = inject(LayoutService);

  protected readonly menuOpen = signal(false);
  protected readonly drawerOpen = signal(false);
  protected readonly dialog = signal<'report' | 'block' | null>(null);
  protected readonly reportReason = signal<ReportReason>(ReportReason.Scam);
  protected readonly notice = signal<string | null>(null);

  protected readonly reasons: readonly ReasonOption[] = [
    { value: ReportReason.Scam, label: 'Lừa đảo' },
    { value: ReportReason.OffPlatformPayment, label: 'Yêu cầu giao dịch ngoài Phòng Tốt' },
    { value: ReportReason.Abusive, label: 'Quấy rối, xúc phạm' },
    { value: ReportReason.Spam, label: 'Spam, quảng cáo' },
    { value: ReportReason.Other, label: 'Lý do khác' },
  ];

  protected readonly conv = computed(() => this.conversations.byId(this.id()) ?? null);
  protected readonly counterpart = computed(() => this.conv()?.counterpart ?? null);
  protected readonly header = computed(() => toConversationHeaderView(this.conv()));
  protected readonly title = computed(() => this.header().title);

  /** Hội thoại Môi giới ↔ Chủ nhà (MobileHost.png): banner bảo vệ, tên người gửi, avatar trong tin. */
  protected readonly hostPair = computed(() => {
    const cp = this.counterpart()?.appType;
    return this.launch.appKey === 'host' || (this.launch.appKey === 'broker' && cp === AppType.Host);
  });

  protected readonly canSend = computed(() => {
    const c = this.conv();
    const allowed = this.session.canSend()[this.id()];
    const blocked = c ? this.conversations.blocked().includes(c.counterpart.participantId) : false;
    return allowed !== false && !blocked && c?.status !== ConversationStatus.Locked;
  });

  /** Phòng của hội thoại — cùng nguồn với khung chat (ConversationRoomStore: pfr-api trực tiếp → thẻ phòng → ngữ cảnh). */
  protected readonly room = computed(() => this.rooms.roomOf(this.id(), this.conv()));

  /** Thẻ phòng ghim đầu danh sách tin (chỉ mobile, hội thoại khách ↔ môi giới — MobileChat.png). */
  protected readonly pinnedRoom = computed(() => (this.layout.desktop() || this.hostPair() ? null : this.room()));

  protected readonly media = computed(() => collectMedia(this.messages.messagesOf(this.id()), this.messages.signedUrls()));

  protected readonly composerVariant = computed(() => (this.layout.desktop() ? 'web' : 'mobile'));
  protected readonly placeholder = computed(() => {
    if (this.layout.desktop()) return 'Nhập tin nhắn, Enter để gửi';
    return this.hostPair() ? `Nhắn cho ${this.counterpart()?.displayName ?? ''}...` : 'Nhập tin nhắn...';
  });
  /** Câu hỏi gợi ý admin đặt cho vai trò này (trang "Mẫu tin" admin → tab "Câu hỏi gợi ý"). */
  protected readonly quickReplies = computed(() => this.templateStore.quickQuestions());
  protected readonly isHostApp = this.launch.appKey === 'host';

  /** Mẫu tin cá nhân (môi giới / chủ nhà) — chip "Mẫu tin:" + "Quản lý" mở trang Mẫu tin của tôi. */
  protected readonly myTemplates = computed(() => this.templateStore.templates().map((t) => ({ id: t.id, label: t.title, body: t.body })));
  protected readonly canManageTemplates = this.templateStore.canManage;

  protected openTemplates(): void {
    void this.router.navigate(['/mau-tin']);
  }

  constructor() {
    effect(() => {
      const id = this.id();
      untracked(() => {
        this.menuOpen.set(false);
        this.drawerOpen.set(false);
        void this.session.openConversation(id);
      });
    });
    inject(DestroyRef).onDestroy(() => this.conversations.select(null));
  }

  // ---------------------------------------------------------------- điều hướng

  protected back(): void {
    if (this.launch.embedded && this.bridge.back()) {
      return;
    }
    void this.router.navigate(['/']);
  }

  protected call(): void {
    const phone = this.counterpart()?.phoneMasked;
    if (phone) {
      this.bridge.call(phone);
    } else {
      this.flash('Chưa có số điện thoại của người này.');
    }
  }

  protected openRoom(roomId: string, buildingId?: string | null): void {
    this.bridge.openRoom(roomId, buildingId);
  }

  protected openDeposit(depositId: string): void {
    this.bridge.openDeposit(depositId);
  }

  // ---------------------------------------------------------------- khung chat
  // Gửi chữ / ảnh / tệp, trả lời, xem ảnh lớn, tải tệp, vị trí, "đang nhập", thẻ phòng, chỉ đường:
  // tất cả trong <pt-chat-thread> (libs/chat-feature). Trang chỉ xử lý điều hướng native + thông báo.

  private readonly thread = viewChild(ChatThreadComponent);

  /** "Ảnh và tệp đã gửi" ở cột thông tin phòng → mở bằng trình xem ảnh của khung chat. */
  protected openMediaByKey(key: string): void {
    this.thread()?.openMediaByKey(key);
  }

  /** Đổi giờ / đề xuất / xác nhận lịch hẹn thuộc hệ thống lịch hẹn Phòng Tốt (chưa có API trong chat). */
  protected onAppointment(): void {
    this.flash('Thao tác lịch hẹn sẽ mở trong ứng dụng Phòng Tốt.');
  }

  // ---------------------------------------------------------------- báo cáo / chặn

  protected toggleMenu(): void {
    this.menuOpen.update((v) => !v);
  }

  protected openDialog(kind: 'report' | 'block'): void {
    this.menuOpen.set(false);
    this.drawerOpen.set(false);
    this.dialog.set(kind);
  }

  protected closeDialog(): void {
    this.dialog.set(null);
  }

  protected async submitReport(): Promise<void> {
    const cp = this.counterpart();
    const last = [...this.messages.messagesOf(this.id())].reverse().find((m) => m.id > 0 && m.senderParticipantId === cp?.participantId);
    const target = last ?? [...this.messages.messagesOf(this.id())].reverse().find((m) => m.id > 0);
    if (!target) {
      this.closeDialog();
      this.flash('Chưa có tin nhắn để báo cáo.');
      return;
    }
    try {
      await this.conversations.report(target.id, this.reportReason());
      this.flash('Đã gửi báo cáo. Phòng Tốt sẽ xem xét trong 24 giờ.');
    } catch {
      this.flash('Gửi báo cáo thất bại.');
    }
    this.closeDialog();
  }

  protected async confirmBlock(): Promise<void> {
    const cp = this.counterpart();
    if (!cp) return;
    try {
      await this.conversations.block(cp.participantId, this.id());
      this.flash(`Đã chặn ${cp.displayName}.`);
    } catch {
      this.flash('Chặn thất bại.');
    }
    this.closeDialog();
  }

  protected flash(text: string): void {
    this.notice.set(text);
    setTimeout(() => {
      if (this.notice() === text) this.notice.set(null);
    }, 3500);
  }
}
