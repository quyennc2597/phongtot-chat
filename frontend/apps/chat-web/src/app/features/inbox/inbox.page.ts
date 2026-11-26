import { ScrollingModule } from '@angular/cdk/scrolling';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import { AppType, ContextType, ConversationStore, type ConversationFilterKey, toConversationItemView } from '@phongtot/chat-core';
import { ConversationItemComponent, type ConversationItemView, PtIconComponent } from '@phongtot/chat-ui';
import { LayoutService } from '../../core/layout.service';

const SEARCH_DEBOUNCE_MS = 400;

/**
 * Container danh sách hội thoại (Main.png mobile / cột trái WebChat.png).
 * Mobile: hội thoại mở đè toàn màn hình (danh sách giữ nguyên vị trí cuộn bên dưới).
 * Desktop: lưới [360px danh sách][khung chat + cột phải] với <router-outlet>.
 */
@Component({
  selector: 'pt-inbox-page',
  imports: [ScrollingModule, RouterOutlet, ConversationItemComponent, PtIconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './inbox.page.html',
  styleUrl: './inbox.page.scss',
})
export class InboxPage {
  private readonly store = inject(ConversationStore);
  private readonly router = inject(Router);
  protected readonly layout = inject(LayoutService);
  private searchTimer: ReturnType<typeof setTimeout> | null = null;

  protected readonly filter = this.store.filter;
  protected readonly keyword = this.store.keyword;
  protected readonly loading = this.store.loading;
  protected readonly error = this.store.error;
  protected readonly selectedId = this.store.selectedId;
  protected readonly unreadConversations = this.store.unreadConversations;
  protected readonly hasChild = signal(false);

  protected readonly items = computed<ConversationItemView[]>(() => {
    const now = new Date();
    return this.store.visible().map((c) => toConversationItemView(c, { now }));
  });

  protected readonly itemSize = computed(() => (this.layout.desktop() ? 76 : 85));

  protected readonly chips: readonly { key: ConversationFilterKey; label: string }[] = [
    { key: 'all', label: 'Tất cả' },
    { key: 'unread', label: 'Chưa đọc' },
    { key: 'support', label: 'Hỗ trợ' },
  ];

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      if (this.searchTimer) clearTimeout(this.searchTimer);
    });
  }

  protected trackById(_: number, item: ConversationItemView): string {
    return item.id;
  }

  protected onSearch(value: string): void {
    this.store.setKeyword(value);
    if (this.searchTimer) clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => {
      void this.store.load().catch(() => undefined);
    }, SEARCH_DEBOUNCE_MS);
  }

  protected setFilter(key: ConversationFilterKey): void {
    this.store.setFilter(key);
  }

  protected open(id: string): void {
    void this.router.navigate(['/c', id]);
  }

  protected onScrolledIndex(index: number): void {
    if (index + 15 >= this.items().length) {
      void this.store.loadMore().catch(() => undefined);
    }
  }

  /** Nút soạn tin: mở hội thoại với Phòng Tốt Hỗ trợ (người dùng không tự tìm người lạ — ChatPolicy). */
  protected async compose(): Promise<void> {
    try {
      const conv = await this.store.open({ targetAppType: AppType.Admin, contextType: ContextType.None });
      await this.router.navigate(['/c', conv.id]);
    } catch (err: unknown) {
      console.warn('[chat] mở hội thoại hỗ trợ lỗi', err);
    }
  }

  protected retry(): void {
    void this.store.load().catch(() => undefined);
  }
}
