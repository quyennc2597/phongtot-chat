import { ChangeDetectionStrategy, Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { ChatHubService, type MessageReplyDto, MessageStore, MessageType, type MessageRow, parsePayload, replyRefOf, toReplyQuote } from '@phongtot/chat-core';
import {
  type AppointmentActionEvent,
  type AppointmentCardVariant,
  ComposerComponent,
  type ComposerTemplate,
  type ComposerVariant,
  type ImageOpenEvent,
  MediaViewerComponent,
  MessageListComponent,
  type MessageView,
} from '@phongtot/chat-ui';

/**
 * KHUNG CHAT DÙNG CHUNG (web chat, WebView app, admin): danh sách tin + ô soạn tin + các hành vi chung.
 * Sửa hành vi chat ở ĐÂY là mọi màn đều được sửa:
 *  - gửi chữ (Enter gửi, Shift+Enter xuống dòng), ảnh (chọn / dán: xem trước rồi mới gửi), tệp, video;
 *  - trả lời tin (thanh "Đang trả lời", trích dẫn, bấm trích dẫn → cuộn tới tin gốc);
 *  - bấm ảnh / video → xem cỡ lớn; gửi lại tin lỗi; tải tin cũ; báo "đang nhập".
 * Phần riêng từng màn (thẻ phòng, lịch hẹn, cờ vi phạm, tải tệp qua native…) đi qua output cho trang xử lý.
 * Trang cha tự dựng `rows` (buildMessageRows với tuỳ chọn của màn đó).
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
      (download)="download.emit($event)"
      (openLocation)="openLocation.emit($event)"
      (openRoom)="openRoom.emit($event)"
      (openDeposit)="openDeposit.emit($event)"
      (appointmentAction)="appointmentAction.emit($event)"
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
        [nativePicker]="nativePicker()"
        [showPlus]="showPlus()"
        [showRoomButton]="showRoomButton()"
        [replyTo]="replyQuote()"
        (cancelReply)="replying.set(null)"
        (send)="sendText($event)"
        (typing)="hub.typing(conversationId())"
        (pickImages)="sendImages($event)"
        (pickFiles)="sendFiles($event)"
        (requestImage)="requestImage.emit()"
        (plus)="plus.emit()"
        (roomCard)="roomCard.emit()"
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

  readonly conversationId = input.required<string>();
  readonly rows = input.required<readonly MessageRow[]>();
  readonly variant = input<ComposerVariant>('web');
  /** false → ẩn ô soạn tin và nút "Trả lời" (giám sát chỉ đọc, hội thoại khoá…). */
  readonly canSend = input<boolean>(true);
  readonly gridColumns = input<number>(2);
  readonly withAvatars = input<boolean>(false);
  readonly appointmentVariant = input<AppointmentCardVariant>('mobile');
  readonly canRespond = input<boolean>(false);
  readonly typingName = input<string | null>(null);
  readonly moderation = input<boolean>(false);
  readonly busyMessageId = input<number | null>(null);
  readonly placeholder = input<string>('Nhập tin nhắn...');
  readonly quickReplies = input<readonly string[]>([]);
  readonly templates = input<readonly ComposerTemplate[]>([]);
  readonly nativePicker = input<boolean>(false);
  readonly showPlus = input<boolean>(true);
  readonly showRoomButton = input<boolean>(false);

  readonly download = output<number>();
  readonly openLocation = output<string>();
  readonly openRoom = output<{ roomId: string; buildingId: string | null }>();
  readonly openDeposit = output<string>();
  readonly appointmentAction = output<AppointmentActionEvent>();
  readonly hideFlagged = output<number>();
  readonly dismissFlagged = output<number>();
  /** WebView: native chọn + upload ảnh (trang gọi bridge). */
  readonly requestImage = output();
  readonly plus = output();
  readonly roomCard = output();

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
  }

  // ---------------------------------------------------------------- gửi

  protected sendText(text: string): void {
    void this.messages.sendText(this.conversationId(), text, this.takeReply());
  }

  /** Public: trang gọi khi chọn ảnh qua đường khác (vd. bridge trả File trên web). Trả lời đang chọn gắn vào ảnh đầu. */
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
