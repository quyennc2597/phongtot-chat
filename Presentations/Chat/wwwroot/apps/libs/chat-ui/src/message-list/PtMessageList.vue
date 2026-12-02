<script setup lang="ts">
/**
 * Danh sách tin (presentational): nhãn ngày, tin hệ thống, bong bóng, thẻ phòng/lịch hẹn/phiếu cọc, dòng "đang nhập".
 * Tự cuộn xuống cuối khi có tin mới nếu người dùng đang ở gần cuối; cuộn lên đỉnh → phát `loadOlder`.
 */
import { computed, onMounted, ref, watch } from 'vue';
import PtAppointmentCard from '../appointment-card/PtAppointmentCard.vue';
import type { AppointmentCardVariant } from '../appointment-card/types';
import PtDateChip from '../date-chip/PtDateChip.vue';
import PtDepositCard from '../deposit-card/PtDepositCard.vue';
import PtFlaggedMessage from '../flagged-message/PtFlaggedMessage.vue';
import PtMessageBubble from '../message-bubble/PtMessageBubble.vue';
import type { ImageOpenEvent } from '../message-bubble/types';
import type { MessageRow, MessageView } from '../models/view-models';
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
  openDeposit: [depositId: string];
  appointmentAction: [event: AppointmentActionEvent];
  hideFlagged: [messageId: number];
  dismissFlagged: [messageId: number];
}>();

defineSlots<{ ptListHeader?: () => unknown }>();

const scroller = ref<HTMLElement | null>(null);
let stickToBottom = true;
let lastCount = 0;

/** Số dòng hiển thị (tin + dòng "đang nhập") — đổi thì sau khi vẽ xong cuộn xuống đáy nếu đang bám đáy (thay afterRenderEffect). */
const renderedCount = computed(() => props.rows.length + (props.typingName ? 1 : 0));
function followBottom(count: number): void {
  const el = scroller.value;
  if (!el) {
    return;
  }
  if (count !== lastCount && (stickToBottom || lastCount === 0)) {
    el.scrollTop = el.scrollHeight;
  }
  lastCount = count;
}
onMounted(() => followBottom(renderedCount.value));
watch(renderedCount, followBottom, { flush: 'post' });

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

function onScroll(): void {
  const el = scroller.value;
  if (!el) {
    return;
  }
  stickToBottom = el.scrollHeight - el.scrollTop - el.clientHeight < 80;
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
          <PtDateChip v-if="row.message.kind === 'system'" :label="row.message.text ?? ''" :system="true" />
          <template v-else-if="row.message.kind === 'room'">
            <div v-if="row.message.room" class="card-row" :class="{ mine: row.message.mine }" :data-mids="row.message.messageIds.join(' ')">
              <PtRoomCard
                :room="row.message.room"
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
  </component>
</template>

<style scoped lang="scss">
pt-message-list {
  display: flex;
  flex-direction: column;
  min-height: 0;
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
