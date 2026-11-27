import { Injector } from '@angular/core';
import { type Observable, of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ChatApiService } from '../api/chat-api.service';
import {
  AppType,
  ContextType,
  type ConversationListItemDto,
  ConversationStatus,
  ConversationType,
  type MessageDto,
  type MessagePage,
  MessageStatus,
  MessageType,
  type SendMessageRequest,
  type SendMessageResult,
} from '../models';
import { OfflineQueue, type OutboxItem } from '../offline/offline-queue';
import { ChatHubService } from '../realtime/chat-hub.service';
import { UploadService } from '../upload/upload.service';
import { ConversationStore, compareConversations, normalizeSearch, previewOf } from './conversation.store';
import { MessageStore, compareMessages, fromDto } from './message.store';

const CONV_ID = '00000000-0000-0000-0000-000000000001';

function conv(id: string, at: string, patch: Partial<ConversationListItemDto> = {}): ConversationListItemDto {
  return {
    id,
    type: ConversationType.Direct,
    status: ConversationStatus.Open,
    contextType: ContextType.Room,
    contextTitle: 'Suha Home Phú Mỹ - Nam Từ Liêm',
    lastMessageId: 10,
    lastMessageAt: at,
    lastMessagePreview: 'Chào anh',
    lastMessageIsMine: false,
    unreadCount: 0,
    isFlagged: false,
    counterpart: { participantId: 2, displayName: 'Nguyễn Minh Tuấn', appType: AppType.Broker, isOnline: false },
    ...patch,
  };
}

function dto(id: number, clientMsgId: string, patch: Partial<MessageDto> = {}): MessageDto {
  return {
    id,
    conversationId: CONV_ID,
    clientMsgId,
    senderParticipantId: 2,
    senderAppType: AppType.Broker,
    type: MessageType.Text,
    content: `tin ${id}`,
    status: MessageStatus.Sent,
    createdAt: new Date(Date.UTC(2026, 10, 19, 9, id)).toISOString(),
    ...patch,
  };
}

class FakeQueue {
  readonly items = new Map<string, OutboxItem>();
  enqueue(req: SendMessageRequest, createdAt: string): Promise<void> {
    this.items.set(req.clientMsgId, { ...req, createdAt, attempts: 0, failed: false });
    return Promise.resolve();
  }
  remove(id: string): Promise<void> {
    this.items.delete(id);
    return Promise.resolve();
  }
  markAttempt(id: string, failed: boolean): Promise<void> {
    const cur = this.items.get(id);
    if (cur) this.items.set(id, { ...cur, attempts: cur.attempts + 1, failed });
    return Promise.resolve();
  }
  all(): Promise<OutboxItem[]> {
    return Promise.resolve([...this.items.values()].sort((a, b) => a.createdAt.localeCompare(b.createdAt)));
  }
}

class FakeHub {
  connected = true;
  sent: SendMessageRequest[] = [];
  reject: Error | null = null;
  noted = 0;
  isConnected(): boolean {
    return this.connected;
  }
  noteMessageId(id: number | null | undefined): void {
    if (typeof id === 'number' && id > this.noted) this.noted = id;
  }
  sendMessage(req: SendMessageRequest): Promise<SendMessageResult> {
    if (this.reject) return Promise.reject(this.reject);
    this.sent.push(req);
    return Promise.resolve({ messageId: 100 + this.sent.length, clientMsgId: req.clientMsgId, createdAt: '2026-11-19T10:00:00Z' });
  }
}

function setup(apiOverrides: Partial<Record<keyof ChatApiService, unknown>> = {}) {
  const hub = new FakeHub();
  const queue = new FakeQueue();
  const api = {
    getConversations: vi.fn(() =>
      of({ items: [conv('a', '2026-11-19T09:00:00Z'), conv('b', '2026-11-19T10:00:00Z', { unreadCount: 2 })], nextCursor: 'c1' }),
    ),
    getMessages: vi.fn((): Observable<MessagePage> => of({ items: [dto(2, 'm2'), dto(1, 'm1')], nextBefore: 1 })),
    signFileUrls: vi.fn(() => of({})),
    startConversation: vi.fn(() => of(conv('new', '2026-11-19T11:00:00Z'))),
  };
  Object.assign(api, apiOverrides);
  const upload = { uploadImage: vi.fn(), uploadVideo: vi.fn(), uploadFile: vi.fn() };
  const injector = Injector.create({
    providers: [
      { provide: ChatApiService, useValue: api },
      { provide: ChatHubService, useValue: hub },
      { provide: OfflineQueue, useValue: queue },
      { provide: UploadService, useValue: upload },
      { provide: MessageStore, useClass: MessageStore },
      { provide: ConversationStore, useClass: ConversationStore },
    ],
  });
  return { injector, hub, queue, api, upload, messages: injector.get(MessageStore), conversations: injector.get(ConversationStore) };
}

describe('helpers', () => {
  it('compareMessages: id tăng dần, tin chờ ở cuối', () => {
    const a = { ...fromDto(dto(1, 'a')) };
    const b = { ...fromDto(dto(2, 'b')) };
    const p = { ...fromDto(dto(0, 'p')), id: 0 };
    expect([p, b, a].sort(compareMessages).map((m) => m.clientMsgId)).toEqual(['a', 'b', 'p']);
  });

  it('compareConversations: mới nhất lên đầu', () => {
    const list = [conv('a', '2026-11-18T00:00:00Z'), conv('b', '2026-11-19T00:00:00Z'), conv('c', '2026-11-19T00:00:00Z')];
    expect(list.sort(compareConversations).map((c) => c.id)).toEqual(['c', 'b', 'a']);
  });

  it('normalizeSearch bỏ dấu', () => {
    expect(normalizeSearch('  Đường Phú Mỹ ')).toBe('duong phu my');
  });

  it('previewOf', () => {
    expect(previewOf({ type: MessageType.Image, content: null })).toBe('[Ảnh]');
    expect(previewOf({ type: MessageType.Text, content: 'hi' })).toBe('hi');
    expect(previewOf({ type: MessageType.Deposit, content: null })).toBe('[Phiếu đặt cọc]');
  });
});

describe('ConversationStore', () => {
  let s: ReturnType<typeof setup>;
  beforeEach(() => {
    s = setup();
  });

  it('load sắp xếp và tính unread', async () => {
    await s.conversations.load();
    expect(s.conversations.conversations().map((c) => c.id)).toEqual(['b', 'a']);
    expect(s.conversations.totalUnread()).toBe(2);
    expect(s.conversations.unreadConversations()).toBe(1);
    expect(s.conversations.nextCursor()).toBe('c1');
  });

  it('lọc theo filter, role và từ khoá không dấu', async () => {
    await s.conversations.load();
    s.conversations.filter.set('unread');
    expect(s.conversations.visible().map((c) => c.id)).toEqual(['b']);
    s.conversations.filter.set('all');
    s.conversations.setKeyword('tuan');
    expect(s.conversations.visible()).toHaveLength(2);
    s.conversations.setKeyword('khong-co');
    expect(s.conversations.visible()).toHaveLength(0);
    s.conversations.setKeyword('');
    s.conversations.role.set(AppType.Host);
    expect(s.conversations.visible()).toHaveLength(0);
  });

  it('applyMessage cập nhật preview, unread và đưa lên đầu', async () => {
    await s.conversations.load();
    s.conversations.applyMessage(dto(50, 'x', { conversationId: 'a', type: MessageType.Image, createdAt: '2026-11-19T12:00:00Z' }), false);
    const first = s.conversations.conversations()[0];
    expect(first?.id).toBe('a');
    expect(first?.lastMessagePreview).toBe('[Ảnh]');
    expect(first?.unreadCount).toBe(1);
    // tin cũ hơn bị bỏ qua
    s.conversations.applyMessage(dto(5, 'old', { conversationId: 'a' }), false);
    expect(s.conversations.byId('a')?.unreadCount).toBe(1);
  });

  it('không tăng unread khi đang mở hoặc tin của mình; markReadLocal về 0', async () => {
    await s.conversations.load();
    s.conversations.select('b');
    s.conversations.applyMessage(dto(60, 'y', { conversationId: 'b' }), false);
    expect(s.conversations.byId('b')?.unreadCount).toBe(2);
    s.conversations.markReadLocal('b');
    expect(s.conversations.byId('b')?.unreadCount).toBe(0);
    expect(s.conversations.selected()?.id).toBe('b');
  });

  it('applyPresence + open', async () => {
    await s.conversations.load();
    s.conversations.applyPresence({ participantId: 2, isOnline: true });
    expect(s.conversations.conversations().every((c) => c.counterpart.isOnline)).toBe(true);
    const c = await s.conversations.open({ contextType: ContextType.Room, contextId: 'r1' });
    expect(c.id).toBe('new');
    expect(s.conversations.selectedId()).toBe('new');
  });

  it('loadMore dùng cursor', async () => {
    await s.conversations.load();
    await s.conversations.loadMore();
    expect(s.api.getConversations).toHaveBeenCalledTimes(2);
  });

  it('load lỗi → error', async () => {
    const t = setup({ getConversations: vi.fn(() => throwError(() => new Error('x'))) });
    await expect(t.conversations.load()).rejects.toThrow();
    expect(t.conversations.error()).not.toBeNull();
  });
});

describe('MessageStore', () => {
  let s: ReturnType<typeof setup>;
  beforeEach(() => {
    s = setup();
  });

  it('load sắp xếp tăng dần và lưu cursor', async () => {
    await s.messages.load(CONV_ID);
    expect(s.messages.messagesOf(CONV_ID).map((m) => m.id)).toEqual([1, 2]);
    expect(s.messages.pageOf(CONV_ID)?.nextBefore).toBe(1);
  });

  it('gửi optimistic rồi ghép theo clientMsgId khi server xác nhận', async () => {
    await s.messages.sendText(CONV_ID, '  Ok em, 17h30 anh qua nhé ');
    const list = s.messages.messagesOf(CONV_ID);
    expect(list).toHaveLength(1);
    const m = list[0]!;
    expect(m.content).toBe('Ok em, 17h30 anh qua nhé');
    expect(m.local).toBe('sent');
    expect(m.id).toBe(101);
    expect(s.queue.items.size).toBe(0);

    // Hub phát lại cùng tin → không nhân đôi
    s.messages.applyServerMessage(dto(101, m.clientMsgId, { senderParticipantId: 1 }));
    expect(s.messages.messagesOf(CONV_ID)).toHaveLength(1);
    expect(s.messages.messagesOf(CONV_ID)[0]?.localOrigin).toBe(true);
  });

  it('bỏ qua tin rỗng', async () => {
    await s.messages.sendText(CONV_ID, '   ');
    expect(s.messages.messagesOf(CONV_ID)).toHaveLength(0);
  });

  it('mất kết nối → giữ "Đang gửi…" trong hàng đợi, flush khi kết nối lại', async () => {
    s.hub.connected = false;
    await s.messages.sendText(CONV_ID, 'a');
    await s.messages.sendText(CONV_ID, 'b');
    expect(s.messages.messagesOf(CONV_ID).map((m) => m.local)).toEqual(['sending', 'sending']);
    expect(s.queue.items.size).toBe(2);

    s.hub.connected = true;
    await s.messages.flushOutbox();
    expect(s.hub.sent.map((r) => r.content)).toEqual(['a', 'b']);
    expect(s.messages.messagesOf(CONV_ID).every((m) => m.local === 'sent')).toBe(true);
    expect(s.queue.items.size).toBe(0);
  });

  it('server từ chối → "Gửi lỗi", Thử lại gửi lại', async () => {
    s.hub.reject = new Error('rate_limited');
    await s.messages.sendText(CONV_ID, 'x');
    const failed = s.messages.messagesOf(CONV_ID)[0]!;
    expect(failed.local).toBe('failed');
    s.hub.reject = null;
    await s.messages.retry(failed.clientMsgId);
    expect(s.messages.messagesOf(CONV_ID)[0]?.local).toBe('sent');
  });

  it('flushOutbox khôi phục tin từ phiên trước', async () => {
    await s.queue.enqueue(
      { conversationId: CONV_ID, clientMsgId: 'old-1', type: MessageType.Text, content: 'cũ', payload: null },
      '2026-11-19T08:00:00Z',
    );
    await s.messages.flushOutbox();
    expect(s.messages.messagesOf(CONV_ID)[0]?.clientMsgId).toBe('old-1');
    expect(s.messages.messagesOf(CONV_ID)[0]?.local).toBe('sent');
  });

  it('sendPayload gửi JSON', async () => {
    await s.messages.sendPayload(CONV_ID, MessageType.RoomCard, { roomId: 'r1' });
    expect(s.hub.sent[0]?.payload).toBe('{"roomId":"r1"}');
  });

  it('sendImages: upload rồi gửi payload attachment; lỗi upload → failed', async () => {
    s.upload.uploadImage.mockResolvedValueOnce({ attachmentId: 7, key: 'k7', thumbKey: 't7' });
    s.upload.uploadImage.mockRejectedValueOnce(new Error('net'));
    const f = { name: 'a.jpg' } as unknown as File;
    await s.messages.sendImages(CONV_ID, [f, f]);
    const list = s.messages.messagesOf(CONV_ID);
    expect(list[0]?.local).toBe('sent');
    expect(JSON.parse(s.hub.sent[0]?.payload ?? '{}')).toEqual({ attachmentId: 7, key: 'k7', thumbKey: 't7' });
    expect(list[1]?.local).toBe('failed');
  });

  it('read / typing / updated', async () => {
    await s.messages.load(CONV_ID);
    s.messages.setReadStates(CONV_ID, [{ participantId: 2, lastReadMessageId: 1 }]);
    s.messages.applyRead({ conversationId: CONV_ID, participantId: 2, lastMessageId: 2 });
    s.messages.applyRead({ conversationId: CONV_ID, participantId: 2, lastMessageId: 1 });
    expect(s.messages.readStates()[CONV_ID]?.[2]).toBe(2);

    s.messages.applyTyping({ conversationId: CONV_ID, participantId: 2, displayName: 'Tuấn' }, 1000);
    expect(s.messages.typingIn(CONV_ID, 2000)).toBe('Tuấn');
    expect(s.messages.typingIn(CONV_ID, 7000)).toBeNull();

    s.messages.applyUpdated(dto(2, 'm2', { status: MessageStatus.HiddenByAdmin, content: null }));
    expect(s.messages.messagesOf(CONV_ID)[1]?.status).toBe(MessageStatus.HiddenByAdmin);
  });

  it('loadOlder dùng nextBefore', async () => {
    await s.messages.load(CONV_ID);
    s.api.getMessages.mockReturnValueOnce(of({ items: [dto(1, 'm1')], nextBefore: null }));
    await s.messages.loadOlder(CONV_ID);
    expect(s.messages.pageOf(CONV_ID)?.nextBefore).toBeNull();
  });
});
