<script setup lang="ts">
/**
 * Danh sách tin (presentational): nhãn ngày, tin hệ thống, bong bóng, thẻ phòng/lịch hẹn/phiếu cọc, dòng "đang nhập".
 * Tự cuộn xuống cuối khi có tin mới (đang ở gần cuối hoặc tin của mình); đang đọc tin cũ → nút "N tin mới". Cuộn lên đỉnh → phát `loadOlder`.
 */
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import PtAppointmentCard from '../appointment-card/PtAppointmentCard.vue';
import type { AppointmentCardVariant } from '../appointment-card/types';
import PtDateChip from '../date-chip/PtDateChip.vue';
import PtDepositCard from '../deposit-card/PtDepositCard.vue';
import PtFlaggedMessage from '../flagged-message/PtFlaggedMessage.vue';
import PtMessageBubble from '../message-bubble/PtMessageBubble.vue';
import type { ImageOpenEvent } from '../message-bubble/types';
import type { MessageRow, MessageView, RoomCardView } from '../models/view-models';
import PtRoomCard from '../room-card/PtRoomCard.vue';
import PtTypingIndicator from '../typing-indicator/PtTypingIndicator.vue';
import type { AppointmentActionEvent } from './types';

const props = withDefaults(
  defineProps<{
    rows: readonly MessageRow[];
    gridColumns?: number;
    withAvatars?: boolean;
    appointmentVariant?: AppointmentCardVariant;
    /** Người xem có quyền xác nhận yêu cầu xem phòng (chủ nhà). */
    canRespond?: boolean;
    typingName?: string | null;
    hasOlder?: boolean;
    /** Admin giám sát: tin có `flagReason` hiện trong khung đỏ với "Ẩn tin nhắn" / "Bỏ qua". */
    moderation?: boolean;
    busyMessageId?: number | null;
    /** Hiện nút "Trả lời" trên tin (tắt khi chỉ xem). */
    replyable?: boolean;
    /** Bố cục thẻ phòng: `detail` (Figma mobile) / `compact`. */
    roomCardLayout?: 'compact' | 'detail';
  }>(),
  {
    gridColumns: 2,
    withAvatars: false,
    appointmentVariant: 'mobile',
    canRespond: false,
    typingName: null,
    hasOlder: false,
    moderation: false,
    busyMessageId: null,
    replyable: false,
    roomCardLayout: 'compact',
  },
);

const emit = defineEmits<{
  /** Bấm "Trả lời" trên một tin. */
  reply: [message: MessageView];
  loadOlder: [];
  retry: [retryKeys: string[]];
  openImage: [event: ImageOpenEvent];
  download: [attachmentId: number];
  openLocation: [messageKey: string];
  openRoom: [event: { roomId: string; buildingId: string | null }];
  /**
   * Bấm link trang tòa nhà / phòng khách đã xem (tin "Khách đang xem" + thẻ của nó). Cha PHẢI xử lý
   * (PtChatThread: web → tab mới; trong app → `nav:building`).
   */
  openPage: [event: { url: string; roomId: string | null; buildingId: string | null }];
  openDeposit: [depositId: string];
  appointmentAction: [event: AppointmentActionEvent];
  hideFlagged: [messageId: number];
  dismissFlagged: [messageId: number];
}>();

defineSlots<{ ptListHeader?: () => unknown }>();

const scroller = ref<HTMLElement | null>(null);
let stickToBottom = true;
let lastTail: string | null = null;
/** Số tin mới của người khác đến khi đang đọc tin cũ (không bám đáy) → hiện nút "Tin mới". */
const unseen = ref(0);

function scrollToBottom(): void {
  const el = scroller.value;
  if (el) {
    el.scrollTop = el.scrollHeight;
  }
  stickToBottom = true;
  unseen.value = 0;
}

/**
 * Đuôi danh sách (khóa dòng cuối + dòng "đang nhập"). Đổi đuôi = có tin mới ở cuối → cuộn xuống nếu đang bám đáy
 * hoặc tin là của mình. Chỉ nạp thêm tin cũ (đầu danh sách) không đổi đuôi → giữ nguyên chỗ đang đọc.
 * Không so số dòng: tin mới đến cùng lúc dòng "đang nhập" biến mất thì số dòng không đổi.
 */
const tail = computed(() => {
  const last = props.rows.at(-1);
  return `${last?.key ?? ''}|${props.typingName ? 1 : 0}`;
});
function followBottom(): void {
  const el = scroller.value;
  if (!el) {
    return;
  }
  const first = lastTail === null;
  const changed = tail.value !== lastTail;
  lastTail = tail.value;
  if (!changed) {
    return;
  }
  const last = props.rows.at(-1)?.message;
  if (first || stickToBottom || last?.mine) {
    scrollToBottom();
  } else if (last && last.kind !== 'system') {
    unseen.value += 1;
  }
}

/** Ảnh / thẻ phòng tải xong làm danh sách cao thêm → nếu đang bám đáy thì kéo xuống tiếp (không để tin cuối bị che). */
function keepBottom(): void {
  if (stickToBottom && scroller.value) {
    scroller.value.scrollTop = scroller.value.scrollHeight;
  }
}
let resize: ResizeObserver | null = null;
onMounted(() => {
  followBottom();
  const el = scroller.value;
  if (!el) {
    return;
  }
  el.addEventListener('load', keepBottom, true); // sự kiện load của <img> không nổi bọt → bắt ở pha capture
  if (typeof ResizeObserver !== 'undefined') {
    resize = new ResizeObserver(keepBottom); // khung soạn tin cao lên (trích dẫn, nhiều dòng) → khung tin thấp lại
    resize.observe(el);
  }
});
onBeforeUnmount(() => {
  scroller.value?.removeEventListener('load', keepBottom, true);
  resize?.disconnect();
});
watch(tail, followBottom, { flush: 'post' });

/** Bấm trích dẫn: cuộn tới tin gốc (nếu đã tải) và tô sáng. Tin gốc quá cũ chưa tải → bấm "Xem tin cũ hơn". */
function jumpTo(messageId: number): void {
  const el = scroller.value?.querySelector<HTMLElement>(`[data-mids~="${messageId}"]`);
  if (!el) {
    return;
  }
  stickToBottom = false;
  el.scrollIntoView({ block: 'center', behavior: 'smooth' });
  el.classList.remove('pt-flash');
  void el.offsetWidth; // khởi động lại animation khi bấm nhiều lần
  el.classList.add('pt-flash');
  setTimeout(() => el.classList.remove('pt-flash'), 1700);
}

/** Thẻ phòng dưới tin "Khách đang xem": "Xem" mở đúng trang khách đã xem; không có link → để container mở phòng. */
function openPageView(room: RoomCardView, roomId: string): void {
  if (room.pageUrl) {
    emit('openPage', { url: room.pageUrl, roomId, buildingId: room.buildingId });
    return;
  }
  emit('openRoom', { roomId, buildingId: room.buildingId });
}

/** Link trên nhãn "Khách đang xem: …" → cùng đường với thẻ phòng bên dưới (app: màn tòa nhà native). */
function openSystemLink(event: MouseEvent, message: MessageView): void {
  const url = message.systemLink;
  if (!url) {
    return;
  }
  event.preventDefault();
  emit('openPage', { url, roomId: message.room?.roomId ?? null, buildingId: message.room?.buildingId ?? null });
}

function onScroll(): void {
  const el = scroller.value;
  if (!el) {
    return;
  }
  stickToBottom = el.scrollHeight - el.scrollTop - el.clientHeight < 80;
  if (stickToBottom) {
    unseen.value = 0;
  }
  if (el.scrollTop < 40 && props.hasOlder) {
    emit('loadOlder');
  }
}
</script>

<template>
  <component :is="'pt-message-list'">
    <div ref="scroller" class="scroller" role="log" aria-live="polite" aria-label="Tin nhắn" tabindex="0" @scroll="onScroll">
      <slot name="ptListHeader" />
      <div v-if="hasOlder" class="older">
        <button type="button" @click="emit('loadOlder')">Xem tin cũ hơn</button>
      </div>
      <template v-for="row in rows" :key="row.key">
        <PtDateChip v-if="row.dateLabel" :label="row.dateLabel" />
        <template v-if="row.message">
          <PtDateChip
            v-if="row.message.kind === 'system'"
            :label="row.message.text ?? ''"
            :system="true"
            :href="row.message.systemLink ?? null"
            @open="openSystemLink($event, row.message)"
          />
          <div v-if="row.message.kind === 'system' && row.message.room" class="card-row page-view">
            <PtRoomCard :room="row.message.room" :layout="roomCardLayout" @open-room="openPageView(row.message.room, $event)" />
          </div>
          <template v-else-if="row.message.kind === 'room'">
            <div v-if="row.message.room" class="card-row" :class="{ mine: row.message.mine }" :data-mids="row.message.messageIds.join(' ')">
              <PtRoomCard
                :room="row.message.room"
                :layout="roomCardLayout"
                @open-room="emit('openRoom', { roomId: $event, buildingId: row.message?.room?.buildingId ?? null })"
              />
              <p class="meta">{{ row.message.time }}</p>
            </div>
          </template>
          <template v-else-if="row.message.kind === 'appointment'">
            <div v-if="row.message.appointment" class="card-row full">
              <PtAppointmentCard
                :appointment="row.message.appointment"
                :variant="appointmentVariant"
                :can-respond="!row.message.mine && canRespond"
                @act="emit('appointmentAction', { appointmentId: row.message?.appointment?.id ?? '', action: $event })"
              />
            </div>
          </template>
          <template v-else-if="row.message.kind === 'deposit'">
            <div v-if="row.message.deposit" class="card-row" :class="{ mine: row.message.mine }">
              <PtDepositCard :deposit="row.message.deposit" @open-deposit="emit('openDeposit', $event)" />
            </div>
          </template>
          <!-- AdminChat.png: tin bị gắn cờ có khung đỏ NGAY trong luồng tin -->
          <PtFlaggedMessage
            v-else-if="moderation && row.message.flagReason && row.message.messageId > 0"
            :id="'flag-' + row.message.messageId"
            class="flagged"
            :reason="row.message.flagReason"
            :busy="busyMessageId === row.message.messageId"
            @hide-message="emit('hideFlagged', row.message?.messageId ?? 0)"
            @dismiss="emit('dismissFlagged', row.message?.messageId ?? 0)"
          >
            <PtMessageBubble :message="row.message" :grid-columns="gridColumns" :with-avatars="withAvatars" />
          </PtFlaggedMessage>
          <PtMessageBubble
            v-else
            :data-mids="row.message.messageIds.join(' ')"
            :message="row.message"
            :grid-columns="gridColumns"
            :with-avatars="withAvatars"
            :replyable="replyable"
            @retry="emit('retry', $event)"
            @open-image="emit('openImage', $event)"
            @download="emit('download', $event)"
            @open-location="emit('openLocation', $event)"
            @reply="emit('reply', $event)"
            @jump-to="jumpTo"
          />
        </template>
      </template>
      <PtTypingIndicator v-if="typingName" :name="typingName ?? ''" />
    </div>
    <button v-if="unseen > 0" type="button" class="new-below" @click="scrollToBottom">
      {{ unseen }} tin mới <span aria-hidden="true">↓</span>
    </button>
  </component>
</template>

<style scoped lang="scss">
pt-message-list {
  position: relative;
  display: flex;
  flex-direction: column;
  min-height: 0;
}

.new-below {
  position: absolute;
  bottom: var(--pt-space-3);
  left: 50%;
  min-height: 36px;
  padding: 0 var(--pt-space-3);
  border: 0;
  border-radius: var(--pt-radius-chip);
  background: var(--pt-teal);
  box-shadow: var(--pt-shadow-card);
  font-size: var(--pt-fs-caption);
  font-weight: 600;
  color: var(--pt-on-accent);
  transform: translateX(-50%);
  cursor: pointer;
}

.scroller {
  display: flex;
  flex: 1;
  flex-direction: column;
  gap: var(--pt-space-3);
  min-height: 0;
  padding: var(--pt-space-3) var(--pt-space-4) var(--pt-space-4);
  overflow-y: auto;
  overscroll-behavior: contain;
}

.older {
  display: flex;
  justify-content: center;
}

.older button {
  position: relative;
  min-height: 36px;
  padding: 0 var(--pt-space-3);
  border: 1px solid var(--pt-border);
  border-radius: var(--pt-radius-chip);
  background: var(--pt-surface);
  font-size: var(--pt-fs-caption);
  color: var(--pt-muted-2);
}

.older button::after {
  /* vùng chạm ≥ 44px, giữ kích thước hiển thị như mockup */
  position: absolute;
  inset: -6px -2px;
  content: '';
}

.card-row {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  max-width: min(100%, 450px);
}

.card-row.page-view {
  align-self: center;
  width: min(360px, 100%);
}

.card-row.full {
  max-width: 100%;
}

.card-row.mine {
  align-self: flex-end;
  align-items: flex-end;
}

.card-row pt-room-card {
  width: 100%;
}

.flagged {
  max-width: min(100%, 560px);
}

pt-message-bubble {
  display: block;
  border-radius: 12px;
}

/* Bấm trích dẫn → tô sáng tin gốc trong 1,6 giây. */
.pt-flash {
  animation: pt-flash 1.6s ease-out;
}

@keyframes pt-flash {
  0%,
  35% {
    background: var(--pt-highlight);
  }

  100% {
    background: transparent;
  }
}

@media (prefers-reduced-motion: reduce) {
  .pt-flash {
    animation: none;
    background: var(--pt-highlight);
  }
}

.meta {
  margin-top: 4px;
  font-size: var(--pt-fs-time);
  color: var(--pt-muted);
}
</style>
