import { ChatApiService } from '../api/chat-api.service';
import { inject } from '../di';
import {
  type ChatMessage,
  type MemberReadStateDto,
  type MessageDto,
  type MessageReplyDto,
  MessageStatus,
  MessageType,
  type ReadEvent,
  type SendMessageRequest,
  type SendMessageResult,
  type TypingEvent,
  parsePayload,
} from '../models';
import { OfflineQueue } from '../offline/offline-queue';
import { signal } from '../reactivity';
import { ChatHubService } from '../realtime/chat-hub.service';
import { UploadService } from '../upload/upload.service';
import { newClientMsgId } from '../util/ids';

export interface ConversationMessages {
  items: ChatMessage[];
  /** Cursor keyset cho trang cũ hơn (null = hết). */
  nextBefore: number | null;
  loading: boolean;
  loaded: boolean;
}

export interface TypingState {
  name: string;
  until: number;
}

const PAGE_SIZE = 30;
const TYPING_TTL_MS = 5000;
const EMPTY: readonly ChatMessage[] = [];

/** Thứ tự: tin đã có id tăng dần; tin chưa xác nhận (id = 0) ở cuối theo thời gian tạo. */
export function compareMessages(a: ChatMessage, b: ChatMessage): number {
  if (a.id > 0 && b.id > 0) {
    return a.id - b.id;
  }
  if (a.id === 0 && b.id === 0) {
    return a.createdAt.localeCompare(b.createdAt);
  }
  return a.id === 0 ? 1 : -1;
}

export function fromDto(dto: MessageDto): ChatMessage {
  return {
    clientMsgId: dto.clientMsgId,
    id: dto.id,
    conversationId: dto.conversationId,
    senderParticipantId: dto.senderParticipantId ?? null,
    senderDisplayName: dto.senderDisplayName ?? null,
    senderStaffName: dto.senderStaffName ?? null,
    senderAppType: dto.senderAppTypeId ?? null,
    type: dto.typeId,
    content: dto.content ?? null,
    payload: dto.payload ?? null,
    status: dto.statusId,
    flagReason: dto.flagReason ?? null,
    createdAt: dto.createdAt,
    local: 'sent',
    localOrigin: false,
    uploadProgress: null,
    localPreviewUrl: null,
    error: null,
    replyTo: dto.replyTo ?? null,
  };
}

function isConnectivityError(err: unknown): boolean {
  if (err instanceof Error && err.message === 'hub_not_connected') {
    return true;
  }
  return typeof navigator !== 'undefined' && navigator.onLine === false;
}

/**
 * Store tin nhắn (signals): messagesByConv, optimistic send, ghép theo clientMsgId, hàng đợi offline.
 * Mọi thay đổi đi qua các method `apply*` (từ Hub/API) hoặc `send*` (từ người dùng) — luồng một chiều.
 */
export class MessageStore {
  private readonly api = inject(ChatApiService);
  private readonly hub = inject(ChatHubService);
  private readonly queue = inject(OfflineQueue);
  private readonly upload = inject(UploadService);

  private readonly state = signal<Readonly<Record<string, ConversationMessages>>>({});
  /** Tệp gốc của tin đang chờ upload (để "Thử lại" upload lại) — chỉ trong bộ nhớ. */
  private readonly pendingFiles = new Map<string, File>();
  private flushing = false;

  readonly messagesByConv = this.state.asReadonly();
  readonly typing = signal<Readonly<Record<string, TypingState>>>({});
  /** conversationId → participantId → lastReadMessageId. */
  readonly readStates = signal<Readonly<Record<string, Readonly<Record<number, number>>>>>({});
  /** Participant của người đang dùng (lấy từ chi tiết hội thoại) — null khi chưa biết. */
  readonly viewerId = signal<number | null>(null);
  /** key tệp → URL đã ký (hạn 15 phút). */
  readonly signedUrls = signal<Readonly<Record<string, string>>>({});

  messagesOf(conversationId: string): readonly ChatMessage[] {
    return this.state()[conversationId]?.items ?? EMPTY;
  }

  pageOf(conversationId: string): ConversationMessages | undefined {
    return this.state()[conversationId];
  }

  typingIn(conversationId: string, now: number = Date.now()): string | null {
    const t = this.typing()[conversationId];
    return t && t.until > now ? t.name : null;
  }

  // ------------------------------------------------------------------ tải

  async load(conversationId: string): Promise<void> {
    const cur = this.state()[conversationId];
    if (cur?.loading || cur?.loaded) {
      return;
    }
    this.patchConv(conversationId, { loading: true });
    try {
      const page = await this.api.getMessages(conversationId, null, PAGE_SIZE);
      this.mergeDtos(conversationId, page.items);
      this.patchConv(conversationId, { loading: false, loaded: true, nextBefore: page.nextBefore ?? null });
    } catch (err: unknown) {
      this.patchConv(conversationId, { loading: false });
      throw err;
    }
  }

  async loadOlder(conversationId: string): Promise<void> {
    const cur = this.state()[conversationId];
    if (!cur || cur.loading || cur.nextBefore === null) {
      return;
    }
    this.patchConv(conversationId, { loading: true });
    try {
      const page = await this.api.getMessages(conversationId, cur.nextBefore, PAGE_SIZE);
      this.mergeDtos(conversationId, page.items);
      this.patchConv(conversationId, { loading: false, nextBefore: page.nextBefore ?? null });
    } catch (err: unknown) {
      this.patchConv(conversationId, { loading: false });
      throw err;
    }
  }

  setReadStates(conversationId: string, states: readonly MemberReadStateDto[]): void {
    const map: Record<number, number> = {};
    for (const s of states) {
      map[s.participantId] = s.lastReadMessageId;
    }
    this.readStates.update((all) => ({ ...all, [conversationId]: map }));
  }

  /** Ký URL cho các key chưa có (ảnh, thumbnail). Lỗi → bỏ qua, ô ảnh hiện placeholder. */
  async ensureSignedUrls(keys: readonly string[]): Promise<void> {
    const have = this.signedUrls();
    const missing = [...new Set(keys)].filter((k) => k && !have[k]).slice(0, 100);
    if (missing.length === 0) {
      return;
    }
    try {
      const urls = await this.api.signFileUrls(missing);
      this.signedUrls.update((all) => ({ ...all, ...urls }));
    } catch (err: unknown) {
      console.warn('[chat] ký URL tệp lỗi', err);
    }
  }

  // ------------------------------------------------------------------ gửi

  /** `replyTo`: tin đang được trả lời (trích dẫn hiện ngay trên bong bóng, server lưu ReplyToMessageId). */
  sendText(conversationId: string, text: string, replyTo: MessageReplyDto | null = null): Promise<void> {
    const content = text.trim();
    if (!content) {
      return Promise.resolve();
    }
    const msg = this.createLocal(conversationId, MessageType.Text, content, null, null, replyTo);
    return this.dispatch(this.toRequest(msg));
  }

  /** Tin có payload sẵn (thẻ phòng, ảnh native đã upload, vị trí...). */
  sendPayload(conversationId: string, type: MessageType, payload: object, content: string | null = null): Promise<void> {
    const msg = this.createLocal(conversationId, type, content, JSON.stringify(payload));
    return this.dispatch(this.toRequest(msg));
  }

  /** Mỗi ảnh là một tin (server chuẩn hoá 1 attachment/tin); UI gộp các ảnh liền nhau thành lưới. */
  async sendImages(conversationId: string, files: readonly File[], replyTo: MessageReplyDto | null = null): Promise<void> {
    // Trả lời bằng ảnh: chỉ ảnh đầu mang trích dẫn (các ảnh liền nhau được gộp thành một lưới).
    const locals = files.map((file, i) => {
      const msg = this.createLocal(conversationId, MessageType.Image, null, null, file, i === 0 ? replyTo : null);
      this.pendingFiles.set(msg.clientMsgId, file);
      return msg;
    });
    for (const msg of locals) {
      await this.uploadAndSend(msg.clientMsgId);
    }
  }

  async sendVideo(conversationId: string, file: File): Promise<void> {
    const msg = this.createLocal(conversationId, MessageType.Video, null, null, file);
    this.pendingFiles.set(msg.clientMsgId, file);
    await this.uploadAndSend(msg.clientMsgId);
  }

  async sendFile(conversationId: string, file: File): Promise<void> {
    const msg = this.createLocal(conversationId, MessageType.File, null, null, null);
    this.pendingFiles.set(msg.clientMsgId, file);
    await this.uploadAndSend(msg.clientMsgId);
  }

  /** "Gửi lỗi – Thử lại". */
  async retry(clientMsgId: string): Promise<void> {
    const msg = this.find(clientMsgId);
    if (!msg || msg.local !== 'failed') {
      return;
    }
    this.patchMessage(clientMsgId, { local: 'sending', error: null });
    if (msg.payload === null && this.pendingFiles.has(clientMsgId)) {
      await this.uploadAndSend(clientMsgId);
      return;
    }
    await this.dispatch(this.toRequest(msg));
  }

  /** Gửi lại các tin trong hàng đợi offline theo thứ tự (gọi khi hub kết nối lại). */
  async flushOutbox(): Promise<void> {
    if (this.flushing) {
      return;
    }
    this.flushing = true;
    try {
      const items = await this.queue.all();
      for (const item of items) {
        if (item.failed) {
          continue;
        }
        if (!this.find(item.clientMsgId)) {
          // Tin còn trong IndexedDB từ phiên trước → hiện lại dạng "Đang gửi…".
          this.insertLocal({
            ...this.blankLocal(item.conversationId, item.typeId, item.content, item.payload),
            clientMsgId: item.clientMsgId,
            createdAt: item.createdAt,
          });
        }
        const ok = await this.trySend(item, false);
        if (!ok) {
          break;
        }
      }
    } finally {
      this.flushing = false;
    }
  }

  // ------------------------------------------------------------------ sự kiện server

  /** Tin mới (Hub `message`, /sync, hoặc trang tải về). Ghép với tin optimistic theo clientMsgId. */
  applyServerMessage(dto: MessageDto): void {
    this.mergeDtos(dto.conversationId, [dto]);
    this.hub.noteMessageId(dto.id);
    this.typing.update((all) => {
      if (!all[dto.conversationId]) {
        return all;
      }
      return Object.fromEntries(Object.entries(all).filter(([id]) => id !== dto.conversationId));
    });
  }

  /** Tin bị ẩn/xoá (Hub `messageUpdated`). */
  applyUpdated(dto: MessageDto): void {
    this.mergeDtos(dto.conversationId, [dto]);
  }

  applyRead(evt: ReadEvent): void {
    this.readStates.update((all) => {
      const conv = all[evt.conversationId] ?? {};
      const prev = conv[evt.participantId] ?? 0;
      if (evt.lastMessageId <= prev) {
        return all;
      }
      return { ...all, [evt.conversationId]: { ...conv, [evt.participantId]: evt.lastMessageId } };
    });
  }

  applyTyping(evt: TypingEvent, now: number = Date.now()): void {
    this.typing.update((all) => ({ ...all, [evt.conversationId]: { name: evt.displayName, until: now + TYPING_TTL_MS } }));
  }

  // ------------------------------------------------------------------ nội bộ

  private async uploadAndSend(clientMsgId: string): Promise<void> {
    const msg = this.find(clientMsgId);
    const file = this.pendingFiles.get(clientMsgId);
    if (!msg || !file) {
      return;
    }
    const onProgress = (p: number): void => this.patchMessage(clientMsgId, { uploadProgress: p });
    try {
      this.patchMessage(clientMsgId, { uploadProgress: 0, local: 'sending', error: null });
      const uploaded =
        msg.type === MessageType.Image
          ? await this.upload.uploadImage(msg.conversationId, file, onProgress)
          : msg.type === MessageType.Video
            ? await this.upload.uploadVideo(msg.conversationId, file, onProgress)
            : await this.upload.uploadFile(msg.conversationId, file, onProgress);
      const payload = JSON.stringify({ attachmentId: uploaded.attachmentId, key: uploaded.key, thumbKey: uploaded.thumbKey });
      this.pendingFiles.delete(clientMsgId);
      this.patchMessage(clientMsgId, { payload, uploadProgress: null });
      const updated = this.find(clientMsgId);
      if (updated) {
        await this.dispatch(this.toRequest(updated));
      }
    } catch (err: unknown) {
      console.warn('[chat] upload lỗi', err);
      this.patchMessage(clientMsgId, { local: 'failed', uploadProgress: null, error: 'upload_failed' });
    }
  }

  private async dispatch(req: SendMessageRequest): Promise<void> {
    const msg = this.find(req.clientMsgId);
    await this.queue.enqueue(req, msg?.createdAt ?? new Date().toISOString());
    if (!this.hub.isConnected()) {
      return; // giữ "Đang gửi…", flushOutbox sẽ gửi khi có mạng
    }
    await this.trySend(req, true);
  }

  /** @returns false nếu lỗi kết nối (dừng flush). */
  private async trySend(req: SendMessageRequest, markFailedOnServerError: boolean): Promise<boolean> {
    let result: SendMessageResult;
    try {
      result = await this.hub.sendMessage(req);
    } catch (err: unknown) {
      if (isConnectivityError(err) || !this.hub.isConnected()) {
        return false;
      }
      console.warn('[chat] gửi tin bị từ chối', err);
      await this.queue.markAttempt(req.clientMsgId, true);
      if (markFailedOnServerError || this.find(req.clientMsgId)) {
        this.patchMessage(req.clientMsgId, { local: 'failed', error: 'send_failed' });
      }
      return true;
    }
    await this.queue.remove(req.clientMsgId);
    this.reconcile(req.conversationId, result);
    return true;
  }

  private reconcile(conversationId: string, result: SendMessageResult): void {
    this.hub.noteMessageId(result.messageId);
    const conv = this.state()[conversationId];
    if (!conv) {
      return;
    }
    // Hub `message` có thể đến trước kết quả invoke → đã có tin id thật thì chỉ cập nhật trạng thái.
    this.patchMessage(result.clientMsgId, { id: result.messageId, createdAt: result.createdAt, local: 'sent', error: null });
    this.sortConv(conversationId);
  }

  private toRequest(msg: ChatMessage): SendMessageRequest {
    return {
      conversationId: msg.conversationId,
      clientMsgId: msg.clientMsgId,
      typeId: msg.type,
      content: msg.content,
      payload: msg.payload,
      replyToMessageId: msg.replyTo?.id ?? null,
    };
  }

  private blankLocal(conversationId: string, type: MessageType, content: string | null, payload: string | null): ChatMessage {
    return {
      clientMsgId: newClientMsgId(),
      id: 0,
      conversationId,
      senderParticipantId: null,
      senderDisplayName: null,
      senderStaffName: null,
      senderAppType: null,
      type,
      content,
      payload,
      status: MessageStatus.Sent,
      flagReason: null,
      createdAt: new Date().toISOString(),
      local: 'sending',
      localOrigin: true,
      uploadProgress: null,
      localPreviewUrl: null,
      error: null,
      replyTo: null,
    };
  }

  private createLocal(
    conversationId: string,
    type: MessageType,
    content: string | null,
    payload: string | null,
    preview?: File | null,
    replyTo: MessageReplyDto | null = null,
  ): ChatMessage {
    const msg: ChatMessage = {
      ...this.blankLocal(conversationId, type, content, payload),
      localPreviewUrl: preview ? this.previewUrl(preview) : null,
      replyTo,
    };
    this.insertLocal(msg);
    return msg;
  }

  private previewUrl(file: File): string | null {
    try {
      return typeof URL.createObjectURL === 'function' ? URL.createObjectURL(file) : null;
    } catch {
      return null;
    }
  }

  private insertLocal(msg: ChatMessage): void {
    this.state.update((all) => {
      const conv = all[msg.conversationId] ?? { items: [], nextBefore: null, loading: false, loaded: false };
      return { ...all, [msg.conversationId]: { ...conv, items: [...conv.items, msg].sort(compareMessages) } };
    });
  }

  private mergeDtos(conversationId: string, dtos: readonly MessageDto[]): void {
    if (dtos.length === 0) {
      this.patchConv(conversationId, {});
      return;
    }
    this.state.update((all) => {
      const conv = all[conversationId] ?? { items: [], nextBefore: null, loading: false, loaded: false };
      const byClient = new Map(conv.items.map((m) => [m.clientMsgId, m] as const));
      for (const dto of dtos) {
        const prev = byClient.get(dto.clientMsgId);
        const next = fromDto(dto);
        byClient.set(
          dto.clientMsgId,
          prev ? { ...next, localOrigin: prev.localOrigin, localPreviewUrl: prev.localPreviewUrl, uploadProgress: null } : next,
        );
      }
      return { ...all, [conversationId]: { ...conv, items: [...byClient.values()].sort(compareMessages) } };
    });
    const keys: string[] = [];
    for (const dto of dtos) {
      const parsed = parsePayload(dto.typeId, dto.payload);
      if (parsed.kind === 'attachment') {
        keys.push(parsed.data.thumbKey ?? parsed.data.key);
        if (dto.typeId === MessageType.Image) {
          keys.push(parsed.data.key);
        }
      }
    }
    if (keys.length > 0) {
      void this.ensureSignedUrls(keys);
    }
  }

  private find(clientMsgId: string): ChatMessage | undefined {
    for (const conv of Object.values(this.state())) {
      const m = conv.items.find((x) => x.clientMsgId === clientMsgId);
      if (m) {
        return m;
      }
    }
    return undefined;
  }

  private patchMessage(clientMsgId: string, patch: Partial<ChatMessage>): void {
    this.state.update((all) => {
      for (const [convId, conv] of Object.entries(all)) {
        const idx = conv.items.findIndex((m) => m.clientMsgId === clientMsgId);
        if (idx >= 0) {
          const items = conv.items.slice();
          const cur = items[idx];
          if (cur) {
            items[idx] = { ...cur, ...patch };
          }
          return { ...all, [convId]: { ...conv, items } };
        }
      }
      return all;
    });
  }

  private sortConv(conversationId: string): void {
    this.state.update((all) => {
      const conv = all[conversationId];
      return conv ? { ...all, [conversationId]: { ...conv, items: conv.items.slice().sort(compareMessages) } } : all;
    });
  }

  private patchConv(conversationId: string, patch: Partial<ConversationMessages>): void {
    this.state.update((all) => {
      const conv = all[conversationId] ?? { items: [], nextBefore: null, loading: false, loaded: false };
      return { ...all, [conversationId]: { ...conv, ...patch } };
    });
  }
}
