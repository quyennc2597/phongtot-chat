<script setup lang="ts">
/**
 * Avatar tròn: ảnh hoặc chữ viết tắt trên nền theo vai trò, chấm online 12px (viền trắng).
 * Kích thước chuẩn: 52 (danh sách mobile), 44 (web), 40 (header/admin), 32 (trong tin).
 */
import { computed, ref, watch } from 'vue';
import type { RoleKind } from '../models/view-models';

const props = withDefaults(
  defineProps<{
    initials?: string;
    url?: string | null;
    size?: number;
    online?: boolean;
    role?: RoleKind | null;
    /** Bảng màu admin (khách xanh dương, môi giới vàng). */
    admin?: boolean;
    /** Màu chấm online: xanh lá (mặc định) hoặc teal (mobile Figma "Phòngtốt for Renter"). */
    onlineTone?: 'green' | 'teal';
  }>(),
  { initials: '', url: null, size: 44, online: false, role: null, admin: false, onlineTone: 'green' },
);

/** Ảnh lỗi (404, CDN chặn…) → hiện chữ viết tắt thay vì ô trống; đổi URL thì thử lại. */
const broken = ref(false);
watch(
  () => props.url,
  () => {
    broken.value = false;
  },
);

const fontSize = computed(() => Math.round(props.size * 0.34));
const dotSize = computed(() => {
  if (props.onlineTone === 'teal') return props.size >= 40 ? 10 : 8; // Figma: avatar 42 → chấm 10, avatar 36 → chấm 8
  return props.size >= 48 ? 12 : 10;
});
const toneClass = computed(() => {
  const role = props.role;
  if (role === 'support') return 'av tone-support';
  if (role === 'customer') return props.admin ? 'av tone-customer-admin' : 'av tone-customer';
  if (role === 'broker' && props.admin) return 'av tone-broker-admin';
  if (role === null) return 'av tone-neutral';
  return 'av';
});
</script>

<template>
  <component :is="'pt-avatar'">
    <span :class="toneClass" :style="{ width: `${size}px`, height: `${size}px`, fontSize: `${fontSize}px` }">
      <img v-if="url && !broken" :src="url" alt="" :width="size" :height="size" loading="lazy" @error="broken = true" />
      <span v-else aria-hidden="true">{{ initials }}</span>
    </span>
    <template v-if="online">
      <span class="dot" :class="{ teal: onlineTone === 'teal' }" :style="{ width: `${dotSize}px`, height: `${dotSize}px` }"></span>
      <span class="pt-visually-hidden">Đang hoạt động</span>
    </template>
  </component>
</template>

<style scoped lang="scss">
pt-avatar {
  position: relative;
  display: inline-flex;
  flex: none;
}

.av {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  overflow: hidden;
  border-radius: 50%;
  font-weight: var(--pt-fw-bold);
  letter-spacing: 0.02em;
  background: var(--pt-teal-50);
  color: var(--pt-teal-dark);
}

.av img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}

.tone-customer {
  background: var(--pt-avatar-indigo-bg);
  color: var(--pt-avatar-indigo-fg);
}

.tone-customer-admin {
  background: var(--pt-tag-customer-bg);
  color: var(--pt-tag-customer-fg);
}

.tone-broker-admin {
  background: var(--pt-tag-broker-admin-bg);
  color: var(--pt-tag-broker-admin-fg);
}

.tone-support {
  background: var(--pt-tag-support-bg);
  color: var(--pt-teal);
}

.tone-neutral {
  background: var(--pt-input);
  color: var(--pt-muted-2);
}

.dot {
  position: absolute;
  right: 0;
  bottom: 0;
  border: 2px solid var(--pt-surface);
  border-radius: 3px;
  background: var(--pt-online);
}

.dot.teal {
  border-width: 1px;
  border-radius: 50%;
  background: var(--pt-m-teal);
}
</style>
