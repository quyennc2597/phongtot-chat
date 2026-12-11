import { ChatApiService } from '../api/chat-api.service';
import { inject } from '../di';
import { signal } from '../reactivity';

/** Mặc định khi chưa tải được cấu hình server (khớp `Files:MaxImagesPerPick` mặc định). */
export const DEFAULT_MAX_IMAGES_PER_PICK = 9;

/**
 * Giới hạn upload lấy từ appsettings "Files" của server (`GET /api/files/limits`).
 * `maxImagesPerPick`: số ảnh tối đa mỗi lần chọn/gửi — áp cho web (input/dán/kéo thả) và picker native (`media:pick.max`).
 */
export class UploadLimitsStore {
  private readonly api = inject(ChatApiService);
  private pending: Promise<void> | null = null;

  readonly maxImagesPerPick = signal(DEFAULT_MAX_IMAGES_PER_PICK);

  /** Tải một lần (gọi lại nhiều lần không sao); lỗi → giữ mặc định. */
  load(): Promise<void> {
    this.pending ??= this.api
      .getFileLimits()
      .then((dto) => {
        if (Number.isInteger(dto.maxImagesPerPick) && dto.maxImagesPerPick > 0) {
          this.maxImagesPerPick.set(dto.maxImagesPerPick);
        }
      })
      .catch((err: unknown) => {
        this.pending = null; // lần sau thử lại
        console.warn('[chat] tải giới hạn upload lỗi', err);
      });
    return this.pending;
  }
}
