import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import { AppType, ConversationStore, toConversationItemView } from '@phongtot/chat-core';
import { type ConversationItemView, type ConversationListChip, ConversationListComponent, PtIconComponent } from '@phongtot/chat-ui';
import { AdminTopBarComponent } from '../../layout/admin-top-bar.component';

/** Chip vai trò: khoá 'all' hoặc mã AppType. */
const ROLE_CHIPS: readonly ConversationListChip[] = [
  { key: 'all', label: 'Tất cả' },
  { key: String(AppType.Customer), label: 'Khách hàng' },
  { key: String(AppType.Broker), label: 'Môi giới' },
  { key: String(AppType.Host), label: 'Chủ nhà' },
];

/**
 * Hộp thư của tôi (AdminChat.png): cột danh sách `<pt-conversation-list>` dùng chung (tìm kiếm, chip Tất cả/Khách hàng/Môi giới/Chủ nhà)
 * + khung chat với tư cách Phòng Tốt Hỗ trợ (route con `/inbox/:id`).
 */
@Component({
  selector: 'pt-admin-inbox-page',
  imports: [RouterOutlet, ConversationListComponent, PtIconComponent, AdminTopBarComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './inbox.page.html',
  styleUrl: './inbox.page.scss',
})
export class AdminInboxPage {
  private readonly store = inject(ConversationStore);
  private readonly router = inject(Router);

  protected readonly keyword = this.store.keyword;
  protected readonly selectedId = this.store.selectedId;
  protected readonly loading = this.store.loading;
  protected readonly hasChild = signal(false);
  protected readonly chips = ROLE_CHIPS;
  protected readonly activeChip = computed(() => {
    const role = this.store.role();
    return role === null ? 'all' : String(role);
  });

  protected readonly items = computed<ConversationItemView[]>(() => {
    const now = new Date();
    return this.store.visible().map((c) => toConversationItemView(c, { now, admin: true }));
  });

  protected setRole(key: string): void {
    this.store.setRole(key === 'all' ? null : (Number(key) as AppType));
  }

  protected setKeyword(value: string): void {
    this.store.setKeyword(value);
  }

  protected reload(): void {
    void this.store.load().catch(() => undefined);
  }

  protected loadMore(): void {
    void this.store.loadMore().catch(() => undefined);
  }

  protected open(id: string): void {
    void this.router.navigate(['/inbox', id]);
  }
}
