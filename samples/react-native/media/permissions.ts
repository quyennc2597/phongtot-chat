/**
 * Xin quyền camera / ảnh / vị trí bằng react-native-permissions.
 *
 * iOS Info.plist (chuỗi tiếng Việt, App Review đọc kỹ):
 *   NSCameraUsageDescription             "Phòng Tốt cần camera để chụp ảnh gửi trong tin nhắn."
 *   NSPhotoLibraryUsageDescription       "Phòng Tốt cần truy cập ảnh để gửi ảnh phòng trong tin nhắn."
 *   NSPhotoLibraryAddUsageDescription    "Phòng Tốt cần quyền lưu ảnh/video bạn tải về từ tin nhắn."
 *   NSLocationWhenInUseUsageDescription  "Phòng Tốt dùng vị trí để chia sẻ địa điểm và chỉ đường xem phòng."
 *   NSMicrophoneUsageDescription         (nếu quay video có tiếng)
 * Android Manifest:
 *   CAMERA, ACCESS_FINE_LOCATION, ACCESS_COARSE_LOCATION,
 *   READ_MEDIA_IMAGES + READ_MEDIA_VIDEO (API 33+), READ_EXTERNAL_STORAGE maxSdkVersion=32,
 *   WRITE_EXTERNAL_STORAGE maxSdkVersion=28 (lưu Thư viện ở Android 9-), POST_NOTIFICATIONS (API 33+).
 */
import { Platform } from 'react-native';
import { PERMISSIONS, RESULTS, request, type Permission } from 'react-native-permissions';

async function ask(permission: Permission | undefined): Promise<boolean> {
  if (!permission) return true;
  const r = await request(permission);
  return r === RESULTS.GRANTED || r === RESULTS.LIMITED;
}

export function ensureCameraPermission(): Promise<boolean> {
  return ask(Platform.select({ ios: PERMISSIONS.IOS.CAMERA, android: PERMISSIONS.ANDROID.CAMERA }));
}

export function ensureLocationPermission(): Promise<boolean> {
  return ask(
    Platform.select({
      ios: PERMISSIONS.IOS.LOCATION_WHEN_IN_USE,
      android: PERMISSIONS.ANDROID.ACCESS_FINE_LOCATION,
    }),
  );
}

/** Quyền LƯU vào Thư viện ảnh (iOS: add-only; Android ≥ 10 không cần quyền khi dùng MediaStore). */
export function ensureSavePhotoPermission(): Promise<boolean> {
  if (Platform.OS === 'ios') return ask(PERMISSIONS.IOS.PHOTO_LIBRARY_ADD_ONLY);
  if (Number(Platform.Version) <= 28) return ask(PERMISSIONS.ANDROID.WRITE_EXTERNAL_STORAGE);
  return Promise.resolve(true);
}
