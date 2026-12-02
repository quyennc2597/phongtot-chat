<script setup lang="ts">
/**
 * Xem ảnh / video cỡ lớn (bấm vào ảnh trong tin nhắn). Dùng chung cho chat-web và admin.
 * Đóng: nút ×, phím Esc, hoặc bấm vào vùng tối bên ngoài ảnh. "Mở ảnh gốc" mở tab mới (URL ký, hạn 15 phút).
 * Bẫy focus tự viết (thay cdkTrapFocus): focus nút "Đóng" khi mở, Tab quay vòng trong hộp, trả focus khi đóng.
 */
import { nextTick, onBeforeUnmount, onMounted, ref } from 'vue';
import PtIcon from '../icon/PtIcon.vue';

withDefaults(defineProps<{ url: string; video?: boolean; alt?: string }>(), { video: false, alt: 'Ảnh trong tin nhắn' });

const emit = defineEmits<{ closed: [] }>();

const FOCUSABLE =
  'a[href], button:not([disabled]), input:not([disabled]), select, textarea, video[controls], [tabindex]:not([tabindex="-1"])';

const dialog = ref<HTMLElement | null>(null);
const closeBtn = ref<HTMLButtonElement | null>(null);
let previous: HTMLElement | null = null;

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
    >
      <div class="bar">
        <a v-if="!video" class="btn" :href="url" target="_blank" rel="noopener noreferrer">Mở ảnh gốc</a>
        <button ref="closeBtn" type="button" class="btn round" aria-label="Đóng" @click="emit('closed')">
          <PtIcon name="close" />
        </button>
      </div>
      <video v-if="video" class="media" :src="url" controls autoplay playsinline></video>
      <img v-else class="media" :src="url" :alt="alt" />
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
  padding: 56px 12px 12px;
  background: var(--pt-overlay-viewer);
}

.media {
  max-width: 100%;
  max-height: 100%;
  border-radius: var(--pt-radius-button);
  object-fit: contain;
  box-shadow: var(--pt-shadow-modal);
}

.bar {
  position: absolute;
  top: 8px;
  right: 8px;
  display: flex;
  gap: 8px;
  align-items: center;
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
