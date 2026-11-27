import { ChangeDetectionStrategy, Component, DestroyRef, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import {
  BridgeFacade,
  ChatHubService,
  ChatSession,
  type ConversationListItemDto,
  ConversationRoomStore,
  ConversationStore,
  type MessageReplyDto,
  MessageStore,
  MessageType,
  TemplateStore,
  buildMessageRows,
  parsePayload,
  replyRefOf,
  toReplyQuote,
} from '@phongtot/chat-core';
import {
  type AppointmentActionEvent,
  type AppointmentCardVariant,
  ComposerComponent,
  type ComposerTemplate,
  type ComposerVariant,
  type ImageOpenEvent,
  MediaViewerComponent,
  MessageListComponent,
  type MessageRow,
  type MessageView,
} from '@phongtot/chat-ui';

const MAPS = 'https://www.google.com/maps/search/?api=1&query=';

/**
 * KHUNG CHAT TRỰC TIẾP DÙNG CHUNG (web chat, WebView app, admin hộp thư + giám sát).
 * Sửa hành vi chat ở ĐÂY là mọi màn đều được sửa:
 *  - dựng danh sách tin (buildMessageRows), "đang nhập…", tải tin cũ, gửi lại tin lỗi;
 *  - gửi chữ (Enter gửi, Shift+Enter xuống dòng), ảnh (chọn / dán: xem trước rồi mới gửi; trong WebView chọn qua native), tệp, video;
 *  - trả lời tin (thanh "Đang trả lời", trích dẫn, bấm trích dẫn → cuộn tới tin gốc);
 *  - bấm ảnh / video → xem cỡ lớn; tải tệp (qua bridge nếu trong app); mở vị trí; chỉ đường lịch hẹn; gửi thẻ phòng.
 * Trang chỉ xử lý phần THỰC SỰ khác nhau qua output: mở phòng / đặt cọc (app native vs Phòng Tốt for Work),
 * thao tác lịch hẹn khác "chỉ đường", ẩn / bỏ qua tin bị gắn cờ. Thông báo ngắn đi ra qua `notice`.
 */
@Component({
  selector: 'pt-chat-thread',
  imports: [MessageListComponent, ComposerComponent, MediaViewerComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <pt-message-list
      class="messages"
      [rows]="rows()"
      [gridColumns]="gridColumns()"
      [withAvatars]="withAvatars()"
      [appointmentVariant]="appointmentVariant()"
      [canRespond]="canRespond()"
      [typingName]="typingName()"
      [hasOlder]="hasOlder()"
      [moderation]="moderation()"
      [busyMessageId]="busyMessageId()"
      [replyable]="canSend()"
      (loadOlder)="loadOlder()"
      (retry)="retry($event)"
      (reply)="startReply($event)"
      (openImage)="openImage($event)"
      (download)="download($event)"
      (openLocation)="openLocation($event)"
      (openRoom)="openRoom.emit($event)"
      (openDeposit)="openDeposit.emit($event)"
      (appointmentAction)="onAppointment($event)"
      (hideFlagged)="hideFlagged.emit($event)"
      (dismissFlagged)="dismissFlagged.emit($event)"
    />
    <ng-content />
    @if (canSend()) {
      <pt-composer
        [variant]="variant()"
        [placeholder]="placeholder()"
        [quickReplies]="quickReplies()"
        [templates]="templates()"
        [canManageTemplates]="canManageTemplates()"
        [nativePicker]="nativePicker()"
        [showPlus]="showPlus()"
        [showRoomButton]="showRoomButton()"
        [replyTo]="replyQuote()"
        (cancelReply)="replying.set(null)"
        (send)="sendText($event)"
        (typing)="hub.typing(conversationId())"
        (pickImages)="sendImages($event)"
        (pickFiles)="sendFiles($event)"
        (requestImage)="requestImage()"
        (plus)="requestImage()"
        (roomCard)="sendRoomCard()"
        (manageTemplates)="manageTemplates.emit()"
      />
    }
    @if (viewer(); as v) {
      <pt-media-viewer [url]="v.url" [video]="v.video" (closed)="viewer.set(null)" />
    }
  `,
  styles: `
    :host {
      display: flex;
      flex: 1;
      flex-direction: column;
      min-width: 0;
      min-height: 0;
    }

    .messages {
      flex: 1;
      min-height: 0;
      /* Trang cha đổi nền danh sách tin bằng biến --chat-thread-bg. */
      background: var(--chat-thread-bg, transparent);
    }
  `,
})
export class ChatThreadComponent {
  protected readonly hub = inject(ChatHubService);
  private readonly messages = inject(MessageStore);
  private readonly conversations = inject(ConversationStore);
  private readonly rooms = inject(ConversationRoomStore);
  private readonly templateStore = inject(TemplateStore);
  private readonly session = inject(ChatSession);
  private readonly bridge = inject(BridgeFacade);

  readonly conversationId = input.required<string>();
  /** Hội thoại (admin lấy từ danh sách giám sát). Không truyền → lấy từ ConversationStore. */
  readonly conversation = input<ConversationListItemDto | null>(null);

  // ---- cách hiển thị danh sách tin
  /** Hiện tên người gửi phía trên bong bóng người khác (admin, cặp chủ nhà). */
  readonly senderNames = input<boolean>(false);
  /** Góc nhìn admin ("Bạn · Thu Hà (Phòng Tốt Hỗ trợ)"). */
  readonly admin = input<boolean>(false);
  /** Admin giám sát chỉ đọc: bên phải là secondParty; tin bị gắn cờ có "Ẩn" / "Bỏ qua". */
  readonly moderation = input<boolean>(false);
  /** Tin đã ẩn / bỏ qua cờ trong phiên → bỏ khung đỏ ngay, không chờ messageUpdated. */
  readonly clearedFlags = input<readonly number[]>([]);
  readonly busyMessageId = input<number | null>(null);
  readonly gridColumns = input<number>(2);
  readonly withAvatars = input<boolean>(false);
  readonly appointmentVariant = input<AppointmentCardVariant>('mobile');
  readonly canRespond = input<boolean>(false);

  // ---- ô soạn tin
  readonly variant = input<ComposerVariant>('web');
  /** false → ẩn ô soạn tin và nút "Trả lời" (giám sát chỉ đọc, hội thoại khoá…). */
  readonly canSend = input<boolean>(true);
  readonly placeholder = input<string>('Nhập tin nhắn...');
  readonly quickReplies = input<readonly string[]>([]);
  readonly templates = input<readonly ComposerTemplate[]>([]);
  readonly showPlus = input<boolean>(true);
  readonly showRoomButton = input<boolean>(false);
  /** Môi giới / chủ nhà: chip "Quản lý" mẫu tin cá nhân → `manageTemplates` (trang mở trang quản lý). */
  readonly canManageTemplates = input<boolean>(false);
  /** Hiện lời chào của bên kia ở đầu cuộc trò chuyện (web chat / WebView). Admin: false. */
  readonly greeting = input<boolean>(true);

  // ---- phần riêng từng app
  readonly openRoom = output<{ roomId: string; buildingId: string | null }>();
  readonly openDeposit = output<string>();
  /** Thao tác lịch hẹn khác "chỉ đường" (chỉ đường đã xử lý ở đây). */
  readonly appointmentAction = output<AppointmentActionEvent>();
  readonly hideFlagged = output<number>();
  readonly dismissFlagged = output<number>();
  /** Thông báo ngắn cho người dùng (lỗi tải tệp, chưa gắn phòng…) — trang hiển thị. */
  readonly notice = output<string>();
  readonly manageTemplates = output();

  protected readonly nativePicker = this.bridge.inWebView;

  private readonly conv = computed(() => this.conversation() ?? this.conversations.byId(this.conversationId()) ?? null);

  /** Phòng của hội thoại (pfr-api trực tiếp → thẻ phòng → ngữ cảnh) — cùng nguồn với cột thông tin của trang. */
  readonly room = computed(() => this.rooms.roomOf(this.conversationId(), this.conv()));

  protected readonly rows = computed(() => {
    const id = this.conversationId();
    const rows = buildMessageRows(this.messages.messagesOf(id), {
      conversation: this.conv(),
      signedUrls: this.messages.signedUrls(),
      readStates: this.messages.readStates()[id],
      showSenderNames: this.senderNames(),
      admin: this.admin(),
      monitor: this.moderation(),
    });
    const cleared = this.clearedFlags();
    const shown =
      cleared.length === 0
        ? rows
        : rows.map((r) => (r.message && cleared.includes(r.message.messageId) ? { ...r, message: { ...r.message, flagReason: null } } : r));
    const greet = this.greetingRow();
    return greet ? [greet, ...shown] : shown;
  });

  /**
   * Lời chào của bên kia (ADR-0025): dòng đầu cuộc trò chuyện, KHÔNG phải tin thật (messageId 0 → không trả lời / không tính đã xem).
   * Chỉ hiện khi đã ở đầu lịch sử (không còn tin cũ hơn để tải).
   */
  private readonly greetingRow = computed<MessageRow | null>(() => {
    const id = this.conversationId();
    const g = this.greeting() ? this.templateStore.greetingOf(id) : null;
    if (!g?.text || this.hasOlder()) {
      return null;
    }
    const view: MessageView = {
      key: `greeting-${id}`,
      messageId: 0,
      kind: 'text',
      mine: false,
      senderName: `${g.senderName ?? ''} · Lời chào tự động`.replace(/^ · /, ''),
      senderRole: null,
      senderRoleLabel: '',
      senderInitials: null,
      text: g.text,
      time: '',
      state: 'sent',
      seen: false,
      images: [],
      video: null,
      file: null,
      room: null,
      appointment: null,
      deposit: null,
      location: null,
      uploadProgress: null,
      flagReason: null,
      retryKeys: [],
      messageIds: [],
      replyTo: null,
    };
    return { key: view.key, dateLabel: null, message: view };
  });

  /** "đang nhập…" (tên gọi cuối); tick mỗi giây để tự tắt khi hết hạn. */
  private readonly tick = signal(Date.now());
  protected readonly typingName = computed(() => {
    this.tick();
    const name = this.messages.typingIn(this.conversationId());
    return name ? (name.split(/\s+/).pop() ?? name) : null;
  });

  protected readonly hasOlder = computed(() => (this.messages.pageOf(this.conversationId())?.nextBefore ?? null) !== null);

  /** Tin đang được trả lời. Xoá sau lần gửi đầu tiên hoặc khi đổi hội thoại. */
  protected readonly replying = signal<MessageReplyDto | null>(null);
  protected readonly replyQuote = computed(() => {
    const r = this.replying();
    return r ? toReplyQuote(r) : null;
  });
  protected readonly viewer = signal<{ url: string; video: boolean } | null>(null);

  constructor() {
    effect(() => {
      this.conversationId();
      untracked(() => {
        this.replying.set(null);
        this.viewer.set(null);
      });
    });
    // Lấy phòng trực tiếp từ pfr-api khi mở hội thoại / khi hội thoại gắn phòng mới.
    effect(() => {
      const c = this.conv();
      untracked(() => this.rooms.ensure(c));
    });
    // Lời chào của bên kia (mỗi hội thoại tải một lần).
    effect(() => {
      const id = this.conversationId();
      if (this.greeting()) {
        untracked(() => this.templateStore.ensureGreeting(id));
      }
    });
    const timer = setInterval(() => this.tick.set(Date.now()), 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  // ---------------------------------------------------------------- gửi

  protected sendText(text: string): void {
    void this.messages.sendText(this.conversationId(), text, this.takeReply());
  }

  /** Public: gửi ảnh từ nguồn khác (vd. kéo thả). Trả lời đang chọn gắn vào ảnh đầu. */
  sendImages(files: File[]): void {
    void this.messages.sendImages(this.conversationId(), files, this.takeReply());
  }

  protected sendFiles(files: File[]): void {
    const id = this.conversationId();
    const images = files.filter((f) => f.type.startsWith('image/'));
    if (images.length > 0) {
      this.sendImages(images);
    }
    for (const f of files) {
      if (f.type.startsWith('video/')) {
        void this.messages.sendVideo(id, f);
      } else if (!f.type.startsWith('image/')) {
        void this.messages.sendFile(id, f);
      }
    }
  }

  /** Nút ảnh / "+": trong WebView native chọn + upload rồi trả attachment; trên web trả File. */
  protected async requestImage(): Promise<void> {
    const id = this.conversationId();
    try {
      const result = await this.bridge.chooseImage(id, 9);
      if (result.source === 'web') {
        this.sendImages(result.files);
        return;
      }
      for (const item of result.items) {
        const type = item.kind === 'video' ? MessageType.Video : MessageType.Image;
        await this.messages.sendPayload(id, type, { attachmentId: item.attachmentId, key: item.key, thumbKey: item.thumbKey ?? null });
      }
    } catch (err: unknown) {
      console.warn('[chat] chọn ảnh lỗi', err);
    }
  }

  protected sendRoomCard(): void {
    const r = this.room();
    if (r) {
      void this.messages.sendPayload(this.conversationId(), MessageType.RoomCard, { roomId: r.roomId });
    } else {
      this.notice.emit('Cuộc trò chuyện chưa gắn với phòng nào.');
    }
  }

  /** Lấy và xoá trạng thái trả lời (chỉ tin gửi đầu tiên mang trích dẫn). */
  private takeReply(): MessageReplyDto | null {
    const r = this.replying();
    this.replying.set(null);
    return r;
  }

  protected retry(keys: string[]): void {
    for (const k of keys) {
      void this.messages.retry(k);
    }
  }

  protected loadOlder(): void {
    void this.messages.loadOlder(this.conversationId()).catch(() => undefined);
  }

  // ---------------------------------------------------------------- trả lời

  protected startReply(view: MessageView): void {
    const m = this.messages.messagesOf(this.conversationId()).find((x) => x.clientMsgId === view.key);
    if (m && m.id > 0) {
      this.replying.set(replyRefOf(m));
    }
  }

  // ---------------------------------------------------------------- tệp, vị trí, lịch hẹn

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
      this.notice.emit('Không tải được tệp. Vui lòng thử lại.');
    }
  }

  protected openLocation(messageKey: string): void {
    const m = this.messages.messagesOf(this.conversationId()).find((x) => x.clientMsgId === messageKey);
    const p = m ? parsePayload(m.type, m.payload) : null;
    if (p?.kind === 'location') {
      window.open(`${MAPS}${p.data.lat},${p.data.lng}`, '_blank', 'noopener');
    }
  }

  protected onAppointment(e: AppointmentActionEvent): void {
    if (e.action === 'directions') {
      const r = this.room();
      window.open(`${MAPS}${encodeURIComponent(r?.address || r?.title || '')}`, '_blank', 'noopener');
      return;
    }
    this.appointmentAction.emit(e);
  }

  // ---------------------------------------------------------------- xem ảnh / video lớn

  protected openImage(e: ImageOpenEvent): void {
    const msgs = this.messages.messagesOf(this.conversationId());
    const start = msgs.findIndex((m) => m.clientMsgId === e.messageKey);
    const target = start >= 0 ? msgs[start + e.index] : undefined;
    if (!target) {
      return;
    }
    const p = parsePayload(target.type, target.payload);
    const key = p.kind === 'attachment' ? p.data.key : null;
    const video = target.type === MessageType.Video;
    const show = (): void => {
      const url = (key ? this.messages.signedUrls()[key] : undefined) ?? target.localPreviewUrl;
      if (url) {
        this.viewer.set({ url, video });
      }
    };
    if (key && !this.messages.signedUrls()[key]) {
      void this.messages.ensureSignedUrls([key]).then(show);
    } else {
      show();
    }
  }

  /** Mở ảnh theo key (vd. "Ảnh và tệp đã gửi" ở cột thông tin phòng) — trang gọi qua viewChild. */
  openMediaByKey(key: string): void {
    const url = this.messages.signedUrls()[key];
    if (url) {
      this.viewer.set({ url, video: false });
      return;
    }
    void this.messages.ensureSignedUrls([key]).then(() => {
      const u = this.messages.signedUrls()[key];
      if (u) {
        this.viewer.set({ url: u, video: false });
      }
    });
  }
}
