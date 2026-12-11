// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import PtMediaViewer from './PtMediaViewer.vue';

describe('PtMediaViewer', () => {
  it('không có link "Mở ảnh gốc" (trong WebView sẽ rời màn chat)', () => {
    const w = mount(PtMediaViewer, { props: { url: '/files/a.jpg' } });

    expect(w.find('a').exists()).toBe(false);
    expect(w.text()).not.toContain('ảnh gốc');
  });

  it('mobile: chỉ có nút ‹ Quay lại, bấm thì đóng', async () => {
    const w = mount(PtMediaViewer, { props: { url: '/files/a.jpg', back: true } });

    expect(w.find('[aria-label="Đóng"]').exists()).toBe(false);
    await w.get('[aria-label="Quay lại"]').trigger('click');
    expect(w.emitted('closed')).toHaveLength(1);
  });

  it('vuốt xuống hoặc lên đủ xa thì đóng', async () => {
    for (const endY of [400, 100]) {
      const w = mount(PtMediaViewer, { props: { url: '/files/a.jpg', back: true } });
      const backdrop = w.get('.backdrop');

      await backdrop.trigger('touchstart', { touches: [{ clientX: 200, clientY: 250 }] });
      await backdrop.trigger('touchmove', { touches: [{ clientX: 205, clientY: 270 }] });
      await backdrop.trigger('touchmove', { touches: [{ clientX: 205, clientY: endY }] });
      await backdrop.trigger('touchend', { touches: [] });

      expect(w.emitted('closed')).toHaveLength(1);
    }
  });

  it('kéo ít rồi thả thì không đóng, ảnh trở về chỗ cũ', async () => {
    const w = mount(PtMediaViewer, { props: { url: '/files/a.jpg', back: true } });
    const backdrop = w.get('.backdrop');
    const now = vi.spyOn(performance, 'now').mockReturnValue(0);

    await backdrop.trigger('touchstart', { touches: [{ clientX: 200, clientY: 250 }] });
    await backdrop.trigger('touchmove', { touches: [{ clientX: 200, clientY: 290 }] });
    expect(w.get('img').attributes('style')).toContain('translateY(40px)');
    now.mockReturnValue(1000); // chậm → không tính là vuốt nhanh
    await backdrop.trigger('touchend', { touches: [] });

    expect(w.emitted('closed')).toBeUndefined();
    expect(w.get('img').attributes('style') ?? '').not.toContain('translateY');
    now.mockRestore();
  });

  it('vuốt ngang hoặc 2 ngón không đóng', async () => {
    const w = mount(PtMediaViewer, { props: { url: '/files/a.jpg', back: true } });
    const backdrop = w.get('.backdrop');

    await backdrop.trigger('touchstart', { touches: [{ clientX: 100, clientY: 250 }] });
    await backdrop.trigger('touchmove', { touches: [{ clientX: 300, clientY: 270 }] });
    await backdrop.trigger('touchend', { touches: [] });
    await backdrop.trigger('touchstart', {
      touches: [
        { clientX: 100, clientY: 250 },
        { clientX: 200, clientY: 250 },
      ],
    });
    await backdrop.trigger('touchmove', {
      touches: [
        { clientX: 100, clientY: 450 },
        { clientX: 200, clientY: 450 },
      ],
    });
    await backdrop.trigger('touchend', { touches: [] });

    expect(w.emitted('closed')).toBeUndefined();
  });

  it('web: nút × đóng', async () => {
    const w = mount(PtMediaViewer, { props: { url: '/files/a.jpg' } });

    await w.get('[aria-label="Đóng"]').trigger('click');
    expect(w.emitted('closed')).toHaveLength(1);
  });
});
