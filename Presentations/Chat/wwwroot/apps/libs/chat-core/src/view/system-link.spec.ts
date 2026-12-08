import { describe, expect, it } from 'vitest';

import { MessageStatus, MessageType } from '../models/enums';
import type { ChatMessage } from '../models/message.model';
import { replyRefOf, systemLinkOf, systemRoomOf } from './view-mappers';

describe('systemLinkOf — tin hệ thống "Khách đang xem: <link>"', () => {
  it('lấy link http(s) trong payload', () => {
    expect(systemLinkOf('{"pageUrl":"https://phongtot.com/a-tn1"}')).toBe('https://phongtot.com/a-tn1');
  });

  it.each([null, '', 'không phải json', '{"pageUrl":"javascript:alert(1)"}', '{"pageUrl":1}', '[]'])('bỏ payload %s', (payload) => {
    expect(systemLinkOf(payload)).toBeNull();
  });
});

describe('replyRefOf — trả lời tin "Khách đang xem" (nút "Trả lời" trên thẻ phòng ghim)', () => {
  it('trích dẫn nội dung tin hệ thống, người gửi "Hệ thống"', () => {
    const m = {
      id: 42,
      type: MessageType.System,
      content: 'Khách đang xem: Timehouse Đỗ Quang · 301',
      senderDisplayName: null,
      senderAppType: null,
      status: MessageStatus.Sent,
    } as unknown as ChatMessage;
    expect(replyRefOf(m)).toEqual({
      id: 42,
      senderDisplayName: 'Hệ thống',
      typeId: MessageType.System,
      preview: 'Khách đang xem: Timehouse Đỗ Quang · 301',
      unavailable: false,
    });
  });
});

describe('systemRoomOf — thẻ phòng nhỏ trong tin "Khách đang xem"', () => {
  it('đọc thông tin phòng trong payload', () => {
    const payload = JSON.stringify({
      pageUrl: 'https://phongtot.com/a-tn4415?phong=15899',
      room: {
        id: '15899',
        buildingId: '4415',
        buildingName: 'Timehouse',
        roomTitle: '301',
        address: 'Đỗ Quang',
        priceFrom: 4500000,
        availableRooms: 1,
        thumbUrl: 'https://img/x.jpg',
      },
    });
    const room = systemRoomOf(payload, 'https://phongtot.com/a-tn4415?phong=15899');
    expect(room).toMatchObject({
      roomId: '15899',
      buildingId: '4415',
      title: 'Timehouse · 301',
      address: 'Đỗ Quang',
      availability: 'Còn 1 phòng',
      thumbUrl: 'https://img/x.jpg',
      pageUrl: 'https://phongtot.com/a-tn4415?phong=15899',
    });
    expect(room?.price).toContain('4.500.000');
  });

  it.each([
    null,
    '{"pageUrl":"https://phongtot.com/a"}',
    '{"room":{"id":1}}',
    '{"room":{"id":"1","buildingName":"A","thumbUrl":"javascript:x"}}',
  ])('không có thẻ / bỏ ảnh lạ: %s', (payload) => {
    const room = systemRoomOf(payload);
    expect(room === null || room.thumbUrl === null).toBe(true);
  });
});
