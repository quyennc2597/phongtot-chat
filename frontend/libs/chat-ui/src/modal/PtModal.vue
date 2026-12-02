<script setup lang="ts">
/**
 * Hộp thoại dùng chung (native `<dialog>` + `showModal()`): trình duyệt tự giữ focus trong hộp, Esc đóng, nền tối.
 * Cha điều khiển bằng prop `open`; mọi cách đóng (Esc, bấm nền, nút ×) đều phát `close` — cha tự đặt `open = false`.
 */
import { onBeforeUnmount, onMounted, useId, useTemplateRef, watch } from 'vue';
import PtIcon from '../icon/PtIcon.vue';

const props = withDefaults(
  defineProps<{
    open: boolean;
    title: string;
    subtitle?: string;
    /** Bề rộng tối đa (CSS), mặc định 560px. */
    width?: string;
  }>(),
  { width: '560px' },
);
const emit = defineEmits<{ close: [] }>();

const dialog = useTemplateRef<HTMLDialogElement>('dialog');
const titleId = `pt-modal-title-${useId()}`;

function sync(open: boolean): void {
  const el = dialog.value;
  if (!el) return;
  if (open && !el.open) {
    if (typeof el.showModal === 'function') el.showModal();
    else el.setAttribute('open', '');
  } else if (!open && el.open) {
    if (typeof el.close === 'function') el.close();
    else el.removeAttribute('open');
  }
}

onMounted(() => sync(props.open));
watch(
  () => props.open,
  (v) => sync(v),
);
onBeforeUnmount(() => sync(false));

/** Esc: chặn trình duyệt tự đóng để cha giữ quyền điều khiển `open`. */
function onCancel(e: Event): void {
  e.preventDefault();
  emit('close');
}

/** Bấm vào nền (chính phần tử dialog, ngoài khung nội dung) → đóng. */
function onBackdrop(e: MouseEvent): void {
  if (e.target === dialog.value) emit('close');
}
</script>

<template>
  <dialog
    ref="dialog"
    class="pt-modal"
    :aria-labelledby="titleId"
    :style="{ '--pt-modal-width': props.width }"
    @cancel="onCancel"
    @click="onBackdrop"
  >
    <div v-if="props.open" class="frame">
      <header class="head">
        <div>
          <h2 :id="titleId">{{ props.title }}</h2>
          <p v-if="props.subtitle">{{ props.subtitle }}</p>
        </div>
        <button type="button" class="close" aria-label="Đóng" @click="emit('close')">
          <PtIcon name="close" :size="20" />
        </button>
      </header>
      <div class="body">
        <slot />
      </div>
      <footer v-if="$slots.footer" class="foot">
        <slot name="footer" />
      </footer>
    </div>
  </dialog>
</template>

<style scoped lang="scss">
.pt-modal {
  width: var(--pt-modal-width);
  max-width: calc(100vw - 32px);
  max-height: calc(100vh - 48px);
  padding: 0;
  border: 0;
  border-radius: var(--pt-radius-panel);
  color: var(--pt-ink);
  background: var(--pt-surface);
  box-shadow: var(--pt-shadow-modal);
}

.pt-modal::backdrop {
  background: var(--pt-overlay-45);
}

.frame {
  display: flex;
  flex-direction: column;
  max-height: calc(100vh - 48px);
}

.head {
  display: flex;
  gap: var(--pt-space-3);
  align-items: center;
  justify-content: space-between;
  padding: var(--pt-space-5) var(--pt-space-5) var(--pt-space-3);
  border-bottom: 1px solid var(--pt-divider);

  h2 {
    font-size: 19px;
    font-weight: var(--pt-fw-bold);
  }

  p {
    font-size: var(--pt-fs-sub);
    color: var(--pt-muted);
  }
}

.close {
  display: inline-flex;
  flex: none;
  align-items: center;
  justify-content: center;
  width: var(--pt-touch);
  height: var(--pt-touch);
  padding: 0;
  border: 0;
  border-radius: 50%;
  color: var(--pt-ink);
  background: var(--pt-input);
}

.body {
  display: flex;
  flex-direction: column;
  gap: var(--pt-space-2);
  padding: var(--pt-space-4) var(--pt-space-5);
  overflow-y: auto;
}

.foot {
  display: flex;
  gap: var(--pt-space-2);
  justify-content: flex-end;
  padding: var(--pt-space-3) var(--pt-space-5);
  border-top: 1px solid var(--pt-divider);
  background: var(--pt-bg-chat);
}

@media (width < 768px) {
  .pt-modal {
    max-width: calc(100vw - 16px);
  }

  .head,
  .body,
  .foot {
    padding-right: var(--pt-space-4);
    padding-left: var(--pt-space-4);
  }
}
</style>
