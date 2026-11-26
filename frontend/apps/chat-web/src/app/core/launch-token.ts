import { InjectionToken } from '@angular/core';
import { type LaunchOptions } from './launch-options';

export const LAUNCH_OPTIONS_TOKEN = new InjectionToken<LaunchOptions>('PT_CHAT_WEB_LAUNCH');
