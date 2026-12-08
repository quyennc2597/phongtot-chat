<script setup lang="ts">
/**
 * Thẻ phòng (MobileChat.png): ảnh 64px, tên tòa 14/600, địa chỉ 12px, "từ **3.500.000đ** · Còn 1 phòng", link "Xem".
 * Bấm "Xem" → container gọi `pt.openRoom(roomId)` (native mở màn Chi tiết phòng).
 * `replyable` (thẻ ghim phía admin / môi giới): thêm nút "Trả lời" → container trích dẫn tin "Khách đang xem" mới nhất.
 */
import { computed } from 'vue';
import type { RoomCardView } from '../models/view-models';

const props = withDefaults(
  defineProps<{
    room: RoomCardView;
    /** Thẻ ghim đầu hội thoại (khác thẻ trong tin ở khoảng cách ngoài). */
    pinned?: boolean;
    /** Hiện nút "Trả lời" trên thẻ. */
    replyable?: boolean;
  }>(),
  { pinned: false, replyable: false },
);

const emit = defineEmits<{ openRoom: [roomId: string]; reply: [roomId: string] }>();

const price = computed(() => {
  const p = props.room.price;
  return p.startsWith('từ ') ? { prefix: 'từ ', amount: p.slice(3) } : { prefix: '', amount: p };
});
</script>

<template>
  <component :is="'pt-room-card'">
    <article class="card" :class="{ pinned }" :aria-label="'Phòng ' + room.title">
      <div class="thumb">
        <img v-if="room.thumbUrl" :src="room.thumbUrl" alt="" width="64" height="64" loading="lazy" />
        <span v-else aria-hidden="true">[Ảnh tòa nhà]</span>
      </div>
      <div class="info">
        <h3 class="title">{{ room.title }}</h3>
        <p v-if="room.address" class="addr">{{ room.address }}</p>
        <p v-if="price.amount" class="price">
          {{ price.prefix }}<strong>{{ price.amount }}</strong>
          <span v-if="room.availability"> · {{ room.availability }}</span>
        </p>
      </div>
      <button
        v-if="replyable"
        type="button"
        class="view reply"
        :aria-label="'Trả lời về phòng ' + room.title"
        title="Trả lời"
        @click="emit('reply', room.roomId)"
      >
        Trả lời
      </button>
      <button type="button" class="view" :aria-label="'Xem phòng ' + room.title" @click="emit('openRoom', room.roomId)">Xem</button>
    </article>
  </component>
</template>

<style scoped lang="scss">
pt-room-card {
  display: block;
}

.card {
  display: flex;
  gap: var(--pt-space-3);
  align-items: center;
  padding: var(--pt-space-3);
  border: 1px solid var(--pt-border);
  border-radius: var(--pt-radius-card);
  background: var(--pt-surface);
}

.thumb {
  display: flex;
  flex: none;
  align-items: center;
  justify-content: center;
  width: 64px;
  height: 64px;
  overflow: hidden;
  border-radius: var(--pt-radius-tag);
  font-size: 9px;
  color: var(--pt-muted);
  background: repeating-linear-gradient(135deg, var(--pt-placeholder-stripe) 0 6px, var(--pt-bg) 6px 12px);
}

.thumb img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}

.info {
  flex: 1;
  min-width: 0;
}

.title {
  overflow: hidden;
  font-size: var(--pt-fs-body);
  font-weight: var(--pt-fw-semibold);
  white-space: nowrap;
  text-overflow: ellipsis;
}

.addr {
  overflow: hidden;
  font-size: var(--pt-fs-caption);
  color: var(--pt-muted);
  white-space: nowrap;
  text-overflow: ellipsis;
}

.price {
  font-size: var(--pt-fs-caption);
  color: var(--pt-muted);
}

.price strong {
  font-size: var(--pt-fs-sub);
  font-weight: var(--pt-fw-bold);
  color: var(--pt-teal-dark);
}

.view {
  min-width: var(--pt-touch);
  min-height: var(--pt-touch);
  padding: 0 var(--pt-space-2);
  border: 0;
  background: none;
  font-weight: var(--pt-fw-semibold);
  color: var(--pt-teal);
}

.reply {
  color: var(--pt-muted);
}
</style>
