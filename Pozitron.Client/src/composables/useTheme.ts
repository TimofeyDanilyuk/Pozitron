import { ref, computed } from 'vue';

export interface AccentPreset {
  id: string;
  label: string;
  light: string;
  dark: string;
  ownLight: string;
  ownDark: string;
}

export type SurfaceId = 'obsidian' | 'neutral' | 'oled';

export interface SurfacePreset {
  id: SurfaceId;
  labelLight: string;
  labelDark: string;
  light: Record<string, string>;
  dark: Record<string, string>;
}

export const ACCENT_PRESETS: AccentPreset[] = [
  {
    id: 'cobalt',
    label: 'Кобальт',
    light: '#3B6EF5',
    dark: '#5B8CFF',
    ownLight: '#EBF1FF',
    ownDark: '#1B2945'
  },
  {
    id: 'violet',
    label: 'Индиго',
    light: '#6D5CE7',
    dark: '#8E7FFF',
    ownLight: '#F0EEFF',
    ownDark: '#262042'
  },
  {
    id: 'rose',
    label: 'Коралл',
    light: '#D94B6A',
    dark: '#F06A86',
    ownLight: '#FCEEF2',
    ownDark: '#3A1E2A'
  },
  {
    id: 'amber',
    label: 'Янтарь',
    light: '#C97B12',
    dark: '#EBA642',
    ownLight: '#FCF4E6',
    ownDark: '#382B19'
  },
  {
    id: 'teal',
    label: 'Бирюза',
    light: '#0F8A8C',
    dark: '#38B8BA',
    ownLight: '#E7F6F6',
    ownDark: '#163338'
  },
  {
    id: 'mono',
    label: 'Графит',
    light: '#27272A',
    dark: '#A1A1AA',
    ownLight: '#EBECEF',
    ownDark: '#272930'
  }
];

export const SURFACE_PRESETS: SurfacePreset[] = [
  {
    id: 'obsidian',
    labelLight: 'Фарфор',
    labelDark: 'Обсидиан',
    light: {
      '--canvas-bg': '#EEF2F7',
      '--sheet-bg': '#FFFFFF',
      '--sheet-subtle': '#F4F6FA',
      '--sheet-hover': '#EAEFF7',
      '--strip-bg': '#FFFFFF',
      '--composer-bg': '#FFFFFF',
      '--border-hairline': 'rgba(15, 23, 42, 0.08)',
      '--border-strong': 'rgba(15, 23, 42, 0.15)'
    },
    dark: {
      '--canvas-bg': '#0D1017',
      '--sheet-bg': '#131822',
      '--sheet-subtle': '#1A2130',
      '--sheet-hover': '#222B3E',
      '--strip-bg': '#131822',
      '--composer-bg': '#18202E',
      '--border-hairline': 'rgba(226, 232, 240, 0.08)',
      '--border-strong': 'rgba(226, 232, 240, 0.15)'
    }
  },
  {
    id: 'neutral',
    labelLight: 'Снег',
    labelDark: 'Уголь',
    light: {
      '--canvas-bg': '#F4F4F5',
      '--sheet-bg': '#FFFFFF',
      '--sheet-subtle': '#F7F7F8',
      '--sheet-hover': '#ECECEE',
      '--strip-bg': '#FFFFFF',
      '--composer-bg': '#FFFFFF',
      '--border-hairline': 'rgba(24, 24, 27, 0.08)',
      '--border-strong': 'rgba(24, 24, 27, 0.16)'
    },
    dark: {
      '--canvas-bg': '#121214',
      '--sheet-bg': '#19191C',
      '--sheet-subtle': '#222226',
      '--sheet-hover': '#2B2B30',
      '--strip-bg': '#19191C',
      '--composer-bg': '#202024',
      '--border-hairline': 'rgba(255, 255, 255, 0.08)',
      '--border-strong': 'rgba(255, 255, 255, 0.15)'
    }
  },
  {
    id: 'oled',
    labelLight: 'Бумага',
    labelDark: 'AMOLED',
    light: {
      '--canvas-bg': '#F2EFE9',
      '--sheet-bg': '#FDFCF9',
      '--sheet-subtle': '#F6F3EE',
      '--sheet-hover': '#EDE9E1',
      '--strip-bg': '#FDFCF9',
      '--composer-bg': '#FFFFFF',
      '--border-hairline': 'rgba(28, 25, 23, 0.09)',
      '--border-strong': 'rgba(28, 25, 23, 0.16)'
    },
    dark: {
      '--canvas-bg': '#000000',
      '--sheet-bg': '#0B0B0D',
      '--sheet-subtle': '#141417',
      '--sheet-hover': '#1E1E22',
      '--strip-bg': '#0B0B0D',
      '--composer-bg': '#121215',
      '--border-hairline': 'rgba(255, 255, 255, 0.09)',
      '--border-strong': 'rgba(255, 255, 255, 0.16)'
    }
  }
];

const isDark = ref(true);
const accentId = ref('cobalt');
const customAccent = ref('#5B8CFF');
const surfaceId = ref<SurfaceId>('obsidian');

function hexToRgb(hex: string): [number, number, number] {
  const clean = hex.replace('#', '');
  const full = clean.length === 3
    ? clean.split('').map(c => c + c).join('')
    : clean.padEnd(6, '0').slice(0, 6);
  const num = Number.parseInt(full, 16);
  if (Number.isNaN(num)) return [91, 140, 255];
  return [(num >> 16) & 255, (num >> 8) & 255, num & 255];
}

function darkenHex(hex: string, factor = 0.88): string {
  const [r, g, b] = hexToRgb(hex);
  const toHex = (n: number) => Math.max(0, Math.min(255, Math.round(n * factor))).toString(16).padStart(2, '0');
  return `#${toHex(r)}${toHex(g)}${toHex(b)}`;
}

function isValidHex(hex: string): boolean {
  return /^#[0-9A-Fa-f]{6}$/.test(hex);
}

function applyThemeVariables() {
  const root = document.documentElement;
  if (isDark.value) {
    root.classList.add('dark');
    root.setAttribute('data-theme', 'dark');
  } else {
    root.classList.remove('dark');
    root.setAttribute('data-theme', 'light');
  }

  const preset = ACCENT_PRESETS.find(p => p.id === accentId.value);
  let accent: string;
  let ownBg: string;

  if (accentId.value === 'custom' && isValidHex(customAccent.value)) {
    accent = customAccent.value;
    const [r, g, b] = hexToRgb(accent);
    ownBg = isDark.value ? `rgba(${r}, ${g}, ${b}, 0.20)` : `rgba(${r}, ${g}, ${b}, 0.11)`;
  } else {
    const active = preset ?? ACCENT_PRESETS[0]!;
    accent = isDark.value ? active.dark : active.light;
    ownBg = isDark.value ? active.ownDark : active.ownLight;
  }

  const [r, g, b] = hexToRgb(accent);
  root.style.setProperty('--chat-accent', accent);
  root.style.setProperty('--chat-accent-hover', darkenHex(accent, 0.88));
  root.style.setProperty('--chat-accent-rgb', `${r}, ${g}, ${b}`);
  root.style.setProperty('--own-msg-bg', ownBg);

  const surface = SURFACE_PRESETS.find(s => s.id === surfaceId.value) ?? SURFACE_PRESETS[0]!;
  const surfaceVars = isDark.value ? surface.dark : surface.light;
  for (const [key, val] of Object.entries(surfaceVars)) {
    root.style.setProperty(key, val);
  }

  const metaTheme = document.querySelector('meta[name="theme-color"]');
  if (metaTheme) {
    metaTheme.setAttribute('content', accent);
  }
}

export function useTheme() {
  const isCustomTheme = computed(() => accentId.value !== 'cobalt' || surfaceId.value !== 'obsidian');

  const initTheme = () => {
    const savedMode = localStorage.getItem('theme');
    isDark.value = savedMode !== 'light';

    const savedAccent = localStorage.getItem('pozitron_theme_accent');
    if (savedAccent && (savedAccent === 'custom' || ACCENT_PRESETS.some(p => p.id === savedAccent))) {
      accentId.value = savedAccent;
    }

    const savedCustom = localStorage.getItem('pozitron_theme_custom_accent');
    if (savedCustom && isValidHex(savedCustom)) {
      customAccent.value = savedCustom;
    }

    const savedSurface = localStorage.getItem('pozitron_theme_surface') as SurfaceId | null;
    if (savedSurface && SURFACE_PRESETS.some(s => s.id === savedSurface)) {
      surfaceId.value = savedSurface;
    }

    applyThemeVariables();
  };

  const setDark = (dark: boolean) => {
    isDark.value = dark;
    localStorage.setItem('theme', dark ? 'dark' : 'light');
    applyThemeVariables();
  };

  const toggleTheme = () => {
    setDark(!isDark.value);
  };

  const setAccent = (id: string) => {
    accentId.value = id;
    localStorage.setItem('pozitron_theme_accent', id);
    applyThemeVariables();
  };

  const setCustomAccent = (hex: string) => {
    if (!isValidHex(hex)) return;
    customAccent.value = hex;
    accentId.value = 'custom';
    localStorage.setItem('pozitron_theme_custom_accent', hex);
    localStorage.setItem('pozitron_theme_accent', 'custom');
    applyThemeVariables();
  };

  const setSurface = (id: SurfaceId) => {
    surfaceId.value = id;
    localStorage.setItem('pozitron_theme_surface', id);
    applyThemeVariables();
  };

  const resetTheme = () => {
    accentId.value = 'cobalt';
    surfaceId.value = 'obsidian';
    localStorage.setItem('pozitron_theme_accent', 'cobalt');
    localStorage.setItem('pozitron_theme_surface', 'obsidian');
    applyThemeVariables();
  };

  return {
    isDark,
    accentId,
    customAccent,
    surfaceId,
    isCustomTheme,
    initTheme,
    setDark,
    toggleTheme,
    setAccent,
    setCustomAccent,
    setSurface,
    resetTheme
  };
}
