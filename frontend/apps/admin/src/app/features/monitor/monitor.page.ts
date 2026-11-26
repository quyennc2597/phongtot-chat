import { ScrollingModule } from '@angular/cdk/scrolling';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import { ConversationStore, toConversationItemView } from '@phongtot/chat-core';
import { ConversationItemComponent, type ConversationItemView, PtIconComponent } from '@phongtot/chat-ui';
import { AdminStore } from '../../core/admin.store';
import { AdminTopBarComponent } from '../../layout/admin-top-bar.component';

interface PairChip {
  label: string;
  pair: string | null;
}

/**
 * Giám sát hội thoại (tab "Giám sát hội thoại", /monitor) và "Bị gắn cờ" (/flags, route data flagged=true).
 * Cùng bố cục hộp thư nhưng CHỈ ĐỌC; mở hội thoại → `AdminConversationPage` với readOnly.
 */
@Component({
  selector: 'pt-monitor-page',
  imports: [ScrollingModule, RouterOutlet, ConversationItemComponent, PtIconComponent, AdminTopBarComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <pt-admin-top-bar active="monitor" [class.hide-narrow]="hasChild()" />
    <div class="layout" [class.has-child]="hasChild()">
      <section class="list" [attr.aria-label]="flagged() ? 'Hội thoại bị gắn cờ' : 'Giám sát hội thoại'">
        <div class="search">
          <pt-icon name="search" [size]="18" />
          <label for="monitor-search" class="pt-visually-hidden">Tìm hội thoại giám sát</label>
          <input #search id="monitor-search" type="search" autocomplete="off" placeholder="Tên, SĐT, mã tòa nhà..." [value]="keyword()" (input)="onSearch(search.value)" />
        </div>
        <div class="chips" role="radiogroup" aria-label="Lọc theo cặp vai trò">
          @for (chip of chips; track chip.label) {
            <button type="button" role="radio" class="chip" [class.active]="pair() === chip.pair" [attr.aria-checked]="pair() === chip.pair" (click)="pair.set(chip.pair)">
              {{ chip.label }}
            </button>
          }
          <label class="toggle">
            <input type="checkbox" [checked]="onlyFlagged()" (change)="onlyFlagged.set(!onlyFlagged())" />
            Chỉ tin bị gắn cờ
          </label>
        </div>
        @if (!loading() && items().length === 0) {
          <p class="empty">Không có hội thoại.</p>
        }
        <cdk-virtual-scroll-viewport class="viewport" [itemSize]="80" (scrolledIndexChange)="onScrolledIndex($event)">
          <pt-conversation-item
            *cdkVirtualFor="let c of items(); trackBy: trackById"
            [item]="c"
            [selected]="c.id === selectedId()"
            variant="admin"
            (selectItem)="open($event)"
          />
        </cdk-virtual-scroll-viewport>
      </section>
      <section class="detail">
        <router-outlet (activate)="hasChild.set(true)" (deactivate)="hasChild.set(false)" />
        @if (!hasChild()) {
          <div class="placeholder">
            <pt-icon name="eye" [size]="40" />
            <p>Chọn hội thoại để giám sát (chỉ đọc)</p>
          </div>
        }
      </section>
    </div>
  `,
  styleUrl: '../inbox/inbox.page.scss',
  styles: `
    .toggle {
      display: inline-flex;
      gap: 6px;
      align-items: center;
      min-height: var(--pt-touch);
      font-size: var(--pt-fs-sub);
      color: var(--pt-muted-2);
    }

    .toggle input {
      accent-color: var(--pt-navy);
    }
  `,
})
export class MonitorPage {
  /** Route data: true ở /flags. */
  readonly flagged = input<boolean>(false);

  private readonly admin = inject(AdminStore);
  private readonly conversations = inject(ConversationStore);
  private readonly router = inject(Router);

  protected readonly pair = signal<string | null>(null);
  protected readonly onlyFlagged = signal(false);
  /** Ô tìm kiếm (hiện ngay) và từ khoá đã khử dội gửi lên server (`q`). */
  protected readonly keyword = signal('');
  private readonly query = signal('');
  private searchTimer: ReturnType<typeof setTimeout> | null = null;
  protected readonly hasChild = signal(false);
  protected readonly loading = this.admin.monitorLoading;
  protected readonly selectedId = this.conversations.selectedId;

  protected readonly chips: readonly PairChip[] = [
    { label: 'Tất cả', pair: null },
    { label: 'Khách ↔ Môi giới', pair: '1-2' },
    { label: 'Môi giới ↔ Chủ nhà', pair: '2-3' },
  ];

  protected readonly items = computed<ConversationItemView[]>(() => {
    const now = new Date();
    return this.admin.monitorItems().map((c) => {
      const v = toConversationItemView(c, { now, admin: true });
      return c.secondParty ? { ...v, name: `${c.counterpart.displayName} ↔ ${c.secondParty.displayName}`, preview: c.lastMessagePreview ?? '' } : v;
    });
  });

  constructor() {
    effect(() => {
      const flagged = this.flagged() || this.onlyFlagged();
      const pair = this.pair();
      const q = this.query();
      untracked(() => void this.admin.loadMonitor({ flagged: flagged ? true : null, pair, q: q || null }).catch(() => undefined));
    });
    inject(DestroyRef).onDestroy(() => {
      if (this.searchTimer) clearTimeout(this.searchTimer);
    });
  }

  protected onSearch(value: string): void {
    this.keyword.set(value);
    if (this.searchTimer) clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => this.query.set(value.trim()), 400);
  }

  protected trackById(_: number, item: ConversationItemView): string {
    return item.id;
  }

  protected open(id: string): void {
    void this.router.navigate([this.flagged() ? '/flags' : '/monitor', id]);
  }

  protected onScrolledIndex(index: number): void {
    if (index + 15 >= this.items().length && this.admin.monitorCursor()) {
      void this.admin
        .loadMonitor({ flagged: this.flagged() || this.onlyFlagged() ? true : null, pair: this.pair(), q: this.query() || null }, true)
        .catch(() => undefined);
    }
  }
}
