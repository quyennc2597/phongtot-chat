import { describe, expect, it } from 'vitest';
import { isAppType, isNativeToWeb, isWebToNative, parseMessage } from './guards';
import { NATIVE_TO_WEB_TYPES, WEB_TO_NATIVE_TYPES, type NativeToWeb, type WebToNative } from './types';

const validNative: NativeToWeb[] = [
  { type: 'auth:token', token: 'a.b.c', appType: 'broker' },
  { type: 'chat:open' },
  { type: 'chat:open', roomId: 'R1', targetUserId: 'U9' },
  { type: 'chat:open', roomId: 'R1', targetPhone: '0912345678' },
  { type: 'chat:open', targetPhone: '+84 912.345.678' },
  { type: 'chat:open', roomId: 'R1', targetUserName: 'lan.host', targetAppType: 'host' },
  { type: 'chat:open', roomId: 'R1', targetUserName: 'nam.broker', targetAppType: 'broker' },
  { type: 'chat:open', buildingId: 'B7', targetUserName: 'lan.host', targetAppType: 'host' },
  { type: 'chat:open', buildingId: 'B7' },
  { type: 'media:picked', attachmentId: 12, key: 'chat/2026/11/19/x/y.jpg', kind: 'image', thumbKey: 't.jpg' },
  { type: 'media:cancel' },
  { type: 'media:cancel', kind: 'image', reason: 'upload_failed', message: 'Tải ảnh lên thất bại' },
  { type: 'location:result', lat: 21.03, lng: 105.78, accuracy: 15 },
  { type: 'file:progress', id: 'f1', percent: 40 },
  { type: 'file:done', id: 'f1', localPath: '/data/x.pdf', savedTo: 'files' },
  { type: 'file:error', id: 'f1', reason: 'expired_url' },
  { type: 'app:foreground' },
  { type: 'app:background' },
];

const validWeb: WebToNative[] = [
  { type: 'auth:expired' },
  { type: 'media:pick', kind: 'video', max: 1 },
  { type: 'media:pick', kind: 'image', max: 3, conversationId: '3f2a1b7c-0000-4000-8000-000000000001' },
  { type: 'location:request' },
  { type: 'unread:count', count: 3 },
  { type: 'nav:room', roomId: 'R1', buildingId: 'B1' },
  { type: 'nav:building', buildingId: '3512' },
  { type: 'nav:deposit', depositId: 'D1' },
  { type: 'nav:call', phone: '0901234567' },
  { type: 'nav:back' },
  { type: 'nav:close' },
  {
    type: 'file:download',
    id: 'f1',
    url: 'https://chat.phongtot.com/files/k?dl=1',
    fileName: 'a.pdf',
    mime: 'application/pdf',
    kind: 'document',
  },
  { type: 'file:open', id: 'f1', localPath: '/x/a.pdf', mime: 'application/pdf' },
  { type: 'file:share', id: 'f1', localPath: '/x/a.pdf', mime: 'application/pdf' },
];

describe('isNativeToWeb', () => {
  it.each(validNative)('chấp nhận $type hợp lệ', (msg) => {
    expect(isNativeToWeb(msg)).toBe(true);
  });

  it('bao phủ đủ mọi loại sự kiện native → web', () => {
    expect(new Set(validNative.map((m) => m.type))).toEqual(new Set(NATIVE_TO_WEB_TYPES));
  });

  it.each([
    null,
    undefined,
    42,
    'auth:token',
    [],
    {},
    { type: 'unknown:event' },
    { type: 'auth:token', token: '', appType: 'broker' },
    { type: 'auth:token', token: 'x', appType: 'PFW' },
    { type: 'auth:token', token: 123, appType: 'customer' },
    { type: 'media:picked', attachmentId: '12', key: 'k', kind: 'image' },
    { type: 'media:picked', attachmentId: 12, key: 'k', kind: 'document' },
    { type: 'location:result', lat: Number.NaN, lng: 1, accuracy: 1 },
    { type: 'file:done', id: 'f', localPath: '/x', savedTo: 'cloud' },
    { type: 'file:error', id: 'f', reason: 'boom' },
    { type: 'chat:open', roomId: 5 },
    { type: 'chat:open', buildingId: 7 },
    { type: 'chat:open', targetPhone: 912345678 },
    { type: 'chat:open', targetPhone: '<script>' },
    { type: 'chat:open', targetPhone: '0912345678901234567890' },
    { type: 'chat:open', targetUserName: 'x', targetAppType: 'customer' },
    { type: 'chat:open', targetUserName: 'x', targetAppType: 'admin' },
    { type: 'chat:open', targetUserName: 'x', targetAppType: 2 },
    { type: 'media:cancel', reason: 'boom' },
    { type: 'media:cancel', kind: 'document' },
    { type: 'media:cancel', message: 'x'.repeat(201) },
    { type: 'nav:room', roomId: 'R1' }, // là WebToNative, không phải NativeToWeb
  ])('từ chối %j', (v) => {
    expect(isNativeToWeb(v)).toBe(false);
  });
});

describe('isWebToNative', () => {
  it.each(validWeb)('chấp nhận $type hợp lệ', (msg) => {
    expect(isWebToNative(msg)).toBe(true);
  });

  it('bao phủ đủ mọi loại sự kiện web → native', () => {
    expect(new Set(validWeb.map((m) => m.type))).toEqual(new Set(WEB_TO_NATIVE_TYPES));
  });

  it.each([
    { type: 'nav:room' },
    { type: 'nav:room', roomId: '' },
    { type: 'unread:count', count: -1 },
    { type: 'unread:count', count: '3' },
    { type: 'media:pick', kind: 'gif' },
    { type: 'media:pick', kind: 'image', max: 'many' },
    { type: 'media:pick', kind: 'image', conversationId: 42 },
    { type: 'file:download', id: 'f', url: '', fileName: 'a', mime: 'x', kind: 'document' },
    { type: 'file:download', id: 'f', url: 'u', fileName: 'a', mime: 'x', kind: 'audio' },
    { type: 'file:open', id: 'f', localPath: '', mime: 'x' },
    { type: 'nav:call', phone: '' },
    { type: 'nav:building' },
    { type: 'nav:building', buildingId: '' },
    { type: 'nav:building', buildingId: 3512 },
    { type: 'auth:token', token: 't', appType: 'customer' },
  ])('từ chối %j', (v) => {
    expect(isWebToNative(v)).toBe(false);
  });
});

describe('parseMessage', () => {
  it('parse chuỗi JSON hợp lệ', () => {
    expect(parseMessage('{"type":"nav:back"}', isWebToNative)).toEqual({ type: 'nav:back' });
  });

  it('nhận object đã parse', () => {
    expect(parseMessage({ type: 'app:foreground' }, isNativeToWeb)).toEqual({ type: 'app:foreground' });
  });

  it('trả null với JSON hỏng, chuỗi rỗng hoặc quá lớn', () => {
    expect(parseMessage('{not json', isWebToNative)).toBeNull();
    expect(parseMessage('', isWebToNative)).toBeNull();
    expect(parseMessage(`{"type":"nav:back","pad":"${'x'.repeat(70_000)}"}`, isWebToNative)).toBeNull();
  });
});

describe('isAppType', () => {
  it('chỉ nhận customer | broker | host', () => {
    expect(isAppType('customer')).toBe(true);
    expect(isAppType('broker')).toBe(true);
    expect(isAppType('host')).toBe(true);
    expect(isAppType('admin')).toBe(true); // app Phòng Tốt for Work (BRIDGE_VERSION 3)
    expect(isAppType('work')).toBe(false);
    expect(isAppType('PFR')).toBe(false);
  });
});
