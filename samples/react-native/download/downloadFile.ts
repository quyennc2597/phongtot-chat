/**
 * Xử lý `file:download`, `file:open`, `file:share` (PROMPT mục 12.2).
 *
 * Vì sao làm ở native: WebView Android bỏ qua link tải, iOS mở file đè lên màn chat.
 *
 * Thư viện:
 *  - react-native-blob-util                 tải có tiến trình, ghi thẳng ra file
 *  - @react-native-camera-roll/camera-roll   lưu ảnh/video vào Thư viện ảnh
 *  - react-native-file-viewer                mở file bằng trình xem của máy
 *  - react-native-share                      bảng Chia sẻ của hệ điều hành
 */
import { CameraRoll } from '@react-native-camera-roll/camera-roll';
import { Platform } from 'react-native';
import ReactNativeBlobUtil from 'react-native-blob-util';
import FileViewer from 'react-native-file-viewer';
import Share from 'react-native-share';
import type {
  FileDownloadMessage,
  FileErrorReason,
  FileOpenMessage,
  FileShareMessage,
  NativeToWeb,
} from '@phongtot/pt-bridge/native';
import { CHAT_ORIGIN, DOWNLOAD_FOLDER } from '../config';
import { ensureSavePhotoPermission } from '../media/permissions';

type Send = (msg: NativeToWeb) => void;

/** Các tác vụ đang tải, để huỷ khi WebView bị huỷ (và chống tải trùng cùng id). */
const running = new Map<string, { cancel: () => void }>();

/** id → đường dẫn cục bộ đã tải (chỉ cho phép open/share file do chính native tải). */
const downloaded = new Map<string, string>();

export async function handleDownload(msg: FileDownloadMessage, send: Send): Promise<void> {
  // Chỉ tải từ domain chat (URL có chữ ký /files/{key}?exp=&sig=&dl=1). Không tải URL lạ.
  if (!msg.url.startsWith(`${CHAT_ORIGIN}/`)) {
    send({ type: 'file:error', id: msg.id, reason: 'unknown' });
    return;
  }
  if (running.has(msg.id)) return;

  const toGallery = msg.kind === 'image' || msg.kind === 'video';
  if (toGallery && !(await ensureSavePhotoPermission())) {
    send({ type: 'file:error', id: msg.id, reason: 'permission_denied' });
    return;
  }

  const dirs = ReactNativeBlobUtil.fs.dirs;
  // Tài liệu: thư mục của app (iOS: Documents — bật UIFileSharingEnabled để hiện trong app Tệp;
  // Android: thư mục riêng của app, KHÔNG cần quyền bộ nhớ). Ảnh/video: tạm vào cache rồi lưu Thư viện.
  const baseDir = toGallery ? dirs.CacheDir : `${dirs.DocumentDir}/${DOWNLOAD_FOLDER}`;
  const path = `${baseDir}/${msg.id}_${safeFileName(msg.fileName)}`;

  try {
    if (!(await ReactNativeBlobUtil.fs.isDir(baseDir))) await ReactNativeBlobUtil.fs.mkdir(baseDir);
  } catch {
    // thư mục đã tồn tại do race — bỏ qua
  }

  const task = ReactNativeBlobUtil.config({ path, overwrite: true, IOSBackgroundTask: true }).fetch('GET', msg.url);
  running.set(msg.id, { cancel: () => task.cancel() });

  let lastPercent = -1;
  task.progress({ count: 20 }, (received, total) => {
    const t = Number(total) > 0 ? Number(total) : msg.sizeBytes ?? 0;
    if (t <= 0) return;
    const percent = Math.min(99, Math.floor((Number(received) / t) * 100));
    if (percent !== lastPercent) {
      lastPercent = percent;
      send({ type: 'file:progress', id: msg.id, percent });
    }
  });

  try {
    const res = await task;
    const status = res.info().status;
    if (status === 403 || status === 410) {
      // URL hết hạn (chữ ký 15 phút) → web tự xin URL mới (GET /api/files/{id}/download-url) và gửi lại.
      await safeUnlink(path);
      send({ type: 'file:error', id: msg.id, reason: 'expired_url' });
      return;
    }
    if (status < 200 || status >= 300) {
      await safeUnlink(path);
      send({ type: 'file:error', id: msg.id, reason: 'network' });
      return;
    }

    if (toGallery) {
      const uri = await CameraRoll.saveAsset(`file://${path}`, { type: msg.kind === 'image' ? 'photo' : 'video' });
      await safeUnlink(path); // đã có bản trong Thư viện
      const localPath = uri.node.image.uri;
      downloaded.set(msg.id, localPath);
      send({ type: 'file:done', id: msg.id, localPath, savedTo: 'gallery' });
    } else {
      downloaded.set(msg.id, path);
      send({ type: 'file:done', id: msg.id, localPath: path, savedTo: 'files' });
    }
  } catch (err) {
    await safeUnlink(path);
    send({ type: 'file:error', id: msg.id, reason: classifyError(err) });
  } finally {
    running.delete(msg.id);
  }
}

export async function handleOpen(msg: FileOpenMessage): Promise<void> {
  const path = downloaded.get(msg.id);
  if (!path || path !== msg.localPath) return; // chỉ mở file chính native đã tải
  try {
    await FileViewer.open(path, { showOpenWithDialog: Platform.OS === 'android', showAppsSuggestions: true });
  } catch (err) {
    console.warn('[chat] không mở được file', err);
  }
}

export async function handleShare(msg: FileShareMessage): Promise<void> {
  const path = downloaded.get(msg.id);
  if (!path || path !== msg.localPath) return;
  try {
    await Share.open({ url: path.startsWith('file://') || path.startsWith('ph://') ? path : `file://${path}`, type: msg.mime, failOnCancel: false });
  } catch {
    // người dùng huỷ
  }
}

/** Huỷ mọi tác vụ đang tải (gọi khi đăng xuất). */
export function cancelAllDownloads(): void {
  for (const t of running.values()) t.cancel();
  running.clear();
}

function safeFileName(name: string): string {
  // Bỏ ký tự đường dẫn để chống path traversal ("../"), giới hạn độ dài.
  const cleaned = name.replace(/[\\/:*?"<>|\u0000-\u001f]/g, '_').replace(/^\.+/, '_');
  return cleaned.slice(-120) || 'file';
}

async function safeUnlink(path: string): Promise<void> {
  try {
    if (await ReactNativeBlobUtil.fs.exists(path)) await ReactNativeBlobUtil.fs.unlink(path);
  } catch {
    // bỏ qua
  }
}

function classifyError(err: unknown): FileErrorReason {
  const text = String(err instanceof Error ? err.message : err).toLowerCase();
  if (text.includes('enospc') || text.includes('no space') || text.includes('storage')) return 'storage_full';
  if (text.includes('permission') || text.includes('denied')) return 'permission_denied';
  if (text.includes('network') || text.includes('timeout') || text.includes('connection')) return 'network';
  return 'unknown';
}
