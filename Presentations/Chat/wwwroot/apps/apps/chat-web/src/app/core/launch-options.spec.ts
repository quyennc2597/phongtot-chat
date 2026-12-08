// @vitest-environment jsdom
import { afterEach, describe, expect, it } from 'vitest';

import { readLaunchOptions } from './launch-options';

function at(search: string): void {
  window.history.replaceState(null, '', `/${search}`);
}

describe('readLaunchOptions — ngữ cảnh khách đang xem (nút chat ở phongtot.com)', () => {
  afterEach(() => at(''));

  it('đọc mã tòa nhà khi không có phòng', () => {
    at('?app=customer&building=4415&embed=1');
    const o = readLaunchOptions();
    expect(o.roomId).toBeNull();
    expect(o.buildingId).toBe('4415');
  });

  it('có cả phòng và tòa nhà → chỉ dùng phòng', () => {
    at('?app=customer&room=15899&building=4415');
    const o = readLaunchOptions();
    expect(o.roomId).toBe('15899');
    expect(o.buildingId).toBeNull();
  });

  it('bỏ mã tòa nhà sai định dạng', () => {
    at('?app=customer&building=' + encodeURIComponent('4415/../x y'));
    expect(readLaunchOptions().buildingId).toBeNull();
  });

  it('đọc link trang khách đang xem, bỏ phần #', () => {
    at('?app=customer&building=4415&page=' + encodeURIComponent('http://localhost:5254/cho-thue-phong-tro-hn/a-tn4415#anh'));
    expect(readLaunchOptions().pageUrl).toBe('http://localhost:5254/cho-thue-phong-tro-hn/a-tn4415');
  });

  it('bỏ link trang không phải http(s)', () => {
    at('?app=customer&page=' + encodeURIComponent('javascript:alert(1)'));
    expect(readLaunchOptions().pageUrl).toBeNull();
  });
});
