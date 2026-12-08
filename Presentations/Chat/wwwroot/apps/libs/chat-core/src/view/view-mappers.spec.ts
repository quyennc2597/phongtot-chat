import { describe, expect, it } from 'vitest';
import {
  AppType,
  type ChatMessage,
  ContextType,
  type ConversationListItemDto,
  ConversationStatus,
  ConversationType,
  MessageStatus,
  MessageType,
  parsePayload,
} from '../models';
import { buildMessageRows, collectMedia, isMine, replyRefOf, toConversationItemView, toMessageView, toReplyQuote } from './view-mappers';

const NOW = new Date(2026, 10, 19, 17, 0);
const at = (h: number, m: number, d = 19): string => new Date(2026, 10, d, h, m).toISOString();

const conv: ConversationListItemDto = {
  id: 'c1',
  typeId: ConversationType.Direct,
  statusId: ConversationStatus.Open,
  contextTypeId: ContextType.Room,
  contextTitle: 'Suha Home Phú Mỹ - Nam Từ Liêm',
  lastMessageId: 5,
  lastMessageAt: at(16, 40),
  lastMessagePreview: 'Em gửi anh thêm ảnh',
  lastMessageIsMine: true,
  unreadCount: 2,
  isFlagged: false,
  counterpart: { participantId: 2, displayName: 'Nguyễn Minh Tuấn', appTypeId: AppType.Broker, isOnline: true },
};

function msg(id: number, patch: Partial<ChatMessage> = {}): ChatMessage {
  return {
    clientMsgId: `m${id}`,
    id,
    conversationId: 'c1',
    senderParticipantId: 2,
    senderDisplayName: 'Nguyễn Minh Tuấn',
    senderStaffName: null,
    senderAppType: AppType.Broker,
    type: MessageType.Text,
    content: `tin ${id}`,
    payload: null,
    status: MessageStatus.Sent,
    flagReason: null,
    createdAt: at(16, 20 + id),
    local: 'sent',
    localOrigin: false,
    uploadProgress: null,
    localPreviewUrl: null,
    error: null,
    replyTo: null,
    ...patch,
  };
}

describe('toConversationItemView', () => {
  it('ánh xạ đúng mockup', () => {
    const v = toConversationItemView(conv, { now: NOW });
    expect(v).toMatchObject({ initials: 'MT', roleLabel: 'Môi giới', role: 'broker', time: '16:40', online: true, unread: 2 });
    expect(v.preview).toBe('Bạn: Em gửi anh thêm ảnh');
  });
});

describe('isMine', () => {
  it('1-1 theo counterpart, hỗ trợ theo appType, giám sát theo secondParty', () => {
    expect(isMine(msg(1), conv)).toBe(false);
    expect(isMine(msg(1, { senderParticipantId: 9 }), conv)).toBe(true);
    expect(isMine(msg(1, { localOrigin: true }), conv)).toBe(true);
    expect(isMine(msg(1, { type: MessageType.System, senderParticipantId: 9 }), conv)).toBe(false);
    const support = { ...conv, counterpart: { ...conv.counterpart, participantId: 0, appTypeId: AppType.Admin } };
    expect(isMine(msg(1, { senderAppType: AppType.Admin, senderParticipantId: 50 }), support)).toBe(false);
    expect(isMine(msg(1, { senderAppType: AppType.Customer, senderParticipantId: 9 }), support)).toBe(true);
    const monitor = { ...conv, secondParty: { participantId: 3, displayName: 'Chị Lan', appTypeId: AppType.Host, isOnline: false } };
    expect(isMine(msg(1, { senderParticipantId: 3 }), monitor, true)).toBe(true);
    expect(isMine(msg(1), null)).toBe(false);
  });
});

describe('toMessageView', () => {
  const opts = { conversation: conv, signedUrls: { t1: 'https://x/t1' }, now: NOW };

  it('thẻ phòng, lịch hẹn, phiếu cọc, video, file, vị trí, tin ẩn', () => {
    const room = toMessageView(
      msg(1, {
        type: MessageType.RoomCard,
        payload: JSON.stringify({ roomId: 'r1', buildingName: 'Suha Home', priceFrom: 3500000, availableRooms: 1 }),
      }),
      false,
      opts,
    );
    expect(room.room).toMatchObject({ price: 'từ 3.500.000đ', availability: 'Còn 1 phòng' });

    const appt = toMessageView(
      msg(2, {
        type: MessageType.Appointment,
        payload: JSON.stringify({ appointmentId: 'a', time: at(17, 30), place: 'Suha Home Phú Mỹ', status: 'Confirmed' }),
      }),
      false,
      opts,
    );
    expect(appt.appointment).toEqual({
      id: 'a',
      status: 'confirmed',
      title: 'Lịch xem phòng đã xác nhận',
      subtitle: '17:30 hôm nay · Suha Home Phú Mỹ',
    });

    const dep = toMessageView(
      msg(3, {
        type: MessageType.Deposit,
        payload: JSON.stringify({ depositId: 'd', roomTitle: 'P.402', amount: 3500000, status: 'pending_host', customerName: 'Hoàng Anh' }),
      }),
      true,
      opts,
    );
    expect(dep.deposit).toMatchObject({ amount: '3.500.000đ', statusLabel: 'Chờ chủ nhà xác nhận', pending: true });

    const video = toMessageView(
      msg(4, { type: MessageType.Video, payload: JSON.stringify({ attachmentId: 1, key: 'k', thumbKey: 't1', durationSec: 42 }) }),
      true,
      opts,
    );
    expect(video.video).toEqual({ posterUrl: 'https://x/t1', duration: '0:42' });

    const file = toMessageView(
      msg(5, {
        type: MessageType.File,
        payload: JSON.stringify({ attachmentId: 2, key: 'f', fileName: 'hop-dong.pdf', size: 2048, mime: 'application/pdf' }),
      }),
      true,
      opts,
    );
    expect(file.file).toEqual({ attachmentId: 2, name: 'hop-dong.pdf', size: '2 KB', mime: 'application/pdf' });

    const loc = toMessageView(msg(6, { type: MessageType.Location, payload: JSON.stringify({ lat: 21, lng: 105 }) }), true, opts);
    expect(loc.kind).toBe('location');

    const hidden = toMessageView(msg(7, { status: MessageStatus.HiddenByAdmin }), false, opts);
    expect(hidden.kind).toBe('hidden');
    expect(toMessageView(msg(7, { status: MessageStatus.HiddenByAdmin }), false, { ...opts, admin: true }).kind).toBe('text');
  });

  it('payload hỏng không làm vỡ UI', () => {
    expect(parsePayload(MessageType.Image, '{bad')).toEqual({ kind: 'none' });
    expect(toMessageView(msg(1, { type: MessageType.RoomCard, payload: '[]' }), false, opts).kind).toBe('text');
  });
});

describe('buildMessageRows', () => {
  it('chèn nhãn ngày, gộp ảnh liền nhau, đánh dấu Đã xem', () => {
    const img = (id: number, minute: number): ChatMessage =>
      msg(id, {
        type: MessageType.Image,
        content: null,
        payload: JSON.stringify({ attachmentId: id, key: `k${id}` }),
        createdAt: at(16, minute),
      });
    const rows = buildMessageRows(
      [
        msg(1, { createdAt: at(10, 0, 18) }),
        msg(2, { createdAt: at(16, 21) }),
        msg(3, { senderParticipantId: 9, createdAt: at(16, 25) }),
        img(4, 38),
        img(5, 38),
        img(6, 39),
        msg(7, { senderParticipantId: 9, createdAt: at(16, 41) }),
      ],
      { conversation: conv, signedUrls: {}, readStates: { 2: 7 }, now: NOW, showSenderNames: true },
    );
    expect(rows.map((r) => r.dateLabel ?? r.message?.kind)).toEqual(['Hôm qua', 'text', 'Hôm nay', 'text', 'text', 'images', 'text']);
    const grid = rows[5]?.message;
    expect(grid?.images).toHaveLength(3);
    expect(rows[6]?.message?.seen).toBe(true);
    expect(rows[6]?.message?.time).toBe('16:41');
    expect(rows[3]?.message?.senderName).toBe('Tuấn');
  });

  it('collectMedia', () => {
    const media = collectMedia([msg(1, { type: MessageType.Image, payload: JSON.stringify({ attachmentId: 1, key: 'k' }) }), msg(2)], {
      k: 'u',
    });
    expect(media).toEqual([{ key: 'k', url: 'u', alt: 'Ảnh 1' }]);
  });
});

describe('trả lời tin', () => {
  const img = (id: number, patch: Partial<ChatMessage> = {}): ChatMessage =>
    msg(id, {
      type: MessageType.Image,
      content: null,
      payload: JSON.stringify({ attachmentId: id, key: `k${id}` }),
      createdAt: at(16, 38),
      ...patch,
    });

  it('bong bóng có trích dẫn; tin gốc đã ẩn hiện "không còn hiển thị"', () => {
    const rows = buildMessageRows(
      [
        msg(1, { replyTo: { id: 9, senderDisplayName: 'Tuấn', typeId: MessageType.Text, preview: 'Còn phòng nhé', unavailable: false } }),
        msg(2, { replyTo: { id: 8, senderDisplayName: 'Tuấn', typeId: MessageType.Text, preview: null, unavailable: true } }),
      ],
      { conversation: conv, signedUrls: {}, now: NOW },
    );
    const views = rows.filter((r) => r.message).map((r) => r.message);
    expect(views[0]?.replyTo).toEqual({ messageId: 9, senderName: 'Tuấn', preview: 'Còn phòng nhé', unavailable: false });
    expect(views[1]?.replyTo?.preview).toBe('Tin nhắn không còn hiển thị');
  });

  it('ảnh có trích dẫn KHÔNG gộp vào lưới ảnh trước; messageIds gom id các ảnh trong lưới', () => {
    const rows = buildMessageRows(
      [
        img(4),
        img(5),
        img(6, { replyTo: { id: 1, senderDisplayName: 'Tuấn', typeId: MessageType.Text, preview: 'x', unavailable: false } }),
      ],
      { conversation: conv, signedUrls: {}, now: NOW },
    );
    const grids = rows.filter((r) => r.message?.kind === 'images').map((r) => r.message);
    expect(grids).toHaveLength(2);
    expect(grids[0]?.messageIds).toEqual([4, 5]);
    expect(grids[1]?.replyTo?.messageId).toBe(1);
  });

  it('replyRefOf: tin chữ lấy nội dung, tin ảnh lấy "[Ảnh]", admin hiện "Phòng Tốt Hỗ trợ"', () => {
    expect(replyRefOf(msg(3, { content: 'Giá bao nhiêu?' }))).toMatchObject({ id: 3, preview: 'Giá bao nhiêu?', unavailable: false });
    expect(replyRefOf(img(4)).preview).toBe('[Ảnh]');
    expect(replyRefOf(msg(5, { senderAppType: AppType.Admin, senderDisplayName: 'Thu Hà' })).senderDisplayName).toBe('Phòng Tốt Hỗ trợ');
    expect(toReplyQuote(replyRefOf(msg(6, { content: 'a'.repeat(300) }))).preview).toHaveLength(200);
  });
});
