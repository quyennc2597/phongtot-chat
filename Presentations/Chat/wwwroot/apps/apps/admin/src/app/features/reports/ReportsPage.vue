<script setup lang="ts">
/**
 * Báo cáo quản lý tin nhắn (D-038) — 5 báo cáo: lưu lượng tin, chất lượng hỗ trợ, môi giới / chủ nhà trả lời khách,
 * hội thoại tồn đọng, kiểm duyệt & vi phạm. Số liệu tính ở server (GET /api/admin/stats/*), ngày theo giờ máy chủ.
 * Mỗi bảng xuất được CSV (mở bằng Excel, UTF-8 có BOM).
 */
import { computed, ref, shallowRef, watch } from 'vue';
import { RouterLink } from 'vue-router';
import { type AppType, ConversationType, HttpError, ParticipantStatus, inject, roleLabel } from '@phongtot/chat-core';
import { PtIcon } from '@phongtot/chat-ui';
import { AdminApiService } from '../../core/admin-api.service';
import type {
  BacklogReport,
  MessageVolumeReport,
  ModerationReport,
  ReportPeriod,
  ResponderReport,
  SupportReport,
} from '../../core/report.models';
import VolumeChart from './VolumeChart.vue';

type TabKey = 'messages' | 'support' | 'responders' | 'backlog' | 'moderation';

interface TabDef {
  key: TabKey;
  label: string;
  intro: string;
}

const messagesTab: TabDef = {
  key: 'messages',
  label: 'Lưu lượng tin nhắn',
  intro: 'Số tin nhắn, hội thoại mới và người dùng hoạt động theo ngày.',
};

const tabs: readonly TabDef[] = [
  messagesTab,
  {
    key: 'support',
    label: 'Chất lượng hỗ trợ',
    intro: 'Hội thoại gửi tới Phòng Tốt Hỗ trợ trong kỳ: phản hồi lần đầu mất bao lâu, ai đang xử lý.',
  },
  {
    key: 'responders',
    label: 'Môi giới / chủ nhà trả lời',
    intro: 'Hội thoại khách nhắn trước trong kỳ: môi giới / chủ nhà có trả lời không và sau bao lâu.',
  },
  {
    key: 'backlog',
    label: 'Hội thoại tồn đọng',
    intro: 'Khách đang chờ: tin cuối là của khách và chưa ai trả lời (tính tới hiện tại, không theo khoảng ngày).',
  },
  {
    key: 'moderation',
    label: 'Kiểm duyệt & vi phạm',
    intro: 'Tin bị gắn cờ tự động, bị admin ẩn, bị thu hồi; báo cáo vi phạm và tài khoản bị hạn chế.',
  },
];

const presets = [7, 30, 90] as const;
const waitOptions = [
  { value: 0, label: 'Tất cả' },
  { value: 60, label: 'Chờ ≥ 1 giờ' },
  { value: 240, label: 'Chờ ≥ 4 giờ' },
  { value: 1440, label: 'Chờ ≥ 24 giờ' },
] as const;

const api = inject(AdminApiService);

const tab = shallowRef<TabDef>(messagesTab);
const period = ref<ReportPeriod>(lastDays(30));
const minWait = ref(60);
const loading = ref(false);
const error = ref<string | null>(null);

const volume = shallowRef<MessageVolumeReport | null>(null);
const support = shallowRef<SupportReport | null>(null);
const responders = shallowRef<ResponderReport | null>(null);
const backlog = shallowRef<BacklogReport | null>(null);
const moderation = shallowRef<ModerationReport | null>(null);

const usesPeriod = computed(() => tab.value.key !== 'backlog');
const activePreset = computed(() => presets.find((d) => sameRange(period.value, lastDays(d))) ?? null);

const typeLabels: Record<number, string> = {
  1: 'Văn bản',
  2: 'Ảnh',
  3: 'Video',
  4: 'Tệp',
  5: 'Vị trí',
  6: 'Thẻ phòng',
  7: 'Lịch hẹn',
  8: 'Phiếu đặt cọc',
  9: 'Tin hệ thống',
};
const reportReasonLabels: Record<number, string> = {
  1: 'Spam',
  2: 'Lăng mạ / quấy rối',
  3: 'Lừa đảo',
  4: 'Đòi thanh toán ngoài nền tảng',
  5: 'Khác',
};
const flagLabels: Record<string, string> = {
  off_platform_payment: 'Thanh toán ngoài nền tảng',
  abusive_language: 'Ngôn từ thô tục',
};

// ---------------------------------------------------------------- tải dữ liệu

async function load(): Promise<void> {
  if (usesPeriod.value && period.value.from > period.value.to) {
    error.value = 'Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.';
    return;
  }
  loading.value = true;
  error.value = null;
  try {
    const p = { ...period.value };
    switch (tab.value.key) {
      case 'messages':
        volume.value = await api.statsMessages(p);
        break;
      case 'support':
        support.value = await api.statsSupport(p);
        break;
      case 'responders':
        responders.value = await api.statsResponders(p);
        break;
      case 'backlog':
        backlog.value = await api.statsBacklog(minWait.value);
        break;
      case 'moderation':
        moderation.value = await api.statsModeration(p);
        break;
    }
  } catch (e: unknown) {
    error.value = e instanceof HttpError && e.problem?.title ? e.problem.title : 'Không tải được báo cáo. Vui lòng thử lại.';
  } finally {
    loading.value = false;
  }
}

watch([tab, period, minWait], () => void load(), { immediate: true, deep: true });

function selectTab(t: TabDef): void {
  tab.value = t;
}

function setPreset(days: number): void {
  period.value = lastDays(days);
}

// ---------------------------------------------------------------- định dạng

function isoDay(d: Date): string {
  const p = (n: number): string => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}`;
}

function lastDays(days: number): ReportPeriod {
  const to = new Date();
  const from = new Date(to);
  from.setDate(to.getDate() - (days - 1));
  return { from: isoDay(from), to: isoDay(to) };
}

function sameRange(a: ReportPeriod, b: ReportPeriod): boolean {
  return a.from === b.from && a.to === b.to;
}

const nf = new Intl.NumberFormat('vi-VN');

function num(n: number | null | undefined): string {
  return n === null || n === undefined ? '—' : nf.format(n);
}

function pct(n: number | null | undefined): string {
  return n === null || n === undefined ? '—' : `${nf.format(n)}%`;
}

/** Phút → "45 phút", "2 giờ 5 phút", "3 ngày 4 giờ". */
function duration(minutes: number | null | undefined): string {
  if (minutes === null || minutes === undefined) return '—';
  const m = Math.round(minutes);
  if (m < 1) return '< 1 phút';
  if (m < 60) return `${m} phút`;
  const h = Math.floor(m / 60);
  if (h < 24) return m % 60 ? `${h} giờ ${m % 60} phút` : `${h} giờ`;
  const d = Math.floor(h / 24);
  return h % 24 ? `${d} ngày ${h % 24} giờ` : `${d} ngày`;
}

function shortDay(day: string): string {
  const [, m, d] = day.split('-');
  return `${d}/${m}`;
}

function role(app: AppType | null | undefined): string {
  return roleLabel(app, true);
}

function participantStatus(s: ParticipantStatus): string {
  return s === ParticipantStatus.Banned ? 'Bị khoá' : s === ParticipantStatus.Restricted ? 'Bị hạn chế' : 'Hoạt động';
}

function conversationLink(r: BacklogReport['rows'][number]): string {
  return r.typeId === ConversationType.Support ? `/inbox/${r.conversationId}` : `/monitor/${r.conversationId}`;
}

const busyDays = computed(() => moderation.value?.days.filter((d) => d.flagged + d.hidden + d.recalled + d.reports > 0) ?? []);

// ---------------------------------------------------------------- xuất CSV

function exportCsv(name: string, header: string[], rows: (string | number | null)[][]): void {
  const cell = (v: string | number | null): string => {
    const s = v === null ? '' : String(v);
    return /[",\n]/.test(s) ? `"${s.replace(/"/g, '""')}"` : s;
  };
  const csv = [header, ...rows].map((r) => r.map(cell).join(',')).join('\r\n');
  const blob = new Blob(['﻿' + csv], { type: 'text/csv;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = `${name}${usesPeriod.value ? `_${period.value.from}_${period.value.to}` : ''}.csv`;
  a.click();
  URL.revokeObjectURL(url);
}

function exportCurrent(): void {
  switch (tab.value.key) {
    case 'messages':
      if (volume.value)
        exportCsv(
          'luu-luong-tin-nhan',
          ['Ngày', 'Tổng tin', 'Khách', 'Môi giới', 'Chủ nhà', 'Hỗ trợ', 'Hệ thống', 'Người gửi', 'Hội thoại mới'],
          volume.value.days.map((d) => [
            d.day,
            d.total,
            d.customer,
            d.broker,
            d.host,
            d.admin,
            d.system,
            d.activeSenders,
            d.newConversations,
          ]),
        );
      break;
    case 'support':
      if (support.value)
        exportCsv(
          'chat-luong-ho-tro',
          ['Admin', 'Phản hồi lần đầu', 'Thời gian phản hồi TB (phút)', 'Tin đã gửi', 'Đã xử lý xong'],
          support.value.agents.map((a) => [a.displayName, a.firstReplies, a.avgFirstReplyMinutes, a.messagesSent, a.resolved]),
        );
      break;
    case 'responders':
      if (responders.value)
        exportCsv(
          'moi-gioi-chu-nha-tra-loi',
          ['Người', 'Vai trò', 'Khách nhắn', 'Đã trả lời', 'Chưa trả lời', 'Tỷ lệ trả lời (%)', 'Trả lời lần đầu TB (phút)'],
          responders.value.rows.map((r) => [
            r.displayName,
            role(r.appTypeId),
            r.received,
            r.replied,
            r.unreplied,
            r.replyRatePercent,
            r.avgFirstReplyMinutes,
          ]),
        );
      break;
    case 'backlog':
      if (backlog.value)
        exportCsv(
          'hoi-thoai-ton-dong',
          ['Đã chờ (phút)', 'Khách', 'Cần trả lời', 'Phòng / ngữ cảnh', 'Tin cuối', 'Mã hội thoại'],
          backlog.value.rows.map((r) => [
            r.waitingMinutes,
            r.senderName,
            r.waitingForName ?? 'Phòng Tốt Hỗ trợ',
            r.contextTitle,
            r.lastMessagePreview,
            r.conversationId,
          ]),
        );
      break;
    case 'moderation':
      if (moderation.value)
        exportCsv(
          'kiem-duyet-vi-pham',
          ['Người bị báo cáo', 'Vai trò', 'Trạng thái', 'Số báo cáo', 'Tin bị ẩn'],
          moderation.value.topReported.map((r) => [
            r.displayName,
            role(r.appTypeId),
            participantStatus(r.statusId),
            r.reports,
            r.hiddenMessages,
          ]),
        );
      break;
  }
}
</script>

<template>
  <component :is="'pt-reports-page'">
    <div class="page">
      <h1>Báo cáo tin nhắn</h1>
      <div class="tabs" role="tablist" aria-label="Loại báo cáo">
        <button
          v-for="t in tabs"
          :key="t.key"
          type="button"
          role="tab"
          class="tab"
          :class="{ active: tab.key === t.key }"
          :aria-selected="tab.key === t.key"
          @click="selectTab(t)"
        >
          {{ t.label }}
        </button>
      </div>
      <p class="sub">{{ tab.intro }}</p>

      <div class="filters">
        <template v-if="usesPeriod">
          <div class="presets" role="group" aria-label="Khoảng thời gian nhanh">
            <button
              v-for="d in presets"
              :key="d"
              type="button"
              class="pt-btn pt-btn--sm"
              :class="{ 'is-on': activePreset === d }"
              :aria-pressed="activePreset === d"
              @click="setPreset(d)"
            >
              {{ d }} ngày
            </button>
          </div>
          <label class="field">
            <span>Từ ngày</span>
            <input v-model="period.from" type="date" :max="period.to" />
          </label>
          <label class="field">
            <span>Đến ngày</span>
            <input v-model="period.to" type="date" :min="period.from" />
          </label>
        </template>
        <label v-else class="field">
          <span>Hiển thị</span>
          <select v-model.number="minWait">
            <option v-for="o in waitOptions" :key="o.value" :value="o.value">{{ o.label }}</option>
          </select>
        </label>
        <div class="spacer"></div>
        <button type="button" class="pt-btn pt-btn--sm" :disabled="loading" @click="load()">
          <PtIcon name="retry" :size="16" />
          Tải lại
        </button>
        <button type="button" class="pt-btn pt-btn--sm" :disabled="loading" @click="exportCurrent()">
          <PtIcon name="download" :size="16" />
          Xuất CSV
        </button>
      </div>

      <p v-if="error" class="err" role="alert">{{ error }}</p>
      <p v-if="loading" class="loading" role="status">Đang tải báo cáo…</p>

      <!-- 1. Lưu lượng tin nhắn -->
      <section v-if="tab.key === 'messages' && volume" :aria-busy="loading">
        <div class="tiles">
          <div class="tile">
            <span>Tin nhắn</span><strong>{{ num(volume.totals.messages) }}</strong>
          </div>
          <div class="tile">
            <span>Hội thoại mới</span><strong>{{ num(volume.totals.newConversations) }}</strong>
          </div>
          <div class="tile">
            <span>Hội thoại có tin</span><strong>{{ num(volume.totals.activeConversations) }}</strong>
          </div>
          <div class="tile">
            <span>Người gửi hoạt động</span><strong>{{ num(volume.totals.activeSenders) }}</strong>
          </div>
          <div class="tile">
            <span>Tin bị thu hồi</span><strong>{{ num(volume.totals.recalled) }}</strong>
          </div>
        </div>
        <div class="panel">
          <h2>Số tin nhắn mỗi ngày</h2>
          <VolumeChart :days="volume.days" />
        </div>
        <div class="two">
          <div class="pt-table-wrap">
            <table class="pt-table">
              <caption>
                Theo ngày
              </caption>
              <thead>
                <tr>
                  <th scope="col">Ngày</th>
                  <th scope="col" class="n">Tổng</th>
                  <th scope="col" class="n">Khách</th>
                  <th scope="col" class="n">Môi giới</th>
                  <th scope="col" class="n">Chủ nhà</th>
                  <th scope="col" class="n">Hỗ trợ</th>
                  <th scope="col" class="n">Người gửi</th>
                  <th scope="col" class="n">HT mới</th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="d in [...volume.days].reverse()" :key="d.day" :class="{ 'pt-table__off': d.total === 0 }">
                  <td data-label="Ngày">{{ shortDay(d.day) }}</td>
                  <td class="n" data-label="Tổng">
                    <strong>{{ num(d.total) }}</strong>
                  </td>
                  <td class="n" data-label="Khách">{{ num(d.customer) }}</td>
                  <td class="n" data-label="Môi giới">{{ num(d.broker) }}</td>
                  <td class="n" data-label="Chủ nhà">{{ num(d.host) }}</td>
                  <td class="n" data-label="Hỗ trợ">{{ num(d.admin) }}</td>
                  <td class="n" data-label="Người gửi">{{ num(d.activeSenders) }}</td>
                  <td class="n" data-label="Hội thoại mới">{{ num(d.newConversations) }}</td>
                </tr>
              </tbody>
            </table>
          </div>
          <div class="pt-table-wrap narrow">
            <table class="pt-table">
              <caption>
                Theo loại tin
              </caption>
              <thead>
                <tr>
                  <th scope="col">Loại tin</th>
                  <th scope="col" class="n">Số tin</th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="t in volume.byTypeId" :key="t.key">
                  <td data-label="Loại tin">{{ typeLabels[t.key] ?? t.key }}</td>
                  <td class="n" data-label="Số tin">{{ num(t.count) }}</td>
                </tr>
                <tr v-if="volume.byTypeId.length === 0">
                  <td colspan="2" class="pt-table__empty">Chưa có tin nhắn trong kỳ.</td>
                </tr>
              </tbody>
            </table>
          </div>
        </div>
      </section>

      <!-- 2. Chất lượng hỗ trợ -->
      <section v-if="tab.key === 'support' && support" :aria-busy="loading">
        <div class="tiles">
          <div class="tile">
            <span>Hội thoại hỗ trợ</span><strong>{{ num(support.conversations) }}</strong>
          </div>
          <div class="tile">
            <span>Chưa phản hồi</span><strong :class="{ bad: support.unreplied > 0 }">{{ num(support.unreplied) }}</strong>
          </div>
          <div class="tile">
            <span>Phản hồi lần đầu (trung vị)</span><strong>{{ duration(support.medianFirstReplyMinutes) }}</strong>
          </div>
          <div class="tile">
            <span>Phản hồi lần đầu (trung bình)</span><strong>{{ duration(support.avgFirstReplyMinutes) }}</strong>
          </div>
          <div class="tile">
            <span>Phản hồi trong 5 phút</span><strong>{{ pct(support.repliedWithin5MinutesPercent) }}</strong>
          </div>
          <div class="tile">
            <span>Phản hồi trong 1 giờ</span><strong>{{ pct(support.repliedWithin1HourPercent) }}</strong>
          </div>
          <div class="tile">
            <span>Đã xử lý xong</span><strong>{{ num(support.resolved) }}</strong>
          </div>
        </div>
        <p class="note">Trung vị cho biết phần lớn người dùng chờ bao lâu (ít bị ảnh hưởng bởi vài ca chờ rất lâu).</p>
        <div class="pt-table-wrap">
          <table class="pt-table">
            <caption>
              Theo từng admin
            </caption>
            <thead>
              <tr>
                <th scope="col">Admin</th>
                <th scope="col" class="n">Phản hồi lần đầu</th>
                <th scope="col" class="n">Thời gian phản hồi TB</th>
                <th scope="col" class="n">Tin đã gửi</th>
                <th scope="col" class="n">Đã xử lý xong</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="a in support.agents" :key="a.participantId">
                <td data-label="Admin">
                  <strong>{{ a.displayName }}</strong>
                </td>
                <td class="n" data-label="Phản hồi lần đầu">{{ num(a.firstReplies) }}</td>
                <td class="n" data-label="Thời gian phản hồi TB">{{ duration(a.avgFirstReplyMinutes) }}</td>
                <td class="n" data-label="Tin đã gửi">{{ num(a.messagesSent) }}</td>
                <td class="n" data-label="Đã xử lý xong">{{ num(a.resolved) }}</td>
              </tr>
              <tr v-if="support.agents.length === 0">
                <td colspan="5" class="pt-table__empty">Chưa có hoạt động hỗ trợ trong kỳ.</td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>

      <!-- 3. Môi giới / chủ nhà trả lời khách -->
      <section v-if="tab.key === 'responders' && responders" :aria-busy="loading">
        <div class="tiles">
          <div class="tile">
            <span>Hội thoại khách mở</span><strong>{{ num(responders.received) }}</strong>
          </div>
          <div class="tile">
            <span>Đã được trả lời</span><strong>{{ num(responders.replied) }}</strong>
          </div>
          <div class="tile">
            <span>Tỷ lệ trả lời</span><strong>{{ pct(responders.replyRatePercent) }}</strong>
          </div>
          <div class="tile">
            <span>Trả lời lần đầu (TB)</span><strong>{{ duration(responders.avgFirstReplyMinutes) }}</strong>
          </div>
        </div>
        <div class="pt-table-wrap">
          <table class="pt-table">
            <caption>
              Theo từng môi giới / chủ nhà (nhiều khách nhắn nhất trước)
            </caption>
            <thead>
              <tr>
                <th scope="col">Người</th>
                <th scope="col">Vai trò</th>
                <th scope="col" class="n">Khách nhắn</th>
                <th scope="col" class="n">Đã trả lời</th>
                <th scope="col" class="n">Chưa trả lời</th>
                <th scope="col" class="n">Tỷ lệ trả lời</th>
                <th scope="col" class="n">Trả lời lần đầu TB</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="r in responders.rows" :key="r.participantId">
                <td data-label="Người">
                  <strong>{{ r.displayName }}</strong>
                </td>
                <td data-label="Vai trò">{{ role(r.appTypeId) }}</td>
                <td class="n" data-label="Khách nhắn">{{ num(r.received) }}</td>
                <td class="n" data-label="Đã trả lời">{{ num(r.replied) }}</td>
                <td class="n" data-label="Chưa trả lời">{{ num(r.unreplied) }}</td>
                <td class="n" data-label="Tỷ lệ trả lời">
                  <span v-if="r.replyRatePercent < 50" class="pt-badge warn">
                    <PtIcon name="alert" :size="14" />
                    {{ pct(r.replyRatePercent) }}
                  </span>
                  <template v-else>{{ pct(r.replyRatePercent) }}</template>
                </td>
                <td class="n" data-label="Trả lời lần đầu TB">{{ duration(r.avgFirstReplyMinutes) }}</td>
              </tr>
              <tr v-if="responders.rows.length === 0">
                <td colspan="7" class="pt-table__empty">Chưa có khách nhắn môi giới / chủ nhà trong kỳ.</td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>

      <!-- 4. Hội thoại tồn đọng -->
      <section v-if="tab.key === 'backlog' && backlog" :aria-busy="loading">
        <div class="tiles">
          <div class="tile">
            <span>Đang chờ trả lời</span><strong>{{ num(backlog.summary.total) }}</strong>
          </div>
          <div class="tile">
            <span>Dưới 1 giờ</span><strong>{{ num(backlog.summary.under1Hour) }}</strong>
          </div>
          <div class="tile">
            <span>1 – 4 giờ</span><strong>{{ num(backlog.summary.from1To4Hours) }}</strong>
          </div>
          <div class="tile">
            <span>4 – 24 giờ</span><strong>{{ num(backlog.summary.from4To24Hours) }}</strong>
          </div>
          <div class="tile">
            <span>Quá 24 giờ</span><strong :class="{ bad: backlog.summary.over24Hours > 0 }">{{ num(backlog.summary.over24Hours) }}</strong>
          </div>
          <div class="tile">
            <span>Chờ Phòng Tốt Hỗ trợ</span><strong>{{ num(backlog.summary.support) }}</strong>
          </div>
          <div class="tile">
            <span>Chờ môi giới / chủ nhà</span><strong>{{ num(backlog.summary.direct) }}</strong>
          </div>
        </div>
        <div class="pt-table-wrap">
          <table class="pt-table">
            <caption>
              Chờ lâu nhất trước (tối đa 200 hội thoại)
            </caption>
            <thead>
              <tr>
                <th scope="col">Đã chờ</th>
                <th scope="col">Khách</th>
                <th scope="col">Cần trả lời</th>
                <th scope="col">Phòng / ngữ cảnh</th>
                <th scope="col">Tin cuối</th>
                <th scope="col" class="pt-table__actions"><span class="pt-visually-hidden">Mở</span></th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="r in backlog.rows" :key="r.conversationId">
                <td class="nowrap" data-label="Đã chờ">
                  <strong :class="{ bad: r.waitingMinutes >= 1440 }">{{ duration(r.waitingMinutes) }}</strong>
                </td>
                <td data-label="Khách">{{ r.senderName }}</td>
                <td data-label="Cần trả lời">
                  {{ r.waitingForName ?? 'Phòng Tốt Hỗ trợ' }}
                  <span v-if="r.waitingForAppTypeId" class="muted"> · {{ role(r.waitingForAppTypeId) }}</span>
                </td>
                <td data-label="Phòng / ngữ cảnh">{{ r.contextTitle ?? '—' }}</td>
                <td class="pt-table__text" data-label="Tin cuối">{{ r.lastMessagePreview }}</td>
                <td class="pt-table__actions">
                  <RouterLink class="pt-btn pt-btn--sm" :to="conversationLink(r)">Mở</RouterLink>
                </td>
              </tr>
              <tr v-if="backlog.rows.length === 0">
                <td colspan="6" class="pt-table__empty">Không có hội thoại nào đang chờ theo điều kiện này.</td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>

      <!-- 5. Kiểm duyệt & vi phạm -->
      <section v-if="tab.key === 'moderation' && moderation" :aria-busy="loading">
        <div class="tiles">
          <div class="tile">
            <span>Tin bị gắn cờ</span><strong>{{ num(moderation.totals.flagged) }}</strong>
          </div>
          <div class="tile">
            <span>Tin admin ẩn</span><strong>{{ num(moderation.totals.hidden) }}</strong>
          </div>
          <div class="tile">
            <span>Tin bị thu hồi</span><strong>{{ num(moderation.totals.recalled) }}</strong>
          </div>
          <div class="tile">
            <span>Báo cáo vi phạm</span><strong>{{ num(moderation.totals.reports) }}</strong>
          </div>
          <div class="tile">
            <span>Báo cáo chờ xử lý</span
            ><strong :class="{ bad: moderation.totals.reportsOpen > 0 }">{{ num(moderation.totals.reportsOpen) }}</strong>
          </div>
          <div class="tile">
            <span>Lần hạn chế / khoá tài khoản</span><strong>{{ num(moderation.totals.restrictions) }}</strong>
          </div>
        </div>
        <div class="two">
          <div class="pt-table-wrap">
            <table class="pt-table">
              <caption>
                Lý do gắn cờ tự động
              </caption>
              <thead>
                <tr>
                  <th scope="col">Lý do</th>
                  <th scope="col" class="n">Số tin</th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="r in moderation.flagReasons" :key="r.key">
                  <td data-label="Lý do">{{ flagLabels[r.key] ?? r.key }}</td>
                  <td class="n" data-label="Số tin">{{ num(r.count) }}</td>
                </tr>
                <tr v-if="moderation.flagReasons.length === 0">
                  <td colspan="2" class="pt-table__empty">Không có tin bị gắn cờ.</td>
                </tr>
              </tbody>
            </table>
          </div>
          <div class="pt-table-wrap">
            <table class="pt-table">
              <caption>
                Lý do người dùng báo cáo
              </caption>
              <thead>
                <tr>
                  <th scope="col">Lý do</th>
                  <th scope="col" class="n">Số báo cáo</th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="r in moderation.reportReasons" :key="r.key">
                  <td data-label="Lý do">{{ reportReasonLabels[r.key] ?? r.key }}</td>
                  <td class="n" data-label="Số báo cáo">{{ num(r.count) }}</td>
                </tr>
                <tr v-if="moderation.reportReasons.length === 0">
                  <td colspan="2" class="pt-table__empty">Không có báo cáo vi phạm.</td>
                </tr>
              </tbody>
            </table>
          </div>
        </div>
        <div class="pt-table-wrap">
          <table class="pt-table">
            <caption>
              Người bị báo cáo nhiều nhất
            </caption>
            <thead>
              <tr>
                <th scope="col">Người</th>
                <th scope="col">Vai trò</th>
                <th scope="col">Trạng thái</th>
                <th scope="col" class="n">Số báo cáo</th>
                <th scope="col" class="n">Tin bị ẩn</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="r in moderation.topReported" :key="r.participantId">
                <td data-label="Người">
                  <strong>{{ r.displayName }}</strong>
                </td>
                <td data-label="Vai trò">{{ role(r.appTypeId) }}</td>
                <td data-label="Trạng thái">
                  <span class="pt-badge" :class="{ 'pt-badge--on': r.statusId === ParticipantStatus.Active }">{{
                    participantStatus(r.statusId)
                  }}</span>
                </td>
                <td class="n" data-label="Số báo cáo">{{ num(r.reports) }}</td>
                <td class="n" data-label="Tin bị ẩn">{{ num(r.hiddenMessages) }}</td>
              </tr>
              <tr v-if="moderation.topReported.length === 0">
                <td colspan="5" class="pt-table__empty">Không có ai bị báo cáo trong kỳ.</td>
              </tr>
            </tbody>
          </table>
        </div>
        <div class="pt-table-wrap">
          <table class="pt-table">
            <caption>
              Theo ngày (chỉ ngày có phát sinh)
            </caption>
            <thead>
              <tr>
                <th scope="col">Ngày</th>
                <th scope="col" class="n">Gắn cờ</th>
                <th scope="col" class="n">Admin ẩn</th>
                <th scope="col" class="n">Thu hồi</th>
                <th scope="col" class="n">Báo cáo</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="d in [...busyDays].reverse()" :key="d.day">
                <td data-label="Ngày">{{ shortDay(d.day) }}</td>
                <td class="n" data-label="Gắn cờ">{{ num(d.flagged) }}</td>
                <td class="n" data-label="Admin ẩn">{{ num(d.hidden) }}</td>
                <td class="n" data-label="Thu hồi">{{ num(d.recalled) }}</td>
                <td class="n" data-label="Báo cáo">{{ num(d.reports) }}</td>
              </tr>
              <tr v-if="busyDays.length === 0">
                <td colspan="5" class="pt-table__empty">Không có phát sinh trong kỳ.</td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>
    </div>
  </component>
</template>

<style scoped lang="scss" src="./reports.page.scss"></style>
