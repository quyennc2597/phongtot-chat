<script setup lang="ts">
/**
 * Tin bị gắn cờ (admin giám sát, PROMPT 8.5.6): khung đỏ, dòng "Hệ thống phát hiện: ...",
 * nút "Ẩn tin nhắn" và "Bỏ qua". Nội dung tin hiển thị qua slot mặc định.
 */
import PtIcon from '../icon/PtIcon.vue';

withDefaults(defineProps<{ reason: string; readOnly?: boolean; busy?: boolean }>(), { readOnly: false, busy: false });

const emit = defineEmits<{ hideMessage: []; dismiss: [] }>();
</script>

<template>
  <component :is="'pt-flagged-message'">
    <div class="box" role="group" :aria-label="'Tin bị gắn cờ: ' + reason">
      <p class="reason">
        <PtIcon name="alert" :size="16" />
        <span>Hệ thống phát hiện: {{ reason }}</span>
      </p>
      <slot />
      <div v-if="!readOnly" class="actions">
        <button type="button" class="hide" :disabled="busy" @click="emit('hideMessage')">
          <PtIcon name="eye-off" :size="16" />
          Ẩn tin nhắn
        </button>
        <button type="button" class="ignore" :disabled="busy" @click="emit('dismiss')">Bỏ qua</button>
      </div>
    </div>
  </component>
</template>

<style scoped lang="scss">
pt-flagged-message {
  display: block;
}

.box {
  padding: var(--pt-space-3);
  border: 1px solid var(--pt-danger-border);
  border-radius: var(--pt-radius-card);
  background: var(--pt-danger-bg);
}

.reason {
  display: flex;
  gap: 6px;
  align-items: center;
  margin-bottom: var(--pt-space-2);
  font-size: var(--pt-fs-caption);
  font-weight: var(--pt-fw-semibold);
  color: var(--pt-danger-fg);
}

.actions {
  display: flex;
  gap: var(--pt-space-2);
  margin-top: var(--pt-space-3);
}

button {
  display: inline-flex;
  gap: 6px;
  align-items: center;
  min-height: var(--pt-touch);
  padding: 0 var(--pt-space-4);
  border-radius: var(--pt-radius-button);
  font-weight: var(--pt-fw-semibold);
}

.hide {
  border: 1px solid var(--pt-danger-border);
  color: var(--pt-danger-fg);
  background: var(--pt-surface);
}

.ignore {
  border: 1px solid var(--pt-border);
  color: var(--pt-ink);
  background: var(--pt-surface);
}

button[disabled] {
  opacity: 0.55;
}
</style>
