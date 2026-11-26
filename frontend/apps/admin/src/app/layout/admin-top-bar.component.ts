import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { ConversationStore } from '@phongtot/chat-core';
import { PtIconComponent } from '@phongtot/chat-ui';
import { AdminStore } from '../core/admin.store';
import { formatCount } from '../core/format-count';
import { NewMessageDialog } from '../features/new-message/new-message.dialog';

/**
 * Thanh trên của màn Tin nhắn admin: H1 "Tin nhắn", segmented tab "Hộp thư của tôi · 12" | "Giám sát hội thoại · 1.284",
 * nút "Thông báo hàng loạt" (viền) và "+ Nhắn tin mới" (teal, mở modal 8.6).
 */
@Component({
  selector: 'pt-admin-top-bar',
  imports: [RouterLink, PtIconComponent, NewMessageDialog],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="bar">
      <h1>Tin nhắn</h1>
      <nav class="seg" aria-label="Chế độ xem">
        <a routerLink="/inbox" [class.active]="active() === 'inbox'" [attr.aria-current]="active() === 'inbox' ? 'page' : null">
          Hộp thư của tôi · {{ inboxCount() }}
        </a>
        <a routerLink="/monitor" [class.active]="active() === 'monitor'" [attr.aria-current]="active() === 'monitor' ? 'page' : null">
          Giám sát hội thoại · {{ monitorCount() }}
        </a>
      </nav>
      <div class="right">
        <a class="pt-btn" routerLink="/broadcasts" aria-label="Thông báo hàng loạt" title="Thông báo hàng loạt">
          <pt-icon name="send" [size]="18" />
          <span class="txt">Thông báo hàng loạt</span>
        </a>
        <button type="button" class="pt-btn pt-btn--primary" aria-label="Nhắn tin mới" title="Nhắn tin mới" (click)="dialogOpen.set(true)">
          <pt-icon name="plus" [size]="18" />
          <span class="txt">Nhắn tin mới</span>
        </button>
      </div>
    </div>
    @if (dialogOpen()) {
      <pt-new-message-dialog (closed)="dialogOpen.set(false)" (created)="onCreated($event)" />
    }
  `,
  styles: `
    .bar {
      display: flex;
      gap: var(--pt-space-5);
      align-items: center;
      padding: var(--pt-space-5) var(--pt-space-6) var(--pt-space-4);
    }

    h1 {
      font-family: var(--pt-font-heading);
      font-size: 22px;
      font-weight: var(--pt-fw-bold);
    }

    .seg {
      display: inline-flex;
      gap: 2px;
      padding: 4px;
      border-radius: var(--pt-radius-button-lg);
      background: var(--pt-chip-date);
    }

    .seg a {
      display: inline-flex;
      align-items: center;
      min-height: 36px;
      padding: 0 var(--pt-space-4);
      border-radius: var(--pt-radius-button);
      font-size: var(--pt-fs-sub);
      color: var(--pt-muted-2);
      text-decoration: none;
    }

    .seg a.active {
      font-weight: var(--pt-fw-bold);
      color: var(--pt-navy);
      background: var(--pt-surface);
      box-shadow: var(--pt-shadow-card);
    }

    .right {
      display: flex;
      gap: var(--pt-space-3);
      margin-left: auto;
    }

    .right a {
      text-decoration: none;
    }

    .seg a {
      position: relative;
    }

    .seg a::after {
      /* vùng chạm ≥ 44px, giữ kích thước hiển thị như mockup */
      position: absolute;
      inset: -6px -2px;
      content: '';
    }

    .seg a {
      white-space: nowrap;
    }

    /* Laptop nhỏ / tablet: nút chỉ còn icon. */
    @media (width < 1280px) {
      .bar {
        gap: var(--pt-space-3);
        padding: var(--pt-space-4) var(--pt-space-4) var(--pt-space-3);
      }

      .right .pt-btn {
        width: var(--pt-touch);
        padding: 0;
      }

      .txt {
        position: absolute;
        width: 1px;
        height: 1px;
        overflow: hidden;
        clip-path: inset(50%);
        white-space: nowrap;
      }
    }

    /* Điện thoại: tiêu đề + nút một hàng, thanh chọn chế độ xuống hàng dưới (cuộn ngang nếu thiếu chỗ). */
    @media (width < 768px) {
      .bar {
        flex-wrap: wrap;
        gap: var(--pt-space-2);
        padding: var(--pt-space-3);
      }

      h1 {
        font-size: 19px;
      }

      .seg {
        order: 3;
        flex: 1 0 100%;
        overflow-x: auto;
        scrollbar-width: none;
      }

      .seg a {
        flex: 1 0 auto;
        justify-content: center;
        padding: 0 var(--pt-space-3);
      }
    }
  `,
})
export class AdminTopBarComponent {
  private readonly admin = inject(AdminStore);
  private readonly conversations = inject(ConversationStore);
  private readonly router = inject(Router);

  readonly active = input<'inbox' | 'monitor'>('inbox');
  protected readonly dialogOpen = signal(false);

  protected readonly inboxCount = computed(() => formatCount(this.admin.counts()?.myInbox ?? this.conversations.conversations().length));
  protected readonly monitorCount = computed(() => formatCount(this.admin.counts()?.monitored ?? this.admin.monitorItems().length));

  protected onCreated(conversationId: string): void {
    this.dialogOpen.set(false);
    void this.router.navigate(['/inbox', conversationId]);
  }
}
