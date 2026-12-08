import { AppType, type ConversationListItemDto } from '../models';
import { assigneeOf, toConversationItemView } from './view-mappers';

function conv(extra: Partial<ConversationListItemDto>): ConversationListItemDto {
  return {
    id: 'c1',
    typeId: 2,
    statusId: 1,
    contextTypeId: 0,
    lastMessageIsMine: false,
    unreadCount: 0,
    isFlagged: false,
    counterpart: { participantId: 5, displayName: 'Khách A', appTypeId: AppType.Customer, isOnline: false },
    ...extra,
  } as ConversationListItemDto;
}

describe('assigneeOf (D-046)', () => {
  it('nhãn theo người đang xử lý', () => {
    expect(assigneeOf(conv({ assignment: 'unassigned' }))).toEqual({ kind: 'unassigned', label: 'Chưa ai nhận' });
    expect(assigneeOf(conv({ assignment: 'mine' }))?.label).toBe('Đang xử lý: Bạn');
    expect(assigneeOf(conv({ assignment: 'others', assignedAdminName: 'Thu Hà' }))?.label).toBe('Đang xử lý: Thu Hà');
    expect(assigneeOf(conv({ assignment: 'others', assignedAdminName: null }))?.label).toBe('Đang xử lý: nhân viên khác');
    expect(assigneeOf(conv({ assignment: null }))).toBeNull();
  });

  it('chỉ hiện ở góc nhìn admin', () => {
    const c = conv({ assignment: 'others', assignedAdminName: 'Thu Hà' });
    expect(toConversationItemView(c, { admin: true }).assignee?.kind).toBe('others');
    expect(toConversationItemView(c).assignee).toBeNull();
  });
});
