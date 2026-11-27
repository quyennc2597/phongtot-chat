import { ScrollingModule } from '@angular/cdk/scrolling';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, input, output } from '@angular/core';
import { ConversationItemComponent, type ConversationItemVariant } from '../conversation-item/conversation-item.component';
import { PtIconComponent } from '../icon/pt-icon.component';
import type { ConversationItemView } from '../models/view-models';

/** Chip lọc danh sách (khoá do trang đặt: bộ lọc, vai trò, cặp vai trò…). */
export interface ConversationListChip {
  key: string;
  label: string;
  /** Số hiện sau nhãn (vd. "Chưa đọc · 3"); 0 / không truyền → ẩn. */
  badge?: number;
}

export type ConversationListVariant = ConversationItemVariant;

const SEARCH_DEBOUNCE_MS = 400;
const LOAD_MORE_THRESHOLD = 15;
let nextId = 0;

/**
 * CỘT DANH SÁCH HỘI THOẠI DÙNG CHUNG (web chat mobile/desktop, admin "Hộp thư của tôi", "Giám sát", "Bị gắn cờ").
 * Ô tìm kiếm (khử dội 400ms), chip lọc, trạng thái lỗi / rỗng, cuộn ảo + "tải thêm" khi gần cuối.
 * Chỉ hiển thị: trang đọc store và xử lý output. Phần thêm ở hàng chip (vd. "Chỉ tin bị gắn cờ") chiếu qua `[listExtra]`.
 */
@Component({
  selector: 'pt-conversation-list',
  imports: [ScrollingModule, ConversationItemComponent, PtIconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class]': 'variant()' },
  template: `
    <div class="search">
      <pt-icon name="search" [size]="18" />
      <label [for]="searchId" class="pt-visually-hidden">{{ searchLabel() }}</label>
      <input
        #search
        type="search"
        autocomplete="off"
        [id]="searchId"
        [placeholder]="searchPlaceholder()"
        [value]="keyword()"
        (input)="onInput(search.value)"
      />
    </div>

    @if (chips().length > 0) {
      <div class="chips" role="radiogroup" [attr.aria-label]="chipsLabel()">
        @for (chip of chips(); track chip.key) {
          <button
            type="button"
            role="radio"
            class="chip"
            [class.active]="activeChip() === chip.key"
            [attr.aria-checked]="activeChip() === chip.key"
            (click)="chipChange.emit(chip.key)"
          >
            {{ chip.label }}
            @if (chip.badge) {
              <span> · {{ chip.badge }}</span>
            }
          </button>
        }
        <ng-content select="[listExtra]" />
      </div>
    }

    @if (error(); as err) {
      <div class="state" role="alert">
        <p>{{ err }}</p>
        <button type="button" class="pt-btn" (click)="retry.emit()">Thử lại</button>
      </div>
    } @else if (!loading() && items().length === 0) {
      <div class="state">
        <p>{{ keyword() ? noMatchText() : emptyText() }}</p>
        @if (!keyword()) {
          <ng-content select="[listEmpty]" />
        }
      </div>
    }

    <cdk-virtual-scroll-viewport class="viewport" [itemSize]="itemSize()" (scrolledIndexChange)="onScrolledIndex($event)">
      <pt-conversation-item
        *cdkVirtualFor="let c of items(); trackBy: trackById"
        [item]="c"
        [selected]="c.id === selectedId()"
        [variant]="variant()"
        (selectItem)="selectItem.emit($event)"
      />
    </cdk-virtual-scroll-viewport>
  `,
  styles: `
    :host {
      display: flex;
      flex: 1;
      flex-direction: column;
      min-height: 0;
    }

    .search {
      display: flex;
      gap: var(--pt-space-2);
      align-items: center;
      height: var(--pt-touch);
      margin: 0 var(--pt-space-4) var(--pt-space-3);
      padding: 0 var(--pt-space-3);
      border-radius: var(--pt-radius-input);
      color: var(--pt-muted);
      background: var(--pt-input);
    }

    .search input {
      flex: 1;
      min-width: 0;
      height: 100%;
      border: 0;
      outline: 0;
      font-size: var(--pt-fs-body);
      color: var(--pt-ink);
      background: transparent;
    }

    .search input::placeholder {
      color: var(--pt-muted);
    }

    .chips {
      display: flex;
      gap: var(--pt-space-2);
      align-items: center;
      padding: 0 var(--pt-space-4) var(--pt-space-3);
      overflow-x: auto;
    }

    .chip {
      position: relative;
      flex: none;
      height: var(--pt-chip-height);
      padding: 0 var(--pt-space-4);
      border: 1px solid var(--pt-border);
      border-radius: var(--pt-radius-chip);
      font-size: var(--pt-fs-body);
      font-weight: var(--pt-fw-medium);
      color: var(--pt-ink);
      background: var(--pt-surface);
    }

    .chip.active {
      border-color: var(--pt-ink);
      font-weight: var(--pt-fw-bold);
      color: var(--pt-on-accent);
      background: var(--pt-ink);
    }

    .viewport {
      flex: 1;
      min-height: 0;
      border-top: 1px solid var(--pt-divider);
    }

    .state {
      padding: var(--pt-space-6) var(--pt-space-4);
      color: var(--pt-muted);
      text-align: center;
    }

    .state button {
      margin-top: var(--pt-space-3);
    }

    /* ---- web desktop (WebChat.png) ---- */
    :host(.web) .search {
      margin: 0 var(--pt-space-4) var(--pt-space-4);
      border-radius: var(--pt-radius-button);
    }

    :host(.web) .viewport {
      border-top: 0;
    }

    /* ---- admin (AdminChat.png) ---- */
    :host(.admin) .search {
      margin: var(--pt-space-3) var(--pt-space-3) var(--pt-space-2);
      border-radius: var(--pt-radius-button);
    }

    :host(.admin) .chips {
      flex-wrap: wrap;
      gap: 6px;
      padding: 0 var(--pt-space-3) var(--pt-space-3);
      overflow-x: visible;
      border-bottom: 1px solid var(--pt-divider);
    }

    :host(.admin) .chip {
      flex: initial;
      height: 34px;
      padding: 0 var(--pt-space-3);
      font-size: var(--pt-fs-sub);
      font-weight: var(--pt-fw-regular);
    }

    :host(.admin) .chip.active {
      border-color: var(--pt-navy);
      font-weight: var(--pt-fw-semibold);
      background: var(--pt-navy);
    }

    /* Vùng chạm ≥ 44px (PROMPT mục 7) mà vẫn giữ kích thước hiển thị như mockup. */
    :host(.admin) .chip::after {
      position: absolute;
      inset: -6px -2px;
      content: '';
    }

    :host(.admin) .viewport {
      border-top: 0;
    }

    :host(.admin) .state {
      padding: var(--pt-space-5);
    }
  `,
})
export class ConversationListComponent {
  readonly items = input.required<readonly ConversationItemView[]>();
  readonly selectedId = input<string | null>(null);
  readonly variant = input<ConversationListVariant>('mobile');

  readonly keyword = input<string>('');
  readonly searchPlaceholder = input<string>('Tìm theo tên, tòa nhà...');
  readonly searchLabel = input<string>('Tìm hội thoại');

  readonly chips = input<readonly ConversationListChip[]>([]);
  readonly activeChip = input<string | null>(null);
  readonly chipsLabel = input<string>('Lọc hội thoại');

  readonly loading = input<boolean>(false);
  readonly error = input<string | null>(null);
  readonly emptyText = input<string>('Chưa có tin nhắn nào.');
  readonly noMatchText = input<string>('Không tìm thấy hội thoại phù hợp.');

  /** Gõ tìm kiếm — phát NGAY (lọc tại chỗ). */
  readonly keywordChange = output<string>();
  /** Gõ tìm kiếm — phát sau 400ms ngừng gõ (gọi server). */
  readonly searchSettled = output<string>();
  readonly chipChange = output<string>();
  readonly selectItem = output<string>();
  /** Cuộn gần cuối danh sách → trang tải trang tiếp theo. */
  readonly nearEnd = output();
  readonly retry = output();

  protected readonly searchId = `pt-conv-search-${nextId++}`;
  protected readonly itemSize = computed(() => ({ mobile: 85, web: 76, admin: 80 })[this.variant()]);

  private timer: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      if (this.timer) clearTimeout(this.timer);
    });
  }

  protected onInput(value: string): void {
    this.keywordChange.emit(value);
    if (this.timer) clearTimeout(this.timer);
    this.timer = setTimeout(() => this.searchSettled.emit(value.trim()), SEARCH_DEBOUNCE_MS);
  }

  protected onScrolledIndex(index: number): void {
    if (index + LOAD_MORE_THRESHOLD >= this.items().length) {
      this.nearEnd.emit();
    }
  }

  protected trackById(_: number, item: ConversationItemView): string {
    return item.id;
  }
}
