import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { AvatarComponent } from '../avatar/avatar.component';
import { PtIconComponent } from '../icon/pt-icon.component';
import { type ConversationItemView } from '../models/view-models';
import { RoleTagComponent } from '../role-tag/role-tag.component';

export type ConversationItemVariant = 'mobile' | 'web' | 'admin';

/**
 * Một dòng hội thoại (Main.png / WebChat.png / AdminChat.png).
 * Dòng 1: tên + nhãn vai trò + giờ; dòng 2: (icon nhà) ngữ cảnh; dòng 3: tin cuối (đậm nếu chưa đọc) + badge.
 */
@Component({
  selector: 'pt-conversation-item',
  imports: [AvatarComponent, RoleTagComponent, PtIconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let c = item();
    <button
      type="button"
      class="row"
      [class.selected]="selected()"
      [class.unread]="c.unread > 0"
      [class]="variant()"
      [attr.aria-current]="selected() ? 'true' : null"
      [attr.aria-label]="ariaLabel()"
      (click)="selectItem.emit(c.id)"
    >
      <pt-avatar
        [initials]="c.initials"
        [url]="c.avatarUrl"
        [size]="avatarSize()"
        [online]="c.online && variant() !== 'admin'"
        [role]="c.role"
        [admin]="variant() === 'admin'"
      />
      <span class="body">
        <span class="line1">
          <span class="name">{{ c.name }}</span>
          @if (c.roleLabel) {
            <pt-role-tag [role]="c.role" [label]="c.roleLabel" [admin]="variant() === 'admin'" />
          }
          @if (c.flagged) {
            <span class="flag" title="Bị gắn cờ"><pt-icon name="flag" [size]="12" /></span>
          }
          <span class="time">{{ c.time }}</span>
        </span>
        @if (c.context) {
          <span class="line2">
            @if (variant() === 'mobile') {
              <pt-icon name="home" [size]="13" />
            }
            <span class="ellipsis">{{ c.context }}</span>
          </span>
        }
        <span class="line3">
          <span class="preview ellipsis">{{ c.preview }}</span>
          @if (c.unread > 0) {
            <span class="badge">{{ c.unread > 99 ? '99+' : c.unread }}</span>
          }
        </span>
      </span>
    </button>
  `,
  styles: `
    :host {
      display: block;
    }

    .row {
      display: flex;
      gap: var(--pt-space-3);
      align-items: center;
      width: 100%;
      min-height: var(--pt-touch);
      padding: var(--pt-space-3) var(--pt-space-4);
      text-align: left;
      background: var(--pt-surface);
      border: 0;
      border-bottom: 1px solid var(--pt-divider);
      color: var(--pt-ink);
    }

    .row:hover {
      background: var(--pt-teal-25-alt);
    }

    .row.selected {
      background: var(--pt-teal-25);
    }

    .row.web,
    .row.admin {
      gap: var(--pt-space-3);
      border-bottom: 0;
    }

    .row.admin {
      border-bottom: 1px solid var(--pt-divider);
    }

    .body {
      display: flex;
      flex: 1;
      flex-direction: column;
      gap: 2px;
      min-width: 0;
    }

    .line1,
    .line2,
    .line3 {
      display: flex;
      gap: 6px;
      align-items: center;
      min-width: 0;
    }

    .name {
      overflow: hidden;
      font-size: var(--pt-fs-name);
      font-weight: var(--pt-fw-semibold);
      white-space: nowrap;
      text-overflow: ellipsis;
    }

    .web .name,
    .admin .name {
      font-size: var(--pt-fs-name-sm);
    }

    .time {
      margin-left: auto;
      padding-left: var(--pt-space-2);
      font-size: var(--pt-fs-caption);
      color: var(--pt-muted);
      white-space: nowrap;
    }

    .flag {
      display: inline-flex;
      color: var(--pt-danger-fg);
    }

    .line2 {
      font-size: var(--pt-fs-caption);
      color: var(--pt-muted);
    }

    .line3 {
      font-size: var(--pt-fs-body);
      color: var(--pt-muted);
    }

    .web .line3,
    .admin .line3 {
      font-size: var(--pt-fs-sub);
    }

    .unread .preview {
      font-weight: var(--pt-fw-semibold);
      color: var(--pt-ink);
    }

    .ellipsis {
      overflow: hidden;
      white-space: nowrap;
      text-overflow: ellipsis;
    }

    .preview {
      flex: 1;
    }

    .badge {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      min-width: var(--pt-badge);
      height: var(--pt-badge);
      padding: 0 6px;
      margin-left: auto;
      border-radius: var(--pt-radius-pill);
      font-size: var(--pt-fs-time);
      font-weight: var(--pt-fw-bold);
      color: var(--pt-on-accent);
      background: var(--pt-teal);
    }
  `,
})
export class ConversationItemComponent {
  readonly item = input.required<ConversationItemView>();
  readonly selected = input<boolean>(false);
  readonly variant = input<ConversationItemVariant>('mobile');
  readonly selectItem = output<string>();

  protected readonly avatarSize = computed(() => (this.variant() === 'mobile' ? 52 : this.variant() === 'web' ? 44 : 40));
  protected readonly ariaLabel = computed(() => {
    const c = this.item();
    const unread = c.unread > 0 ? `, ${c.unread} tin chưa đọc` : '';
    return `${c.name}${c.roleLabel ? ` (${c.roleLabel})` : ''}, ${c.time}: ${c.preview}${unread}`;
  });
}
