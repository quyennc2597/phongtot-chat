import { ChangeDetectionStrategy, Component, computed, effect, inject, untracked } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import {
  AppType,
  BridgeFacade,
  ChatHubService,
  ContextType,
  ConversationStore,
  logoutWebSession,
  webAccountView,
} from '@phongtot/chat-core';
import { AccountMenuComponent, PtIconComponent, type PtIconName } from '@phongtot/chat-ui/shell';
import { LAUNCH_OPTIONS_TOKEN } from './core/launch-token';
import { LayoutService } from './core/layout.service';

interface TabItem {
  label: string;
  icon: PtIconName;
  href: string | null;
}

const PHONGTOT_WEB = 'https://phongtot.com';

/**
 * Khung chat-web:
 * - Web ≥1024 (WebChat.png): header 64px (logo, menu thành phố, "Phòng đã lưu", "Tin nhắn" + badge, avatar).
 * - Mobile 390 (Main.png): tab bar dưới 5 mục; ẨN khi `?embed=1` / trong WebView (app native có tab bar riêng).
 * Xử lý `chat:open` từ native: mở hội thoại theo id, hoặc mở/tạo hội thoại theo phòng.
 */
@Component({
  selector: 'pt-root',
  imports: [RouterOutlet, PtIconComponent, AccountMenuComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (showWebHeader()) {
      <header class="web-header">
        <a class="logo" [href]="home" aria-label="Phòng tốt - Trang chủ">Phòng tốt</a>
        <nav class="menu" aria-label="Khu vực">
          <a [href]="home + '/ho-chi-minh'">Hồ Chí Minh</a>
          <a [href]="home + '/ha-noi'">Hà Nội</a>
          <a [href]="home + '/can-ho-mini'">Căn hộ mini</a>
          <a [href]="home + '/cam-nang'">Cẩm nang</a>
        </nav>
        <div class="right">
          <a [href]="home + '/phong-da-luu'">Phòng đã lưu</a>
          <a class="active" href="#/" aria-current="page">
            <pt-icon name="message" [size]="16" />
            Tin nhắn
            @if (unread() > 0) {
              <span class="badge" [attr.aria-label]="unread() + ' tin chưa đọc'">{{ unread() }}</span>
            }
          </a>
          @if (account; as a) {
            <pt-account-menu [name]="a.name" [initials]="a.initials" [subtitle]="a.subtitle" (logout)="logout()" />
          } @else {
            <a class="me" [href]="home + '/tai-khoan'" aria-label="Tài khoản"><pt-icon name="user" [size]="18" /></a>
          }
        </div>
      </header>
    }
    @if (connection() === 'reconnecting' || connection() === 'disconnected') {
      <p class="conn" role="status">
        {{ connection() === 'reconnecting' ? 'Đang kết nối lại…' : 'Mất kết nối – tin sẽ được gửi khi có mạng' }}
      </p>
    }
    <main class="main" [class.with-tabs]="showTabBar()">
      <router-outlet />
    </main>
    @if (showTabBar()) {
      <nav class="tabbar" aria-label="Điều hướng chính">
        @for (t of tabs; track t.label) {
          @if (t.href) {
            <a class="tab" [href]="t.href">
              <pt-icon [name]="t.icon" [size]="22" />
              <span>{{ t.label }}</span>
            </a>
          } @else {
            <a class="tab active" href="#/" aria-current="page">
              <pt-icon [name]="t.icon" [size]="22" />
              <span>{{ t.label }}</span>
            </a>
          }
        }
      </nav>
    }
  `,
  styleUrl: './app.component.scss',
})
export class AppComponent {
  private readonly launch = inject(LAUNCH_OPTIONS_TOKEN);
  private readonly layout = inject(LayoutService);
  private readonly bridge = inject(BridgeFacade);
  private readonly conversations = inject(ConversationStore);
  private readonly router = inject(Router);
  private readonly hub = inject(ChatHubService);

  protected readonly home = PHONGTOT_WEB;
  /** Đăng nhập bằng màn đăng nhập web → menu tài khoản (tên + Đăng xuất); trang host / WebView → không có. */
  protected readonly account = webAccountView();
  protected readonly unread = this.conversations.totalUnread;
  protected readonly connection = this.hub.connectionState;
  protected readonly showWebHeader = computed(() => this.layout.desktop() && !this.launch.embedded);
  protected readonly showTabBar = computed(() => !this.layout.desktop() && !this.launch.embedded);

  protected readonly tabs: readonly TabItem[] = [
    { label: 'Trang chủ', icon: 'home', href: PHONGTOT_WEB },
    { label: 'Tìm phòng', icon: 'search', href: `${PHONGTOT_WEB}/tim-phong` },
    { label: 'Tin nhắn', icon: 'message', href: null },
    { label: 'Đã lưu', icon: 'heart', href: `${PHONGTOT_WEB}/phong-da-luu` },
    { label: 'Tài khoản', icon: 'user', href: `${PHONGTOT_WEB}/tai-khoan` },
  ];

  constructor() {
    if (this.launch.roomId) {
      void this.handleChatOpen(undefined, this.launch.roomId);
    }
    effect(() => {
      const req = this.bridge.chatOpenRequest();
      if (!req) {
        return;
      }
      untracked(() => {
        this.bridge.consumeChatOpen();
        void this.handleChatOpen(req.conversationId, req.roomId, req.targetUserId);
      });
    });
  }

  protected logout(): void {
    logoutWebSession();
  }

  private async handleChatOpen(conversationId?: string, roomId?: string, targetUserId?: string): Promise<void> {
    if (conversationId) {
      await this.router.navigate(['/c', conversationId]);
      return;
    }
    if (!roomId && !targetUserId) {
      return;
    }
    // Khách nhắn môi giới; môi giới nhắn chủ nhà; chủ nhà nhắn môi giới.
    const targetAppType = this.launch.appKey === 'broker' ? AppType.Host : AppType.Broker;
    try {
      const conv = await this.conversations.open({
        targetUserId: targetUserId ?? null,
        targetAppType: targetUserId ? targetAppType : null,
        contextType: roomId ? ContextType.Room : ContextType.None,
        contextId: roomId ?? null,
      });
      await this.router.navigate(['/c', conv.id]);
    } catch (err: unknown) {
      console.warn('[chat] chat:open lỗi', err);
    }
  }
}
