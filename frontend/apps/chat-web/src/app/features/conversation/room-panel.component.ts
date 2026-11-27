import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { type ImageTileView, PtIconComponent, type RoomCardView } from '@phongtot/chat-ui';

/**
 * Cột phải "Phòng đang trao đổi" (WebChat.png, 320px) — presentational cục bộ của chat-web.
 * Ảnh 170px, tên 17/700, địa chỉ, tag, giá 20/700 teal, "Xem chi tiết" (viền) + "Đặt cọc" (teal, chữ trắng 700),
 * lưới "Ảnh và tệp đã gửi" 4 cột, link "Báo cáo cuộc trò chuyện".
 */
@Component({
  selector: 'pt-room-panel',
  imports: [PtIconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (room(); as r) {
      <section aria-labelledby="room-panel-title">
        <h2 class="label">Phòng đang trao đổi</h2>
        <div class="photo">
          @if (r.thumbUrl) {
            <img [src]="r.thumbUrl" alt="" />
          } @else {
            <span aria-hidden="true">[Ảnh tòa nhà]</span>
          }
        </div>
        <h3 id="room-panel-title" class="name">{{ r.title }}</h3>
        @if (r.address) {
          <p class="addr">{{ r.address }}</p>
        }
        @if (allTags().length > 0 || r.availability) {
          <ul class="tags">
            @for (t of allTags(); track t) {
              <li>{{ t }}</li>
            }
            @if (r.availability) {
              <li class="hot">Chỉ {{ r.availability.toLowerCase() }} trống</li>
            }
          </ul>
        }
        @if (price().amount) {
          <p class="price">
            {{ price().prefix }}<strong>{{ price().amount }}</strong
            >/tháng
          </p>
        }
        <div class="actions">
          <button type="button" class="pt-btn" (click)="viewRoom.emit(r.roomId)">Xem chi tiết</button>
          <button type="button" class="pt-btn pt-btn--primary" (click)="deposit.emit(r.roomId)">Đặt cọc</button>
        </div>
      </section>
    } @else {
      <p class="empty">Cuộc trò chuyện chưa gắn với phòng nào.</p>
    }

    <section class="media" aria-labelledby="media-title">
      <h2 id="media-title" class="label">Ảnh và tệp đã gửi</h2>
      <div class="grid">
        @for (m of shownMedia(); track m.key; let i = $index) {
          <button type="button" class="cell" [attr.aria-label]="m.alt" (click)="openMedia.emit(m.key)">
            @if (m.url) {
              <img [src]="m.url" alt="" loading="lazy" />
            }
            @if (i === shownMedia().length - 1 && hiddenCount() > 0) {
              <span class="more">+{{ hiddenCount() }}</span>
            }
          </button>
        } @empty {
          <p class="none">Chưa có ảnh hoặc tệp.</p>
        }
      </div>
      <button type="button" class="report" (click)="report.emit()">
        <pt-icon name="flag" [size]="14" />
        Báo cáo cuộc trò chuyện
      </button>
    </section>
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: var(--pt-space-4);
      height: 100%;
      padding: var(--pt-space-4);
      overflow-y: auto;
      background: var(--pt-surface);
    }

    .label {
      margin-bottom: var(--pt-space-3);
      font-size: var(--pt-fs-body);
      font-weight: var(--pt-fw-semibold);
      color: var(--pt-muted-2);
    }

    .photo {
      display: flex;
      align-items: center;
      justify-content: center;
      height: 170px;
      overflow: hidden;
      border-radius: var(--pt-radius-button-lg);
      font-size: var(--pt-fs-caption);
      color: var(--pt-muted);
      background: repeating-linear-gradient(135deg, var(--pt-placeholder-stripe) 0 10px, var(--pt-bg) 10px 20px);
    }

    .photo img {
      width: 100%;
      height: 100%;
      object-fit: cover;
    }

    .name {
      margin-top: var(--pt-space-4);
      font-size: 17px;
      font-weight: var(--pt-fw-bold);
    }

    .addr {
      margin-top: 4px;
      font-size: var(--pt-fs-sub);
      color: var(--pt-muted);
    }

    .tags {
      display: flex;
      flex-wrap: wrap;
      gap: 6px;
      margin: var(--pt-space-3) 0 0;
      padding: 0;
      list-style: none;
    }

    .tags li {
      padding: 3px 8px;
      border-radius: var(--pt-radius-tag);
      font-size: var(--pt-fs-caption);
      background: var(--pt-input);
    }

    .tags li.hot {
      font-weight: var(--pt-fw-semibold);
      color: var(--pt-teal-dark);
      background: var(--pt-teal-50);
    }

    .price {
      margin-top: var(--pt-space-4);
      font-size: var(--pt-fs-sub);
      color: var(--pt-muted);
    }

    .price strong {
      font-size: 20px;
      font-weight: var(--pt-fw-bold);
      color: var(--pt-teal);
    }

    .actions {
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: var(--pt-space-2);
      margin-top: var(--pt-space-3);
    }

    .media {
      margin-top: auto;
      padding-top: var(--pt-space-4);
      border-top: 1px solid var(--pt-divider);
    }

    .grid {
      display: grid;
      grid-template-columns: repeat(4, 1fr);
      gap: 6px;
    }

    .cell {
      position: relative;
      aspect-ratio: 1;
      padding: 0;
      overflow: hidden;
      border: 0;
      border-radius: var(--pt-radius-button);
      background: var(--pt-input);
    }

    .cell img {
      width: 100%;
      height: 100%;
      object-fit: cover;
    }

    .more {
      position: absolute;
      inset: 0;
      display: flex;
      align-items: center;
      justify-content: center;
      font-size: var(--pt-fs-sub);
      color: var(--pt-muted-2);
      background: var(--pt-input);
    }

    .none,
    .empty {
      grid-column: 1 / -1;
      font-size: var(--pt-fs-caption);
      color: var(--pt-muted);
    }

    .report {
      display: inline-flex;
      gap: 4px;
      align-items: center;
      min-height: var(--pt-touch);
      padding: 0;
      border: 0;
      background: none;
      font-size: var(--pt-fs-sub);
      color: var(--pt-teal-link);
      text-decoration: underline;
    }
  `,
})
export class RoomPanelComponent {
  readonly room = input<RoomCardView | null>(null);
  readonly tags = input<readonly string[]>([]);
  readonly media = input<readonly ImageTileView[]>([]);

  readonly viewRoom = output<string>();
  readonly deposit = output<string>();
  readonly openMedia = output<string>();
  readonly report = output();

  /** Tag truyền vào (nếu có) hoặc tag trong thẻ phòng. */
  protected readonly allTags = computed<readonly string[]>(() => (this.tags().length > 0 ? this.tags() : (this.room()?.tags ?? [])));
  protected readonly shownMedia = computed(() => this.media().slice(0, 4));
  protected readonly hiddenCount = computed(() => Math.max(0, this.media().length - 4) + (this.media().length > 4 ? 1 : 0));
  protected readonly price = computed(() => {
    const p = this.room()?.price ?? '';
    return p.startsWith('từ ') ? { prefix: 'từ ', amount: p.slice(3) } : { prefix: '', amount: p };
  });
}
