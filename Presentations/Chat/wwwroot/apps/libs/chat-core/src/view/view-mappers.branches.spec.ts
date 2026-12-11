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
} from '../models';
import { buildMessageRows, toConversationHeaderView, toMessageView } from './view-mappers';

const at = (h: number, m: number): string => new Date(2026, 10, 19, h, m).toISOString();

const conv: ConversationListItemDto = {
  id: 'c1',
  typeId: ConversationType.Direct,
  statusId: ConversationStatus.Open,
  contextTypeId: ContextType.Room,
  contextTitle: null,
  lastMessageId: null,
  lastMessageAt: null,
  lastMessagePreview: null,
  lastMessageIsMine: false,
  unreadCount: 0,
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
    createdAt: at(16, 20),
    local: 'sent',
    localOrigin: false,
    uploadProgress: null,
    localPreviewUrl: null,
    error: null,
    replyTo: null,
    ...patch,
  };
}

const opts = { conversation: conv, signedUrls: {} };

describe('toConversationHeaderView', () => {
  it('chưa tải hội thoại → tiêu đề chờ', () => {
    expect(toConversationHeaderView(null)).toMatchObject({ title: 'Đang tải…', role: null, online: false });
  });

  it('người dùng thường thấy tên, trạng thái, không có nhãn vai trò', () => {
    expect(toConversationHeaderView(conv)).toMatchObject({ title: 'Nguyễn Minh Tuấn', online: true, roleLabel: null });
  });

  it('admin thấy nhãn vai trò', () => {
    expect(toConversationHeaderView(conv, { admin: true }).roleLabel).toBeTruthy();
  });

  it('giám sát: tiêu đề là cặp hai bên, chỉ đọc', () => {
    const secondParty = { participantId: 3, displayName: 'Lê Thu', appTypeId: AppType.Customer, isOnline: false };
    expect(toConversationHeaderView({ ...conv, secondParty }, { monitor: true })).toMatchObject({
      title: 'Nguyễn Minh Tuấn ↔ Lê Thu',
      subtitle: 'Giám sát · chỉ đọc',
      online: false,
    });
    expect(toConversationHeaderView(conv, { monitor: true }).title).toBe('Nguyễn Minh Tuấn');
  });
});

describe('toMessageView — thẻ lịch hẹn và đặt cọc', () => {
  const appointment = (status: string): ChatMessage =>
    msg(1, {
      type: MessageType.Appointment,
      payload: JSON.stringify({ appointmentId: 'a1', status, time: at(18, 0), place: 'Sảnh A' }),
    });

  it.each([
    ['Confirmed', 'confirmed', 'Lịch xem phòng đã xác nhận'],
    ['accepted', 'confirmed', 'Lịch xem phòng đã xác nhận'],
    ['pending', 'requested', 'Yêu cầu xem phòng'],
    ['new', 'requested', 'Yêu cầu xem phòng'],
    ['done', 'other', 'Lịch xem phòng'],
  ])('lịch hẹn %s → %s', (status, kind, title) => {
    expect(toMessageView(appointment(status), false, opts).appointment).toMatchObject({ status: kind, title });
  });

  const deposit = (status: string, customerName: string | null): ChatMessage =>
    msg(2, {
      type: MessageType.Deposit,
      payload: JSON.stringify({ depositId: 'd1', roomTitle: 'P.301', amount: 2000000, status, customerName }),
    });

  it('phiếu cọc đang chờ có tên khách', () => {
    expect(toMessageView(deposit('pending_host', 'Lê Thu'), false, opts).deposit).toMatchObject({
      statusLabel: 'Chờ chủ nhà xác nhận',
      pending: true,
      subtitle: 'khách Lê Thu',
    });
  });

  it('trạng thái cọc lạ giữ nguyên chuỗi, không có tên khách', () => {
    expect(toMessageView(deposit('la_lam', null), false, opts).deposit).toMatchObject({
      statusLabel: 'la_lam',
      pending: false,
      subtitle: '',
    });
  });

  it('cuộc gọi (D-052) → ô "Cuộc gọi nhỡ từ <tên>" theo nội dung server đặt', () => {
    const v = toMessageView(msg(4, { type: MessageType.Call, payload: null, content: 'Cuộc gọi nhỡ từ Tuấn' }), true, opts);
    expect(v.kind).toBe('call');
    expect(v.text).toBe('Cuộc gọi nhỡ từ Tuấn');
  });

  it('cuộc gọi chưa có nội dung (tin cũ / đang gửi) → "Cuộc gọi nhỡ"', () => {
    expect(toMessageView(msg(5, { type: MessageType.Call, payload: null, content: null }), true, opts).text).toBe('Cuộc gọi nhỡ');
  });

  it.each([MessageType.Location, MessageType.RoomCard, MessageType.Appointment, MessageType.Deposit])(
    'payload hỏng (loại %s) → hiển thị như tin chữ',
    (type) => {
      expect(toMessageView(msg(3, { type, payload: null }), false, opts).kind).toBe('text');
    },
  );
});

describe('buildMessageRows — gộp ảnh đang gửi', () => {
  const image = (id: number, patch: Partial<ChatMessage>): ChatMessage => msg(id, { type: MessageType.Image, content: null, ...patch });
  const group = (...messages: ChatMessage[]) => buildMessageRows(messages, opts).filter((r) => r.message);

  it('một ảnh lỗi → cả nhóm lỗi và nhớ ảnh cần gửi lại', () => {
    const rows = group(
      image(1, {}),
      image(0, { clientMsgId: 'x', local: 'failed', uploadProgress: 40 }),
      image(0, { clientMsgId: 'y', local: 'sending', uploadProgress: 80 }),
    );
    expect(rows).toHaveLength(1);
    expect(rows[0]?.message).toMatchObject({ state: 'failed', retryKeys: ['x'], uploadProgress: 40, messageIds: [1] });
  });

  it('ảnh đang gửi → nhóm đang gửi', () => {
    const rows = group(image(1, {}), image(2, { local: 'sending' }));
    expect(rows[0]?.message).toMatchObject({ state: 'sending', messageId: 2, messageIds: [1, 2] });
  });
});

describe('buildMessageRows — tin đội hỗ trợ (D-048)', () => {
  const support: ConversationListItemDto = {
    ...conv,
    typeId: ConversationType.Support,
    counterpart: { participantId: 9, displayName: 'Khách A', appTypeId: AppType.Customer, isOnline: false },
  };
  const fromStaff = (id: number, sender: number, staff: string): ChatMessage =>
    msg(id, { senderParticipantId: sender, senderAppType: AppType.Admin, senderDisplayName: 'Phòng Tốt Hỗ trợ', senderStaffName: staff });

  it('tin của mình ghi "Bạn", tin đồng nghiệp ghi tên họ', () => {
    const rows = buildMessageRows([fromStaff(1, 7, 'Thu Hà'), fromStaff(2, 8, 'Minh Anh')], {
      conversation: support,
      signedUrls: {},
      admin: true,
      showSenderNames: true,
      viewerParticipantId: 7,
    });
    expect(rows.filter((r) => r.message).map((r) => r.message?.senderName)).toEqual([
      'Bạn · Thu Hà (Phòng Tốt Hỗ trợ)',
      'Minh Anh (Phòng Tốt Hỗ trợ)',
    ]);
  });
});
