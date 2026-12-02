/**
 * Design tokens (PROMPT mục 7) — bản TypeScript, đồng bộ với `_tokens.scss`.
 * Dùng khi cần giá trị trong code (canvas, test, meta theme-color). Trong CSS luôn dùng `var(--pt-*)`.
 */
export const ptColors = {
  teal: '#2AC6C5',
  tealDark: '#0B6B6A',
  tealLink: '#1A8F8E',
  tealLogo: '#1FA9A8',
  teal50: '#E3F7F7',
  teal25: '#EEFAFA',
  teal25Alt: '#F0FBFB',
  tealSidebarSub: '#9FE3E2',
  navy: '#00597F',
  navyDark: '#003D57',
  navyDark2: '#004563',
  navyMutedText: '#D6ECF2',
  ink: '#1F2328',
  muted: '#5B6470',
  muted2: '#4B5563',
  border: '#E4E7EB',
  divider: '#F0F1F3',
  surface: '#FFFFFF',
  bg: '#F5F6F8',
  bgChat: '#F8F9FA',
  input: '#F3F4F6',
  chipDate: '#E9EBEF',
  online: '#16A34A',
  tagCustomer: { bg: '#DBEAFE', fg: '#1E40AF' },
  tagBroker: { bg: '#E3F7F7', fg: '#0B6B6A' },
  tagBrokerAdmin: { bg: '#FEF3C7', fg: '#92400E' },
  tagHost: { bg: '#E3F7F7', fg: '#0B6B6A' },
  tagSupport: { bg: '#E6F0F5', fg: '#2AC6C5' },
  danger: { bg: '#FEF2F2', border: '#FCA5A5', fg: '#991B1B' },
  flagBadge: { bg: '#FECACA', fg: '#7F1D1D' },
  pending: { bg: '#FEF3C7', fg: '#92400E' },
} as const;

export const ptFonts = {
  heading: "'Montserrat', 'Helvetica Neue', Helvetica, Arial, sans-serif",
  body: "'Helvetica Neue', Helvetica, Arial, sans-serif",
} as const;

export const ptRadius = {
  card: 14,
  panel: 16,
  button: 10,
  buttonLg: 12,
  input: 12,
  chip: 18,
  tag: 6,
  bubbleOther: '16px 16px 16px 4px',
  bubbleMine: '16px 16px 4px 16px',
} as const;

export const ptSize = {
  touch: 44,
  avatarListMobile: 52,
  avatarListWeb: 44,
  avatarHeader: 40,
  avatarMessage: 32,
  chip: 36,
  quickChip: 32,
  badge: 20,
  webHeader: 64,
  webListColumn: 360,
  webSideColumn: 320,
  webMax: 1360,
  adminSidebar: 220,
} as const;

/** Breakpoint chuyển từ bố cục 1 cột (mobile 390) sang 3 cột (web 1440). */
export const ptBreakpoints = {
  desktop: 1024,
  wide: 1280,
} as const;
