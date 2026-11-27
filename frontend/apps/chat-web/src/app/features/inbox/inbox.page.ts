import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import {
  AppType,
  ContextType,
  type ConversationFilterKey,
  ConversationStore,
  logoutWebSession,
  TemplateStore,
  toConversationItemView,
  webAccountView,
} from '@phongtot/chat-core';
import {
  AccountMenuComponent,
  type ConversationItemView,
  type ConversationListChip,
  ConversationListComponent,
  PtIconComponent,
} from '@phongtot/chat-ui';
import { LAUNCH_OPTIONS_TOKEN } from '../../core/launch-token';
import { LayoutService } from '../../core/layout.service';

const FILTERS: readonly { key: ConversationFilterKey; label: string }[] = [
  { key: 'all', label: 'Tất cả' },
  { key: 'unread', label: 'Chưa đọc' },
  { key: 'support', label: 'Hỗ trợ' },
];

/**
 * Container danh sách hội thoại (Main.png mobile / cột trái WebChat.png).
 * Cột danh sách là `<pt-conversation-list>` dùng chung (chat-ui) — trang chỉ nối store + điều hướng.
 * Mobile: hội thoại mở đè toàn màn hình (danh sách giữ nguyên vị trí cuộn bên dưới).
 * Desktop: lưới [360px danh sách][khung chat + cột phải] với <router-outlet>.
 */
@Component({
  selector: 'pt-inbox-page',
  imports: [RouterOutlet, ConversationListComponent, PtIconComponent, AccountMenuComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './inbox.page.html',
  styleUrl: './inbox.page.scss',
})
export class InboxPage {
  private readonly store = inject(ConversationStore);
  private readonly router = inject(Router);
  protected readonly layout = inject(LayoutService);

  protected readonly filter = this.store.filter;
  protected readonly keyword = this.store.keyword;
  protected readonly loading = this.store.loading;
  protected readonly error = this.store.error;
  protected readonly selectedId = this.store.selectedId;
  protected readonly hasChild = signal(false);
  protected readonly isCustomer = inject(LAUNCH_OPTIONS_TOKEN).appKey === 'customer';
  /** Menu tài khoản (tên + Đăng xuất): chỉ khi đăng nhập bằng màn đăng nhập web (WebView / trang host tự quản lý phiên). */
  protected readonly account = webAccountView();
  /** Môi giới / chủ nhà: nút "Mẫu tin của tôi" (mẫu tin cá nhân + lời chào). */
  protected readonly canManageTemplates = inject(TemplateStore).canManage;

  protected readonly items = computed<ConversationItemView[]>(() => {
    const now = new Date();
    return this.store.visible().map((c) => toConversationItemView(c, { now }));
  });

  protected readonly chips = computed<ConversationListChip[]>(() =>
    FILTERS.map((f) => (f.key === 'unread' ? { ...f, badge: this.store.unreadConversations() } : f)),
  );

  protected setKeyword(value: string): void {
    this.store.setKeyword(value);
  }

  protected setFilter(key: string): void {
    this.store.setFilter(key as ConversationFilterKey);
  }

  protected reload(): void {
    void this.store.load().catch(() => undefined);
  }

  protected loadMore(): void {
    void this.store.loadMore().catch(() => undefined);
  }

  protected openTemplates(): void {
    void this.router.navigate(['/mau-tin']);
  }

  protected logout(): void {
    logoutWebSession();
  }

  protected open(id: string): void {
    void this.router.navigate(['/c', id]);
  }

  /** Nút ✎ / "Nhắn Phòng Tốt Hỗ trợ": mở (hoặc tạo) hội thoại hỗ trợ — người dùng không tự tìm người lạ (ChatPolicy). */
  protected async compose(): Promise<void> {
    try {
      const conv = await this.store.open({ targetAppType: AppType.Admin, contextType: ContextType.None });
      await this.router.navigate(['/c', conv.id]);
    } catch (err: unknown) {
      console.warn('[chat] mở hội thoại hỗ trợ lỗi', err);
    }
  }
}
