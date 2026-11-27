import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { AvatarComponent } from '../avatar/avatar.component';
import { PtIconComponent } from '../icon/pt-icon.component';
import { type ImageTileView, type MessageView } from '../models/view-models';
import { RoleTagComponent } from '../role-tag/role-tag.component';

export interface ImageOpenEvent {
  messageKey: string;
  index: number;
}

/**
 * Bong bóng tin (text, ảnh, video, tệp, vị trí, tin bị ẩn).
 * - Người khác: nền trắng có viền, bo `16 16 16 4`; của mình: nền teal-50, căn phải, bo `16 16 4 16`.
 * - Lưới ảnh 2 cột (mobile) / 3 cột (web); ô cuối "+N" phủ nền tối 55%.
 * - Video: nút play, thời lượng, thanh tiến trình upload ở cạnh dưới ("Đang tải lên 68%").
 * - Trạng thái: "Đang gửi…", "Gửi lỗi – Thử lại", "16:41 · Đã xem".
 */
@Component({
  selector: 'pt-message-bubble',
  imports: [AvatarComponent, PtIconComponent, RoleTagComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let m = message();
    <div class="wrap" [class.mine]="m.mine">
      @if (m.senderName) {
        <p class="sender">
          <span>{{ m.senderName }}</span>
          @if (m.senderRoleLabel) {
            <span aria-hidden="true">·</span>
            <pt-role-tag [role]="m.senderRole" [label]="m.senderRoleLabel" [plain]="true" />
          }
        </p>
      }
      @if (m.replyTo; as q) {
        <button
          type="button"
          class="quote"
          [class.with-av]="showAvatar()"
          [class.gone]="q.unavailable"
          [attr.aria-label]="'Trả lời ' + q.senderName + ': ' + q.preview + '. Bấm để xem tin gốc'"
          (click)="jumpTo.emit(q.messageId)"
        >
          <pt-icon name="reply" [size]="13" />
          <span class="q-body">
            <span class="q-name">{{ q.senderName }}</span>
            <span class="q-text">{{ q.preview }}</span>
          </span>
        </button>
      }
      <div class="line">
        @if (showAvatar()) {
          <span class="av-slot">
            @if (m.senderInitials) {
              <pt-avatar [initials]="m.senderInitials" [size]="32" [role]="m.senderRole" />
            }
          </span>
        }
        @switch (m.kind) {
          @case ('images') {
            <div class="grid" [style.grid-template-columns]="gridTemplate()" role="group" [attr.aria-label]="m.images.length + ' ảnh'">
              @for (tile of visibleTiles(); track tile.key; let i = $index) {
                <button type="button" class="tile" [attr.aria-label]="tile.alt" (click)="openImage.emit({ messageKey: m.key, index: i })">
                  @if (tile.url) {
                    <img [src]="tile.url" alt="" loading="lazy" />
                  } @else {
                    <span class="ph" aria-hidden="true">[{{ tile.alt }}]</span>
                  }
                  @if (i === visibleTiles().length - 1 && overflow() > 0) {
                    <span class="more">+{{ overflow() }}</span>
                  }
                </button>
              }
              @if (m.uploadProgress !== null) {
                <span class="progress" role="progressbar" [attr.aria-valuenow]="m.uploadProgress" aria-valuemin="0" aria-valuemax="100">
                  <span [style.width.%]="m.uploadProgress"></span>
                </span>
              }
            </div>
          }
          @case ('video') {
            <div class="video">
              @if (m.video?.posterUrl; as poster) {
                <img [src]="poster" alt="" loading="lazy" />
              }
              <button type="button" class="play" aria-label="Phát video" (click)="openImage.emit({ messageKey: m.key, index: 0 })">
                <pt-icon name="play" [size]="18" [filled]="true" />
              </button>
              @if (m.video?.duration; as duration) {
                <span class="dur">{{ duration }}</span>
              }
              @if (m.uploadProgress !== null) {
                <span class="progress" role="progressbar" [attr.aria-valuenow]="m.uploadProgress" aria-valuemin="0" aria-valuemax="100">
                  <span [style.width.%]="m.uploadProgress"></span>
                </span>
              }
            </div>
          }
          @case ('file') {
            <div class="bubble file">
              <pt-icon name="file-text" [size]="22" />
              @if (m.file; as f) {
                <span class="fname">
                  <strong>{{ f.name }}</strong>
                  <small>{{ f.size }}</small>
                </span>
                @if (f.attachmentId > 0) {
                  <button type="button" class="icon-btn" [attr.aria-label]="'Tải về ' + f.name" (click)="download.emit(f.attachmentId)">
                    <pt-icon name="download" [size]="18" />
                  </button>
                }
              }
            </div>
          }
          @case ('location') {
            <button type="button" class="bubble loc" (click)="openLocation.emit(m.key)">
              <pt-icon name="map-pin" [size]="18" />
              <span>{{ m.location?.label }}</span>
            </button>
          }
          @case ('hidden') {
            <div class="bubble hidden">{{ m.text }}</div>
          }
          @default {
            <div class="bubble">{{ m.text }}</div>
          }
        }
        @if (canReply()) {
          <button type="button" class="reply-btn" aria-label="Trả lời tin nhắn" title="Trả lời" (click)="reply.emit(m)">
            <pt-icon name="reply" [size]="16" />
          </button>
        }
      </div>
      <p class="meta" [class.failed]="m.state === 'failed'">
        @switch (m.state) {
          @case ('sending') {
            @if (m.uploadProgress !== null && m.kind === 'video') {
              <span>Đang tải lên {{ m.uploadProgress }}%</span>
            } @else {
              <span>Đang gửi…</span>
            }
          }
          @case ('failed') {
            <button type="button" class="retry" (click)="retry.emit(m.retryKeys)">
              <pt-icon name="retry" [size]="13" />
              Gửi lỗi – Thử lại
            </button>
          }
          @default {
            <span
              >{{ m.time }}
              @if (m.seen) {
                <span> · Đã xem</span>
              }
            </span>
          }
        }
      </p>
    </div>
  `,
  styles: `
    :host {
      display: block;
    }

    .wrap {
      display: flex;
      flex-direction: column;
      align-items: flex-start;
      max-width: 100%;
    }

    .wrap.mine {
      align-items: flex-end;
    }

    .sender {
      display: flex;
      gap: 4px;
      align-items: center;
      margin: 0 0 4px 40px;
      font-size: var(--pt-fs-caption);
      color: var(--pt-muted);
    }

    .mine .sender {
      margin-left: 0;
    }

    .line {
      display: flex;
      gap: var(--pt-space-2);
      align-items: flex-end;
      max-width: min(78%, 560px);
    }

    .mine .line {
      flex-direction: row-reverse;
    }

    /* Nút "Trả lời": hiện khi rê chuột / focus vào tin (máy tính); luôn hiện mờ trên màn cảm ứng. */
    .reply-btn {
      display: inline-flex;
      flex: none;
      align-items: center;
      justify-content: center;
      align-self: center;
      width: 32px;
      height: 32px;
      padding: 0;
      border: 0;
      border-radius: 50%;
      color: var(--pt-muted-2);
      background: none;
      opacity: 0;
      transition: opacity 0.12s;
    }

    .wrap:hover .reply-btn,
    .reply-btn:focus-visible {
      opacity: 1;
    }

    .reply-btn:hover {
      background: var(--pt-input);
    }

    @media (hover: none) {
      .reply-btn {
        opacity: 0.6;
      }
    }

    /* Trích dẫn tin được trả lời (bấm → cuộn tới tin gốc). */
    .quote {
      display: flex;
      gap: 6px;
      align-items: flex-start;
      max-width: min(78%, 560px);
      margin-bottom: 2px;
      padding: 6px 10px;
      border: 0;
      border-left: 3px solid var(--pt-teal);
      border-radius: 8px;
      font-size: var(--pt-fs-caption);
      line-height: 1.4;
      text-align: left;
      color: var(--pt-muted);
      background: var(--pt-input);
      cursor: pointer;
    }

    .quote.with-av {
      margin-left: 40px;
    }

    .quote.gone {
      font-style: italic;
      border-left-color: var(--pt-border);
    }

    .q-body {
      display: flex;
      flex-direction: column;
      min-width: 0;
    }

    .q-name {
      font-weight: var(--pt-fw-bold);
      color: var(--pt-ink);
    }

    .q-text {
      display: -webkit-box;
      overflow: hidden;
      -webkit-line-clamp: 2;
      -webkit-box-orient: vertical;
      white-space: pre-wrap;
    }

    .av-slot {
      flex: none;
      width: 32px;
    }

    .bubble {
      padding: 10px 14px;
      border: 1px solid var(--pt-border);
      border-radius: var(--pt-radius-bubble-other);
      font-size: var(--pt-fs-body);
      line-height: 1.5;
      white-space: pre-wrap;
      overflow-wrap: anywhere;
      background: var(--pt-surface);
      color: var(--pt-ink);
    }

    .mine .bubble {
      border-color: var(--pt-teal-50);
      border-radius: var(--pt-radius-bubble-mine);
      background: var(--pt-teal-50);
    }

    .bubble.hidden {
      font-style: italic;
      color: var(--pt-muted);
      background: var(--pt-bg-chat);
    }

    .grid {
      position: relative;
      display: grid;
      gap: 4px;
      width: min(300px, 70vw);
      overflow: hidden;
      border-radius: var(--pt-radius-panel);
    }

    .tile {
      position: relative;
      aspect-ratio: 1 / 0.75;
      padding: 0;
      overflow: hidden;
      border: 0;
      background: repeating-linear-gradient(135deg, var(--pt-placeholder-stripe) 0 8px, var(--pt-bg) 8px 16px);
    }

    .tile img {
      width: 100%;
      height: 100%;
      object-fit: cover;
    }

    .ph {
      font-size: var(--pt-fs-time);
      color: var(--pt-muted);
    }

    .more {
      position: absolute;
      inset: 0;
      display: flex;
      align-items: center;
      justify-content: center;
      font-size: 18px;
      font-weight: var(--pt-fw-bold);
      color: var(--pt-on-accent);
      background: var(--pt-overlay-55);
    }

    .video {
      position: relative;
      width: 200px;
      height: 120px;
      overflow: hidden;
      border-radius: var(--pt-radius-card);
      background: repeating-linear-gradient(135deg, var(--pt-placeholder-stripe) 0 8px, var(--pt-bg) 8px 16px);
    }

    .video img {
      width: 100%;
      height: 100%;
      object-fit: cover;
    }

    .play {
      position: absolute;
      top: 50%;
      left: 50%;
      display: flex;
      align-items: center;
      justify-content: center;
      width: var(--pt-touch);
      height: var(--pt-touch);
      border: 0;
      border-radius: 50%;
      color: var(--pt-on-accent);
      background: var(--pt-overlay-play);
      transform: translate(-50%, -50%);
    }

    .dur {
      position: absolute;
      bottom: 10px;
      left: 8px;
      padding: 1px 6px;
      border-radius: var(--pt-radius-tag);
      font-size: var(--pt-fs-time);
      color: var(--pt-on-accent);
      background: var(--pt-overlay-play);
    }

    .progress {
      position: absolute;
      right: 0;
      bottom: 0;
      left: 0;
      height: 4px;
      background: var(--pt-border);
    }

    .progress span {
      display: block;
      height: 100%;
      background: var(--pt-teal);
      transition: width 0.2s;
    }

    .file,
    .loc {
      display: flex;
      gap: var(--pt-space-2);
      align-items: center;
      text-align: left;
    }

    .fname {
      display: flex;
      flex-direction: column;
      min-width: 0;
    }

    .fname small {
      font-size: var(--pt-fs-caption);
      color: var(--pt-muted);
    }

    .icon-btn {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      width: var(--pt-touch);
      height: var(--pt-touch);
      border: 0;
      background: none;
      color: var(--pt-teal-dark);
    }

    .meta {
      margin-top: 4px;
      font-size: var(--pt-fs-time);
      color: var(--pt-muted);
    }

    .wrap:not(.mine) .meta {
      padding-left: 0;
    }

    .retry {
      display: inline-flex;
      gap: 4px;
      align-items: center;
      min-height: 32px;
      padding: 0;
      border: 0;
      background: none;
      font-size: var(--pt-fs-caption);
      font-weight: var(--pt-fw-semibold);
      color: var(--pt-danger-fg);
    }

    .retry {
      position: relative;
    }

    .retry::after {
      /* vùng chạm ≥ 44px, giữ kích thước hiển thị như mockup */
      position: absolute;
      inset: -6px -2px;
      content: '';
    }
  `,
})
export class MessageBubbleComponent {
  readonly message = input.required<MessageView>();
  /** 2 (mobile) hoặc 3 (web) cột cho lưới ảnh. */
  readonly gridColumns = input<number>(2);
  /** Chừa chỗ avatar 32px bên trái tin người khác (hội thoại có nhiều người gửi). */
  readonly withAvatars = input<boolean>(false);
  /** Hiện nút "Trả lời" (tắt ở màn giám sát chỉ đọc). */
  readonly replyable = input<boolean>(false);

  readonly retry = output<string[]>();
  readonly openImage = output<ImageOpenEvent>();
  readonly download = output<number>();
  readonly openLocation = output<string>();
  /** Bấm "Trả lời" trên tin này. */
  readonly reply = output<MessageView>();
  /** Bấm vào trích dẫn → cuộn tới tin gốc (id server). */
  readonly jumpTo = output<number>();

  protected readonly showAvatar = computed(() => this.withAvatars() && !this.message().mine);
  /** Chỉ trả lời được tin đã có id server, không phải tin hệ thống / đã ẩn / đang gửi lỗi. */
  protected readonly canReply = computed(() => {
    const m = this.message();
    return this.replyable() && m.messageId > 0 && m.state === 'sent' && m.kind !== 'system' && m.kind !== 'hidden';
  });
  protected readonly visibleTiles = computed<ImageTileView[]>(() => this.message().images.slice(0, Math.max(1, this.gridColumns())));
  protected readonly overflow = computed(() => this.message().images.length - this.visibleTiles().length);
  protected readonly gridTemplate = computed(() => `repeat(${Math.min(this.visibleTiles().length, this.gridColumns())}, 1fr)`);
}
