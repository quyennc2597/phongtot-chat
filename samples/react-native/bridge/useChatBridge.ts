/**
 * Hook nối WebView chat với pt-bridge.
 *
 *   const { webViewRef, onMessage, onLoadEnd, onNavigationStateChange, sendToWeb, injectedBefore } =
 *     useChatBridge({ navigation });
 *
 * - Web → Native: `onMessage` → decodeWebToNative (bỏ qua message lạ) → bridgeHandler.
 * - Native → Web: `sendToWeb(msg)` → webViewRef.injectJavaScript(encodeNativeToWeb(msg)).
 * - Gửi `app:foreground` / `app:background` theo AppState (web dùng để reconnect SignalR + /sync).
 */
import { useCallback, useEffect, useMemo, useRef } from 'react';
import { AppState, Linking, Platform } from 'react-native';
import type { WebView, WebViewMessageEvent, WebViewNavigation } from 'react-native-webview';
import {
  buildInjectedJavaScriptBeforeContentLoaded,
  decodeWebToNative,
  encodeNativeToWeb,
  type NativeToWeb,
} from '@phongtot/pt-bridge/native';
import { APP_TYPE, getFreshToken } from '../auth/chatAuth';
import { CHAT_ORIGIN, CONVERSATION_ROUTE } from '../config';
import { handleDownload, handleOpen, handleShare } from '../download/downloadFile';
import { pickAndUpload } from '../media/pickAndUpload';
import { setAppBadge } from '../push/badge';
import { createBridgeHandler } from './bridgeHandler';
import { getLocationResult } from './location';

// Kiểu tối thiểu của React Navigation để mẫu không phụ thuộc cấu trúc route của app.
interface NavLike {
  navigate(screen: string, params?: object): void;
  goBack(): void;
  canGoBack(): boolean;
}

export interface UseChatBridgeOptions {
  navigation: NavLike;
  /** Gọi khi phải đăng nhập lại. */
  onLoggedOut?: () => void;
}

export function useChatBridge({ navigation, onLoggedOut }: UseChatBridgeOptions) {
  const webViewRef = useRef<WebView>(null);
  const conversationIdRef = useRef<string | null>(null);
  /** Web đang ở trang gốc (danh sách) hay không — dùng cho nút back Android. */
  const canGoBackInWebRef = useRef(false);
  const pageReadyRef = useRef(false);
  /** Message native → web gửi trước khi trang sẵn sàng (vd chat:open từ push lúc mở app). */
  const pendingRef = useRef<NativeToWeb[]>([]);

  const sendToWeb = useCallback((msg: NativeToWeb) => {
    if (!pageReadyRef.current || !webViewRef.current) {
      pendingRef.current.push(msg);
      return;
    }
    webViewRef.current.injectJavaScript(encodeNativeToWeb(msg));
  }, []);

  const handler = useMemo(
    () =>
      createBridgeHandler({
        appType: APP_TYPE,
        send: sendToWeb,
        getToken: getFreshToken,
        onLoggedOut: () => onLoggedOut?.(),
        currentConversationId: () => conversationIdRef.current,
        pickAndUpload,
        getLocation: getLocationResult,
        setBadge: setAppBadge,
        openRoom: (roomId, buildingId) => {
          // Cách 1 (khuyên dùng): React Navigation — ChatScreen ở lại trong stack, KHÔNG bị unmount,
          // Back từ màn phòng quay lại đúng hội thoại + vị trí cuộn.
          navigation.navigate('RoomDetail', { roomId, buildingId });
          // Cách 2: deep link có sẵn của app (ROOM_DEEP_LINK từ pt-bridge):
          // void Linking.openURL(ROOM_DEEP_LINK(roomId)); // phongtot://room/{id}
        },
        openDeposit: (depositId) => navigation.navigate('DepositDetail', { depositId }),
        call: (phone) => void Linking.openURL(`tel:${phone}`),
        goBack: () => {
          if (navigation.canGoBack()) navigation.goBack();
        },
        close: () => {
          if (navigation.canGoBack()) navigation.goBack();
        },
        download: (m) => handleDownload(m, sendToWeb),
        openFile: handleOpen,
        shareFile: handleShare,
      }),
    [navigation, onLoggedOut, sendToWeb],
  );

  const onMessage = useCallback(
    (e: WebViewMessageEvent) => {
      // Chỉ nhận message từ domain chat (phòng khi WebView lỡ điều hướng ra ngoài).
      if (!e.nativeEvent.url.startsWith(`${CHAT_ORIGIN}/`)) return;
      const msg = decodeWebToNative(e.nativeEvent.data);
      if (!msg) return; // message lạ → bỏ qua, không làm gì
      handler.handle(msg).catch((err: unknown) => console.warn('[chat] bridge lỗi', msg.type, err));
    },
    [handler],
  );

  const onLoadEnd = useCallback(() => {
    pageReadyRef.current = true;
    // Gửi token trước, rồi các message đang chờ (chat:open...).
    void handler.onPageLoaded().finally(() => {
      const pending = pendingRef.current;
      pendingRef.current = [];
      for (const m of pending) sendToWeb(m);
    });
  }, [handler, sendToWeb]);

  const onNavigationStateChange = useCallback((nav: WebViewNavigation) => {
    canGoBackInWebRef.current = nav.canGoBack;
    const m = CONVERSATION_ROUTE.exec(nav.url);
    conversationIdRef.current = m?.[1] ?? null;
  }, []);

  /** WebView bị hệ điều hành kill (iOS hết RAM / Android renderer crash) → tải lại. */
  const onContentProcessDidTerminate = useCallback(() => {
    pageReadyRef.current = false;
    webViewRef.current?.reload();
  }, []);

  useEffect(() => {
    const sub = AppState.addEventListener('change', (state) => {
      if (state === 'active') sendToWeb({ type: 'app:foreground' });
      else if (state === 'background') sendToWeb({ type: 'app:background' });
    });
    return () => sub.remove();
  }, [sendToWeb]);

  const injectedBefore = useMemo(
    () => buildInjectedJavaScriptBeforeContentLoaded({ platform: Platform.OS }),
    [],
  );

  return {
    webViewRef,
    sendToWeb,
    onMessage,
    onLoadEnd,
    onNavigationStateChange,
    onContentProcessDidTerminate,
    canGoBackInWebRef,
    injectedBefore,
  };
}
