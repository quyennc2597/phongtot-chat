import { type HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { ChatApiService } from '../api/chat-api.service';
import { APP_TYPE_HEADER, AuthTokenProvider } from '../auth/auth-token.provider';
import { CHAT_CONFIG } from '../config/chat-config';
import { inject } from '../di';
import {
  type ConversationUpdatedEvent,
  type ForceLogoutEvent,
  type MessageDto,
  type PresenceEvent,
  type RawPresenceEvent,
  type ReadEvent,
  type SendMessageRequest,
  type SendMessageResult,
  type SyncResult,
  type TypingEvent,
} from '../models';
import { signal } from '../reactivity';

export type ConnectionState = 'disconnected' | 'connecting' | 'connected' | 'reconnecting';

/** Sự kiện realtime đã chuẩn hoá (server → client) + sự kiện vòng đời kết nối. */
export type HubEvent =
  | { type: 'message'; message: MessageDto }
  | { type: 'messageUpdated'; message: MessageDto }
  | { type: 'read'; event: ReadEvent }
  | { type: 'typing'; event: TypingEvent }
  | { type: 'conversationUpdated'; conversationId: string }
  | { type: 'presence'; event: PresenceEvent }
  | { type: 'forceLogout'; reason: string }
  | { type: 'synced'; result: SyncResult }
  | { type: 'connected'; reconnected: boolean };

/** Lịch tự kết nối lại (PROMPT 11). */
export const RECONNECT_DELAYS_MS: readonly number[] = [0, 2000, 5000, 10000, 30000];
const TYPING_THROTTLE_MS = 3000;

function isTokenExpired(message: string | null | undefined): boolean {
  return typeof message === 'string' && message.includes('token_expired');
}
const MAX_SYNC_ROUNDS = 10;

/**
 * Bọc `@microsoft/signalr`: MỘT kết nối cho mỗi thiết bị/tab tới `/hubs/chat`.
 * - `accessTokenFactory` luôn hỏi AuthTokenProvider → token mới nhất (WebView: từ bridge).
 * - App gửi qua query `app` (WebSocket không gửi được header) + header `X-App-Type` cho negotiate.
 * - `onreconnected` → gọi `/sync?sinceMessageId=` để lấy tin bị lỡ, phát ra `synced`.
 * Sự kiện phát qua `on(listener)` (trả hàm huỷ đăng ký); ChatSession chuyển vào store (luồng một chiều).
 */
export class ChatHubService {
  private readonly config = inject(CHAT_CONFIG);
  private readonly auth = inject(AuthTokenProvider);
  private readonly api = inject(ChatApiService);

  private connection: HubConnection | null = null;
  private stoppedByUser = false;
  private refreshing = false;
  private retryTimer: ReturnType<typeof setTimeout> | null = null;
  private retryAttempt = 0;
  private lastMessageId = 0;
  private readonly typingSentAt = new Map<string, number>();
  private readonly listeners = new Set<(e: HubEvent) => void>();
  /** Hội thoại đang xem (null = không xem / app nền) — gửi lại sau mỗi lần kết nối (server giữ theo kết nối). */
  private viewing: string | null = null;
  readonly connectionState = signal<ConnectionState>('disconnected');

  /** Đăng ký nhận sự kiện realtime. Trả hàm huỷ đăng ký. */
  on(listener: (e: HubEvent) => void): () => void {
    this.listeners.add(listener);
    return () => {
      this.listeners.delete(listener);
    };
  }

  private emit(e: HubEvent): void {
    for (const l of [...this.listeners]) {
      try {
        l(e);
      } catch (err: unknown) {
        console.error('[chat] lỗi xử lý sự kiện hub', err);
      }
    }
  }

  /** Ghi nhận id tin lớn nhất đã biết (dùng cho /sync sau khi kết nối lại). */
  noteMessageId(id: number | null | undefined): void {
    if (typeof id === 'number' && id > this.lastMessageId) {
      this.lastMessageId = id;
    }
  }

  get lastKnownMessageId(): number {
    return this.lastMessageId;
  }

  isConnected(): boolean {
    return this.connection?.state === HubConnectionState.Connected;
  }

  async connect(): Promise<void> {
    this.stoppedByUser = false;
    const conn = this.connection ?? this.build();
    if (conn.state !== HubConnectionState.Disconnected) {
      return;
    }
    this.connectionState.set('connecting');
    try {
      await conn.start();
      this.retryAttempt = 0;
      this.connectionState.set('connected');
      this.sendViewing();
      this.emit({ type: 'connected', reconnected: false });
      if (this.lastMessageId > 0) {
        await this.syncMissed();
      }
    } catch (err: unknown) {
      console.warn('[chat] Không kết nối được hub, thử lại sau.', err);
      this.connectionState.set('disconnected');
      this.scheduleRetry();
    }
  }

  async disconnect(): Promise<void> {
    this.stoppedByUser = true;
    if (this.retryTimer) {
      clearTimeout(this.retryTimer);
      this.retryTimer = null;
    }
    await this.connection?.stop();
    this.connectionState.set('disconnected');
  }

  /** Gửi tin (Hub `SendMessage`) — ném lỗi nếu chưa kết nối hoặc server từ chối. */
  async sendMessage(req: SendMessageRequest): Promise<SendMessageResult> {
    const conn = this.requireConnected();
    try {
      return await conn.invoke<SendMessageResult>('SendMessage', req);
    } catch (err: unknown) {
      if (err instanceof Error && isTokenExpired(err.message)) {
        // Tin giữ trong hàng đợi (lỗi kết nối) và được gửi lại khi kết nối lại với token mới.
        void this.reconnectWithFreshToken();
        throw new Error('hub_not_connected');
      }
      throw err;
    }
  }

  /** Token hết hạn (forceLogout "token_expired" hoặc HubException "token_expired"): xin token mới, kết nối lại. */
  async reconnectWithFreshToken(): Promise<void> {
    if (this.refreshing) {
      return;
    }
    this.refreshing = true;
    try {
      await this.auth.getToken(true);
      const conn = this.connection;
      if (conn && conn.state !== HubConnectionState.Disconnected) {
        this.stoppedByUser = true;
        await conn.stop();
      }
      await this.connect();
    } catch (err: unknown) {
      console.warn('[chat] không lấy được token mới', err);
      this.auth.markExpired();
    } finally {
      this.refreshing = false;
    }
  }

  async markRead(conversationId: string, lastMessageId: number): Promise<void> {
    if (!this.isConnected() || !this.connection) {
      await this.api.markRead(conversationId, lastMessageId);
      return;
    }
    await this.connection.invoke('MarkRead', conversationId, lastMessageId);
  }

  /** Báo đang nhập — tự giới hạn 1 lần / 3 giây / hội thoại. */
  typing(conversationId: string): void {
    const now = Date.now();
    const last = this.typingSentAt.get(conversationId) ?? 0;
    if (now - last < TYPING_THROTTLE_MS || !this.isConnected() || !this.connection) {
      return;
    }
    this.typingSentAt.set(conversationId, now);
    this.connection.send('Typing', conversationId).catch((err: unknown) => console.warn('[chat] typing', err));
  }

  /**
   * Báo server hội thoại đang mở trên màn hình (null = không xem hội thoại nào / app chạy nền).
   * Server không push tin của hội thoại người dùng đang xem; còn lại (kể cả khi còn kết nối) đều push.
   */
  setViewing(conversationId: string | null): void {
    if (this.viewing === conversationId) {
      return;
    }
    this.viewing = conversationId;
    this.sendViewing();
  }

  private sendViewing(): void {
    if (!this.isConnected() || !this.connection) {
      return; // gửi khi kết nối (lại)
    }
    this.connection.send('SetViewing', this.viewing).catch((err: unknown) => console.warn('[chat] SetViewing', err));
  }

  /** Admin giám sát: tham gia group hội thoại (chỉ đọc). */
  async joinConversation(conversationId: string): Promise<void> {
    await this.requireConnected().invoke('JoinConversation', conversationId);
  }

  /** Gọi lại /sync thủ công (vd app quay lại foreground). */
  async resync(): Promise<void> {
    if (this.lastMessageId > 0) {
      await this.syncMissed();
    }
  }

  private requireConnected(): HubConnection {
    if (!this.connection || this.connection.state !== HubConnectionState.Connected) {
      throw new Error('hub_not_connected');
    }
    return this.connection;
  }

  private build(): HubConnection {
    const appKey = this.config.appKey;
    const url = `${this.config.apiBaseUrl}${this.config.hubPath}?app=${encodeURIComponent(appKey)}`;
    const conn = new HubConnectionBuilder()
      .withUrl(url, {
        accessTokenFactory: () => this.auth.getToken(),
        headers: { [APP_TYPE_HEADER]: appKey },
      })
      .withAutomaticReconnect([...RECONNECT_DELAYS_MS])
      .configureLogging(LogLevel.Warning)
      .build();

    conn.on('message', (m: MessageDto) => {
      this.noteMessageId(m.id);
      this.emit({ type: 'message', message: m });
    });
    conn.on('messageUpdated', (m: MessageDto) => this.emit({ type: 'messageUpdated', message: m }));
    conn.on('read', (e: ReadEvent) => this.emit({ type: 'read', event: e }));
    conn.on('typing', (e: TypingEvent) => this.emit({ type: 'typing', event: e }));
    conn.on('conversationUpdated', (e: ConversationUpdatedEvent) => {
      if (e && typeof e.conversationId === 'string') {
        this.emit({ type: 'conversationUpdated', conversationId: e.conversationId });
      }
    });
    conn.on('presence', (e: RawPresenceEvent) =>
      this.emit({ type: 'presence', event: { participantId: e.participantId, isOnline: e.isOnline ?? e.online ?? false } }),
    );
    conn.on('forceLogout', (e: ForceLogoutEvent | null) => {
      const reason = e?.reason ?? 'unknown';
      this.emit({ type: 'forceLogout', reason });
      if (isTokenExpired(reason)) {
        // Quyết định #25: token hết hạn → xin token mới rồi kết nối lại (không coi là đăng xuất).
        void this.reconnectWithFreshToken();
      } else {
        this.auth.markExpired();
        void this.disconnect();
      }
    });

    conn.onreconnecting(() => this.connectionState.set('reconnecting'));
    conn.onreconnected(() => {
      this.connectionState.set('connected');
      this.sendViewing();
      this.emit({ type: 'connected', reconnected: true });
      void this.syncMissed();
    });
    conn.onclose((err?: Error) => {
      this.connectionState.set('disconnected');
      if (err && isTokenExpired(err.message) && !this.stoppedByUser) {
        void this.reconnectWithFreshToken();
        return;
      }
      // withAutomaticReconnect đã hết lượt (hoặc server đóng) → tự thử lại với backoff, trừ khi người dùng chủ động ngắt.
      if (!this.stoppedByUser) {
        this.scheduleRetry();
      }
    });

    this.connection = conn;
    return conn;
  }

  private scheduleRetry(): void {
    if (this.retryTimer || this.stoppedByUser) {
      return;
    }
    const delays = RECONNECT_DELAYS_MS;
    const delay = delays[Math.min(this.retryAttempt, delays.length - 1)] ?? 30000;
    this.retryAttempt++;
    this.retryTimer = setTimeout(
      () => {
        this.retryTimer = null;
        void this.connect();
      },
      Math.max(delay, 2000),
    );
  }

  /** Lấy tin bị lỡ khi mất kết nối (tối đa 500 tin / lượt, lặp khi hasMore). */
  private async syncMissed(): Promise<void> {
    try {
      for (let round = 0; round < MAX_SYNC_ROUNDS; round++) {
        const result = await this.api.sync(this.lastMessageId);
        for (const m of result.messages) {
          this.noteMessageId(m.id);
        }
        this.noteMessageId(result.lastMessageId);
        this.emit({ type: 'synced', result });
        if (!result.hasMore || result.messages.length === 0) {
          break;
        }
      }
    } catch (err: unknown) {
      console.warn('[chat] /sync lỗi', err);
    }
  }
}
