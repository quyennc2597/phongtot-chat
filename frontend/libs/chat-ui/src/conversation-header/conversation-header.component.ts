import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { AvatarComponent } from '../avatar/avatar.component';
import { PtIconComponent } from '../icon/pt-icon.component';
import type { ConversationHeaderView } from '../models/view-models';
import { RoleTagComponent } from '../role-tag/role-tag.component';

export type ConversationHeaderVariant = 'mobile' | 'web' | 'admin';

/**
 * HEADER HỘI THOẠI DÙNG CHUNG (web chat mobile/desktop, WebView, admin hộp thư + giám sát):
 * nút ← (tuỳ chọn), avatar, tên (+ nhãn vai trò ở admin), dòng trạng thái có chấm online.
 * Dữ liệu dựng bằng `toConversationHeaderView` (chat-core). Nút thao tác bên phải do trang chiếu vào (`<ng-content>`).
 */
@Component({
  selector: 'pt-conversation-header',
  imports: [AvatarComponent, PtIconComponent, RoleTagComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class]': 'variant()' },
  template: `
    @if (showBack()) {
      <button type="button" class="back" [attr.aria-label]="backLabel()" (click)="back.emit()">
        <pt-icon name="chevron-left" />
      </button>
    }
    <pt-avatar [initials]="view().initials" [url]="view().avatarUrl" [size]="avatarSize()" [role]="view().role" [admin]="admin()" />
    <div class="who">
      <h2 class="name-line">
        <span class="name" [id]="titleId()">{{ view().title }}</span>
        @if (view().roleLabel; as label) {
          <pt-role-tag class="tag" [role]="view().role" [label]="label" [admin]="admin()" />
        }
      </h2>
      @if (view().subtitle) {
        <p class="presence">
          @if (view().online) {
            <span class="dot" aria-hidden="true"></span>
          }
          {{ view().subtitle }}
        </p>
      }
    </div>
    <ng-content />
  `,
  styles: `
    :host {
      display: flex;
      flex: none;
      gap: var(--pt-space-2);
      align-items: center;
      padding: var(--pt-space-2) var(--pt-space-2) var(--pt-space-2) var(--pt-space-1);
      border-bottom: 1px solid var(--pt-border);
      background: var(--pt-surface);
    }

    .back {
      display: inline-flex;
      flex: none;
      align-items: center;
      justify-content: center;
      width: var(--pt-touch);
      height: var(--pt-touch);
      padding: 0;
      border: 0;
      border-radius: 50%;
      color: var(--pt-ink);
      background: none;
    }

    .who {
      flex: 1;
      min-width: 0;
    }

    .name-line {
      display: flex;
      gap: var(--pt-space-2);
      align-items: center;
      margin: 0;
      font-size: 16px;
      font-weight: var(--pt-fw-semibold);
    }

    .name {
      overflow: hidden;
      white-space: nowrap;
      text-overflow: ellipsis;
    }

    .presence {
      overflow: hidden;
      margin: 0;
      font-size: var(--pt-fs-caption);
      color: var(--pt-muted);
      white-space: nowrap;
      text-overflow: ellipsis;
    }

    .dot {
      display: inline-block;
      width: 8px;
      height: 8px;
      margin-right: 6px;
      border-radius: 50%;
      background: var(--pt-online);
    }

    /* ---- web desktop (WebChat.png) ---- */
    :host(.web) {
      gap: var(--pt-space-3);
      padding: var(--pt-space-4) var(--pt-space-5);
      border-bottom-color: var(--pt-divider);
    }

    :host(.web) .name-line {
      font-size: var(--pt-fs-name);
    }

    /* ---- admin (AdminChat.png) ---- */
    :host(.admin) {
      gap: var(--pt-space-3);
      padding: var(--pt-space-4);
      border-bottom-color: var(--pt-divider);
    }

    :host(.admin) .presence {
      font-size: var(--pt-fs-sub);
    }

    /* Admin: danh sách và hội thoại nằm cạnh nhau từ 1024px → ẩn nút ←. */
    @media (width >= 1024px) {
      :host(.admin) .back {
        display: none;
      }
    }

    @media (width < 1024px) {
      :host(.admin) .back {
        margin-left: -8px;
      }
    }

    @media (width < 768px) {
      :host(.admin) {
        gap: var(--pt-space-2);
        padding: var(--pt-space-2) var(--pt-space-3);
      }

      :host(.admin) .tag {
        display: none;
      }
    }
  `,
})
export class ConversationHeaderComponent {
  readonly view = input.required<ConversationHeaderView>();
  readonly variant = input<ConversationHeaderVariant>('mobile');
  /** id của tên — trang dùng cho `aria-labelledby` của vùng chat. */
  readonly titleId = input<string>('conv-title');
  readonly showBack = input<boolean>(false);
  readonly backLabel = input<string>('Quay lại');
  readonly back = output();

  protected readonly admin = computed(() => this.variant() === 'admin');
  protected readonly avatarSize = computed(() => (this.variant() === 'web' ? 44 : 40));
}
