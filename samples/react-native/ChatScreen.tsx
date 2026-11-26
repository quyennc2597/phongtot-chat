/**
 * ChatScreen — vỏ WebView nhúng chat-web (chat.phongtot.com) vào app Khách / Pro / Host.
 * MẪU THAM KHẢO: đội RN copy rồi chỉnh theo navigation/auth của app.
 *
 * Điểm bắt buộc (docs/MOBILE_INTEGRATION.md):
 *  1. originWhitelist CHỈ domain chat + chặn điều hướng ra ngoài (onShouldStartLoadWithRequest).
 *  2. injectedJavaScriptBeforeContentLoaded = script của pt-bridge (KHÔNG chứa token).
 *  3. Token đi qua message `auth:token` sau onLoadEnd / khi web gửi `auth:expired`.
 *  4. allowsInlineMediaPlayback (video trong bong bóng chat không bật toàn màn hình iOS).
 *  5. Nút back Android: back trong web trước, hết lịch sử web mới rời màn.
 *  6. Màn ở lại trong stack khi mở màn phòng/phiếu cọc native → không mất vị trí cuộn.
 *  7. Nhận `chat:open` từ route params (push FCM, nút "Nhắn môi giới" ở màn phòng).
 */
import React, { useCallback, useEffect } from 'react';
import { ActivityIndicator, BackHandler, Linking, Platform, StyleSheet, View } from 'react-native';
import { WebView, type WebViewNavigation } from 'react-native-webview';
import type { ShouldStartLoadRequest } from 'react-native-webview/lib/WebViewTypes';
import { isAllowedChatUrl } from '@phongtot/pt-bridge/native';
import { APP_TYPE } from './auth/chatAuth';
import { useChatBridge } from './bridge/useChatBridge';
import { CHAT_ORIGIN, chatUrl } from './config';
import { refreshUnreadCount } from './push/badge';

/** Params của route Chat (React Navigation). */
export interface ChatRouteParams {
  /** Mở thẳng một hội thoại (từ push FCM). */
  conversationId?: string;
  /** Từ màn Chi tiết phòng: "Nhắn môi giới" → web mở/tạo hội thoại 1-1 gắn phòng. */
  roomId?: string;
  targetUserId?: string;
  /** Đổi mỗi lần điều hướng để cùng params vẫn kích hoạt chat:open (vd Date.now()). */
  nonce?: number;
}

interface Props {
  navigation: {
    navigate(screen: string, params?: object): void;
    goBack(): void;
    canGoBack(): boolean;
    addListener(event: 'focus' | 'blur', cb: () => void): () => void;
  };
  route: { params?: ChatRouteParams };
  onLoggedOut?: () => void;
}

const SOURCE = { uri: chatUrl(APP_TYPE) };

export function ChatScreen({ navigation, route, onLoggedOut }: Props): React.JSX.Element {
  const bridge = useChatBridge({ navigation, onLoggedOut });
  const { sendToWeb, webViewRef, canGoBackInWebRef } = bridge;
  const params = route.params;

  // chat:open — mở hội thoại theo params (push FCM hoặc "Nhắn môi giới").
  // sendToWeb tự đệm nếu trang chưa tải xong.
  useEffect(() => {
    if (!params) return;
    const { conversationId, roomId, targetUserId } = params;
    if (!conversationId && !roomId && !targetUserId) return;
    sendToWeb({
      type: 'chat:open',
      ...(conversationId ? { conversationId } : {}),
      ...(roomId ? { roomId } : {}),
      ...(targetUserId ? { targetUserId } : {}),
    });
  }, [params?.conversationId, params?.roomId, params?.targetUserId, params?.nonce, sendToWeb]); // eslint-disable-line react-hooks/exhaustive-deps

  // Nút back Android: ưu tiên lịch sử của chat-web (HashLocationStrategy).
  useEffect(() => {
    if (Platform.OS !== 'android') return undefined;
    let sub: { remove(): void } | null = null;
    const onFocus = () => {
      sub = BackHandler.addEventListener('hardwareBackPress', () => {
        if (canGoBackInWebRef.current) {
          webViewRef.current?.goBack();
          return true; // đã xử lý
        }
        return false; // để React Navigation rời màn chat
      });
    };
    const offFocus = navigation.addListener('focus', onFocus);
    const offBlur = navigation.addListener('blur', () => sub?.remove());
    onFocus();
    return () => {
      offFocus();
      offBlur();
      sub?.remove();
    };
  }, [navigation, webViewRef, canGoBackInWebRef]);

  // Vào lại màn chat → cập nhật badge từ API (phòng khi WebView chưa kịp gửi unread:count).
  useEffect(() => navigation.addListener('focus', () => void refreshUnreadCount()), [navigation]);

  // Chặn điều hướng ra ngoài domain chat; link ngoài (tel:, https khác) mở bằng hệ điều hành.
  const onShouldStartLoadWithRequest = useCallback((req: ShouldStartLoadRequest) => {
    if (isAllowedChatUrl(req.url, [CHAT_ORIGIN])) return true;
    if (/^(https?:|tel:|mailto:)/i.test(req.url)) void Linking.openURL(req.url);
    return false;
  }, []);

  const onNavigationStateChange = useCallback(
    (nav: WebViewNavigation) => bridge.onNavigationStateChange(nav),
    [bridge],
  );

  return (
    <View style={styles.root}>
      <WebView
        ref={webViewRef}
        source={SOURCE}
        // ---- bảo mật
        originWhitelist={[CHAT_ORIGIN]}
        onShouldStartLoadWithRequest={onShouldStartLoadWithRequest}
        setSupportMultipleWindows={false}
        javaScriptCanOpenWindowsAutomatically={false}
        allowFileAccess={false}
        allowFileAccessFromFileURLs={false}
        allowUniversalAccessFromFileURLs={false}
        mixedContentMode="never"
        webviewDebuggingEnabled={__DEV__}
        // ---- bridge
        injectedJavaScriptBeforeContentLoaded={bridge.injectedBefore}
        onMessage={bridge.onMessage}
        onLoadEnd={bridge.onLoadEnd}
        onNavigationStateChange={onNavigationStateChange}
        onContentProcessDidTerminate={bridge.onContentProcessDidTerminate}
        onRenderProcessGone={bridge.onContentProcessDidTerminate}
        // ---- media
        allowsInlineMediaPlayback
        mediaPlaybackRequiresUserAction
        allowsFullscreenVideo
        // ---- trải nghiệm
        domStorageEnabled // IndexedDB (Dexie – hàng đợi offline) cần bật; KHÔNG chứa token
        cacheEnabled
        pullToRefreshEnabled={false}
        bounces={false}
        overScrollMode="never"
        keyboardDisplayRequiresUserAction={false}
        hideKeyboardAccessoryView
        automaticallyAdjustContentInsets={false}
        contentInsetAdjustmentBehavior="never"
        decelerationRate="normal"
        textZoom={100} // Android: không phóng chữ theo cài đặt hệ thống làm vỡ layout
        startInLoadingState
        renderLoading={() => (
          <View style={styles.loading}>
            <ActivityIndicator color="#1FA9A8" />
          </View>
        )}
      />
    </View>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1, backgroundColor: '#FFFFFF' },
  loading: { ...StyleSheet.absoluteFillObject, alignItems: 'center', justifyContent: 'center', backgroundColor: '#FFFFFF' },
});

export default ChatScreen;
