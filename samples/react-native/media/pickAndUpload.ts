/**
 * Xử lý `media:pick`: mở thư viện ảnh/video của máy → upload lên chat API → trả `media:picked`.
 *
 * Thư viện: react-native-image-picker (chọn), react-native-blob-util (upload multipart, stream từ file,
 * không đọc cả file vào RAM), @bam.tech/react-native-image-resizer (resize + thumbnail, xoá EXIF).
 *
 * Quy tắc giống web (PROMPT mục 11): ảnh resize cạnh dài 1600px, chất lượng 0.8; thumbnail 320px;
 * bỏ EXIF/GPS. Video > 100MB nên dùng tus (`/api/files/tus`) — xem docs/MOBILE_INTEGRATION.md.
 */
import ImageResizer from '@bam.tech/react-native-image-resizer';
import ReactNativeBlobUtil from 'react-native-blob-util';
import { launchImageLibrary, type Asset } from 'react-native-image-picker';
import type { MediaKind, MediaPickedMessage } from '@phongtot/pt-bridge/native';
import { chatHeaders } from '../auth/chatAuth';
import { CHAT_API } from '../config';

interface UploadResponse {
  attachmentId: number;
  key: string;
  thumbKey?: string | null;
}

/**
 * Trả về danh sách `media:picked` (có thể rỗng nếu người dùng huỷ).
 * Lỗi upload một ảnh → bỏ qua ảnh đó (web sẽ không nhận), các ảnh khác vẫn gửi.
 */
export async function pickAndUpload(
  kind: MediaKind,
  max: number,
  conversationId: string | null,
): Promise<MediaPickedMessage[]> {
  if (!conversationId) return []; // không biết đang ở hội thoại nào → không upload được

  const res = await launchImageLibrary({
    mediaType: kind === 'image' ? 'photo' : 'video',
    selectionLimit: Math.max(1, Math.min(max, 10)),
    includeExtra: false, // không cần EXIF/vị trí
    videoQuality: 'high',
  });
  if (res.didCancel || !res.assets?.length) return [];

  const out: MediaPickedMessage[] = [];
  for (const asset of res.assets) {
    try {
      const uploaded = await uploadAsset(asset, kind, conversationId);
      out.push({
        type: 'media:picked',
        attachmentId: uploaded.attachmentId,
        key: uploaded.key,
        kind,
        ...(uploaded.thumbKey ? { thumbKey: uploaded.thumbKey } : {}),
      });
    } catch (err) {
      console.warn('[chat] upload lỗi', err); // KHÔNG log token/URL có chữ ký
    }
  }
  return out;
}

async function uploadAsset(asset: Asset, kind: MediaKind, conversationId: string): Promise<UploadResponse> {
  if (!asset.uri) throw new Error('no_uri');
  let mainUri = asset.uri;
  let thumbUri: string | null = null;

  if (kind === 'image') {
    // Resize + nén; image-resizer ghi file mới KHÔNG kèm EXIF (keepMeta=false).
    const main = await ImageResizer.createResizedImage(asset.uri, 1600, 1600, 'JPEG', 80, 0, undefined, false, {
      mode: 'contain',
      onlyScaleDown: true,
    });
    const thumb = await ImageResizer.createResizedImage(asset.uri, 320, 320, 'JPEG', 70, 0, undefined, false, {
      mode: 'contain',
      onlyScaleDown: true,
    });
    mainUri = main.uri;
    thumbUri = thumb.uri;
  }
  // Video: thumbnail tạo bằng react-native-create-thumbnail (tuỳ chọn) — bỏ qua trong mẫu.

  const headers = await chatHeaders();
  const parts: { name: string; filename?: string; type?: string; data: string }[] = [
    { name: 'conversationId', data: conversationId },
    {
      name: 'file',
      filename: asset.fileName ?? (kind === 'image' ? 'photo.jpg' : 'video.mp4'),
      type: kind === 'image' ? 'image/jpeg' : asset.type ?? 'video/mp4',
      data: ReactNativeBlobUtil.wrap(toPath(mainUri)), // stream từ file, không base64
    },
  ];
  if (thumbUri) {
    parts.push({ name: 'thumbnail', filename: 'thumb.jpg', type: 'image/jpeg', data: ReactNativeBlobUtil.wrap(toPath(thumbUri)) });
  }
  if (asset.width) parts.push({ name: 'width', data: String(asset.width) });
  if (asset.height) parts.push({ name: 'height', data: String(asset.height) });
  if (asset.duration) parts.push({ name: 'durationSec', data: String(Math.round(asset.duration)) });

  // Tên trường form: ĐỐI CHIẾU docs/API.md khi backend chốt endpoint POST /api/files.
  const resp = await ReactNativeBlobUtil.fetch(
    'POST',
    `${CHAT_API}/files`,
    { ...headers, 'Content-Type': 'multipart/form-data' },
    parts,
  );
  const status = resp.info().status;
  if (status < 200 || status >= 300) throw new Error(`upload_http_${status}`);
  return resp.json() as UploadResponse;
}

function toPath(uri: string): string {
  return uri.startsWith('file://') ? uri.slice('file://'.length) : uri;
}
