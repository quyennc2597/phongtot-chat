export type ComposerVariant = 'mobile' | 'web' | 'admin';

export interface ComposerTemplate {
  id: number | string;
  label: string;
  body: string;
}

/** Định dạng ảnh server nhận (khớp `accept` của input ảnh). */
const PASTE_IMAGE_TYPES = new Set(['image/jpeg', 'image/png', 'image/webp', 'image/heic']);

/** Số ảnh dán tối đa chờ gửi cùng lúc. */
export const MAX_PASTED_IMAGES = 10;

/** Lấy file ảnh trong clipboard; đặt tên có đuôi đúng (ảnh chụp màn hình thường tên "image.png" hoặc rỗng). */
export function pastedImages(data: DataTransfer | null): File[] {
  if (!data) {
    return [];
  }
  const files: File[] = [];
  for (const item of Array.from(data.items)) {
    if (item.kind !== 'file' || !PASTE_IMAGE_TYPES.has(item.type)) {
      continue;
    }
    const file = item.getAsFile();
    if (!file) {
      continue;
    }
    const ext = item.type.split('/')[1] === 'jpeg' ? 'jpg' : item.type.split('/')[1];
    const name = file.name && file.name !== 'image.png' ? file.name : `anh-dan-${Date.now()}-${files.length + 1}.${ext}`;
    files.push(new File([file], name, { type: item.type, lastModified: Date.now() }));
  }
  return files;
}
