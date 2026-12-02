<script setup lang="ts">
/**
 * Banner phía trên danh sách tin.
 * - `safety` (MobileHost.png): khiên + "Đặt cọc và thanh toán qua Phòng Tốt để được bảo vệ quyền lợi." nền teal-50.
 * - `context` (AdminChat.png): icon link + "Liên quan: **Phòng P.402 · Suha Home Phú Mỹ** · ..." + link "Xem phòng", nền teal-25.
 */
import PtIcon from '../icon/PtIcon.vue';
import type { ContextBannerVariant } from './types';

withDefaults(
  defineProps<{
    variant?: ContextBannerVariant;
    prefix?: string;
    highlight?: string;
    text?: string;
    actionLabel?: string;
  }>(),
  { variant: 'safety', prefix: '', highlight: '', text: '', actionLabel: '' },
);

const emit = defineEmits<{ action: [] }>();
</script>

<template>
  <component :is="'pt-context-banner'">
    <div class="banner" :class="{ context: variant === 'context' }" role="note">
      <PtIcon :name="variant === 'safety' ? 'shield' : 'link'" :size="18" />
      <p>
        <span v-if="prefix">{{ prefix }}&#32;</span>
        <strong v-if="highlight">{{ highlight }}</strong>
        <span>{{ text }}</span>
      </p>
      <button v-if="actionLabel" type="button" class="link" @click="emit('action')">{{ actionLabel }}</button>
    </div>
  </component>
</template>

<style scoped lang="scss">
pt-context-banner {
  display: block;
}

.banner {
  display: flex;
  flex-wrap: wrap;
  gap: var(--pt-space-2);
  align-items: flex-start;
  padding: var(--pt-space-3) var(--pt-space-4);
  font-size: var(--pt-fs-sub);
  color: var(--pt-teal-dark);
  background: var(--pt-teal-50);
}

.banner.context {
  flex-direction: column;
  background: var(--pt-teal-25);
  color: var(--pt-ink);
}

.banner.context pt-icon {
  color: var(--pt-teal-dark);
}

p {
  flex: 1;
}

strong {
  font-weight: var(--pt-fw-bold);
  color: var(--pt-teal-dark);
}

.link {
  position: relative;
  align-self: flex-end;
  min-height: 32px;
  padding: 0;
  border: 0;
  background: none;
  font-weight: var(--pt-fw-semibold);
  color: var(--pt-teal-link);
  text-decoration: underline;
}

.link::after {
  /* vùng chạm ≥ 44px, giữ kích thước hiển thị như mockup */
  position: absolute;
  inset: -6px -2px;
  content: '';
}
</style>
