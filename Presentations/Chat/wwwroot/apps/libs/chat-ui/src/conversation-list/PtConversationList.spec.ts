// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import type { ConversationItemView } from '../models/view-models';
import PtConversationList from './PtConversationList.vue';

const item = (id: string, over: Partial<ConversationItemView> = {}): ConversationItemView => ({
  id,
  name: `Khách ${id}`,
  initials: 'K',
  avatarUrl: null,
  role: 'customer',
  roleLabel: 'Khách',
  online: false,
  time: '10:00',
  context: null,
  preview: 'xin chào',
  unread: 0,
  flagged: false,
  ...over,
});

describe('PtConversationList', () => {
  afterEach(() => vi.useRealTimers());

  it('keywordChange phát ngay, searchSettled sau 400ms ngừng gõ (đã trim)', async () => {
    vi.useFakeTimers();
    const w = mount(PtConversationList, { props: { items: [] } });
    const input = w.get('input[type="search"]');
    await input.setValue('a');
    vi.advanceTimersByTime(200);
    await input.setValue(' ab ');
    expect(w.emitted('keywordChange')).toEqual([['a'], [' ab ']]);
    vi.advanceTimersByTime(399);
    expect(w.emitted('searchSettled')).toBeUndefined();
    vi.advanceTimersByTime(1);
    expect(w.emitted('searchSettled')).toEqual([['ab']]);
  });

  it('render dòng <pt-conversation-item>, chọn dòng phát selectItem; gốc mang class variant', async () => {
    const w = mount(PtConversationList, { props: { items: [item('1'), item('2', { unread: 3 })], selectedId: '2', variant: 'admin' } });
    expect(w.element.tagName.toLowerCase()).toBe('pt-conversation-list');
    expect(w.classes()).toContain('admin');
    const rows = w.findAll('pt-conversation-item');
    expect(rows).toHaveLength(2);
    expect(rows[1]?.get('button').attributes('aria-current')).toBe('true');
    expect(rows[1]?.get('.badge').text()).toBe('3');
    await rows[0]?.get('button').trigger('click');
    expect(w.emitted('selectItem')).toEqual([['1']]);
  });

  it('chip + slot listExtra; rỗng hiện emptyText + slot listEmpty, có từ khoá thì noMatchText', async () => {
    const w = mount(PtConversationList, {
      props: {
        items: [],
        chips: [
          { key: 'all', label: 'Tất cả' },
          { key: 'unread', label: 'Chưa đọc', badge: 2 },
        ],
        activeChip: 'all',
      },
      slots: { listExtra: '<label class="toggle">Chỉ tin bị gắn cờ</label>', listEmpty: '<button class="new">Nhắn mới</button>' },
    });
    const chips = w.findAll('.chip');
    expect(chips[0]?.attributes('aria-checked')).toBe('true');
    expect(chips[1]?.text().replace(/\s+/g, ' ')).toBe('Chưa đọc · 2');
    expect(w.find('.chips .toggle').exists()).toBe(true);
    await chips[1]?.trigger('click');
    expect(w.emitted('chipChange')).toEqual([['unread']]);
    expect(w.get('.state').text()).toContain('Chưa có tin nhắn nào.');
    expect(w.find('.state .new').exists()).toBe(true);

    await w.setProps({ keyword: 'xyz' });
    expect(w.get('.state').text()).toContain('Không tìm thấy hội thoại phù hợp.');
    expect(w.find('.state .new').exists()).toBe(false);
  });

  it('lỗi: role=alert + "Thử lại" phát retry', async () => {
    const w = mount(PtConversationList, { props: { items: [], error: 'Mất kết nối' } });
    expect(w.get('[role="alert"]').text()).toContain('Mất kết nối');
    await w.get('[role="alert"] button').trigger('click');
    expect(w.emitted('retry')).toHaveLength(1);
  });

  it('nearEnd: phát khi gắn (danh sách ngắn) và khi cuộn gần cuối', async () => {
    const items = Array.from({ length: 40 }, (_, i) => item(String(i)));
    const short = mount(PtConversationList, { props: { items: items.slice(0, 5) } });
    expect(short.emitted('nearEnd')).toHaveLength(1);

    const w = mount(PtConversationList, { props: { items } });
    expect(w.emitted('nearEnd')).toBeUndefined();
    const viewport = w.get('.viewport');
    (viewport.element as HTMLElement).scrollTop = 85 * 26; // dòng đầu = 26 → 26 + 15 ≥ 40
    await viewport.trigger('scroll');
    expect(w.emitted('nearEnd')).toHaveLength(1);
  });
});
