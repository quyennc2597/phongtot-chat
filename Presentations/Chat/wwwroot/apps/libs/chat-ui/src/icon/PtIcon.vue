<script setup lang="ts">
/**
 * Icon SVG nét (stroke 2, round cap/join), màu theo `currentColor`. Không dùng emoji.
 * Icon trang trí → aria-hidden; nút chỉ có icon phải đặt aria-label ở <button>.
 */
import { computed } from 'vue';
import { PT_ICONS, type PtIconName } from './icons';

const props = withDefaults(defineProps<{ name: PtIconName; size?: number; strokeWidth?: number; filled?: boolean }>(), {
  size: 24,
  strokeWidth: 2,
  filled: false,
});

const paths = computed<readonly string[]>(() => PT_ICONS[props.name]);
</script>

<template>
  <component :is="'pt-icon'">
    <svg
      xmlns="http://www.w3.org/2000/svg"
      viewBox="0 0 24 24"
      :width="size"
      :height="size"
      :fill="filled ? 'currentColor' : 'none'"
      stroke="currentColor"
      :stroke-width="strokeWidth"
      stroke-linecap="round"
      stroke-linejoin="round"
      aria-hidden="true"
      focusable="false"
    >
      <path v-for="(d, i) in paths" :key="i" :d="d" />
    </svg>
  </component>
</template>

<style scoped lang="scss">
pt-icon {
  display: inline-flex;
  flex: none;
  line-height: 0;
}
</style>
