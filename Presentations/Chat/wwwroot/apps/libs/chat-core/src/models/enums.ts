/**
 * Enum khớp `Core/Hdy.Core.Common/Enums/Enums.cs` — JSON là SỐ.
 * Dùng object `as const` + union số để template dùng được và không sinh code enum.
 * TODO(api-client): thay bằng enum do NSwag sinh khi chạy `npm run gen:api`.
 */
export const AppType = { Customer: 1, Broker: 2, Host: 3, Admin: 4 } as const;
export type AppType = (typeof AppType)[keyof typeof AppType];

export const ConversationType = { Direct: 1, Support: 2 } as const;
export type ConversationType = (typeof ConversationType)[keyof typeof ConversationType];

export const ConversationStatus = { Open: 1, Resolved: 2, Locked: 3 } as const;
export type ConversationStatus = (typeof ConversationStatus)[keyof typeof ConversationStatus];

export const ContextType = { None: 0, Room: 1, Building: 2, Appointment: 3, Deposit: 4 } as const;
export type ContextType = (typeof ContextType)[keyof typeof ContextType];

export const MessageType = {
  Text: 1,
  Image: 2,
  Video: 3,
  File: 4,
  Location: 5,
  RoomCard: 6,
  Appointment: 7,
  Deposit: 8,
  System: 9,
  /** D-052: "Cuộc gọi nhỡ từ <tên>" — ghi nhận thao tác bấm Gọi khi số điện thoại đang ẩn; server tự đặt nội dung. */
  Call: 10,
} as const;
export type MessageType = (typeof MessageType)[keyof typeof MessageType];

export const MessageStatus = { Sent: 1, HiddenByAdmin: 2, DeletedBySender: 3 } as const;
export type MessageStatus = (typeof MessageStatus)[keyof typeof MessageStatus];

export const ParticipantStatus = { Active: 1, Restricted: 2, Banned: 3 } as const;
export type ParticipantStatus = (typeof ParticipantStatus)[keyof typeof ParticipantStatus];

export const ReportReason = { Spam: 1, Abusive: 2, Scam: 3, OffPlatformPayment: 4, Other: 5 } as const;
export type ReportReason = (typeof ReportReason)[keyof typeof ReportReason];

/** Tên app dạng chuỗi dùng cho `?app=`, header `X-App-Type`, bridge. */
export type AppKey = 'customer' | 'broker' | 'host' | 'admin';

export const APP_KEY_TO_TYPE: Readonly<Record<AppKey, AppType>> = {
  customer: AppType.Customer,
  broker: AppType.Broker,
  host: AppType.Host,
  admin: AppType.Admin,
};

export function parseAppKey(value: string | null | undefined): AppKey | null {
  return value === 'customer' || value === 'broker' || value === 'host' || value === 'admin' ? value : null;
}
