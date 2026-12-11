<script setup lang="ts">
/**
 * Xem ảnh / video cỡ lớn (bấm vào ảnh trong tin nhắn). Dùng chung cho chat-web và admin.
 * Đóng: nút × (mobile: nút ‹ quay lại — prop `back`), phím Esc, bấm vào vùng tối bên ngoài ảnh, hoặc VUỐT LÊN / XUỐNG
 * (điện thoại: ảnh đi theo ngón tay; kéo quá SWIPE_CLOSE_PX hoặc vuốt nhanh → đóng, chưa đủ → trượt về; 2 ngón = phóng to, không tính).
 * Không có nút "Mở ảnh gốc" (trong WebView mở tab mới làm rời màn chat). Thanh nút chừa tai thỏ / thanh trạng thái (safe-area).
 * Bẫy focus tự viết (thay cdkTrapFocus): focus nút "Đóng" khi mở, Tab quay vòng trong hộp, trả focus khi đóng.
 */
import { computed, nextTick, onBeforeUnmount, onMounted, ref } from 'vue';
import PtIcon from '../icon/PtIcon.vue';

withDefaults(
  defineProps<{
    url: string;
    video?: boolean;
    alt?: string;
    /** Mobile: nút ‹ "Quay lại" ở góc trái thay cho nút × (giống điều hướng của app). */
    back?: boolean;
  }>(),
  { video: false, alt: 'Ảnh trong tin nhắn', back: false },
);

const emit = defineEmits<{ closed: [] }>();

const FOCUSABLE =
  'a[href], button:not([disabled]), input:not([disabled]), select, textarea, video[controls], [tabindex]:not([tabindex="-1"])';

/** Kéo dọc quá khoảng này (px) thì đóng. */
const SWIPE_CLOSE_PX = 80;
/** Hoặc vuốt nhanh: ≥ 0,5 px/ms và đã đi ≥ 30px. */
const SWIPE_FAST_PX_PER_MS = 0.5;
const SWIPE_FAST_MIN_PX = 30;
/** Ngón tay đi dưới ngưỡng này chưa coi là vuốt (tránh nhầm với chạm). */
const SWIPE_START_PX = 10;

const dialog = ref<HTMLElement | null>(null);
const closeBtn = ref<HTMLButtonElement | null>(null);
let previous: HTMLElement | null = null;

const dragY = ref(0);
const dragging = ref(false);
let tracking = false;
let startX = 0;
let startY = 0;
let startAt = 0;

const mediaStyle = computed(() => ({
  transform: dragY.value ? `translateY(${dragY.value}px)` : undefined,
  opacity: dragY.value ? String(Math.max(0.4, 1 - Math.abs(dragY.value) / 400)) : undefined,
  transition: dragging.value ? 'none' : undefined,
}));

function resetDrag(): void {
  tracking = false;
  dragging.value = false;
  dragY.value = 0;
}

function onTouchStart(event: TouchEvent): void {
  const t = event.touches[0];
  if (event.touches.length !== 1 || !t) {
    resetDrag(); // 2 ngón = phóng to, không phải vuốt đóng
    return;
  }
  tracking = true;
  startX = t.clientX;
  startY = t.clientY;
  startAt = performance.now();
}

function onTouchMove(event: TouchEvent): void {
  const t = event.touches[0];
  if (!tracking) {
    return;
  }
  if (event.touches.length !== 1 || !t) {
    resetDrag();
    return;
  }
  const dy = t.clientY - startY;
  const dx = t.clientX - startX;
  if (!dragging.value) {
    if (Math.abs(dy) < SWIPE_START_PX) {
      return;
    }
    if (Math.abs(dx) > Math.abs(dy)) {
      tracking = false; // vuốt ngang (vd. tua video) → bỏ qua
      return;
    }
    dragging.value = true;
  }
  dragY.value = dy;
}

function onTouchEnd(): void {
  if (!tracking) {
    return;
  }
  const dy = Math.abs(dragY.value);
  const speed = dy / Math.max(performance.now() - startAt, 1);
  const close = dragging.value && (dy >= SWIPE_CLOSE_PX || (dy >= SWIPE_FAST_MIN_PX && speed >= SWIPE_FAST_PX_PER_MS));
  resetDrag();
  if (close) {
    emit('closed');
  }
}

/** Chỉ đóng khi bấm vào vùng tối, không đóng khi bấm vào ảnh / nút. */
function onBackdrop(event: MouseEvent): void {
  if (event.target === event.currentTarget) {
    emit('closed');
  }
}

function onKeydown(event: KeyboardEvent): void {
  if (event.key === 'Escape') {
    emit('closed');
    return;
  }
  if (event.key !== 'Tab' || !dialog.value) {
    return;
  }
  const items = Array.from(dialog.value.querySelectorAll<HTMLElement>(FOCUSABLE));
  const first = items[0];
  const last = items[items.length - 1];
  if (!first || !last) {
    event.preventDefault();
    return;
  }
  const active = document.activeElement;
  if (event.shiftKey && (active === first || !dialog.value.contains(active))) {
    event.preventDefault();
    last.focus();
  } else if (!event.shiftKey && (active === last || !dialog.value.contains(active))) {
    event.preventDefault();
    first.focus();
  }
}

onMounted(() => {
  previous = document.activeElement instanceof HTMLElement ? document.activeElement : null;
  void nextTick(() => closeBtn.value?.focus());
});

onBeforeUnmount(() => {
  if (previous?.isConnected) {
    previous.focus();
  }
});
</script>

<template>
  <component :is="'pt-media-viewer'">
    <div
      ref="dialog"
      class="backdrop"
      role="dialog"
      aria-modal="true"
      :aria-label="video ? 'Xem video' : 'Xem ảnh'"
      @click="onBackdrop"
      @keydown="onKeydown"
      @touchstart.passive="onTouchStart"
      @touchmove.passive="onTouchMove"
      @touchend="onTouchEnd"
      @touchcancel="resetDrag"
    >
      <div v-if="back" class="bar bar--start">
        <button ref="closeBtn" type="button" class="btn round" aria-label="Quay lại" @click="emit('closed')">
          <PtIcon name="chevron-left" />
        </button>
      </div>
      <div v-if="!back" class="bar">
        <button ref="closeBtn" type="button" class="btn round" aria-label="Đóng" @click="emit('closed')">
          <PtIcon name="close" />
        </button>
      </div>
      <video v-if="video" class="media" :style="mediaStyle" :src="url" controls autoplay playsinline></video>
      <img v-else class="media" :style="mediaStyle" :src="url" :alt="alt" draggable="false" />
    </div>
  </component>
</template>

<style scoped lang="scss">
.backdrop {
  position: fixed;
  inset: 0;
  z-index: 50;
  display: flex;
  align-items: center;
  justify-content: center;
  padding: calc(env(safe-area-inset-top, 0px) + 56px) 12px calc(env(safe-area-inset-bottom, 0px) + 12px);
  background: var(--pt-overlay-viewer);
  touch-action: pinch-zoom; /* vuốt dọc để đóng, không cuộn trang phía sau; vẫn phóng to bằng 2 ngón */
}

.media {
  max-width: 100%;
  max-height: 100%;
  border-radius: var(--pt-radius-button);
  object-fit: contain;
  box-shadow: var(--pt-shadow-modal);
  transition:
    transform 0.2s ease,
    opacity 0.2s ease;
}

@media (prefers-reduced-motion: reduce) {
  .media {
    transition: none;
  }
}

.bar {
  position: absolute;
  top: calc(env(safe-area-inset-top, 0px) + 8px);
  right: 8px;
  display: flex;
  gap: 8px;
  align-items: center;
}

.bar--start {
  right: auto;
  left: 8px;
}

.btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-height: 40px;
  padding: 0 14px;
  border: 0;
  border-radius: 20px;
  font-size: 14px;
  text-decoration: none;
  color: var(--pt-on-accent);
  background: var(--pt-overlay-btn);
}

.btn.round {
  width: 40px;
  padding: 0;
}

.btn:hover,
.btn:focus-visible {
  background: var(--pt-overlay-btn-hover);
}
</style>
