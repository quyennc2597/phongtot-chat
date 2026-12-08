// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import type { MessageRow, MessageView } from '../models/view-models';
import PtMessageList from './PtMessageList.vue';

function row(id: number, mine = false): MessageRow {
  const message = {
    key: `m${id}`,
    messageId: id,
    kind: 'text',
    mine,
    senderName: null,
    senderRole: null,
    senderRoleLabel: '',
    senderInitials: null,
    text: `tin ${id}`,
    time: '07:00',
    state: 'sent',
    seen: false,
    images: [],
    video: null,
    file: null,
    room: null,
    appointment: null,
    deposit: null,
    location: null,
    uploadProgress: null,
    flagReason: null,
    retryKeys: [],
    messageIds: [id],
    replyTo: null,
  } as unknown as MessageView;
  return { key: `m${id}`, dateLabel: null, message };
}

/** jsdom không tính bố cục → giả chiều cao khung cuộn. */
function fakeLayout(el: HTMLElement, scrollHeight: number, clientHeight = 500): void {
  Object.defineProperty(el, 'scrollHeight', { configurable: true, value: scrollHeight });
  Object.defineProperty(el, 'clientHeight', { configurable: true, value: clientHeight });
}

describe('PtMessageList — tự cuộn khi có tin mới', () => {
  it('đang ở đáy: tin mới (kể cả lúc dòng "đang nhập" vừa tắt) → cuộn xuống đáy', async () => {
    const w = mount(PtMessageList, { props: { rows: [row(1)], typingName: 'Lan' } });
    const el = w.get('.scroller').element as HTMLElement;
    fakeLayout(el, 2000);
    // số dòng không đổi (tin mới thay dòng "đang nhập") nhưng vẫn phải cuộn
    await w.setProps({ rows: [row(1), row(2)], typingName: null });
    expect(el.scrollTop).toBe(2000);
    expect(w.find('.new-below').exists()).toBe(false);
  });

  it('đang đọc tin cũ: tin người khác → nút "1 tin mới", bấm thì xuống đáy; tin của mình → luôn xuống đáy', async () => {
    const w = mount(PtMessageList, { props: { rows: [row(1)] } });
    const el = w.get('.scroller').element as HTMLElement;
    fakeLayout(el, 3000);
    el.scrollTop = 100;
    await w.get('.scroller').trigger('scroll');

    await w.setProps({ rows: [row(1), row(2)] });
    expect(el.scrollTop).toBe(100);
    expect(w.get('.new-below').text()).toContain('1 tin mới');

    await w.get('.new-below').trigger('click');
    expect(el.scrollTop).toBe(3000);
    expect(w.find('.new-below').exists()).toBe(false);

    el.scrollTop = 100;
    await w.get('.scroller').trigger('scroll');
    await w.setProps({ rows: [row(1), row(2), row(3, true)] });
    expect(el.scrollTop).toBe(3000);
  });

  it('nạp tin cũ hơn (thêm ở đầu) → không kéo xuống đáy', async () => {
    const w = mount(PtMessageList, { props: { rows: [row(5)], hasOlder: true } });
    const el = w.get('.scroller').element as HTMLElement;
    fakeLayout(el, 3000);
    el.scrollTop = 10;
    await w.get('.scroller').trigger('scroll');
    await w.setProps({ rows: [row(3), row(4), row(5)] });
    expect(el.scrollTop).toBe(10);
    expect(w.find('.new-below').exists()).toBe(false);
  });
});
