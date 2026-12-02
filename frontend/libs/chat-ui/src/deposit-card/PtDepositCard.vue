<script setup lang="ts">
/**
 * Thẻ phiếu đặt cọc (AdminChat.png): icon thẻ, "Phiếu đặt cọc · P.402", số tiền, trạng thái (vàng khi chờ),
 * nút "Xem phiếu" viền teal → container gọi `pt.openDeposit(depositId)`.
 */
import PtIcon from '../icon/PtIcon.vue';
import type { DepositView } from '../models/view-models';

defineProps<{ deposit: DepositView }>();

const emit = defineEmits<{ openDeposit: [depositId: string] }>();
</script>

<template>
  <component :is="'pt-deposit-card'">
    <article class="card" :aria-label="deposit.title">
      <div class="head">
        <span class="ico"><PtIcon name="card" :size="20" /></span>
        <div>
          <h3>{{ deposit.title }}</h3>
          <p v-if="deposit.subtitle">{{ deposit.subtitle }}</p>
        </div>
      </div>
      <dl>
        <div class="kv">
          <dt>Số tiền cọc</dt>
          <dd class="amount">{{ deposit.amount }}</dd>
        </div>
        <div class="kv">
          <dt>Trạng thái</dt>
          <dd>
            <span class="status" :class="{ pending: deposit.pending }">{{ deposit.statusLabel }}</span>
          </dd>
        </div>
      </dl>
      <button type="button" class="view" @click="emit('openDeposit', deposit.id)">Xem phiếu</button>
    </article>
  </component>
</template>

<style scoped lang="scss">
pt-deposit-card {
  display: block;
  width: 100%;
  max-width: 390px;
}

.card {
  padding: var(--pt-space-4);
  border: 1px solid var(--pt-border);
  border-radius: var(--pt-radius-card);
  background: var(--pt-surface);
}

.head {
  display: flex;
  gap: var(--pt-space-3);
  align-items: center;
  margin-bottom: var(--pt-space-3);
}

.ico {
  display: inline-flex;
  flex: none;
  align-items: center;
  justify-content: center;
  width: 36px;
  height: 36px;
  border-radius: var(--pt-radius-button);
  color: var(--pt-teal-dark);
  background: var(--pt-teal-50);
}

h3 {
  font-size: var(--pt-fs-body);
  font-weight: var(--pt-fw-bold);
}

p {
  font-size: var(--pt-fs-sub);
  color: var(--pt-muted);
}

dl {
  margin: 0 0 var(--pt-space-3);
}

.kv {
  display: flex;
  justify-content: space-between;
  padding: 4px 0;
  font-size: var(--pt-fs-sub);
}

dt {
  color: var(--pt-muted);
}

dd {
  margin: 0;
}

.amount {
  font-weight: var(--pt-fw-bold);
}

.status {
  padding: 2px 8px;
  border-radius: var(--pt-radius-tag);
  font-weight: var(--pt-fw-semibold);
  background: var(--pt-teal-50);
  color: var(--pt-teal-dark);
}

.status.pending {
  background: var(--pt-pending-bg);
  color: var(--pt-pending-fg);
}

.view {
  width: 100%;
  min-height: var(--pt-touch);
  border: 1px solid var(--pt-teal);
  border-radius: var(--pt-radius-button);
  font-weight: var(--pt-fw-semibold);
  color: var(--pt-teal-dark);
  background: var(--pt-surface);
}
</style>
