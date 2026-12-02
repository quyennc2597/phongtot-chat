import type { AppType, ConversationType, ParticipantStatus } from '@phongtot/chat-core';

/**
 * Báo cáo quản lý tin nhắn (D-038) — khớp `backend/src/PhongTot.Chat.Repository/Models/ReportDtos.cs`.
 * Ngày `day` dạng "yyyy-MM-dd" theo giờ máy chủ; thời gian chờ / phản hồi tính bằng phút.
 */
export interface CountByKey {
  key: number;
  count: number;
}

export interface CountByText {
  key: string;
  count: number;
}

export interface MessageVolumeDay {
  day: string;
  total: number;
  customer: number;
  broker: number;
  host: number;
  admin: number;
  system: number;
  activeSenders: number;
  newConversations: number;
}

export interface MessageVolumeReport {
  totals: { messages: number; newConversations: number; activeSenders: number; activeConversations: number; recalled: number };
  days: MessageVolumeDay[];
  byTypeId: CountByKey[];
}

export interface SupportAgentRow {
  participantId: number;
  displayName: string;
  firstReplies: number;
  avgFirstReplyMinutes: number | null;
  messagesSent: number;
  resolved: number;
}

export interface SupportReport {
  conversations: number;
  replied: number;
  unreplied: number;
  avgFirstReplyMinutes: number | null;
  medianFirstReplyMinutes: number | null;
  repliedWithin5MinutesPercent: number | null;
  repliedWithin1HourPercent: number | null;
  resolved: number;
  agents: SupportAgentRow[];
}

export interface ResponderRow {
  participantId: number;
  displayName: string;
  appTypeId: AppType;
  received: number;
  replied: number;
  unreplied: number;
  replyRatePercent: number;
  avgFirstReplyMinutes: number | null;
}

export interface ResponderReport {
  received: number;
  replied: number;
  replyRatePercent: number | null;
  avgFirstReplyMinutes: number | null;
  rows: ResponderRow[];
}

export interface BacklogRow {
  conversationId: string;
  typeId: ConversationType;
  contextTitle: string | null;
  lastMessagePreview: string | null;
  lastMessageAt: string;
  waitingMinutes: number;
  senderParticipantId: number;
  senderName: string;
  senderAppTypeId: AppType;
  waitingForParticipantId: number | null;
  waitingForName: string | null;
  waitingForAppTypeId: AppType | null;
}

export interface BacklogReport {
  summary: {
    total: number;
    under1Hour: number;
    from1To4Hours: number;
    from4To24Hours: number;
    over24Hours: number;
    support: number;
    direct: number;
  };
  rows: BacklogRow[];
}

export interface ModerationDay {
  day: string;
  flagged: number;
  hidden: number;
  recalled: number;
  reports: number;
}

export interface ReportedParticipantRow {
  participantId: number;
  displayName: string;
  appTypeId: AppType;
  statusId: ParticipantStatus;
  reports: number;
  hiddenMessages: number;
}

export interface ModerationReport {
  totals: { flagged: number; hidden: number; recalled: number; reports: number; reportsOpen: number; restrictions: number };
  days: ModerationDay[];
  flagReasons: CountByText[];
  reportReasons: CountByKey[];
  topReported: ReportedParticipantRow[];
}

/** Khoảng ngày "yyyy-MM-dd", gồm cả 2 đầu. */
export interface ReportPeriod {
  from: string;
  to: string;
}

