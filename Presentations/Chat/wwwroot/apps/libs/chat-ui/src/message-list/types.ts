import type { AppointmentAction } from '../appointment-card/types';

export interface AppointmentActionEvent {
  appointmentId: string;
  action: AppointmentAction;
}
