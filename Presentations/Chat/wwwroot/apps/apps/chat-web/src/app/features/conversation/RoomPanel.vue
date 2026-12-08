<script setup lang="ts">
/**
 * Cột phải "Phòng đang trao đổi" (WebChat.png, 320px) — presentational cục bộ của chat-web.
 * Ảnh 170px, tên 17/700, địa chỉ, tag, giá 20/700 teal, "Xem chi tiết" (viền) + "Đặt cọc" (teal, chữ trắng 700),
 * lưới "Ảnh và tệp đã gửi" 4 cột, link "Báo cáo cuộc trò chuyện".
 */
import { computed } from 'vue';
import { type ImageTileView, PtIcon, type RoomCardView } from '@phongtot/chat-ui';

const props = withDefaults(
  defineProps<{
    room?: RoomCardView | null;
    tags?: readonly string[];
    media?: readonly ImageTileView[];
    /** Môi giới / chủ nhà: nút "Trả lời" (trích dẫn tin "Khách đang xem" mới nhất) — giống thẻ phòng ghim ở màn hẹp. */
    replyable?: boolean;
  }>(),
  { room: null, tags: () => [], media: () => [], replyable: false },
);

const emit = defineEmits<{
  viewRoom: [roomId: string];
  deposit: [roomId: string];
  openMedia: [key: string];
  report: [];
  reply: [];
}>();

/** Tag truyền vào (nếu có) hoặc tag trong thẻ phòng. */
const allTags = computed<readonly string[]>(() => (props.tags.length > 0 ? props.tags : (props.room?.tags ?? [])));
const shownMedia = computed(() => props.media.slice(0, 4));
const hiddenCount = computed(() => Math.max(0, props.media.length - 4) + (props.media.length > 4 ? 1 : 0));
const price = computed(() => {
  const p = props.room?.price ?? '';
  return p.startsWith('từ ') ? { prefix: 'từ ', amount: p.slice(3) } : { prefix: '', amount: p };
});
</script>

<template>
  <component :is="'pt-room-panel'">
    <section v-if="room" aria-labelledby="room-panel-title">
      <h2 class="label">Phòng đang trao đổi</h2>
      <div class="photo">
        <img v-if="room.thumbUrl" :src="room.thumbUrl" alt="" />
        <span v-else aria-hidden="true">[Ảnh tòa nhà]</span>
      </div>
      <h3 id="room-panel-title" class="name">{{ room.title }}</h3>
      <p v-if="room.address" class="addr">{{ room.address }}</p>
      <ul v-if="allTags.length > 0 || room.availability" class="tags">
        <li v-for="t in allTags" :key="t">{{ t }}</li>
        <li v-if="room.availability" class="hot">Chỉ {{ room.availability.toLowerCase() }} trống</li>
      </ul>
      <p v-if="price.amount" class="price">
        {{ price.prefix }}<strong>{{ price.amount }}</strong
        >/tháng
      </p>
      <div class="actions">
        <button type="button" class="pt-btn" @click="emit('viewRoom', room.roomId)">Xem chi tiết</button>
        <button type="button" class="pt-btn pt-btn--primary" @click="emit('deposit', room.roomId)">Đặt cọc</button>
        <button v-if="replyable" type="button" class="pt-btn reply" :aria-label="'Trả lời về phòng ' + room.title" @click="emit('reply')">
          Trả lời về phòng này
        </button>
      </div>
    </section>
    <p v-else class="empty">Cuộc trò chuyện chưa gắn với phòng nào.</p>

    <section class="media" aria-labelledby="media-title">
      <h2 id="media-title" class="label">Ảnh và tệp đã gửi</h2>
      <div class="grid">
        <button v-for="(m, i) in shownMedia" :key="m.key" type="button" class="cell" :aria-label="m.alt" @click="emit('openMedia', m.key)">
          <img v-if="m.url" :src="m.url" alt="" loading="lazy" />
          <span v-if="i === shownMedia.length - 1 && hiddenCount > 0" class="more">+{{ hiddenCount }}</span>
        </button>
        <p v-if="shownMedia.length === 0" class="none">Chưa có ảnh hoặc tệp.</p>
      </div>
      <button type="button" class="report" @click="emit('report')">
        <PtIcon name="flag" :size="14" />
        Báo cáo cuộc trò chuyện
      </button>
    </section>
  </component>
</template>

<style scoped lang="scss" src="./room-panel.scss"></style>
