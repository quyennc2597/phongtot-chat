<script setup lang="ts">
/** Nhãn vai trò: 11px/600, padding 2px 7px, bo 6px. Màu theo vai trò (admin: môi giới vàng). */
import { computed } from 'vue';
import type { RoleKind } from '../models/view-models';

const props = withDefaults(
  defineProps<{
    role: RoleKind | null;
    label: string;
    admin?: boolean;
    /** Kiểu chữ không nền (dòng "Tuấn · Môi giới" phía trên bong bóng). */
    plain?: boolean;
  }>(),
  { admin: false, plain: false },
);

const cls = computed(() => [props.role ?? 'host', props.admin ? 'admin' : '', props.plain ? 'plain' : ''].join(' ').trim());
</script>

<template>
  <component :is="'pt-role-tag'">
    <span :class="cls">{{ label }}</span>
  </component>
</template>

<style scoped lang="scss">
pt-role-tag {
  display: inline-flex;
  flex: none;
}

span {
  display: inline-block;
  padding: 2px 7px;
  border-radius: var(--pt-radius-tag);
  font-size: var(--pt-fs-tag);
  font-weight: var(--pt-fw-semibold);
  line-height: 1.3;
  white-space: nowrap;
}

.customer {
  background: var(--pt-tag-customer-bg);
  color: var(--pt-tag-customer-fg);
}

.broker,
.host {
  background: var(--pt-tag-host-bg);
  color: var(--pt-tag-host-fg);
}

.broker.admin {
  background: var(--pt-tag-broker-admin-bg);
  color: var(--pt-tag-broker-admin-fg);
}

.support {
  background: var(--pt-tag-support-bg);
  color: var(--pt-tag-support-fg);
}

.plain {
  padding: 0;
  background: none;
  color: var(--pt-teal-dark);
}

.plain.customer {
  color: var(--pt-tag-customer-fg);
}
</style>
