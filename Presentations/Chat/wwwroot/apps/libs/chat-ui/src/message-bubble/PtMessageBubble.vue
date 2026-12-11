<script setup lang="ts">
/**
 * Bong bóng tin (text, ảnh, video, tệp, vị trí, ghi nhận bấm gọi, tin bị ẩn).
 * - Người khác: nền trắng có viền, bo `16 16 16 4`; của mình: nền teal-50, căn phải, bo `16 16 4 16`.
 * - Lưới ảnh 2 cột (mobile) / 3 cột (web); ô cuối "+N" phủ nền tối 55%.
 * - Video: nút play, thời lượng, thanh tiến trình upload ở cạnh dưới ("Đang tải lên 68%").
 * - Trạng thái: "Đang gửi…", "Gửi lỗi – Thử lại", "16:41 · Đã xem".
 */
import { computed } from 'vue';
import tickDouble from '../assets/renter/tick-double.svg';
import PtAvatar from '../avatar/PtAvatar.vue';
import PtIcon from '../icon/PtIcon.vue';
import type { ImageTileView, MessageView } from '../models/view-models';
import PtRoleTag from '../role-tag/PtRoleTag.vue';
import type { ImageOpenEvent } from './types';

const props = withDefaults(
  defineProps<{
    message: MessageView;
    /** 2 (mobile) hoặc 3 (web) cột cho lưới ảnh. */
    gridColumns?: number;
    /** Chừa chỗ avatar 32px bên trái tin người khác (hội thoại có nhiều người gửi). */
    withAvatars?: boolean;
    /** Hiện nút "Trả lời" (tắt ở màn giám sát chỉ đọc). */
    replyable?: boolean;
  }>(),
  { gridColumns: 2, withAvatars: false, replyable: false },
);

const emit = defineEmits<{
  retry: [retryKeys: string[]];
  openImage: [event: ImageOpenEvent];
  download: [attachmentId: number];
  openLocation: [messageKey: string];
  /** Bấm "Trả lời" trên tin này. */
  reply: [message: MessageView];
  /** Bấm vào trích dẫn → cuộn tới tin gốc (id server). */
  jumpTo: [messageId: number];
}>();

const showAvatar = computed(() => props.withAvatars && !props.message.mine);
/** Chỉ trả lời được tin đã có id server, không phải tin hệ thống / đã ẩn / đang gửi lỗi. */
const canReply = computed(() => {
  const m = props.message;
  return props.replyable && m.messageId > 0 && m.state === 'sent' && m.kind !== 'system' && m.kind !== 'hidden';
});
/** Hiện TẤT CẢ ảnh (không gộp "+N"): lưới `gridColumns` cột, tự xuống hàng. */
const visibleTiles = computed<ImageTileView[]>(() => props.message.images);
/**
 * Tin chữ đã gửi: giờ (+ tick đã xem) nằm TRONG bong bóng — chỉ hiện ở mobile (`.pt-mobile`, Figma "Chat tư vấn"),
 * web / admin vẫn dùng dòng giờ bên dưới.
 */
const inlineMeta = computed(() => {
  const k = props.message.kind;
  return (
    props.message.state === 'sent' && k !== 'images' && k !== 'video' && k !== 'file' && k !== 'location' && k !== 'call' && k !== 'hidden'
  );
});
const gridTemplate = computed(() => `repeat(${Math.max(1, Math.min(visibleTiles.value.length, props.gridColumns))}, 1fr)`);
</script>

<template>
  <component :is="'pt-message-bubble'">
    <div class="wrap" :class="{ mine: message.mine, 'inline-meta': inlineMeta }">
      <p v-if="message.senderName" class="sender">
        <span>{{ message.senderName }}</span>
        <template v-if="message.senderRoleLabel">
          <span aria-hidden="true">·</span>
          <PtRoleTag :role="message.senderRole" :label="message.senderRoleLabel" :plain="true" />
        </template>
      </p>
      <button
        v-if="message.replyTo"
        type="button"
        class="quote"
        :class="{ 'with-av': showAvatar, gone: message.replyTo.unavailable }"
        :aria-label="'Trả lời ' + message.replyTo.senderName + ': ' + message.replyTo.preview + '. Bấm để xem tin gốc'"
        @click="emit('jumpTo', message.replyTo.messageId)"
      >
        <PtIcon name="reply" :size="13" />
        <span class="q-body">
          <span class="q-name">{{ message.replyTo.senderName }}</span>
          <span class="q-text">{{ message.replyTo.preview }}</span>
        </span>
      </button>
      <div class="line">
        <span v-if="showAvatar" class="av-slot">
          <PtAvatar v-if="message.senderInitials" :initials="message.senderInitials" :size="32" :role="message.senderRole" />
        </span>
        <div
          v-if="message.kind === 'images'"
          class="grid"
          :style="{ gridTemplateColumns: gridTemplate }"
          role="group"
          :aria-label="message.images.length + ' ảnh'"
        >
          <button
            v-for="(tile, i) in visibleTiles"
            :key="tile.key"
            type="button"
            class="tile"
            :aria-label="tile.alt"
            @click="emit('openImage', { messageKey: message.key, index: i })"
          >
            <img v-if="tile.url" :src="tile.url" alt="" loading="lazy" />
            <span v-else class="ph" aria-hidden="true">[{{ tile.alt }}]</span>
          </button>
          <span
            v-if="message.uploadProgress !== null"
            class="progress"
            role="progressbar"
            :aria-valuenow="message.uploadProgress"
            aria-valuemin="0"
            aria-valuemax="100"
          >
            <span :style="{ width: `${message.uploadProgress}%` }"></span>
          </span>
        </div>
        <div v-else-if="message.kind === 'video'" class="video">
          <img v-if="message.video?.posterUrl" :src="message.video.posterUrl" alt="" loading="lazy" />
          <button type="button" class="play" aria-label="Phát video" @click="emit('openImage', { messageKey: message.key, index: 0 })">
            <PtIcon name="play" :size="18" :filled="true" />
          </button>
          <span v-if="message.video?.duration" class="dur">{{ message.video.duration }}</span>
          <span
            v-if="message.uploadProgress !== null"
            class="progress"
            role="progressbar"
            :aria-valuenow="message.uploadProgress"
            aria-valuemin="0"
            aria-valuemax="100"
          >
            <span :style="{ width: `${message.uploadProgress}%` }"></span>
          </span>
        </div>
        <div v-else-if="message.kind === 'file'" class="bubble file">
          <PtIcon name="file-text" :size="22" />
          <template v-if="message.file">
            <span class="fname">
              <strong>{{ message.file.name }}</strong>
              <small>{{ message.file.size }}</small>
            </span>
            <button
              v-if="message.file.attachmentId > 0"
              type="button"
              class="icon-btn"
              :aria-label="'Tải về ' + message.file.name"
              @click="emit('download', message.file.attachmentId)"
            >
              <PtIcon name="download" :size="18" />
            </button>
          </template>
        </div>
        <button v-else-if="message.kind === 'location'" type="button" class="bubble loc" @click="emit('openLocation', message.key)">
          <PtIcon name="map-pin" :size="18" />
          <span>{{ message.location?.label }}</span>
        </button>
        <div v-else-if="message.kind === 'call'" class="bubble call" role="note">
          <span class="call-ic"><PtIcon name="phone" :size="18" /></span>
          <span>{{ message.text }}</span>
        </div>
        <div v-else-if="message.kind === 'hidden'" class="bubble hidden">{{ message.text }}</div>
        <div v-else class="bubble">
          <span>{{ message.text }}</span>
          <span v-if="inlineMeta" class="in-meta">
            <span>{{ message.time }}</span>
            <img v-if="message.mine && message.seen" :src="tickDouble" alt="Đã xem" width="15" height="15" />
          </span>
        </div>
        <button
          v-if="canReply"
          type="button"
          class="reply-btn"
          aria-label="Trả lời tin nhắn"
          title="Trả lời"
          @click="emit('reply', message)"
        >
          <PtIcon name="reply" :size="16" />
        </button>
      </div>
      <p class="meta" :class="{ failed: message.state === 'failed' }">
        <template v-if="message.state === 'sending'">
          <span v-if="message.uploadProgress !== null && message.kind === 'video'">Đang tải lên {{ message.uploadProgress }}%</span>
          <span v-else>Đang gửi…</span>
        </template>
        <button v-else-if="message.state === 'failed'" type="button" class="retry" @click="emit('retry', message.retryKeys)">
          <PtIcon name="retry" :size="13" />
          Gửi lỗi – Thử lại
        </button>
        <span v-else
          >{{ message.time }}
          <span v-if="message.seen"> · Đã xem</span>
        </span>
      </p>
    </div>
  </component>
</template>

<style scoped lang="scss">
pt-message-bubble {
  display: block;
}

.wrap {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  max-width: 100%;
}

.wrap.mine {
  align-items: flex-end;
}

.sender {
  display: flex;
  gap: 4px;
  align-items: center;
  margin: 0 0 4px 40px;
  font-size: var(--pt-fs-caption);
  color: var(--pt-muted);
}

.mine .sender {
  margin-left: 0;
}

.line {
  display: flex;
  gap: var(--pt-space-2);
  align-items: flex-end;
  max-width: min(78%, 560px);
}

.mine .line {
  flex-direction: row-reverse;
}

/* Nút "Trả lời": hiện khi rê chuột / focus vào tin (máy tính); luôn hiện mờ trên màn cảm ứng. */
.reply-btn {
  display: inline-flex;
  flex: none;
  align-items: center;
  justify-content: center;
  align-self: center;
  width: 32px;
  height: 32px;
  padding: 0;
  border: 0;
  border-radius: 50%;
  color: var(--pt-muted-2);
  background: none;
  opacity: 0;
  transition: opacity 0.12s;
}

.wrap:hover .reply-btn,
.reply-btn:focus-visible {
  opacity: 1;
}

.reply-btn:hover {
  background: var(--pt-input);
}

@media (hover: none) {
  .reply-btn {
    opacity: 0.6;
  }
}

/* Trích dẫn tin được trả lời (bấm → cuộn tới tin gốc). */
.quote {
  display: flex;
  gap: 6px;
  align-items: flex-start;
  max-width: min(78%, 560px);
  margin-bottom: 2px;
  padding: 6px 10px;
  border: 0;
  border-left: 3px solid var(--pt-teal);
  border-radius: 8px;
  font-size: var(--pt-fs-caption);
  line-height: 1.4;
  text-align: left;
  color: var(--pt-muted);
  background: var(--pt-input);
  cursor: pointer;
}

.quote.with-av {
  margin-left: 40px;
}

.quote.gone {
  font-style: italic;
  border-left-color: var(--pt-border);
}

.q-body {
  display: flex;
  flex-direction: column;
  min-width: 0;
}

.q-name {
  font-weight: var(--pt-fw-bold);
  color: var(--pt-ink);
}

.q-text {
  display: -webkit-box;
  overflow: hidden;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  white-space: pre-wrap;
}

.av-slot {
  flex: none;
  width: 32px;
}

.bubble {
  padding: 10px 14px;
  border: 1px solid var(--pt-border);
  border-radius: var(--pt-radius-bubble-other);
  font-size: var(--pt-fs-body);
  line-height: 1.5;
  white-space: pre-wrap;
  overflow-wrap: anywhere;
  background: var(--pt-surface);
  color: var(--pt-ink);
}

.mine .bubble {
  border-color: var(--pt-teal-50);
  border-radius: var(--pt-radius-bubble-mine);
  background: var(--pt-teal-50);
}

/* Giờ trong bong bóng: chỉ mobile (xem `inlineMeta`). */
.in-meta {
  display: none;
}

/* ---- mobile (Figma "Phòngtốt for Renter" → "Chat tư vấn - Chi tiết") ---- */
.pt-mobile .line {
  max-width: min(74%, 560px);
}

.pt-mobile .bubble {
  padding: var(--pt-space-3);
  border: 0;
  border-radius: 0 var(--pt-space-2) var(--pt-space-2);
  color: var(--pt-m-text);
  background: var(--pt-surface);
}

.pt-mobile .mine .bubble {
  border-radius: var(--pt-space-2) var(--pt-space-2) 0;
  color: var(--pt-ink);
  background: var(--pt-m-bubble-mine);
}

.pt-mobile .in-meta {
  display: inline-flex;
  float: right;
  gap: var(--pt-space-1);
  align-items: center;
  margin: 6px 0 -4px var(--pt-space-2);
  font-size: 10px;
  line-height: 1.5;
  white-space: nowrap;
  color: var(--pt-m-text-extra);
}

.pt-mobile .inline-meta > .meta {
  display: none;
}

.bubble.hidden {
  font-style: italic;
  color: var(--pt-muted);
  background: var(--pt-bg-chat);
}

.grid {
  position: relative;
  display: grid;
  gap: 4px;
  width: min(300px, 70vw);
  overflow: hidden;
  border-radius: var(--pt-radius-panel);
}

.tile {
  position: relative;
  aspect-ratio: 1 / 0.75;
  padding: 0;
  overflow: hidden;
  border: 0;
  background: repeating-linear-gradient(135deg, var(--pt-placeholder-stripe) 0 8px, var(--pt-bg) 8px 16px);
}

.tile img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}

.ph {
  font-size: var(--pt-fs-time);
  color: var(--pt-muted);
}

.video {
  position: relative;
  width: 200px;
  height: 120px;
  overflow: hidden;
  border-radius: var(--pt-radius-card);
  background: repeating-linear-gradient(135deg, var(--pt-placeholder-stripe) 0 8px, var(--pt-bg) 8px 16px);
}

.video img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}

.play {
  position: absolute;
  top: 50%;
  left: 50%;
  display: flex;
  align-items: center;
  justify-content: center;
  width: var(--pt-touch);
  height: var(--pt-touch);
  border: 0;
  border-radius: 50%;
  color: var(--pt-on-accent);
  background: var(--pt-overlay-play);
  transform: translate(-50%, -50%);
}

.dur {
  position: absolute;
  bottom: 10px;
  left: 8px;
  padding: 1px 6px;
  border-radius: var(--pt-radius-tag);
  font-size: var(--pt-fs-time);
  color: var(--pt-on-accent);
  background: var(--pt-overlay-play);
}

.progress {
  position: absolute;
  right: 0;
  bottom: 0;
  left: 0;
  height: 4px;
  background: var(--pt-border);
}

.progress span {
  display: block;
  height: 100%;
  background: var(--pt-teal);
  transition: width 0.2s;
}

.file,
.loc {
  display: flex;
  gap: var(--pt-space-2);
  align-items: center;
  text-align: left;
}

.call {
  display: flex;
  gap: var(--pt-space-2);
  align-items: center;
}

.call-ic {
  display: inline-flex;
}

.fname {
  display: flex;
  flex-direction: column;
  min-width: 0;
}

.fname small {
  font-size: var(--pt-fs-caption);
  color: var(--pt-muted);
}

.icon-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: var(--pt-touch);
  height: var(--pt-touch);
  border: 0;
  background: none;
  color: var(--pt-teal-dark);
}

.meta {
  margin-top: 4px;
  font-size: var(--pt-fs-time);
  color: var(--pt-muted);
}

.wrap:not(.mine) .meta {
  padding-left: 0;
}

.retry {
  position: relative;
  display: inline-flex;
  gap: 4px;
  align-items: center;
  min-height: 32px;
  padding: 0;
  border: 0;
  background: none;
  font-size: var(--pt-fs-caption);
  font-weight: var(--pt-fw-semibold);
  color: var(--pt-danger-fg);
}

.retry::after {
  /* vùng chạm ≥ 44px, giữ kích thước hiển thị như mockup */
  position: absolute;
  inset: -6px -2px;
  content: '';
}
</style>
