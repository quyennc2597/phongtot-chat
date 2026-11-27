import { HttpErrorResponse, HttpEventType } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ChatApiService } from '../api/chat-api.service';
import { APP_TYPE_HEADER, AuthTokenProvider } from '../auth/auth-token.provider';
import { CHAT_CONFIG } from '../config/chat-config';
import { type UploadFileResult } from '../models';
import { processImage, readVideoInfo } from './image-processing';

export type ProgressFn = (percent: number) => void;

/** Kết quả upload tối thiểu để tạo payload tin nhắn. */
export interface UploadedAttachment {
  attachmentId: number;
  key: string;
  thumbKey: string | null;
}

export const VIDEO_MAX_BYTES = 100 * 1024 * 1024;
export const FILE_MAX_BYTES = 20 * 1024 * 1024;

/**
 * Upload tệp đính kèm:
 * - Ảnh: resize 1600px q0.8 + thumbnail 320px, xoá EXIF/GPS (canvas) → `POST /api/files` (multipart, có tiến trình).
 * - Tệp nhỏ (pdf): gửi nguyên → `POST /api/files`.
 * - Video: `tus-js-client` → `/api/files/tus` (tải tiếp khi mất mạng). Xong → lấy fileId ở cuối `upload.url`
 *   rồi hỏi `GET /api/files/tus-result/{fileId}` (thử lại khi 404 vì server còn đang xử lý).
 *   tus KHÔNG nhận thumbnail (server không xử lý video) → video chưa có ảnh bìa.
 * Trường multipart theo thứ tự: conversationId, width?, height?, durationSec?, thumbnail?, file (cuối cùng).
 */
@Injectable({ providedIn: 'root' })
export class UploadService {
  private readonly api = inject(ChatApiService);
  private readonly auth = inject(AuthTokenProvider);
  private readonly config = inject(CHAT_CONFIG);

  async uploadImage(conversationId: string, file: File, onProgress: ProgressFn): Promise<UploadedAttachment> {
    const img = await processImage(file);
    // THỨ TỰ BẮT BUỘC (FileEndpoints.cs đọc stream tuần tự, gặp `file` là xử lý ngay):
    // conversationId, width, height, durationSec, thumbnail, file (CUỐI).
    const form = new FormData();
    form.append('conversationId', conversationId);
    form.append('width', String(img.width));
    form.append('height', String(img.height));
    form.append('thumbnail', img.thumbnail, 'thumb.jpg');
    form.append('file', img.blob, this.jpegName(file.name));
    return this.postForm(form, onProgress);
  }

  async uploadFile(conversationId: string, file: File, onProgress: ProgressFn): Promise<UploadedAttachment> {
    if (file.size > FILE_MAX_BYTES) {
      throw new Error('file_too_large');
    }
    const form = new FormData();
    form.append('conversationId', conversationId);
    form.append('file', file, file.name);
    return this.postForm(form, onProgress);
  }

  async uploadVideo(conversationId: string, file: File, onProgress: ProgressFn): Promise<UploadedAttachment & { durationSec: number }> {
    if (file.size > VIDEO_MAX_BYTES) {
      throw new Error('file_too_large');
    }
    const info = await readVideoInfo(file);
    const token = await this.auth.getToken();
    // Tải tus-js-client khi cần (chỉ dùng cho video) → không nằm trong bundle tải lần đầu.
    const { Upload } = await import('tus-js-client');
    return new Promise((resolve, reject) => {
      const upload = new Upload(file, {
        endpoint: this.api.tusEndpoint,
        retryDelays: [0, 2000, 5000, 10000, 30000],
        chunkSize: 5 * 1024 * 1024,
        removeFingerprintOnSuccess: true,
        metadata: {
          conversationId,
          filename: file.name,
          filetype: file.type,
          width: String(info.width),
          height: String(info.height),
          durationSec: String(info.durationSec),
        },
        headers: { Authorization: `Bearer ${token}`, [APP_TYPE_HEADER]: this.config.appKey },
        onProgress: (sent: number, total: number | null) => onProgress(total ? Math.round((sent / total) * 100) : 0),
        onError: (err) => reject(err),
        onSuccess: () => {
          const fileId =
            (upload.url ?? '')
              .split('/')
              .filter((x) => x.length > 0)
              .pop() ?? '';
          if (!fileId) {
            reject(new Error('tus_missing_file_id'));
            return;
          }
          this.waitTusResult(fileId)
            .then((r) => resolve({ ...r, durationSec: info.durationSec }))
            .catch((err: unknown) => reject(err instanceof Error ? err : new Error('tus_result_failed')));
        },
      });
      upload
        .findPreviousUploads()
        .then((previous) => {
          const first = previous[0];
          if (first) {
            upload.resumeFromPreviousUpload(first);
          }
          upload.start();
        })
        .catch(() => upload.start());
    });
  }

  /** Hỏi kết quả xử lý tus: 404 = đang xử lý → thử lại tối đa ~10 giây. */
  private async waitTusResult(fileId: string): Promise<UploadedAttachment> {
    const delays = [300, 700, 1000, 1500, 2000, 2000, 2500];
    let lastErr: unknown = null;
    for (const delay of delays) {
      try {
        const res = await firstValueFrom(this.api.getTusResult(fileId));
        if (res.result) {
          return { attachmentId: res.result.attachmentId, key: res.result.key, thumbKey: res.result.thumbKey ?? null };
        }
        throw new Error(res.errorCode ?? 'tus_upload_failed');
      } catch (err: unknown) {
        if (!(err instanceof HttpErrorResponse) || err.status !== 404) {
          throw err instanceof Error ? err : new Error('tus_result_failed');
        }
        lastErr = err;
      }
      await new Promise<void>((r) => setTimeout(r, delay));
    }
    throw lastErr instanceof Error ? lastErr : new Error('tus_result_timeout');
  }

  private postForm(form: FormData, onProgress: ProgressFn): Promise<UploadedAttachment> {
    return new Promise((resolve, reject) => {
      this.api.uploadFile(form).subscribe({
        next: (ev) => {
          if (ev.type === HttpEventType.UploadProgress) {
            onProgress(ev.total ? Math.round((ev.loaded / ev.total) * 100) : 0);
          } else if (ev.type === HttpEventType.Response) {
            const body: UploadFileResult | null = ev.body;
            if (!body) {
              reject(new Error('upload_empty_response'));
              return;
            }
            onProgress(100);
            resolve({ attachmentId: body.attachmentId, key: body.key, thumbKey: body.thumbKey ?? null });
          }
        },
        error: (err: unknown) => reject(err instanceof Error ? err : new Error('upload_failed')),
      });
    });
  }

  private jpegName(name: string): string {
    const base = name.replace(/\.[^.]+$/, '');
    return `${base || 'image'}.jpg`;
  }
}
