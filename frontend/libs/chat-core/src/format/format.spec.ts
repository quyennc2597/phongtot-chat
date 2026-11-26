import { describe, expect, it } from 'vitest';
import { AppType } from '../models/enums';
import { formatFileSize, formatMoney, formatPriceFrom } from './money';
import { initialsOf, presenceLine, roleKind, roleLabel, shortName } from './names';
import { calendarDaysAgo, dayKey, formatAppointmentTime, formatClock, formatDayChip, formatDuration, formatListTime } from './time';

// Dùng giờ máy (local) để không phụ thuộc múi giờ của máy chạy test.
const local = (y: number, mo: number, d: number, h = 0, mi = 0): Date => new Date(y, mo - 1, d, h, mi);
// Thứ Năm 19/11/2026 17:00
const NOW = local(2026, 11, 19, 17, 0);

describe('formatMoney', () => {
  it('định dạng kiểu 3.500.000đ', () => {
    expect(formatMoney(3_500_000)).toBe('3.500.000đ');
    expect(formatMoney(500_000)).toBe('500.000đ');
    expect(formatMoney(999)).toBe('999đ');
    expect(formatMoney(0)).toBe('0đ');
    expect(formatMoney(1_234_567.6)).toBe('1.234.568đ');
    expect(formatMoney(-2000)).toBe('-2.000đ');
  });

  it('trả rỗng cho giá trị không hợp lệ', () => {
    expect(formatMoney(null)).toBe('');
    expect(formatMoney(undefined)).toBe('');
    expect(formatMoney(Number.NaN)).toBe('');
  });

  it('formatPriceFrom', () => {
    expect(formatPriceFrom(3_500_000)).toBe('từ 3.500.000đ');
    expect(formatPriceFrom(null)).toBe('');
  });

  it('formatFileSize', () => {
    expect(formatFileSize(512)).toBe('512 B');
    expect(formatFileSize(820 * 1024)).toBe('820 KB');
    expect(formatFileSize(12.4 * 1024 * 1024)).toBe('12,4 MB');
    expect(formatFileSize(-1)).toBe('');
    expect(formatFileSize(null)).toBe('');
  });
});

describe('formatListTime', () => {
  it('cùng ngày → giờ:phút', () => {
    expect(formatListTime(local(2026, 11, 19, 16, 40), NOW)).toBe('16:40');
    expect(formatListTime(local(2026, 11, 19, 9, 5), NOW)).toBe('09:05');
  });

  it('hôm qua → "Hôm qua"', () => {
    expect(formatListTime(local(2026, 11, 18, 23, 59), NOW)).toBe('Hôm qua');
  });

  it('trong tuần → thứ viết tắt', () => {
    // 13/11/2026 là thứ Sáu, 16/11/2026 là thứ Hai, 15/11/2026 là Chủ nhật
    expect(formatListTime(local(2026, 11, 13, 10), NOW)).toBe('T6');
    expect(formatListTime(local(2026, 11, 16, 10), NOW)).toBe('T2');
    expect(formatListTime(local(2026, 11, 15, 10), NOW)).toBe('CN');
  });

  it('xa hơn → dd/MM, khác năm → dd/MM/yyyy', () => {
    expect(formatListTime(local(2026, 10, 28, 10), NOW)).toBe('28/10');
    expect(formatListTime(local(2025, 10, 28, 10), NOW)).toBe('28/10/2025');
  });

  it('nhận chuỗi ISO và giá trị rỗng/sai', () => {
    expect(formatListTime(local(2026, 11, 19, 16, 40).toISOString(), NOW)).toBe('16:40');
    expect(formatListTime(null, NOW)).toBe('');
    expect(formatListTime('không-phải-ngày', NOW)).toBe('');
  });
});

describe('formatDayChip / formatClock / dayKey', () => {
  it('nhãn ngày', () => {
    expect(formatDayChip(local(2026, 11, 19, 8), NOW)).toBe('Hôm nay');
    expect(formatDayChip(local(2026, 11, 18, 8), NOW)).toBe('Hôm qua');
    expect(formatDayChip(local(2026, 10, 29, 8), NOW)).toBe('T5, 29/10');
    expect(formatDayChip(local(2025, 1, 2, 8), NOW)).toBe('02/01/2025');
    expect(formatDayChip(undefined, NOW)).toBe('');
  });

  it('giờ', () => {
    expect(formatClock(local(2026, 11, 19, 16, 41))).toBe('16:41');
    expect(formatClock(null)).toBe('');
  });

  it('dayKey', () => {
    expect(dayKey(local(2026, 1, 5, 23, 59))).toBe('2026-01-05');
    expect(dayKey(null)).toBe('');
  });

  it('calendarDaysAgo qua ranh giới nửa đêm', () => {
    expect(calendarDaysAgo(local(2026, 11, 18, 23, 59), local(2026, 11, 19, 0, 1))).toBe(1);
  });
});

describe('formatAppointmentTime / formatDuration', () => {
  it('lịch hẹn', () => {
    expect(formatAppointmentTime(local(2026, 11, 19, 17, 30), NOW)).toBe('17:30 hôm nay');
    expect(formatAppointmentTime(local(2026, 11, 20, 9, 0), NOW)).toBe('09:00 ngày mai');
    expect(formatAppointmentTime(local(2026, 11, 18, 9, 0), NOW)).toBe('09:00 hôm qua');
    expect(formatAppointmentTime(local(2026, 10, 29, 9, 0), NOW)).toBe('09:00 · T5, 29/10');
    expect(formatAppointmentTime(null, NOW)).toBe('');
  });

  it('thời lượng', () => {
    expect(formatDuration(42)).toBe('0:42');
    expect(formatDuration(125)).toBe('2:05');
    expect(formatDuration(3725)).toBe('1:02:05');
    expect(formatDuration(null)).toBe('');
    expect(formatDuration(-3)).toBe('');
  });
});

describe('names', () => {
  it('initialsOf', () => {
    expect(initialsOf('Nguyễn Minh Tuấn')).toBe('MT');
    expect(initialsOf('Trần Thu Hà')).toBe('TH');
    expect(initialsOf('Chị Lan')).toBe('CL');
    expect(initialsOf('Hà')).toBe('HÀ');
    expect(initialsOf('  ')).toBe('?');
    expect(initialsOf('bất kỳ', AppType.Admin)).toBe('PT');
  });

  it('shortName', () => {
    expect(shortName('Nguyễn Minh Tuấn')).toBe('Tuấn');
    expect(shortName(null)).toBe('');
  });

  it('roleLabel / roleKind', () => {
    expect(roleLabel(AppType.Broker)).toBe('Môi giới');
    expect(roleLabel(AppType.Customer)).toBe('Khách thuê');
    expect(roleLabel(AppType.Customer, true)).toBe('Khách');
    expect(roleLabel(AppType.Host)).toBe('Chủ nhà');
    expect(roleLabel(AppType.Admin)).toBe('Hỗ trợ');
    expect(roleLabel(null)).toBe('');
    expect(roleKind(AppType.Admin)).toBe('support');
    expect(roleKind(AppType.Host)).toBe('host');
    expect(roleKind(AppType.Customer)).toBe('customer');
    expect(roleKind(AppType.Broker)).toBe('broker');
    expect(roleKind(undefined)).toBeNull();
  });

  it('presenceLine', () => {
    expect(presenceLine(AppType.Broker, true)).toBe('Môi giới Phòng Tốt · Đang hoạt động');
    expect(presenceLine(AppType.Host, true)).toBe('Phòng tốt for Host · Đang hoạt động');
    expect(presenceLine(null, false)).toBe('Ngoại tuyến');
  });
});
