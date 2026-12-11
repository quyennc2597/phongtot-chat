import { ChatApiService } from '../api/chat-api.service';
import { inject } from '../di';
import { formatPriceFrom } from '../format';
import { ContextType, type ConversationListItemDto, MessageType } from '../models';
import { signal } from '../reactivity';
import type { RoomCardView } from '../view/view-models';
import { toMessageView } from '../view/view-mappers';
import { MessageStore } from './message.store';

/**
 * PHÒNG CỦA HỘI THOẠI — dùng chung cho web chat, WebView và admin (một nguồn, sửa một chỗ).
 * Thứ tự ưu tiên: dữ liệu pfr-api trực tiếp (`GET /api/conversations/{id}/room`, giá/ảnh mới nhất)
 * → thẻ phòng mới nhất trong hội thoại (đúng phòng ngữ cảnh) → dựng tối thiểu từ ngữ cảnh.
 */
export class ConversationRoomStore {
  private readonly api = inject(ChatApiService);
  private readonly messages = inject(MessageStore);

  /** Khoá `${conversationId}|${contextId}` → phòng lấy từ pfr-api. */
  private readonly live = signal<Readonly<Record<string, RoomCardView>>>({});
  private readonly requested = new Set<string>();

  /** Gọi khi mở hội thoại (trong effect): chỉ gọi pfr-api một lần cho mỗi cặp hội thoại + phòng. */
  ensure(conv: ConversationListItemDto | null): void {
    const key = liveKey(conv);
    if (!conv || !key || this.requested.has(key)) {
      return;
    }
    this.requested.add(key);
    this.api
      .getConversationRoom(conv.id)
      .then((r) =>
        this.live.update((m) => ({
          ...m,
          [key]: {
            roomId: r.roomId,
            buildingId: r.buildingId,
            title: r.roomTitle ? `${r.buildingName} · ${r.roomTitle}` : r.buildingName,
            buildingName: r.buildingName,
            roomTitle: r.roomTitle ?? null,
            address: r.address ?? '',
            price: formatPriceFrom(r.priceFrom),
            availability: r.availableRooms ? `Còn ${r.availableRooms} phòng` : '',
            thumbUrl: r.thumbUrl,
            tags: r.tags,
            pageUrl: r.pageUrl ?? null,
          },
        })),
      )
      // pfr-api lỗi / phòng không còn → giữ thẻ phòng / ngữ cảnh đã lưu; cho phép thử lại lần mở sau.
      .catch(() => this.requested.delete(key));
  }

  /** Đọc trong computed(): phụ thuộc signal phòng trực tiếp + tin nhắn của hội thoại. */
  roomOf(conversationId: string, conv: ConversationListItemDto | null): RoomCardView | null {
    const key = liveKey(conv);
    const live = key ? this.live()[key] : undefined;
    if (live) {
      return live;
    }
    const list = this.messages.messagesOf(conversationId);
    for (let i = list.length - 1; i >= 0; i--) {
      const m = list[i];
      if (m?.type === MessageType.RoomCard) {
        const v = toMessageView(m, false, { conversation: conv, signedUrls: {} });
        if (v.room && (!conv?.contextId || v.room.roomId === conv.contextId)) {
          return v.room;
        }
      }
    }
    if (conv?.contextTypeId === ContextType.Room && conv.contextId) {
      return {
        roomId: conv.contextId,
        buildingId: null,
        title: conv.contextTitle ?? 'Phòng',
        address: '',
        price: '',
        availability: '',
        thumbUrl: null,
        tags: [],
      };
    }
    return null;
  }
}

function liveKey(conv: ConversationListItemDto | null): string | null {
  return conv && (conv.contextTypeId === ContextType.Room || conv.contextTypeId === ContextType.Building) && conv.contextId
    ? `${conv.id}|${conv.contextId}`
    : null;
}
