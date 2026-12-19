import { Platform, type TextStyle } from 'react-native';

/**
 * Direção "Balcão Noturno" — cromo obsidiana, canvas osso mineral e cobre
 * como único sinal de ação/atenção. Verde e vermelho ficam reservados a
 * estado (positivo/erro), nunca a decoração.
 */
export const colors = {
  chrome: '#0B110E',
  chromeRaised: '#151D18',
  chromeLine: '#26332C',
  onChrome: '#F2EFE6',
  onChromeMuted: '#9AA69E',

  canvas: '#E8E5DC',
  surface: '#F7F5EF',
  surfaceRaised: '#FFFFFF',
  surfaceSunken: '#DDD8CB',
  surfaceMuted: '#EFEBE1',

  ink: '#131A16',
  inkSoft: '#39423C',
  muted: '#5D665F',
  dim: '#7D857E',

  line: '#D2CCBE',
  lineSoft: '#E3DED2',

  copper: '#C2652E',
  copperStrong: '#9C4620',
  copperBright: '#E5A06A',
  copperSurface: '#F4E4D6',

  success: '#1F6B4C',
  successSurface: '#E2EFE6',
  danger: '#A64236',
  dangerSurface: '#F7E7E2',
  amber: '#8A5A16',
  amberSurface: '#F4EAD4',
  focus: '#2E6F8E',
} as const;

export const space = {
  xs: 4,
  sm: 8,
  md: 12,
  lg: 16,
  xl: 24,
  xxl: 32,
} as const;

export const radius = {
  sm: 8,
  md: 12,
  lg: 16,
  xl: 22,
  pill: 999,
} as const;

export const sizes = {
  touch: 48,
  control: 44,
  tabBar: 60,
  appBar: 58,
} as const;

export const monoFont = Platform.select({
  ios: 'Menlo',
  android: 'monospace',
  default: 'monospace',
});

export const type = {
  eyebrow: {
    fontFamily: monoFont,
    fontSize: 11,
    fontWeight: '700',
    letterSpacing: 0.9,
    textTransform: 'uppercase',
    color: colors.copperStrong,
  },
  label: {
    fontFamily: monoFont,
    fontSize: 11,
    fontWeight: '700',
    letterSpacing: 0.7,
    textTransform: 'uppercase',
    color: colors.muted,
  },
  display: {
    fontSize: 26,
    fontWeight: '700',
    letterSpacing: -0.6,
    color: colors.ink,
  },
  title: {
    fontSize: 18,
    fontWeight: '700',
    letterSpacing: -0.2,
    color: colors.ink,
  },
  body: {
    fontSize: 14,
    lineHeight: 20,
    color: colors.inkSoft,
  },
  meta: {
    fontSize: 12,
    lineHeight: 18,
    color: colors.muted,
  },
  number: {
    fontFamily: monoFont,
    fontVariant: ['tabular-nums'],
    color: colors.ink,
  },
} satisfies Record<string, TextStyle>;
