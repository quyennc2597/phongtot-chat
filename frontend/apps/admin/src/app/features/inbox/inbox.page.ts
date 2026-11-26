import { ScrollingModule } from '@angular/cdk/scrolling';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import { AppType, ConversationStore, toConversationItemView } from '@phongtot/chat-core';
import { ConversationItemComponent, type ConversationItemView, PtIconComponent } from '@phongtot/chat-ui';
import { AdminTopBarComponent } from '../../layout/admin-top-bar.component';

interface RoleChip {
  label: string;
  role: AppType | null;
}

/**
 * Hộp thư của tôi (AdminChat.png): cột danh sách (tìm kiếm, chip Tất cả/Khách hàng/Môi giới/Chủ nhà) +
 * khung chat với tư cách Phòng Tốt Hỗ trợ (route con `/inbox/:id`).
 */
@Component({
  selector: 'pt-admin-inbox-page',
  imports: [ScrollingModule, RouterOutlet, ConversationItemComponent, PtIconComponent, AdminTopBarComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './inbox.page.html',
  styleUrl: './inbox.page.scss',
})
export class AdminInboxPage {
  private readonly store = inject(ConversationStore);
  private readonly router = inject(Router);
  private searchTimer: ReturnType<typeof setTimeout> | null = null;

  protected readonly role = this.store.role;
  protected readonly keyword = this.store.keyword;
  protected readonly selectedId = this.store.selectedId;
  protected readonly loading = this.store.loading;
  protected readonly hasChild = signal(false);

  protected readonly chips: readonly RoleChip[] = [
    { label: 'Tất cả', role: null },
    { label: 'Khách hàng', role: AppType.Customer },
    { label: 'Môi giới', role: AppType.Broker },
    { label: 'Chủ nhà', role: AppType.Host },
  ];

  protected readonly items = computed<ConversationItemView[]>(() => {
    const now = new Date();
    return this.store.visible().map((c) => toConversationItemView(c, { now, admin: true }));
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      if (this.searchTimer) clearTimeout(this.searchTimer);
    });
  }

  protected trackById(_: number, item: ConversationItemView): string {
    return item.id;
  }

  protected setRole(role: AppType | null): void {
    this.store.setRole(role);
  }

  protected onSearch(value: string): void {
    this.store.setKeyword(value);
    if (this.searchTimer) clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => void this.store.load().catch(() => undefined), 400);
  }

  protected open(id: string): void {
    void this.router.navigate(['/inbox', id]);
  }

  protected onScrolledIndex(index: number): void {
    if (index + 15 >= this.items().length) {
      void this.store.loadMore().catch(() => undefined);
    }
  }
}
