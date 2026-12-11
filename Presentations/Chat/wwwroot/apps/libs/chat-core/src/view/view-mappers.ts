import { formatFileSize, formatMoney, formatPriceFrom } from '../format/money';
import { initialsOf, presenceLine, roleKind, roleLabel, shortName } from '../format/names';
import { dayKey, formatAppointmentTime, formatClock, formatDayChip, formatDuration, formatListTime } from '../format/time';
import {
  AppType,
  type ChatMessage,
  type ConversationListItemDto,
  type MessageReplyDto,
  MessageStatus,
  MessageType,
  parsePayload,
} from '../models';
import {
  type AppointmentStatusKind,
  type AssigneeView,
  type ConversationHeaderView,
  type ConversationItemView,
  type DepositView,
  type ImageTileView,
  type MessageRow,
  type MessageView,
  type ReplyQuoteView,
  type RoomCardView,
} from './view-models';

const IMAGE_GROUP_WINDOW_MS = 2 * 60 * 1000;

export interface ConversationViewOptions {
  now?: Date;
  /** Góc nhìn admin: nhãn "Khách" thay vì "Khách thuê", nhãn môi giới màu vàng. */
  admin?: boolean;
}

export function toConversationItemView(c: ConversationListItemDto, opts: ConversationViewOptions = {}): ConversationItemView {
  const cp = c.counterpart;
  const preview = c.lastMessagePreview ?? '';
  return {
    id: c.id,
    name: cp.displayName,
    initials: initialsOf(cp.displayName, cp.appTypeId),
    avatarUrl: cp.avatarUrl ?? null,
    role: roleKind(cp.appTypeId),
    roleLabel: roleLabel(cp.appTypeId, opts.admin ?? false),
    online: cp.isOnline,
    time: formatListTime(c.lastMessageAt, opts.now ?? new Date()),
    context: c.contextTitle ?? null,
    preview: c.lastMessageIsMine && preview ? `Bạn: ${preview}` : preview,
    unread: c.unreadCount,
    flagged: c.isFlagged,
    assignee: opts.admin ? assigneeOf(c) : null,
  };
}

/** Nhãn người đang xử lý (chỉ admin, D-046): "Chưa ai nhận" / "Đang xử lý: Bạn" / "Đang xử lý: Thu Hà". */
export function assigneeOf(c: ConversationListItemDto): AssigneeView | null {
  switch (c.assignment) {
    case 'unassigned':
      return { kind: 'unassigned', label: 'Chưa ai nhận' };
    case 'mine':
      return { kind: 'mine', label: 'Đang xử lý: Bạn' };
    case 'others':
      return { kind: 'others', label: `Đang xử lý: ${c.assignedAdminName?.trim() || 'nhân viên khác'}` };
    default:
      return null;
  }
}

/** Tin có phải "của mình" theo góc nhìn người xem. */
export function isMine(m: ChatMessage, conv: ConversationListItemDto | null, monitor = false): boolean {
  if (monitor) {
    return conv?.secondParty ? m.senderParticipantId === conv.secondParty.participantId : false;
  }
  if (m.localOrigin) {
    return true;
  }
  if (m.type === MessageType.System || !conv) {
    return false;
  }
  if (conv.counterpart.appTypeId === AppType.Admin) {
    // Hội thoại hỗ trợ (góc nhìn người dùng): tin không phải của Hỗ trợ là của mình.
    return m.senderAppType !== AppType.Admin;
  }
  return m.senderParticipantId !== null && m.senderParticipantId !== conv.counterpart.participantId;
}

export interface MessageRowOptions {
  conversation: ConversationListItemDto | null;
  signedUrls: Readonly<Record<string, string>>;
  /** participantId → lastReadMessageId của hội thoại này. */
  readStates?: Readonly<Record<number, number>>;
  now?: Date;
  /** Hiện tên người gửi phía trên bong bóng người khác (admin, chủ nhà). */
  showSenderNames?: boolean;
  /** Góc nhìn admin (nhãn "Bạn · Thu Hà (Phòng Tốt Hỗ trợ)"). */
  admin?: boolean;
  /** Admin giám sát (chỉ đọc): bên phải là secondParty. */
  monitor?: boolean;
  /** Participant người đang xem: tin đội hỗ trợ của người khác ghi tên họ, không ghi "Bạn" (D-048). */
  viewerParticipantId?: number | null;
}

function appointmentKind(status: string): AppointmentStatusKind {
  const s = status.toLowerCase();
  if (s.includes('confirm') || s === 'accepted' || s === 'approved') return 'confirmed';
  if (s.includes('request') || s.includes('pending') || s === 'new') return 'requested';
  return 'other';
}

function depositView(id: string, roomTitle: string, amount: number, status: string, customerName: string | null | undefined): DepositView {
  const s = status.toLowerCase();
  const map: Record<string, string> = {
    pending_host: 'Chờ chủ nhà xác nhận',
    pending: 'Chờ xác nhận',
    confirmed: 'Đã xác nhận',
    paid: 'Đã thanh toán',
    cancelled: 'Đã huỷ',
    refunded: 'Đã hoàn cọc',
  };
  return {
    id,
    title: `Phiếu đặt cọc · ${roomTitle}`,
    subtitle: customerName ? `khách ${customerName}` : '',
    amount: formatMoney(amount),
    statusLabel: map[s] ?? status,
    pending: s.startsWith('pending'),
  };
}

function baseView(m: ChatMessage, mine: boolean): MessageView {
  return {
    key: m.clientMsgId,
    messageId: m.id,
    kind: 'text',
    mine,
    senderName: null,
    senderRole: null,
    senderRoleLabel: '',
    senderInitials: null,
    text: m.content,
    time: formatClock(m.createdAt),
    state: m.local,
    seen: false,
    images: [],
    video: null,
    file: null,
    room: null,
    appointment: null,
    deposit: null,
    location: null,
    uploadProgress: m.uploadProgress,
    flagReason: m.flagReason,
    retryKeys: m.local === 'failed' ? [m.clientMsgId] : [],
    messageIds: m.id > 0 ? [m.id] : [],
    replyTo: m.replyTo ? toReplyQuote(m.replyTo) : null,
  };
}

/** Trích dẫn tin được trả lời (bong bóng + ô soạn tin). */
export function toReplyQuote(r: MessageReplyDto): ReplyQuoteView {
  return {
    messageId: r.id,
    senderName: r.senderDisplayName ?? 'Tin nhắn',
    preview: r.unavailable ? 'Tin nhắn không còn hiển thị' : r.preview || '[Tin nhắn]',
    unavailable: r.unavailable,
  };
}

/** Tin cuộc gọi (D-052): server đặt nội dung "Cuộc gọi nhỡ từ <tên>"; tin cũ / tin đang gửi chưa có → "Cuộc gọi nhỡ". */
export function missedCallText(content: string | null | undefined): string {
  return content?.trim() || 'Cuộc gọi nhỡ';
}

/** Tên người gửi khi trích dẫn tin hệ thống (khớp server: MessageRepository.ToReply). */
const SYSTEM_SENDER = 'Hệ thống';

/** Tạo trích dẫn từ một tin trong store (khi bấm "Trả lời") — dùng cho ô soạn tin và tin gửi đi. */
export function replyRefOf(m: ChatMessage): MessageReplyDto {
  const preview =
    m.type === MessageType.Text || m.type === MessageType.System
      ? (m.content ?? '')
      : m.type === MessageType.Call
        ? `[${missedCallText(m.content)}]`
        : (TYPE_PREVIEW[m.type] ?? '[Tin nhắn]');
  return {
    id: m.id,
    senderDisplayName:
      m.type === MessageType.System ? SYSTEM_SENDER : m.senderAppType === AppType.Admin ? 'Phòng Tốt Hỗ trợ' : m.senderDisplayName,
    typeId: m.type,
    preview: preview.length > 200 ? preview.slice(0, 200) : preview,
    unavailable: m.status !== MessageStatus.Sent,
  };
}

const TYPE_PREVIEW: Partial<Record<MessageType, string>> = {
  [MessageType.Image]: '[Ảnh]',
  [MessageType.Video]: '[Video]',
  [MessageType.File]: '[Tệp]',
  [MessageType.Location]: '[Vị trí]',
  [MessageType.RoomCard]: '[Thẻ phòng]',
  [MessageType.Appointment]: '[Lịch hẹn]',
  [MessageType.Deposit]: '[Phiếu đặt cọc]',
  [MessageType.Call]: '[Cuộc gọi nhỡ]',
};

function imageTile(m: ChatMessage, signed: Readonly<Record<string, string>>, index: number): ImageTileView {
  const p = parsePayload(m.type, m.payload);
  const key = p.kind === 'attachment' ? p.data.key : m.clientMsgId;
  const url =
    p.kind === 'attachment' ? (signed[p.data.thumbKey ?? p.data.key] ?? signed[p.data.key] ?? m.localPreviewUrl) : m.localPreviewUrl;
  return { key, url: url ?? null, alt: `Ảnh ${index + 1}` };
}

/** Link trong payload tin hệ thống (`{"pageUrl":"https://..."}`), chỉ nhận http(s). */
export function systemLinkOf(payload: string | null | undefined): string | null {
  if (!payload) {
    return null;
  }
  try {
    const json: unknown = JSON.parse(payload);
    const url = json && typeof json === 'object' ? (json as Record<string, unknown>)['pageUrl'] : null;
    if (typeof url !== 'string') {
      return null;
    }
    const u = new URL(url);
    return u.protocol === 'https:' || u.protocol === 'http:' ? u.toString() : null;
  } catch {
    return null;
  }
}

/**
 * Thẻ phòng nhỏ trong tin "Khách đang xem" (payload `{"pageUrl","room":{...}}` — server chụp thông tin phòng / tòa nhà lúc khách bấm chat).
 * Không có `room` hoặc sai kiểu → null (chỉ hiện dòng chữ).
 */
export function systemRoomOf(payload: string | null | undefined, pageUrl: string | null = null): RoomCardView | null {
  if (!payload) {
    return null;
  }
  try {
    const json: unknown = JSON.parse(payload);
    const r = json && typeof json === 'object' ? (json as Record<string, unknown>)['room'] : null;
    if (!r || typeof r !== 'object') {
      return null;
    }
    const o = r as Record<string, unknown>;
    const str = (k: string): string | null => (typeof o[k] === 'string' ? (o[k] as string) : null);
    const num = (k: string): number | null => (typeof o[k] === 'number' ? (o[k] as number) : null);
    const id = str('id');
    const buildingName = str('buildingName');
    if (!id || !buildingName) {
      return null;
    }
    const roomTitle = str('roomTitle');
    const available = num('availableRooms');
    const thumb = str('thumbUrl');
    return {
      roomId: id,
      buildingId: str('buildingId'),
      title: roomTitle ? `${buildingName} · ${roomTitle}` : buildingName,
      buildingName,
      roomTitle,
      address: str('address') ?? '',
      price: formatPriceFrom(num('priceFrom')),
      availability: available ? `Còn ${available} phòng` : '',
      thumbUrl: thumb && /^https?:\/\//i.test(thumb) ? thumb : null,
      tags: [],
      pageUrl,
    };
  } catch {
    return null;
  }
}

export function toMessageView(m: ChatMessage, mine: boolean, opts: MessageRowOptions): MessageView {
  const v = baseView(m, mine);
  const now = opts.now ?? new Date();
  if (m.status !== MessageStatus.Sent && !opts.admin) {
    return { ...v, kind: 'hidden', text: m.status === MessageStatus.HiddenByAdmin ? 'Tin nhắn đã bị ẩn' : 'Tin nhắn đã bị thu hồi' };
  }
  const p = parsePayload(m.type, m.payload);
  switch (m.type) {
    case MessageType.Text:
      return v;
    case MessageType.System: {
      const systemLink = systemLinkOf(m.payload);
      return { ...v, kind: 'system', systemLink, room: systemRoomOf(m.payload, systemLink) };
    }
    case MessageType.Image:
      return { ...v, kind: 'images', images: [imageTile(m, opts.signedUrls, 0)] };
    case MessageType.Video: {
      const thumbKey = p.kind === 'attachment' ? p.data.thumbKey : null;
      return {
        ...v,
        kind: 'video',
        video: {
          posterUrl: (thumbKey ? opts.signedUrls[thumbKey] : undefined) ?? null,
          duration: formatDuration(p.kind === 'attachment' ? p.data.durationSec : null),
        },
      };
    }
    case MessageType.File:
      return {
        ...v,
        kind: 'file',
        file:
          p.kind === 'attachment'
            ? {
                attachmentId: p.data.attachmentId,
                name: p.data.fileName ?? 'Tệp',
                size: formatFileSize(p.data.size),
                mime: p.data.mime ?? 'application/octet-stream',
              }
            : { attachmentId: 0, name: 'Tệp', size: '', mime: 'application/octet-stream' },
      };
    case MessageType.Location:
      return p.kind === 'location'
        ? { ...v, kind: 'location', location: { label: p.data.address ?? 'Vị trí đã chia sẻ', lat: p.data.lat, lng: p.data.lng } }
        : v;
    case MessageType.RoomCard:
      return p.kind === 'room'
        ? {
            ...v,
            kind: 'room',
            room: {
              roomId: p.data.roomId,
              buildingId: p.data.buildingId ?? null,
              title: p.data.roomTitle ? `${p.data.buildingName} · ${p.data.roomTitle}` : p.data.buildingName,
              buildingName: p.data.buildingName,
              roomTitle: p.data.roomTitle ?? null,
              address: p.data.address ?? '',
              price: formatPriceFrom(p.data.priceFrom),
              availability: p.data.availableRooms ? `Còn ${p.data.availableRooms} phòng` : '',
              thumbUrl: p.data.thumbUrl ?? null,
              tags: Array.isArray(p.data.tags) ? p.data.tags.filter((t): t is string => typeof t === 'string') : [],
            },
          }
        : v;
    case MessageType.Appointment:
      if (p.kind !== 'appointment') return v;
      {
        const kind = appointmentKind(p.data.status);
        return {
          ...v,
          kind: 'appointment',
          appointment: {
            id: p.data.appointmentId,
            status: kind,
            title: kind === 'confirmed' ? 'Lịch xem phòng đã xác nhận' : kind === 'requested' ? 'Yêu cầu xem phòng' : 'Lịch xem phòng',
            subtitle: [formatAppointmentTime(p.data.time, now), p.data.place].filter((x) => x).join(' · '),
          },
        };
      }
    case MessageType.Call:
      return { ...v, kind: 'call', text: missedCallText(m.content) };
    case MessageType.Deposit:
      return p.kind === 'deposit'
        ? {
            ...v,
            kind: 'deposit',
            deposit: depositView(p.data.depositId, p.data.roomTitle, p.data.amount, p.data.status, p.data.customerName),
          }
        : v;
    default:
      return v;
  }
}

function senderOf(m: ChatMessage): string {
  return `${m.senderParticipantId ?? 'local'}|${m.senderAppType ?? ''}`;
}

/**
 * Dựng danh sách dòng hiển thị: chèn nhãn ngày, gộp ảnh liền nhau (cùng người, ≤ 2 phút) thành lưới,
 * gắn tên người gửi đầu chuỗi, đánh dấu "Đã xem" ở tin cuối cùng của mình đã được đọc.
 */
export function buildMessageRows(messages: readonly ChatMessage[], opts: MessageRowOptions): MessageRow[] {
  const now = opts.now ?? new Date();
  const conv = opts.conversation;
  const rows: MessageRow[] = [];
  let lastDay = '';
  let prev: ChatMessage | null = null;
  let current: MessageView | null = null;

  const counterpartRead = conv && opts.readStates ? (opts.readStates[conv.counterpart.participantId] ?? 0) : 0;

  for (const m of messages) {
    const mine = isMine(m, conv, opts.monitor ?? false);
    const day = dayKey(m.createdAt);
    if (day !== lastDay) {
      rows.push({ key: `d-${day}`, dateLabel: formatDayChip(m.createdAt, now), message: null });
      lastDay = day;
      prev = null;
      current = null;
    }

    // Gộp ảnh vào lưới của tin trước.
    if (
      m.type === MessageType.Image &&
      m.status === MessageStatus.Sent &&
      current?.kind === 'images' &&
      m.replyTo === null &&
      prev?.type === MessageType.Image &&
      senderOf(prev) === senderOf(m) &&
      Date.parse(m.createdAt) - Date.parse(prev.createdAt) <= IMAGE_GROUP_WINDOW_MS
    ) {
      const group: MessageView = current;
      group.images = [...group.images, imageTile(m, opts.signedUrls, group.images.length)];
      group.time = formatClock(m.createdAt);
      group.messageId = Math.max(group.messageId, m.id);
      if (m.id > 0) {
        group.messageIds = [...group.messageIds, m.id];
      }
      if (m.local === 'failed') {
        group.state = 'failed';
        group.retryKeys = [...group.retryKeys, m.clientMsgId];
      } else if (m.local === 'sending' && group.state !== 'failed') {
        group.state = 'sending';
      }
      if (m.uploadProgress !== null) {
        group.uploadProgress = Math.min(group.uploadProgress ?? 100, m.uploadProgress);
      }
      prev = m;
      continue;
    }

    const view = toMessageView(m, mine, { ...opts, now });
    const startsRun = !prev || senderOf(prev) !== senderOf(m) || prev.type === MessageType.System;
    if (startsRun && view.kind !== 'system') {
      if (!mine && opts.showSenderNames) {
        view.senderName =
          m.senderAppType === AppType.Admin
            ? (m.senderDisplayName ?? 'Phòng Tốt Hỗ trợ')
            : shortName(m.senderDisplayName) || m.senderDisplayName;
        view.senderRole = roleKind(m.senderAppType);
        view.senderRoleLabel = roleLabel(m.senderAppType, opts.admin ?? false);
        view.senderInitials = initialsOf(m.senderDisplayName, m.senderAppType);
      } else if (mine && opts.admin && m.senderStaffName) {
        // Cùng phía "Phòng Tốt Hỗ trợ" (bên phải); chỉ tin của chính mình mới ghi "Bạn".
        const byColleague = !!opts.viewerParticipantId && !m.localOrigin && m.senderParticipantId !== opts.viewerParticipantId;
        view.senderName = byColleague ? `${m.senderStaffName} (Phòng Tốt Hỗ trợ)` : `Bạn · ${m.senderStaffName} (Phòng Tốt Hỗ trợ)`;
      }
    }
    rows.push({ key: m.clientMsgId, dateLabel: null, message: view });
    current = view;
    prev = m;
  }

  // "Đã xem": tin cuối cùng của mình có id ≤ lastRead của người kia.
  if (counterpartRead > 0) {
    for (let i = rows.length - 1; i >= 0; i--) {
      const v = rows[i]?.message;
      if (v?.mine && v.messageId > 0) {
        v.seen = v.messageId <= counterpartRead;
        break;
      }
    }
  }
  return rows;
}

/** Danh sách key ảnh/tệp đã gửi trong hội thoại (cột phải "Ảnh và tệp đã gửi"). */
export function collectMedia(messages: readonly ChatMessage[], signed: Readonly<Record<string, string>>): ImageTileView[] {
  const out: ImageTileView[] = [];
  for (const m of messages) {
    if ((m.type === MessageType.Image || m.type === MessageType.Video) && m.status === MessageStatus.Sent) {
      out.push(imageTile(m, signed, out.length));
    }
  }
  return out.reverse();
}

/**
 * Header hội thoại dùng chung (một chỗ quyết định tên / ảnh / vai trò / dòng trạng thái).
 * `monitor`: admin giám sát — tiêu đề cặp "A ↔ B", dòng phụ "Giám sát · chỉ đọc".
 */
export function toConversationHeaderView(
  conv: ConversationListItemDto | null,
  opts: { admin?: boolean; monitor?: boolean } = {},
): ConversationHeaderView {
  const cp = conv?.counterpart ?? null;
  if (!conv || !cp) {
    return { title: 'Đang tải…', initials: '', avatarUrl: null, role: null, roleLabel: null, online: false, subtitle: '' };
  }
  const base = {
    initials: initialsOf(cp.displayName, cp.appTypeId),
    avatarUrl: cp.avatarUrl ?? null,
    role: roleKind(cp.appTypeId),
  };
  if (opts.monitor) {
    const title = conv.secondParty ? `${cp.displayName} ↔ ${conv.secondParty.displayName}` : cp.displayName;
    return { ...base, title, roleLabel: null, online: false, subtitle: 'Giám sát · chỉ đọc' };
  }
  return {
    ...base,
    title: cp.displayName,
    roleLabel: opts.admin ? roleLabel(cp.appTypeId, true) || null : null,
    online: cp.isOnline,
    subtitle: presenceLine(cp.appTypeId, cp.isOnline),
  };
}
