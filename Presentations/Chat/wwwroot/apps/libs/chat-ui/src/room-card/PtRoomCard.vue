<script setup lang="ts">
/**
 * Thẻ phòng (MobileChat.png): ảnh 64px, tên tòa 14/600, địa chỉ 12px, "từ **3.500.000đ** · Còn 1 phòng", link "Xem".
 * Bấm "Xem" → container gọi `pt.openRoom(roomId)` (native mở màn Chi tiết phòng).
 * `replyable` (thẻ ghim phía admin / môi giới): thêm nút "Trả lời" → container trích dẫn tin "Khách đang xem" mới nhất.
 * `layout="detail"` (Figma "Phòngtốt for Renter" → "thẻ danh sách phòng"): ô mã phòng + ID, tên tòa nhà, địa chỉ,
 * kẻ đứt, ảnh 100px + bảng Trạng thái / Giá. Bấm cả thẻ → mở phòng.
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
    layout?: 'compact' | 'detail';
  }>(),
  { pinned: false, replyable: false, layout: 'compact' },
);

const emit = defineEmits<{ openRoom: [roomId: string]; reply: [roomId: string] }>();

const price = computed(() => {
  const p = props.room.price;
  return p.startsWith('từ ') ? { prefix: 'từ ', amount: p.slice(3) } : { prefix: '', amount: p };
});

/** Bố cục detail: tách tên tòa / mã phòng (dữ liệu cũ chỉ có `title` "Tòa · Phòng"). */
const names = computed(() => {
  const r = props.room;
  if (r.buildingName !== undefined) return { building: r.buildingName, code: r.roomTitle ?? null };
  const i = r.title.lastIndexOf(' · ');
  return i > 0 ? { building: r.title.slice(0, i), code: r.title.slice(i + 3) } : { building: r.title, code: null };
});
</script>

<template>
  <component :is="'pt-room-card'">
    <article v-if="layout === 'detail'" class="detail" :class="{ pinned }" :aria-label="'Phòng ' + room.title">
      <button type="button" class="d-open" :aria-label="'Xem phòng ' + room.title" @click="emit('openRoom', room.roomId)">
        <span class="d-top">
          <span v-if="names.code" class="d-code">
            <span class="d-code-name">{{ names.code }}</span>
            <span class="d-code-id">ID: {{ room.roomId }}</span>
          </span>
          <span class="d-head">
            <span class="d-building">{{ names.building }}</span>
            <span v-if="room.address" class="d-addr">{{ room.address }}</span>
          </span>
        </span>
        <span class="d-rule" aria-hidden="true"></span>
        <span class="d-bottom">
          <span class="d-thumb">
            <img v-if="room.thumbUrl" :src="room.thumbUrl" alt="" width="100" height="100" loading="lazy" />
          </span>
          <span class="d-rows">
            <span v-if="room.availability" class="d-row">
              <span class="d-label">Trạng thái</span>
              <span class="d-value status">{{ room.availability }}</span>
            </span>
            <span v-if="price.amount" class="d-row">
              <span class="d-label">Giá</span>
              <span class="d-value">{{ price.prefix }}{{ price.amount }}</span>
            </span>
            <span v-if="room.tags.length > 0" class="d-row">
              <span class="d-label">Nổi bật</span>
              <span class="d-value">{{ room.tags.join(' - ') }}</span>
            </span>
          </span>
        </span>
      </button>
      <button
        v-if="replyable"
        type="button"
        class="d-reply"
        :aria-label="'Trả lời về phòng ' + room.title"
        @click="emit('reply', room.roomId)"
      >
        Trả lời
      </button>
    </article>
    <article v-else class="card" :class="{ pinned }" :aria-label="'Phòng ' + room.title">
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

/* ---- layout="detail" (Figma "thẻ danh sách phòng", 361 × 188) ---- */
.detail {
  display: flex;
  flex-direction: column;
  padding: var(--pt-space-2);
  border-radius: var(--pt-space-2);
  background: var(--pt-surface);
}

.d-open {
  display: flex;
  flex-direction: column;
  gap: var(--pt-space-2);
  width: 100%;
  padding: 0;
  border: 0;
  text-align: left;
  font-family: Roboto, var(--pt-font-body);
  background: none;
}

.d-top,
.d-bottom {
  display: flex;
  gap: var(--pt-space-2);
  align-items: flex-start;
  width: 100%;
}

.d-code {
  display: flex;
  flex: none;
  flex-direction: column;
  gap: 2px;
  align-items: center;
  justify-content: center;
  width: 100px;
  min-height: 52px;
  padding: var(--pt-space-1) var(--pt-space-2);
  border-radius: var(--pt-space-1);
  text-align: center;
  background: var(--pt-m-bg-2);
}

.d-code-name {
  flex: none;
  overflow: hidden;
  max-width: 100%;
  font-size: 20px;
  font-weight: var(--pt-fw-semibold);
  line-height: 24px;
  white-space: nowrap;
  text-overflow: ellipsis;
  color: var(--pt-m-primary);
}

.d-code-id {
  overflow: hidden;
  max-width: 100%;
  font-size: var(--pt-fs-caption);
  line-height: 14px;
  white-space: nowrap;
  text-overflow: ellipsis;
  color: var(--pt-m-text-base);
}

.d-head,
.d-rows {
  display: flex;
  flex: 1;
  flex-direction: column;
  gap: var(--pt-space-1);
  min-width: 0;
  font-size: var(--pt-fs-body);
  line-height: 16px;
}

.d-rows {
  gap: var(--pt-space-2);
}

.d-building {
  font-weight: var(--pt-fw-medium);
  color: var(--pt-m-primary);
}

.d-addr {
  color: var(--pt-m-text-extra);
}

.d-rule {
  display: block;
  width: 100%;
  border-top: 1px dashed var(--pt-m-text-extra);
}

.d-thumb {
  flex: none;
  width: 100px;
  height: 100px;
  overflow: hidden;
  border-radius: var(--pt-space-1);
  background: var(--pt-m-bg);
}

.d-thumb img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}

.d-row {
  display: flex;
  gap: var(--pt-space-2);
  align-items: flex-start;
}

.d-label {
  flex: none;
  width: 64px;
  color: var(--pt-m-text-extra);
}

.d-value {
  flex: 1;
  min-width: 0;
  color: var(--pt-m-text-base);
}

.d-value.status {
  font-weight: var(--pt-fw-medium);
  color: var(--pt-m-pink);
}

.d-reply {
  align-self: flex-end;
  min-height: var(--pt-touch);
  padding: 0 var(--pt-space-2);
  border: 0;
  font-weight: var(--pt-fw-semibold);
  color: var(--pt-m-teal);
  background: none;
}
</style>
