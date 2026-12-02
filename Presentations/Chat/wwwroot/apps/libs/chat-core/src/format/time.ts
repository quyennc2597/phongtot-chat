/**
 * Định dạng thời gian hiển thị (PROMPT 11): "16:40", "Hôm qua", "T5", "28/10".
 * Đầu vào là chuỗi ISO UTC từ server (hoặc Date); hiển thị theo giờ máy người dùng.
 * `now` truyền vào để test được.
 */

const WEEKDAY_SHORT = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'] as const;

function toDate(value: string | Date | null | undefined): Date | null {
  if (value === null || value === undefined) {
    return null;
  }
  const d = value instanceof Date ? value : new Date(value);
  return Number.isNaN(d.getTime()) ? null : d;
}

function pad2(n: number): string {
  return n < 10 ? `0${n}` : `${n}`;
}

function startOfDay(d: Date): number {
  return new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime();
}

/** Số ngày lịch giữa `d` và `now` (0 = cùng ngày, 1 = hôm qua...). */
export function calendarDaysAgo(d: Date, now: Date): number {
  return Math.round((startOfDay(now) - startOfDay(d)) / 86_400_000);
}

/** "16:40" */
export function formatClock(value: string | Date | null | undefined): string {
  const d = toDate(value);
  return d ? `${pad2(d.getHours())}:${pad2(d.getMinutes())}` : '';
}

/**
 * Thời gian ở danh sách hội thoại:
 * cùng ngày → "16:40"; hôm qua → "Hôm qua"; trong 6 ngày trước → "T2".."T7"/"CN";
 * cùng năm → "28/10"; khác năm → "28/10/2025".
 */
export function formatListTime(value: string | Date | null | undefined, now: Date = new Date()): string {
  const d = toDate(value);
  if (!d) {
    return '';
  }
  const days = calendarDaysAgo(d, now);
  if (days <= 0) {
    return formatClock(d);
  }
  if (days === 1) {
    return 'Hôm qua';
  }
  if (days < 7) {
    return WEEKDAY_SHORT[d.getDay()] ?? '';
  }
  const dm = `${pad2(d.getDate())}/${pad2(d.getMonth() + 1)}`;
  return d.getFullYear() === now.getFullYear() ? dm : `${dm}/${d.getFullYear()}`;
}

/** Nhãn ngày giữa danh sách tin: "Hôm nay", "Hôm qua", "T5, 28/10", "28/10/2025". */
export function formatDayChip(value: string | Date | null | undefined, now: Date = new Date()): string {
  const d = toDate(value);
  if (!d) {
    return '';
  }
  const days = calendarDaysAgo(d, now);
  if (days <= 0) {
    return 'Hôm nay';
  }
  if (days === 1) {
    return 'Hôm qua';
  }
  const dm = `${pad2(d.getDate())}/${pad2(d.getMonth() + 1)}`;
  if (d.getFullYear() !== now.getFullYear()) {
    return `${dm}/${d.getFullYear()}`;
  }
  return `${WEEKDAY_SHORT[d.getDay()] ?? ''}, ${dm}`;
}

/** Khoá ngày (yyyy-mm-dd theo giờ máy) để chèn nhãn ngày. */
export function dayKey(value: string | Date | null | undefined): string {
  const d = toDate(value);
  return d ? `${d.getFullYear()}-${pad2(d.getMonth() + 1)}-${pad2(d.getDate())}` : '';
}

/** "17:30 hôm nay", "17:30 hôm qua", "17:30 · T5, 28/10" — dùng cho thẻ lịch hẹn. */
export function formatAppointmentTime(value: string | Date | null | undefined, now: Date = new Date()): string {
  const d = toDate(value);
  if (!d) {
    return '';
  }
  const days = calendarDaysAgo(d, now);
  const clock = formatClock(d);
  if (days === 0) {
    return `${clock} hôm nay`;
  }
  if (days === -1) {
    return `${clock} ngày mai`;
  }
  if (days === 1) {
    return `${clock} hôm qua`;
  }
  return `${clock} · ${formatDayChip(d, now)}`;
}

/** Thời lượng video: 42 → "0:42", 3725 → "1:02:05". */
export function formatDuration(totalSeconds: number | null | undefined): string {
  if (totalSeconds === null || totalSeconds === undefined || !Number.isFinite(totalSeconds) || totalSeconds < 0) {
    return '';
  }
  const s = Math.round(totalSeconds);
  const h = Math.floor(s / 3600);
  const m = Math.floor((s % 3600) / 60);
  const sec = s % 60;
  return h > 0 ? `${h}:${pad2(m)}:${pad2(sec)}` : `${m}:${pad2(sec)}`;
}
