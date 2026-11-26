/**
 * Định dạng tiền kiểu Phòng Tốt: `3.500.000đ` (dấu chấm nghìn, chữ "đ" liền sau, không khoảng trắng).
 * Không dùng Intl vì `vi-VN` cho ra "3.500.000 ₫" (khác mockup) và khác nhau giữa các engine.
 */
export function formatMoney(amount: number | null | undefined): string {
  if (amount === null || amount === undefined || !Number.isFinite(amount)) {
    return '';
  }
  const rounded = Math.round(amount);
  const sign = rounded < 0 ? '-' : '';
  const digits = Math.abs(rounded).toString();
  return `${sign}${digits.replace(/\B(?=(\d{3})+(?!\d))/g, '.')}đ`;
}

/** "từ 3.500.000đ" — tiền tố cho giá phòng. */
export function formatPriceFrom(amount: number | null | undefined): string {
  const money = formatMoney(amount);
  return money ? `từ ${money}` : '';
}

/** Kích thước tệp: "820 KB", "12,4 MB". */
export function formatFileSize(bytes: number | null | undefined): string {
  if (bytes === null || bytes === undefined || !Number.isFinite(bytes) || bytes < 0) {
    return '';
  }
  if (bytes < 1024) {
    return `${bytes} B`;
  }
  if (bytes < 1024 * 1024) {
    return `${Math.round(bytes / 1024)} KB`;
  }
  const mb = bytes / (1024 * 1024);
  return `${mb.toFixed(1).replace('.', ',')} MB`;
}
