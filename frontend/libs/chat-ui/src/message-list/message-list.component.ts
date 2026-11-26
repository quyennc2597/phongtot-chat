import {
  ChangeDetectionStrategy,
  Component,
  type ElementRef,
  afterRenderEffect,
  input,
  output,
  untracked,
  viewChild,
} from '@angular/core';
import { type AppointmentAction, AppointmentCardComponent, type AppointmentCardVariant } from '../appointment-card/appointment-card.component';
import { DateChipComponent } from '../date-chip/date-chip.component';
import { DepositCardComponent } from '../deposit-card/deposit-card.component';
import { FlaggedMessageComponent } from '../flagged-message/flagged-message.component';
import { type ImageOpenEvent, MessageBubbleComponent } from '../message-bubble/message-bubble.component';
import { type MessageRow, type MessageView } from '../models/view-models';
import { RoomCardComponent } from '../room-card/room-card.component';
import { TypingIndicatorComponent } from '../typing-indicator/typing-indicator.component';

export interface AppointmentActionEvent {
  appointmentId: string;
  action: AppointmentAction;
}

/**
 * Danh sách tin (presentational): nhãn ngày, tin hệ thống, bong bóng, thẻ phòng/lịch hẹn/phiếu cọc, dòng "đang nhập".
 * Tự cuộn xuống cuối khi có tin mới nếu người dùng đang ở gần cuối; cuộn lên đỉnh → phát `loadOlder`.
 */
@Component({
  selector: 'pt-message-list',
  imports: [
    DateChipComponent,
    MessageBubbleComponent,
    RoomCardComponent,
    AppointmentCardComponent,
    DepositCardComponent,
    TypingIndicatorComponent,
    FlaggedMessageComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div #scroller class="scroller" role="log" aria-live="polite" aria-label="Tin nhắn" tabindex="0" (scroll)="onScroll()">
      <ng-content select="[ptListHeader]" />
      @if (hasOlder()) {
        <div class="older">
          <button type="button" (click)="loadOlder.emit()">Xem tin cũ hơn</button>
        </div>
      }
      @for (row of rows(); track row.key) {
        @if (row.dateLabel) {
          <pt-date-chip [label]="row.dateLabel" />
        }
        @if (row.message; as m) {
          @switch (m.kind) {
            @case ('system') {
              <pt-date-chip [label]="m.text ?? ''" [system]="true" />
            }
            @case ('room') {
              @if (m.room; as room) {
                <div class="card-row" [class.mine]="m.mine" [attr.data-mids]="m.messageIds.join(' ')">
                  <pt-room-card [room]="room" (openRoom)="openRoom.emit({ roomId: $event, buildingId: room.buildingId })" />
                  <p class="meta">{{ m.time }}</p>
                </div>
              }
            }
            @case ('appointment') {
              @if (m.appointment; as a) {
                <div class="card-row full">
                  <pt-appointment-card
                    [appointment]="a"
                    [variant]="appointmentVariant()"
                    [canRespond]="!m.mine && canRespond()"
                    (act)="appointmentAction.emit({ appointmentId: a.id, action: $event })"
                  />
                </div>
              }
            }
            @case ('deposit') {
              @if (m.deposit; as d) {
                <div class="card-row" [class.mine]="m.mine">
                  <pt-deposit-card [deposit]="d" (openDeposit)="openDeposit.emit($event)" />
                </div>
              }
            }
            @default {
              @if (moderation() && m.flagReason && m.messageId > 0) {
                <!-- AdminChat.png: tin bị gắn cờ có khung đỏ NGAY trong luồng tin -->
                <pt-flagged-message
                  class="flagged"
                  [attr.id]="'flag-' + m.messageId"
                  [reason]="m.flagReason"
                  [busy]="busyMessageId() === m.messageId"
                  (hideMessage)="hideFlagged.emit(m.messageId)"
                  (dismiss)="dismissFlagged.emit(m.messageId)"
                >
                  <pt-message-bubble [message]="m" [gridColumns]="gridColumns()" [withAvatars]="withAvatars()" />
                </pt-flagged-message>
              } @else {
                <pt-message-bubble
                  [attr.data-mids]="m.messageIds.join(' ')"
                  [message]="m"
                  [gridColumns]="gridColumns()"
                  [withAvatars]="withAvatars()"
                  [replyable]="replyable()"
                  (retry)="retry.emit($event)"
                  (openImage)="openImage.emit($event)"
                  (download)="download.emit($event)"
                  (openLocation)="openLocation.emit($event)"
                  (reply)="reply.emit($event)"
                  (jumpTo)="jumpTo($event)"
                />
              }
            }
          }
        }
      }
      @if (typingName()) {
        <pt-typing-indicator [name]="typingName() ?? ''" />
      }
    </div>
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      min-height: 0;
    }

    .scroller {
      display: flex;
      flex: 1;
      flex-direction: column;
      gap: var(--pt-space-3);
      min-height: 0;
      padding: var(--pt-space-3) var(--pt-space-4) var(--pt-space-4);
      overflow-y: auto;
      overscroll-behavior: contain;
    }

    .older {
      display: flex;
      justify-content: center;
    }

    .older button {
      min-height: 36px;
      padding: 0 var(--pt-space-3);
      border: 1px solid var(--pt-border);
      border-radius: var(--pt-radius-chip);
      background: var(--pt-surface);
      font-size: var(--pt-fs-caption);
      color: var(--pt-muted-2);
    }

    .card-row {
      display: flex;
      flex-direction: column;
      align-items: flex-start;
      max-width: min(100%, 450px);
    }

    .card-row.full {
      max-width: 100%;
    }

    .card-row.mine {
      align-self: flex-end;
      align-items: flex-end;
    }

    .card-row pt-room-card {
      width: 100%;
    }

    .flagged {
      max-width: min(100%, 560px);
    }

    pt-message-bubble {
      display: block;
      border-radius: 12px;
    }

    /* Bấm trích dẫn → tô sáng tin gốc trong 1,6 giây. */
    .pt-flash {
      animation: pt-flash 1.6s ease-out;
    }

    @keyframes pt-flash {
      0%,
      35% {
        background: var(--pt-highlight);
      }
      100% {
        background: transparent;
      }
    }

    @media (prefers-reduced-motion: reduce) {
      .pt-flash {
        animation: none;
        background: var(--pt-highlight);
      }
    }

    .meta {
      margin-top: 4px;
      font-size: var(--pt-fs-time);
      color: var(--pt-muted);
    }

    .older button {
      position: relative;
    }

    .older button::after {
      /* vùng chạm ≥ 44px, giữ kích thước hiển thị như mockup */
      position: absolute;
      inset: -6px -2px;
      content: '';
    }
  `,
})
export class MessageListComponent {
  readonly rows = input.required<readonly MessageRow[]>();
  readonly gridColumns = input<number>(2);
  readonly withAvatars = input<boolean>(false);
  readonly appointmentVariant = input<AppointmentCardVariant>('mobile');
  /** Người xem có quyền xác nhận yêu cầu xem phòng (chủ nhà). */
  readonly canRespond = input<boolean>(false);
  readonly typingName = input<string | null>(null);
  readonly hasOlder = input<boolean>(false);
  /** Admin giám sát: tin có `flagReason` hiện trong khung đỏ với "Ẩn tin nhắn" / "Bỏ qua". */
  readonly moderation = input<boolean>(false);
  readonly busyMessageId = input<number | null>(null);
  /** Hiện nút "Trả lời" trên tin (tắt khi chỉ xem). */
  readonly replyable = input<boolean>(false);

  /** Bấm "Trả lời" trên một tin. */
  readonly reply = output<MessageView>();
  readonly loadOlder = output<void>();
  readonly retry = output<string[]>();
  readonly openImage = output<ImageOpenEvent>();
  readonly download = output<number>();
  readonly openLocation = output<string>();
  readonly openRoom = output<{ roomId: string; buildingId: string | null }>();
  readonly openDeposit = output<string>();
  readonly appointmentAction = output<AppointmentActionEvent>();
  readonly hideFlagged = output<number>();
  readonly dismissFlagged = output<number>();

  private readonly scroller = viewChild.required<ElementRef<HTMLElement>>('scroller');
  private stickToBottom = true;
  private lastCount = 0;

  constructor() {
    afterRenderEffect(() => {
      const count = this.rows().length + (this.typingName() ? 1 : 0);
      const el = untracked(() => this.scroller().nativeElement);
      if (count !== this.lastCount && (this.stickToBottom || this.lastCount === 0)) {
        el.scrollTop = el.scrollHeight;
      }
      this.lastCount = count;
    });
  }

  /** Bấm trích dẫn: cuộn tới tin gốc (nếu đã tải) và tô sáng. Tin gốc quá cũ chưa tải → bấm "Xem tin cũ hơn". */
  protected jumpTo(messageId: number): void {
    const el = this.scroller().nativeElement.querySelector<HTMLElement>(`[data-mids~="${messageId}"]`);
    if (!el) {
      return;
    }
    this.stickToBottom = false;
    el.scrollIntoView({ block: 'center', behavior: 'smooth' });
    el.classList.remove('pt-flash');
    void el.offsetWidth; // khởi động lại animation khi bấm nhiều lần
    el.classList.add('pt-flash');
    setTimeout(() => el.classList.remove('pt-flash'), 1700);
  }

  protected onScroll(): void {
    const el = this.scroller().nativeElement;
    this.stickToBottom = el.scrollHeight - el.scrollTop - el.clientHeight < 80;
    if (el.scrollTop < 40 && this.hasOlder()) {
      this.loadOlder.emit();
    }
  }
}
