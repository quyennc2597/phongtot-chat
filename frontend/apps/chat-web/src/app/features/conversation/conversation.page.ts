import { A11yModule } from '@angular/cdk/a11y';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, effect, inject, input, signal, untracked, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import {
  AppType,
  BridgeFacade,
  ChatApiService,
  ChatSession,
  ContextType,
  ConversationStatus,
  ConversationStore,
  MessageStore,
  MessageType,
  ReportReason,
  type RoomCardView as CoreRoomCardView,
  buildMessageRows,
  collectMedia,
  formatPriceFrom,
  initialsOf,
  parsePayload,
  presenceLine,
  roleKind,
  toMessageView,
} from '@phongtot/chat-core';
import { ChatThreadComponent } from '@phongtot/chat-feature';
import { type AppointmentActionEvent, AvatarComponent, ContextBannerComponent, PtIconComponent, RoomCardComponent } from '@phongtot/chat-ui';
import { LAUNCH_OPTIONS_TOKEN } from '../../core/launch-token';
import { LayoutService } from '../../core/layout.service';
import { RoomPanelComponent } from './room-panel.component';

interface ReasonOption {
  value: ReportReason;
  label: string;
}

const QUICK_REPLIES_CUSTOMER: readonly string[] = ['Giá điện nước?', 'Có chỗ để xe không?', 'Đặt cọc'];

/**
 * Container hội thoại 1-1 (MobileChat.png, MobileHost.png, cột giữa + cột phải WebChat.png).
 * Chỉ ghép store + UI: đọc signal → input(); output() → gọi store/bridge.
 */
@Component({
  selector: 'pt-conversation-page',
  imports: [A11yModule, AvatarComponent, PtIconComponent, RoomCardComponent, ContextBannerComponent, RoomPanelComponent, ChatThreadComponent],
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
  private readonly api = inject(ChatApiService);
  private readonly router = inject(Router);
  private readonly launch = inject(LAUNCH_OPTIONS_TOKEN);
  protected readonly layout = inject(LayoutService);

  private readonly tick = signal(Date.now());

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
  protected readonly title = computed(() => this.counterpart()?.displayName ?? 'Đang tải…');
  protected readonly initials = computed(() => initialsOf(this.counterpart()?.displayName, this.counterpart()?.appType));
  protected readonly role = computed(() => roleKind(this.counterpart()?.appType));
  protected readonly presence = computed(() => {
    const cp = this.counterpart();
    return cp ? presenceLine(cp.appType, cp.isOnline) : '';
  });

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

  protected readonly rows = computed(() =>
    buildMessageRows(this.messages.messagesOf(this.id()), {
      conversation: this.conv(),
      signedUrls: this.messages.signedUrls(),
      readStates: this.messages.readStates()[this.id()],
      showSenderNames: this.hostPair(),
    }),
  );

  protected readonly typingName = computed(() => {
    this.tick();
    const name = this.messages.typingIn(this.id());
    return name ? (name.split(/\s+/).pop() ?? name) : null;
  });

  /** Phòng của hội thoại lấy TRỰC TIẾP từ pfr-api (`GET /api/conversations/{id}/room`) — giá/ảnh/trạng thái mới nhất. */
  private readonly liveRoom = signal<{ conversationId: string; room: CoreRoomCardView } | null>(null);
  private liveRoomKey: string | null = null;

  private loadLiveRoom(): void {
    const id = this.id();
    const c = this.conv();
    const key = c && (c.contextType === ContextType.Room || c.contextType === ContextType.Building) && c.contextId ? `${id}|${c.contextId}` : null;
    if (key === this.liveRoomKey) {
      return;
    }
    this.liveRoomKey = key;
    if (!key) {
      return;
    }
    this.api.getConversationRoom(id).subscribe({
      next: (r) =>
        this.liveRoom.set({
          conversationId: id,
          room: {
            roomId: r.roomId,
            buildingId: r.buildingId,
            title: r.roomTitle ? `${r.buildingName} · ${r.roomTitle}` : r.buildingName,
            address: r.address ?? '',
            price: formatPriceFrom(r.priceFrom),
            availability: r.availableRooms ? `Còn ${r.availableRooms} phòng` : '',
            thumbUrl: r.thumbUrl,
            tags: r.tags,
          },
        }),
      // pfr-api lỗi / phòng không còn → giữ thẻ phòng / ngữ cảnh đã lưu.
      error: () => undefined,
    });
  }

  /** Thẻ phòng: ưu tiên dữ liệu pfr-api trực tiếp; rồi thẻ phòng mới nhất trong hội thoại; không có → dựng từ ngữ cảnh. */
  protected readonly room = computed<CoreRoomCardView | null>(() => {
    const live = this.liveRoom();
    if (live && live.conversationId === this.id()) {
      return live.room;
    }
    const c = this.conv();
    const list = this.messages.messagesOf(this.id());
    for (let i = list.length - 1; i >= 0; i--) {
      const m = list[i];
      if (m && m.type === MessageType.RoomCard) {
        const v = toMessageView(m, false, { conversation: c, signedUrls: {} });
        if (v.room && (!c?.contextId || v.room.roomId === c.contextId)) {
          return v.room;
        }
      }
    }
    if (c && c.contextType === ContextType.Room && c.contextId) {
      return { roomId: c.contextId, buildingId: null, title: c.contextTitle ?? 'Phòng', address: '', price: '', availability: '', thumbUrl: null, tags: [] };
    }
    return null;
  });

  /** Thẻ phòng ghim đầu danh sách tin (chỉ mobile, hội thoại khách ↔ môi giới — MobileChat.png). */
  protected readonly pinnedRoom = computed(() => (this.layout.desktop() || this.hostPair() ? null : this.room()));

  protected readonly media = computed(() => collectMedia(this.messages.messagesOf(this.id()), this.messages.signedUrls()));

  protected readonly composerVariant = computed(() => (this.layout.desktop() ? 'web' : 'mobile'));
  protected readonly placeholder = computed(() => {
    if (this.layout.desktop()) return 'Nhập tin nhắn, Enter để gửi';
    return this.hostPair() ? `Nhắn cho ${this.counterpart()?.displayName ?? ''}...` : 'Nhập tin nhắn...';
  });
  protected readonly quickReplies = computed(() => (this.launch.appKey === 'customer' && !this.layout.desktop() ? QUICK_REPLIES_CUSTOMER : []));
  protected readonly nativePicker = this.bridge.inWebView;
  protected readonly isHostApp = this.launch.appKey === 'host';

  constructor() {
    // Lấy phòng từ pfr-api khi mở hội thoại / khi hội thoại gắn phòng mới.
    effect(() => this.loadLiveRoom());
    effect(() => {
      const id = this.id();
      untracked(() => {
        this.menuOpen.set(false);
        this.drawerOpen.set(false);
        void this.session.openConversation(id);
      });
    });
    const timer = setInterval(() => this.tick.set(Date.now()), 1000);
    inject(DestroyRef).onDestroy(() => {
      clearInterval(timer);
      this.conversations.select(null);
    });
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

  // ---------------------------------------------------------------- gửi
  // Gửi chữ / ảnh / tệp, trả lời tin, xem ảnh lớn, gửi lại, tải tin cũ: nằm trong <pt-chat-thread> (libs/chat-feature).
  // Trang này chỉ xử lý phần riêng: chọn ảnh qua native (WebView), thẻ phòng, lịch hẹn, tải tệp, điều hướng native.

  private readonly thread = viewChild(ChatThreadComponent);

  /** Trong WebView: native chọn + upload rồi trả attachment (media:picked); web: trả File. */
  protected async requestImage(): Promise<void> {
    try {
      const result = await this.bridge.chooseImage(this.id(), 9);
      if (result.source === 'web') {
        this.thread()?.sendImages(result.files);
        return;
      }
      for (const item of result.items) {
        const type = item.kind === 'video' ? MessageType.Video : MessageType.Image;
        await this.messages.sendPayload(this.id(), type, { attachmentId: item.attachmentId, key: item.key, thumbKey: item.thumbKey ?? null });
      }
    } catch (err: unknown) {
      console.warn('[chat] chọn ảnh lỗi', err);
    }
  }

  protected sendRoomCard(): void {
    const c = this.conv();
    if (c?.contextType === ContextType.Room && c.contextId) {
      void this.messages.sendPayload(this.id(), MessageType.RoomCard, { roomId: c.contextId });
    } else {
      this.flash('Cuộc trò chuyện chưa gắn với phòng nào.');
    }
  }

  // ---------------------------------------------------------------- ảnh, tệp, thẻ

  /** "Ảnh và tệp đã gửi" ở cột thông tin phòng → mở bằng trình xem ảnh của khung chat. */
  protected openMediaByKey(key: string): void {
    this.thread()?.openMediaByKey(key);
  }

  protected async download(attachmentId: number): Promise<void> {
    try {
      const dto = await this.session.getDownloadUrl(attachmentId);
      const kind = dto.mime.startsWith('image/') ? 'image' : dto.mime.startsWith('video/') ? 'video' : 'document';
      await this.bridge.downloadFile(
        { id: String(attachmentId), url: dto.url, fileName: dto.fileName, mime: dto.mime, kind, sizeBytes: dto.sizeBytes },
        async () => (await this.session.getDownloadUrl(attachmentId)).url,
      );
    } catch (err: unknown) {
      console.warn('[chat] tải tệp lỗi', err);
      this.flash('Không tải được tệp. Vui lòng thử lại.');
    }
  }

  protected openLocation(messageKey: string): void {
    const m = this.messages.messagesOf(this.id()).find((x) => x.clientMsgId === messageKey);
    const p = m ? parsePayload(m.type, m.payload) : null;
    if (p?.kind === 'location') {
      window.open(`https://www.google.com/maps/search/?api=1&query=${p.data.lat},${p.data.lng}`, '_blank', 'noopener');
    }
  }

  protected onAppointment(e: AppointmentActionEvent): void {
    if (e.action === 'directions') {
      const room = this.room();
      const q = encodeURIComponent(room?.address || room?.title || '');
      window.open(`https://www.google.com/maps/search/?api=1&query=${q}`, '_blank', 'noopener');
      return;
    }
    // Đổi giờ / đề xuất / xác nhận lịch hẹn thuộc hệ thống lịch hẹn Phòng Tốt (chưa có API trong chat).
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

  private flash(text: string): void {
    this.notice.set(text);
    setTimeout(() => {
      if (this.notice() === text) this.notice.set(null);
    }, 3500);
  }
}
