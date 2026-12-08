// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import type { RoomCardView } from '@phongtot/chat-ui';
import RoomPanel from './RoomPanel.vue';

const room: RoomCardView = {
  roomId: '15899',
  buildingId: '4415',
  title: 'Timehouse · 301',
  address: 'Đỗ Quang',
  price: 'từ 4.500.000đ',
  availability: 'Còn 1 phòng',
  thumbUrl: null,
  tags: [],
};

describe('RoomPanel — "Trả lời về phòng này" (môi giới / chủ nhà, màn rộng)', () => {
  it('khách: không có nút', () => {
    const w = mount(RoomPanel, { props: { room } });
    expect(w.find('button.reply').exists()).toBe(false);
  });

  it('replyable → bấm phát sự kiện reply', async () => {
    const w = mount(RoomPanel, { props: { room, replyable: true } });
    await w.get('button.reply').trigger('click');
    expect(w.emitted('reply')).toHaveLength(1);
  });
});
