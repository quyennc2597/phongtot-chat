import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { type RoomCardView } from '../models/view-models';

/**
 * Thẻ phòng (MobileChat.png): ảnh 64px, tên tòa 14/600, địa chỉ 12px, "từ **3.500.000đ** · Còn 1 phòng", link "Xem".
 * Bấm "Xem" → container gọi `pt.openRoom(roomId)` (native mở màn Chi tiết phòng).
 */
@Component({
  selector: 'pt-room-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let r = room();
    <article class="card" [class.pinned]="pinned()" [attr.aria-label]="'Phòng ' + r.title">
      <div class="thumb">
        @if (r.thumbUrl) {
          <img [src]="r.thumbUrl" alt="" width="64" height="64" loading="lazy" />
        } @else {
          <span aria-hidden="true">[Ảnh tòa nhà]</span>
        }
      </div>
      <div class="info">
        <h3 class="title">{{ r.title }}</h3>
        @if (r.address) {
          <p class="addr">{{ r.address }}</p>
        }
        @if (price().amount) {
          <p class="price">
            {{ price().prefix }}<strong>{{ price().amount }}</strong>
            @if (r.availability) {
              <span> · {{ r.availability }}</span>
            }
          </p>
        }
      </div>
      <button type="button" class="view" [attr.aria-label]="'Xem phòng ' + r.title" (click)="openRoom.emit(r.roomId)">Xem</button>
    </article>
  `,
  styles: `
    :host {
      display: block;
    }

    .card {
      display: flex;
      gap: var(--pt-space-3);
      align-items: center;
      padding: var(--pt-space-3);
      border: 1px solid var(--pt-border);
      border-radius: var(--pt-radius-card);
      background: var(--pt-surface);
    }

    .thumb {
      display: flex;
      flex: none;
      align-items: center;
      justify-content: center;
      width: 64px;
      height: 64px;
      overflow: hidden;
      border-radius: var(--pt-radius-tag);
      font-size: 9px;
      color: var(--pt-muted);
      background: repeating-linear-gradient(135deg, var(--pt-placeholder-stripe) 0 6px, var(--pt-bg) 6px 12px);
    }

    .thumb img {
      width: 100%;
      height: 100%;
      object-fit: cover;
    }

    .info {
      flex: 1;
      min-width: 0;
    }

    .title {
      overflow: hidden;
      font-size: var(--pt-fs-body);
      font-weight: var(--pt-fw-semibold);
      white-space: nowrap;
      text-overflow: ellipsis;
    }

    .addr {
      overflow: hidden;
      font-size: var(--pt-fs-caption);
      color: var(--pt-muted);
      white-space: nowrap;
      text-overflow: ellipsis;
    }

    .price {
      font-size: var(--pt-fs-caption);
      color: var(--pt-muted);
    }

    .price strong {
      font-size: var(--pt-fs-sub);
      font-weight: var(--pt-fw-bold);
      color: var(--pt-teal-dark);
    }

    .view {
      min-width: var(--pt-touch);
      min-height: var(--pt-touch);
      padding: 0 var(--pt-space-2);
      border: 0;
      background: none;
      font-weight: var(--pt-fw-semibold);
      color: var(--pt-teal);
    }
  `,
})
export class RoomCardComponent {
  readonly room = input.required<RoomCardView>();
  /** Thẻ ghim đầu hội thoại (khác thẻ trong tin ở khoảng cách ngoài). */
  readonly pinned = input<boolean>(false);
  readonly openRoom = output<string>();

  protected readonly price = computed(() => {
    const p = this.room().price;
    return p.startsWith('từ ') ? { prefix: 'từ ', amount: p.slice(3) } : { prefix: '', amount: p };
  });
}
