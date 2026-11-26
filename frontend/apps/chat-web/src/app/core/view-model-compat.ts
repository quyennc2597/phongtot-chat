// L-05 (code review 19/11): chat-core và chat-ui giữ 2 bản view model giống hệt (2 lib không được import nhau).
// File này (thuộc tầng feature, được import cả hai) bắt lỗi BIÊN DỊCH nếu hai bản lệch nhau.
// Được đưa vào compilation qua `tsconfig.app.json` → `include`.
import type * as Core from '@phongtot/chat-core';
import type * as Ui from '@phongtot/chat-ui';

type Equal<A, B> = (<T>() => T extends A ? 1 : 2) extends (<T>() => T extends B ? 1 : 2) ? true : false;
type Expect<T extends true> = T;

export type ViewModelCompat = [
  Expect<Equal<Core.RoleKind, Ui.RoleKind>>,
  Expect<Equal<Core.ConversationItemView, Ui.ConversationItemView>>,
  Expect<Equal<Core.BubbleState, Ui.BubbleState>>,
  Expect<Equal<Core.ImageTileView, Ui.ImageTileView>>,
  Expect<Equal<Core.VideoView, Ui.VideoView>>,
  Expect<Equal<Core.FileView, Ui.FileView>>,
  Expect<Equal<Core.RoomCardView, Ui.RoomCardView>>,
  Expect<Equal<Core.AppointmentStatusKind, Ui.AppointmentStatusKind>>,
  Expect<Equal<Core.AppointmentView, Ui.AppointmentView>>,
  Expect<Equal<Core.DepositView, Ui.DepositView>>,
  Expect<Equal<Core.LocationView, Ui.LocationView>>,
  Expect<Equal<Core.MessageKind, Ui.MessageKind>>,
  Expect<Equal<Core.MessageView, Ui.MessageView>>,
  Expect<Equal<Core.MessageRow, Ui.MessageRow>>,
];
