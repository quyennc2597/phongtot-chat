// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import PtComposer from './PtComposer.vue';

describe('PtComposer', () => {
  it('Enter gửi chữ đã trim và xoá ô nhập; Shift+Enter không gửi', async () => {
    const w = mount(PtComposer, { props: { variant: 'web' } });
    const box = w.get('textarea');
    await box.setValue('  xin chào  ');
    expect(w.emitted('typing')).toHaveLength(1);

    await box.trigger('keydown', { key: 'Enter', shiftKey: true });
    expect(w.emitted('send')).toBeUndefined();

    await box.trigger('keydown', { key: 'Enter' });
    expect(w.emitted('send')).toEqual([['xin chào']]);
    expect((box.element as HTMLTextAreaElement).value).toBe('');
    expect(w.get('button.send').attributes('disabled')).toBeDefined();
  });

  it('giữ DOM quan sát được: gốc <pt-composer>, chip câu hỏi nhanh gửi ngay', async () => {
    const w = mount(PtComposer, { props: { quickReplies: ['Còn phòng không?'] } });
    expect(w.element.tagName.toLowerCase()).toBe('pt-composer');
    const chip = w.get('.chips:not(.templates) .chip');
    expect(chip.text()).toBe('Còn phòng không?');
    await chip.trigger('click');
    expect(w.emitted('send')).toEqual([['Còn phòng không?']]);
    expect(w.find('button[aria-label="Gửi"]').exists()).toBe(true);
  });

  it('mẫu tin điền nội dung vào ô; chip "+ Tạo mẫu tin" / "Quản lý" phát manageTemplates', async () => {
    const w = mount(PtComposer, { props: { canManageTemplates: true } });
    expect(w.get('.chip.manage').text()).toBe('+ Tạo mẫu tin');
    await w.setProps({ templates: [{ id: 1, label: 'Chào', body: 'Chào anh/chị' }] });
    expect(w.get('.chip.manage').text()).toBe('⚙ Cài đặt mẫu tin');
    await w.get('.chips.templates .chip.teal').trigger('click');
    expect((w.get('textarea').element as HTMLTextAreaElement).value).toBe('Chào anh/chị');
    await w.get('.chip.manage').trigger('click');
    expect(w.emitted('manageTemplates')).toHaveLength(1);
  });

  it('thanh "Đang trả lời": × và Esc phát cancelReply', async () => {
    const w = mount(PtComposer, {
      props: { replyTo: { messageId: 5, senderName: 'Tuấn', preview: 'Phòng còn không?', unavailable: false } },
    });
    expect(w.get('.replying').text()).toContain('Đang trả lời Tuấn');
    await w.get('button[aria-label="Huỷ trả lời"]').trigger('click');
    await w.get('textarea').trigger('keydown', { key: 'Escape' });
    expect(w.emitted('cancelReply')).toHaveLength(2);
  });

  it('mobile (Figma): nút "+" chọn ảnh, không có nút ảnh riêng / đính kèm', async () => {
    const w = mount(PtComposer, { props: { nativePicker: true } });
    await w.get('button[aria-label="Thêm"]').trigger('click');
    expect(w.emitted('plus')).toHaveLength(1);
    expect(w.find('button[aria-label="Gửi ảnh"]').exists()).toBe(false);
    expect(w.find('button[aria-label="Đính kèm tệp"]').exists()).toBe(false);
  });

  it('nativePicker không có nút "+" (hội thoại môi giới ↔ chủ nhà): bấm ảnh phát requestImage', async () => {
    const w = mount(PtComposer, { props: { nativePicker: true, showPlus: false } });
    await w.get('button[aria-label="Gửi ảnh"]').trigger('click');
    expect(w.emitted('requestImage')).toHaveLength(1);
  });

  it('mobile: nút gửi chỉ hiện khi đã gõ', async () => {
    const w = mount(PtComposer);
    const hidden = (): boolean => (w.get('button[aria-label="Gửi"]').attributes('style') ?? '').includes('display: none');
    expect(hidden()).toBe(true);
    await w.get('textarea').setValue('Hi');
    expect(hidden()).toBe(false);
  });

  it('disabled: không gửi', async () => {
    const w = mount(PtComposer, { props: { disabled: true, variant: 'admin' } });
    await w.get('textarea').trigger('keydown', { key: 'Enter' });
    expect(w.emitted('send')).toBeUndefined();
    expect(w.find('button[aria-label="Gửi ảnh"]').exists()).toBe(false);
  });
});
