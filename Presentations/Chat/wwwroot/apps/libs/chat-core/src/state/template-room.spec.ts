import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ChatApiService } from '../api/chat-api.service';
import { inject, provide, resetInjector } from '../di';
import {
  AppType,
  ContextType,
  type ConversationListItemDto,
  ConversationStatus,
  ConversationType,
  type ChatMessage,
  type MessageTemplateDto,
} from '../models';
import { computed } from '../reactivity';
import { ConversationRoomStore } from './conversation-room.store';
import { MessageStore } from './message.store';
import { TemplateStore } from './template.store';

const flush = (): Promise<void> => new Promise((r) => setTimeout(r, 0));

function conv(patch: Partial<ConversationListItemDto> = {}): ConversationListItemDto {
  return {
    id: 'c1',
    typeId: ConversationType.Direct,
    statusId: ConversationStatus.Open,
    contextTypeId: ContextType.Room,
    contextId: 'r1',
    contextTitle: 'Phòng 101',
    lastMessageId: 1,
    lastMessageAt: '2026-11-19T09:00:00Z',
    lastMessagePreview: '',
    lastMessageIsMine: false,
    unreadCount: 0,
    isFlagged: false,
    counterpart: { participantId: 2, displayName: 'Tuấn', appTypeId: AppType.Broker, isOnline: false },
    ...patch,
  };
}

const tpl = (id: number, title: string): MessageTemplateDto => ({ id, title, content: `nội dung ${id}` }) as unknown as MessageTemplateDto;

describe('TemplateStore', () => {
  let api: Record<string, ReturnType<typeof vi.fn>>;
  let store: TemplateStore;

  beforeEach(() => {
    resetInjector();
    api = {
      getMyTemplates: vi.fn(() =>
        Promise.resolve({ quickQuestions: ['Còn phòng không?'], templates: [tpl(1, 'a')], canManage: true, greeting: 'Xin chào' }),
      ),
      createMyTemplate: vi.fn(() => Promise.resolve(tpl(2, 'b'))),
      updateMyTemplate: vi.fn(() => Promise.resolve(tpl(1, 'a2'))),
      deleteMyTemplate: vi.fn(() => Promise.resolve(undefined)),
      saveMyGreeting: vi.fn(() => Promise.resolve(undefined)),
      getConversationGreeting: vi.fn(() => Promise.resolve({ text: 'Chào bạn' })),
    };
    provide(ChatApiService, api as unknown as ChatApiService);
    store = inject(TemplateStore);
  });

  it('load + save (tạo / sửa) + remove + saveGreeting', async () => {
    await store.load();
    expect(store.loaded()).toBe(true);
    expect(store.quickQuestions()).toEqual(['Còn phòng không?']);
    expect(store.canManage()).toBe(true);
    expect(store.greeting()).toBe('Xin chào');

    await store.save(null, { title: 'b', content: 'x' } as never);
    expect(store.templates().map((t) => t.id)).toEqual([1, 2]);
    await store.save(1, { title: 'a2', content: 'y' } as never);
    expect(store.templates()[0]?.title).toBe('a2');
    await store.remove(2);
    expect(store.templates().map((t) => t.id)).toEqual([1]);

    await store.saveGreeting('   ');
    expect(store.greeting()).toBeNull();
    await store.saveGreeting(' Chào ');
    expect(store.greeting()).toBe(' Chào '.trim());
  });

  it('load lỗi vẫn đánh dấu loaded', async () => {
    api['getMyTemplates']!.mockReturnValueOnce(Promise.reject(new Error('x')));
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    await store.load();
    expect(store.loaded()).toBe(true);
    expect(store.templates()).toEqual([]);
    warn.mockRestore();
  });

  it('ensureGreeting gọi một lần; lỗi thì cho thử lại', async () => {
    store.ensureGreeting('c1');
    store.ensureGreeting('c1');
    await flush();
    expect(api['getConversationGreeting']).toHaveBeenCalledTimes(1);
    expect(store.greetingOf('c1')?.text).toBe('Chào bạn');

    api['getConversationGreeting']!.mockReturnValueOnce(Promise.reject(new Error('x')));
    store.ensureGreeting('c2');
    await flush();
    expect(store.greetingOf('c2')).toBeNull();
    store.ensureGreeting('c2');
    expect(api['getConversationGreeting']).toHaveBeenCalledTimes(3);
  });
});

describe('ConversationRoomStore', () => {
  let api: Record<string, ReturnType<typeof vi.fn>>;
  let messages: ChatMessage[];
  let store: ConversationRoomStore;

  beforeEach(() => {
    resetInjector();
    messages = [];
    api = {
      getConversationRoom: vi.fn(() =>
        Promise.resolve({
          roomId: 'r1',
          buildingId: 'b1',
          buildingName: 'Suha Home',
          roomTitle: 'P101',
          address: 'Nam Từ Liêm',
          priceFrom: 3500000,
          availableRooms: 2,
          thumbUrl: null,
          tags: ['Điều hoà'],
        }),
      ),
    };
    provide(ChatApiService, api as unknown as ChatApiService);
    provide(MessageStore, { messagesOf: () => messages } as unknown as MessageStore);
    store = inject(ConversationRoomStore);
  });

  it('chưa có dữ liệu pfr-api → dựng từ ngữ cảnh; có rồi → dùng pfr-api (computed cập nhật)', async () => {
    const c = conv();
    const room = computed(() => store.roomOf('c1', c));
    expect(room()?.title).toBe('Phòng 101');
    store.ensure(c);
    store.ensure(c);
    await flush();
    expect(api['getConversationRoom']).toHaveBeenCalledTimes(1);
    expect(room()?.title).toBe('Suha Home · P101');
    expect(room()?.availability).toBe('Còn 2 phòng');
  });

  it('pfr-api lỗi → cho thử lại; không có ngữ cảnh → null', async () => {
    api['getConversationRoom']!.mockReturnValueOnce(Promise.reject(new Error('404')));
    const c = conv();
    store.ensure(c);
    await flush();
    store.ensure(c);
    expect(api['getConversationRoom']).toHaveBeenCalledTimes(2);
    store.ensure(null);
    expect(store.roomOf('c9', conv({ contextTypeId: ContextType.None, contextId: null }))).toBeNull();
    expect(store.roomOf('c9', null)).toBeNull();
  });
});
