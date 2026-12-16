/**
 * @phongtot/pt-bridge — entry cho WEB (chat-web, admin).
 * Phía React Native import '@phongtot/pt-bridge/native' (không phụ thuộc DOM).
 */
export * from './types';
export { isAppType, isNativeToWeb, isWebToNative, parseMessage } from './guards';
export {
  configureBridge,
  enableParentHost,
  enableWebSessionAuth,
  getEmbedInfo,
  getReactNativeWebView,
  isInWebView,
  isParentHost,
  isWebSessionAuth,
  isTrustedMessageEvent,
  onNativeMessage,
  postToNative,
  receiveFromNative,
  type BridgeOptions,
  type NativeMessageHandler,
  type PtEmbedInfo,
  type ReactNativeWebViewLike,
} from './bridge';
export {
  BridgeError,
  createPt,
  pt,
  readJwtExp,
  sanitizePhone,
  type BridgeErrorCode,
  type ChooseImageOptions,
  type ChooseImageResult,
  type DownloadOptions,
  type DownloadRequest,
  type DownloadResult,
  type GeoPoint,
  type LocalFileRef,
  type PickedMedia,
  type Pt,
  type PtConfig,
  type ShareFileRef,
} from './pt';
export { toPfrAppCode, fromPfrAppCode } from './native';
