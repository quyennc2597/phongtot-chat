<script setup lang="ts">
/**
 * Thẻ lịch hẹn.
 * - Đã xác nhận (MobileChat.png): icon lịch nền teal-50, nút "Đổi giờ" (viền) + "Chỉ đường" (teal). Web: link "Chỉ đường" bên phải.
 * - Yêu cầu xem phòng (MobileHost.png, người nhận): "Đề xuất giờ khác" (viền) + "Xác nhận" (teal).
 */
import PtIcon from '../icon/PtIcon.vue';
import type { AppointmentView } from '../models/view-models';
import type { AppointmentAction, AppointmentCardVariant } from './types';

withDefaults(
  defineProps<{
    appointment: AppointmentView;
    variant?: AppointmentCardVariant;
    /** Người xem là bên nhận yêu cầu (chủ nhà) → hiện "Đề xuất giờ khác" / "Xác nhận". */
    canRespond?: boolean;
  }>(),
  { variant: 'mobile', canRespond: true },
);

const emit = defineEmits<{ act: [action: AppointmentAction] }>();
</script>

<template>
  <component :is="'pt-appointment-card'">
    <article class="card" :class="{ web: variant === 'web' }" :aria-label="appointment.title">
      <div class="head">
        <span class="ico"><PtIcon name="calendar" :size="20" /></span>
        <div class="txt">
          <h3>{{ appointment.title }}</h3>
          <p>{{ appointment.subtitle }}</p>
        </div>
        <button
          v-if="variant === 'web' && appointment.status === 'confirmed'"
          type="button"
          class="link"
          @click="emit('act', 'directions')"
        >
          Chỉ đường
        </button>
      </div>
      <div v-if="variant === 'mobile' && appointment.status === 'confirmed'" class="actions">
        <button type="button" class="btn" @click="emit('act', 'reschedule')">Đổi giờ</button>
        <button type="button" class="btn primary" @click="emit('act', 'directions')">Chỉ đường</button>
      </div>
      <div v-if="appointment.status === 'requested' && canRespond" class="actions wide">
        <button type="button" class="btn" @click="emit('act', 'propose')">Đề xuất giờ khác</button>
        <button type="button" class="btn primary" @click="emit('act', 'confirm')">Xác nhận</button>
      </div>
    </article>
  </component>
</template>

<style scoped lang="scss">
pt-appointment-card {
  display: block;
}

.card {
  padding: var(--pt-space-3) var(--pt-space-4);
  border: 1px solid var(--pt-border);
  border-radius: var(--pt-radius-card);
  background: var(--pt-surface);
}

.card.web {
  max-width: 450px;
}

.head {
  display: flex;
  gap: var(--pt-space-3);
  align-items: center;
}

.ico {
  display: inline-flex;
  flex: none;
  align-items: center;
  justify-content: center;
  width: 36px;
  height: 36px;
  border-radius: var(--pt-radius-button);
  color: var(--pt-teal);
  background: var(--pt-teal-50);
}

.txt {
  flex: 1;
  min-width: 0;
}

h3 {
  font-size: var(--pt-fs-body);
  font-weight: var(--pt-fw-semibold);
}

p {
  font-size: var(--pt-fs-sub);
  color: var(--pt-muted);
}

.actions {
  display: flex;
  gap: var(--pt-space-2);
  margin-top: var(--pt-space-3);
}

.actions.wide .btn {
  flex: 1;
}

.btn {
  min-height: var(--pt-touch);
  padding: 0 var(--pt-space-4);
  border: 1px solid var(--pt-border);
  border-radius: var(--pt-radius-button);
  font-weight: var(--pt-fw-semibold);
  color: var(--pt-ink);
  background: var(--pt-surface);
}

.btn.primary {
  border-color: var(--pt-teal);
  color: var(--pt-on-accent);
  background: var(--pt-teal);
}

.link {
  min-height: var(--pt-touch);
  border: 0;
  background: none;
  font-weight: var(--pt-fw-semibold);
  color: var(--pt-teal);
}
</style>
