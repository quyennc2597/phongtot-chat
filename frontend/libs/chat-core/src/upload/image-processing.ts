/** Ảnh đã xử lý trên client: đã resize, đã xoá EXIF/GPS (vẽ lại qua canvas → JPEG mới không có metadata). */
export interface ProcessedImage {
  blob: Blob;
  thumbnail: Blob;
  width: number;
  height: number;
}

export const IMAGE_MAX_EDGE = 1600;
export const IMAGE_QUALITY = 0.8;
export const THUMB_MAX_EDGE = 320;
export const THUMB_QUALITY = 0.7;

/** Tính kích thước mới giữ tỉ lệ, cạnh dài ≤ maxEdge (không phóng to). */
export function fitWithin(width: number, height: number, maxEdge: number): { width: number; height: number } {
  const longest = Math.max(width, height);
  if (longest <= maxEdge || longest === 0) {
    return { width, height };
  }
  const scale = maxEdge / longest;
  return { width: Math.max(1, Math.round(width * scale)), height: Math.max(1, Math.round(height * scale)) };
}

function canvasToBlob(canvas: HTMLCanvasElement, quality: number): Promise<Blob> {
  return new Promise((resolve, reject) => {
    canvas.toBlob((b) => (b ? resolve(b) : reject(new Error('canvas_to_blob_failed'))), 'image/jpeg', quality);
  });
}

function draw(source: CanvasImageSource, width: number, height: number): HTMLCanvasElement {
  const canvas = document.createElement('canvas');
  canvas.width = width;
  canvas.height = height;
  const ctx = canvas.getContext('2d');
  if (!ctx) {
    throw new Error('canvas_2d_unavailable');
  }
  ctx.imageSmoothingQuality = 'high';
  ctx.drawImage(source, 0, 0, width, height);
  return canvas;
}

/**
 * Resize về cạnh dài 1600px (chất lượng 0.8) + thumbnail 320px.
 * `imageOrientation: 'from-image'` áp hướng EXIF trước khi vẽ; ảnh xuất ra KHÔNG còn EXIF/GPS.
 */
export async function processImage(file: Blob): Promise<ProcessedImage> {
  const bitmap = await createImageBitmap(file, { imageOrientation: 'from-image' });
  try {
    const main = fitWithin(bitmap.width, bitmap.height, IMAGE_MAX_EDGE);
    const thumb = fitWithin(bitmap.width, bitmap.height, THUMB_MAX_EDGE);
    const [blob, thumbnail] = await Promise.all([
      canvasToBlob(draw(bitmap, main.width, main.height), IMAGE_QUALITY),
      canvasToBlob(draw(bitmap, thumb.width, thumb.height), THUMB_QUALITY),
    ]);
    return { blob, thumbnail, width: main.width, height: main.height };
  } finally {
    bitmap.close();
  }
}

export interface VideoInfo {
  width: number;
  height: number;
  durationSec: number;
  poster: Blob | null;
}

/** Đọc kích thước, thời lượng và chụp khung hình đầu làm poster (320px) cho video. */
export function readVideoInfo(file: Blob): Promise<VideoInfo> {
  return new Promise((resolve) => {
    const url = URL.createObjectURL(file);
    const video = document.createElement('video');
    video.preload = 'metadata';
    video.muted = true;
    video.playsInline = true;
    const done = (info: VideoInfo): void => {
      URL.revokeObjectURL(url);
      resolve(info);
    };
    video.onerror = () => done({ width: 0, height: 0, durationSec: 0, poster: null });
    video.onloadeddata = () => {
      const base = { width: video.videoWidth, height: video.videoHeight, durationSec: Math.round(video.duration || 0) };
      try {
        const size = fitWithin(video.videoWidth, video.videoHeight, THUMB_MAX_EDGE);
        canvasToBlob(draw(video, size.width, size.height), THUMB_QUALITY)
          .then((poster) => done({ ...base, poster }))
          .catch(() => done({ ...base, poster: null }));
      } catch {
        done({ ...base, poster: null });
      }
    };
    video.src = url;
  });
}
