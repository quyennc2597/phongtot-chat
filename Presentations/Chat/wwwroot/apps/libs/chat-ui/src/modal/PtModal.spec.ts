// @vitest-environment jsdom
import { describe, expect, it } from 'vitest';
import { mount } from '@vue/test-utils';
import PtModal from './PtModal.vue';

const mountModal = (open: boolean) =>
  mount(PtModal, {
    props: { open, title: 'Thêm mẫu tin' },
    slots: { default: '<p class="b">Thân</p>', footer: '<button class="ok">Lưu</button>' },
    attachTo: document.body,
  });

describe('PtModal', () => {
  it('đóng thì không render nội dung', () => {
    const w = mountModal(false);
    expect(w.find('.b').exists()).toBe(false);
    expect(w.find('dialog').attributes('open')).toBeUndefined();
    w.unmount();
  });

  it('mở: hiện tiêu đề, thân, footer; tiêu đề gắn aria-labelledby', async () => {
    const w = mountModal(true);
    const dialog = w.find('dialog');
    expect(dialog.attributes('open')).toBeDefined();
    expect(w.find('h2').text()).toBe('Thêm mẫu tin');
    expect(dialog.attributes('aria-labelledby')).toBe(w.find('h2').attributes('id'));
    expect(w.find('.b').exists()).toBe(true);
    expect(w.find('.ok').exists()).toBe(true);
    await w.setProps({ open: false });
    expect(w.find('dialog').attributes('open')).toBeUndefined();
    w.unmount();
  });

  it('Esc (cancel), bấm nền, nút × → phát close; bấm trong khung thì không', async () => {
    const w = mountModal(true);
    await w.find('dialog').trigger('cancel');
    await w.find('dialog').trigger('click');
    await w.find('.close').trigger('click');
    await w.find('.b').trigger('click');
    expect(w.emitted('close')).toHaveLength(3);
    w.unmount();
  });
});
