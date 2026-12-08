// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import type { RoomCardView } from '../models/view-models';
import PtRoomCard from './PtRoomCard.vue';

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

describe('PtRoomCard — nút "Trả lời" (thẻ phòng ghim phía admin / môi giới)', () => {
  it('mặc định không có nút Trả lời', () => {
    const w = mount(PtRoomCard, { props: { room } });
    expect(w.find('button.reply').exists()).toBe(false);
  });

  it('replyable → có nút, bấm phát sự kiện reply với mã phòng', async () => {
    const w = mount(PtRoomCard, { props: { room, replyable: true } });
    await w.get('button.reply').trigger('click');
    expect(w.emitted('reply')).toEqual([['15899']]);
  });
});
