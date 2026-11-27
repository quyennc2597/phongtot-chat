import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import { ConversationStore, toConversationItemView } from '@phongtot/chat-core';
import { type ConversationItemView, type ConversationListChip, ConversationListComponent, PtIconComponent } from '@phongtot/chat-ui';
import { AdminStore } from '../../core/admin.store';
import { AdminTopBarComponent } from '../../layout/admin-top-bar.component';

/** Chip cặp vai trò: khoá 'all' hoặc mã cặp gửi lên server (`pair`). */
const PAIR_CHIPS: readonly ConversationListChip[] = [
  { key: 'all', label: 'Tất cả' },
  { key: '1-2', label: 'Khách ↔ Môi giới' },
  { key: '2-3', label: 'Môi giới ↔ Chủ nhà' },
];

/**
 * Giám sát hội thoại (tab "Giám sát hội thoại", /monitor) và "Bị gắn cờ" (/flags, route data flagged=true).
 * Cùng bố cục + cùng `<pt-conversation-list>` với hộp thư nhưng CHỈ ĐỌC; mở hội thoại → `AdminConversationPage` với readOnly.
 */
@Component({
  selector: 'pt-monitor-page',
  imports: [RouterOutlet, ConversationListComponent, PtIconComponent, AdminTopBarComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <pt-admin-top-bar active="monitor" [class.hide-narrow]="hasChild()" />
    <div class="layout" [class.has-child]="hasChild()">
      <section class="list" [attr.aria-label]="flagged() ? 'Hội thoại bị gắn cờ' : 'Giám sát hội thoại'">
        <pt-conversation-list
          variant="admin"
          searchLabel="Tìm hội thoại giám sát"
          searchPlaceholder="Tên, SĐT, mã tòa nhà..."
          chipsLabel="Lọc theo cặp vai trò"
          emptyText="Không có hội thoại."
          noMatchText="Không có hội thoại."
          [items]="items()"
          [selectedId]="selectedId()"
          [keyword]="keyword()"
          [chips]="chips"
          [activeChip]="pair() ?? 'all'"
          [loading]="loading()"
          (keywordChange)="keyword.set($event)"
          (searchSettled)="query.set($event)"
          (chipChange)="pair.set($event === 'all' ? null : $event)"
          (selectItem)="open($event)"
          (nearEnd)="loadMore()"
        >
          <label listExtra class="toggle">
            <input type="checkbox" [checked]="onlyFlagged()" (change)="onlyFlagged.set(!onlyFlagged())" />
            Chỉ tin bị gắn cờ
          </label>
        </pt-conversation-list>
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
  protected readonly query = signal('');
  protected readonly hasChild = signal(false);
  protected readonly loading = this.admin.monitorLoading;
  protected readonly selectedId = this.conversations.selectedId;
  protected readonly chips = PAIR_CHIPS;

  protected readonly items = computed<ConversationItemView[]>(() => {
    const now = new Date();
    return this.admin.monitorItems().map((c) => {
      const v = toConversationItemView(c, { now, admin: true });
      return c.secondParty
        ? { ...v, name: `${c.counterpart.displayName} ↔ ${c.secondParty.displayName}`, preview: c.lastMessagePreview ?? '' }
        : v;
    });
  });

  private readonly filters = computed(() => ({
    flagged: this.flagged() || this.onlyFlagged() ? true : null,
    pair: this.pair(),
    q: this.query() || null,
  }));

  constructor() {
    effect(() => {
      const f = this.filters();
      untracked(() => void this.admin.loadMonitor(f).catch(() => undefined));
    });
  }

  protected open(id: string): void {
    void this.router.navigate([this.flagged() ? '/flags' : '/monitor', id]);
  }

  protected loadMore(): void {
    if (this.admin.monitorCursor()) {
      void this.admin.loadMonitor(this.filters(), true).catch(() => undefined);
    }
  }
}
