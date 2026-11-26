/**
 * Xử lý `location:request` → `location:result`.
 * Thư viện: @react-native-community/geolocation (hoặc react-native-geolocation-service trên Android).
 * Hợp đồng KHÔNG có sự kiện lỗi vị trí: nếu bị từ chối/thất bại thì KHÔNG gửi gì,
 * web sẽ tự timeout (20s) và hiện thông báo.
 */
import Geolocation from '@react-native-community/geolocation';
import type { LocationResultMessage } from '@phongtot/pt-bridge/native';
import { ensureLocationPermission } from '../media/permissions';

export async function getLocationResult(): Promise<LocationResultMessage | null> {
  if (!(await ensureLocationPermission())) return null;
  return new Promise((resolve) => {
    Geolocation.getCurrentPosition(
      (pos) =>
        resolve({
          type: 'location:result',
          lat: pos.coords.latitude,
          lng: pos.coords.longitude,
          accuracy: pos.coords.accuracy,
        }),
      () => resolve(null),
      { enableHighAccuracy: true, timeout: 15_000, maximumAge: 60_000 },
    );
  });
}
