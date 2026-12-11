<script setup lang="ts">
/** Nhãn ngày ("Hôm nay") hoặc nhãn tin hệ thống, giữa khung chat, nền `--pt-chip-date`. */
withDefaults(
  defineProps<{
    label: string;
    /** Tin hệ thống ("Phòng Tốt Hỗ trợ bắt đầu cuộc trò chuyện · 16:55"). */
    system?: boolean;
    /** Tin hệ thống có link (vd. "Khách đang xem: …") → cả nhãn là link mở tab mới. */
    href?: string | null;
  }>(),
  { system: false, href: null },
);

/** Bấm link (chỉ khi có `href`). Cha có thể `preventDefault()` để tự xử lý (vd. trong app → mở màn tòa nhà native). */
const emit = defineEmits<{ open: [event: MouseEvent] }>();
</script>

<template>
  <component :is="'pt-date-chip'">
    <a
      v-if="href"
      class="link"
      :href="href"
      target="_blank"
      rel="noopener noreferrer"
      :title="href"
      role="note"
      @click="emit('open', $event)"
      >{{ label }}</a
    >
    <span v-else :role="system ? 'note' : 'separator'">{{ label }}</span>
  </component>
</template>

<style scoped lang="scss">
pt-date-chip {
  display: flex;
  justify-content: center;
  margin: var(--pt-space-2) 0;
}

span,
a {
  max-width: 90%;
  padding: 3px 10px;
  border-radius: var(--pt-radius-pill);
  font-size: var(--pt-fs-caption);
  color: var(--pt-muted-2);
  text-align: center;
  background: var(--pt-chip-date);
}

/* ---- mobile (Figma "Hôm nay"): nền trắng, bo 8 ---- */
.pt-mobile span,
.pt-mobile a {
  padding: 2px var(--pt-space-3);
  border-radius: var(--pt-space-2);
  line-height: 1.5;
  color: var(--pt-m-text-extra-1);
  background: var(--pt-surface);
}

a.link {
  color: var(--pt-teal-link);
  text-decoration: underline;
  overflow-wrap: anywhere;
}
</style>
