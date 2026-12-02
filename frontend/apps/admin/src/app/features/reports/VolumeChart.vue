<script setup lang="ts">
/**
 * Biểu đồ cột "số tin nhắn mỗi ngày" (1 chuỗi → không cần chú thích, tiêu đề đã gọi tên).
 * Cột mảnh, đầu cột bo 4px, cách nhau 2px, lưới mờ; rê chuột / focus một ngày → tooltip chi tiết theo vai trò.
 * Bảng "Theo ngày" ngay dưới là bản xem dạng bảng của cùng số liệu.
 */
import { computed, ref } from 'vue';
import type { MessageVolumeDay } from '../../core/report.models';

const props = defineProps<{ days: readonly MessageVolumeDay[] }>();

const hover = ref<number | null>(null);
const nf = new Intl.NumberFormat('vi-VN');

/** Trục y tròn số: 1, 2, 5 × 10^n. */
const max = computed(() => {
  const top = Math.max(1, ...props.days.map((d) => d.total));
  const pow = 10 ** Math.floor(Math.log10(top));
  const step = [1, 2, 5, 10].find((m) => m * pow >= top) ?? 10;
  return step * pow;
});
const ticks = computed(() => [0, 0.5, 1].map((f) => Math.round(max.value * f)));
/** Nhãn trục x: tối đa ~10 nhãn để không chồng chữ. */
const labelEvery = computed(() => Math.max(1, Math.ceil(props.days.length / 10)));
const active = computed(() => (hover.value === null ? null : (props.days[hover.value] ?? null)));
const tipLeft = computed(() => (hover.value === null ? '0%' : `${((hover.value + 0.5) / props.days.length) * 100}%`));

function short(day: string): string {
  const [, m, d] = day.split('-');
  return `${d}/${m}`;
}

function height(total: number): string {
  return `${(total / max.value) * 100}%`;
}
</script>

<template>
  <div class="chart" @mouseleave="hover = null">
    <div class="plot">
      <div class="grid" aria-hidden="true">
        <div v-for="t in [...ticks].reverse()" :key="t" class="line">
          <span>{{ nf.format(t) }}</span>
        </div>
      </div>
      <div class="bars" role="list" aria-label="Số tin nhắn mỗi ngày">
        <button
          v-for="(d, i) in days"
          :key="d.day"
          type="button"
          role="listitem"
          class="col"
          :class="{ on: hover === i }"
          :aria-label="`${short(d.day)}: ${nf.format(d.total)} tin`"
          @mouseenter="hover = i"
          @focus="hover = i"
          @blur="hover = null"
        >
          <span class="bar" :style="{ height: height(d.total) }"></span>
        </button>
      </div>
      <div v-if="active" class="tip" role="status" :style="{ left: tipLeft }">
        <strong>{{ short(active.day) }} · {{ nf.format(active.total) }} tin</strong>
        <span>Khách {{ nf.format(active.customer) }} · Môi giới {{ nf.format(active.broker) }}</span>
        <span>Chủ nhà {{ nf.format(active.host) }} · Hỗ trợ {{ nf.format(active.admin) }}</span>
        <span>Hội thoại mới {{ nf.format(active.newConversations) }}</span>
      </div>
    </div>
    <div class="axis" aria-hidden="true">
      <span v-for="(d, i) in days" :key="d.day" class="tick">{{ i % labelEvery === 0 ? short(d.day) : '' }}</span>
    </div>
  </div>
</template>

<style scoped lang="scss">
.chart {
  --axis-w: 44px;

  position: relative;
  margin-top: var(--pt-space-3);
}

.plot {
  position: relative;
  height: 200px;
  margin-left: var(--axis-w);
}

.grid {
  position: absolute;
  inset: 0;
  display: flex;
  flex-direction: column;
  justify-content: space-between;
  pointer-events: none;

  .line {
    position: relative;
    border-top: 1px solid var(--pt-divider);

    span {
      position: absolute;
      top: -8px;
      left: calc(-1 * var(--axis-w));
      width: calc(var(--axis-w) - 8px);
      font-size: var(--pt-fs-caption);
      color: var(--pt-muted);
      text-align: right;
    }
  }
}

.bars {
  position: absolute;
  inset: 0;
  display: flex;
  gap: 2px;
  align-items: flex-end;
}

.col {
  display: flex;
  flex: 1;
  align-items: flex-end;
  height: 100%;
  min-width: 0;
  padding: 0;
  border: 0;
  background: transparent;
  cursor: default;

  &:focus-visible {
    outline: 2px solid var(--pt-focus-ring);
    outline-offset: 1px;
  }
}

.bar {
  width: 100%;
  min-height: 0;
  border-radius: 4px 4px 0 0;
  background: var(--pt-teal);
  transition: background 0.12s;
}

.col.on .bar {
  background: var(--pt-teal-dark);
}

.tip {
  position: absolute;
  top: 0;
  z-index: 1;
  display: flex;
  flex-direction: column;
  gap: 2px;
  padding: var(--pt-space-2) var(--pt-space-3);
  border: 1px solid var(--pt-border);
  border-radius: var(--pt-radius-button);
  font-size: var(--pt-fs-caption);
  white-space: nowrap;
  color: var(--pt-muted-2);
  background: var(--pt-surface);
  box-shadow: var(--pt-shadow-card);
  transform: translateX(-50%);
  pointer-events: none;

  strong {
    font-size: var(--pt-fs-sub);
    color: var(--pt-ink);
  }
}

.axis {
  display: flex;
  gap: 2px;
  margin-top: 4px;
  margin-left: var(--axis-w);

  .tick {
    flex: 1;
    min-width: 0;
    overflow: visible;
    font-size: var(--pt-fs-caption);
    white-space: nowrap;
    color: var(--pt-muted);
  }
}
</style>
