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
    light: '#2F5FE0',
    dark: '#5B8CFF',
    ownLight: '#CFDCFA',
    ownDark: '#1B2945'
  },
  {
    id: 'violet',
    label: 'Индиго',
    light: '#5B4BD1',
    dark: '#8E7FFF',
    ownLight: '#DCD6F8',
    ownDark: '#262042'
  },
  {
    id: 'rose',
    label: 'Коралл',
    light: '#C23D5B',
    dark: '#F06A86',
    ownLight: '#F3D2DA',
    ownDark: '#3A1E2A'
  },
  {
    id: 'amber',
    label: 'Янтарь',
    light: '#A8640B',
    dark: '#EBA642',
    ownLight: '#EEDCC0',
    ownDark: '#382B19'
  },
  {
    id: 'teal',
    label: 'Бирюза',
    light: '#0C7678',
    dark: '#38B8BA',
    ownLight: '#CBE6E7',
    ownDark: '#163338'
  },
  {
    id: 'mono',
    label: 'Графит',
    light: '#27272A',
    dark: '#A1A1AA',
    ownLight: '#D5D8DF',
    ownDark: '#272930'
  }
];

export const SURFACE_PRESETS: SurfacePreset[] = [
  {
    id: 'obsidian',
    labelLight: 'Фарфор',
    labelDark: 'Обсидиан',
    light: {
      '--canvas-bg': '#D8E0EC',
      '--sheet-bg': '#E7ECF4',
      '--sheet-subtle': '#DDE4EE',
      '--sheet-hover': '#D1DAE8',
      '--strip-bg': '#E7ECF4',
      '--composer-bg': '#EFF3F9',
      '--border-hairline': 'rgba(15, 23, 42, 0.10)',
      '--border-strong': 'rgba(15, 23, 42, 0.18)'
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
      '--canvas-bg': '#DCDDE1',
      '--sheet-bg': '#E8E9EC',
      '--sheet-subtle': '#DFE0E4',
      '--sheet-hover': '#D4D6DC',
      '--strip-bg': '#E8E9EC',
      '--composer-bg': '#F0F1F3',
      '--border-hairline': 'rgba(24, 24, 27, 0.10)',
      '--border-strong': 'rgba(24, 24, 27, 0.18)'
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
      '--canvas-bg': '#DFD9CE',
      '--sheet-bg': '#ECE7DE',
      '--sheet-subtle': '#E3DDD2',
      '--sheet-hover': '#D8D1C4',
      '--strip-bg': '#ECE7DE',
      '--composer-bg': '#F3EFE8',
      '--border-hairline': 'rgba(28, 25, 23, 0.11)',
      '--border-strong': 'rgba(28, 25, 23, 0.19)'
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

const darkAccentId = ref('cobalt');
const darkCustomAccent = ref('#5B8CFF');
const darkSurfaceId = ref<SurfaceId>('obsidian');

const lightAccentId = ref('cobalt');
const lightCustomAccent = ref('#2F5FE0');
const lightSurfaceId = ref<SurfaceId>('obsidian');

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
  const dark = isDark.value;
  if (dark) {
    root.classList.add('dark');
    root.setAttribute('data-theme', 'dark');
  } else {
    root.classList.remove('dark');
    root.setAttribute('data-theme', 'light');
  }

  const activeAccentId = dark ? darkAccentId.value : lightAccentId.value;
  const activeCustom = dark ? darkCustomAccent.value : lightCustomAccent.value;
  const activeSurfaceId = dark ? darkSurfaceId.value : lightSurfaceId.value;

  const preset = ACCENT_PRESETS.find(p => p.id === activeAccentId);
  let accent: string;
  let ownBg: string;

  if (activeAccentId === 'custom' && isValidHex(activeCustom)) {
    accent = activeCustom;
    const [r, g, b] = hexToRgb(accent);
    ownBg = dark ? `rgba(${r}, ${g}, ${b}, 0.20)` : `rgba(${r}, ${g}, ${b}, 0.16)`;
  } else {
    const active = preset ?? ACCENT_PRESETS[0]!;
    accent = dark ? active.dark : active.light;
    ownBg = dark ? active.ownDark : active.ownLight;
  }

  const [r, g, b] = hexToRgb(accent);
  root.style.setProperty('--chat-accent', accent);
  root.style.setProperty('--chat-accent-hover', darkenHex(accent, 0.88));
  root.style.setProperty('--chat-accent-rgb', `${r}, ${g}, ${b}`);
  root.style.setProperty('--own-msg-bg', ownBg);

  const surface = SURFACE_PRESETS.find(s => s.id === activeSurfaceId) ?? SURFACE_PRESETS[0]!;
  const surfaceVars = dark ? surface.dark : surface.light;
  for (const [key, val] of Object.entries(surfaceVars)) {
    root.style.setProperty(key, val);
  }

  const metaTheme = document.querySelector('meta[name="theme-color"]');
  if (metaTheme) {
    metaTheme.setAttribute('content', accent);
  }
}

export function useTheme() {
  const accentId = computed(() => (isDark.value ? darkAccentId.value : lightAccentId.value));
  const customAccent = computed(() => (isDark.value ? darkCustomAccent.value : lightCustomAccent.value));
  const surfaceId = computed(() => (isDark.value ? darkSurfaceId.value : lightSurfaceId.value));
  const isCustomTheme = computed(() => accentId.value !== 'cobalt' || surfaceId.value !== 'obsidian');

  const initTheme = () => {
    const savedMode = localStorage.getItem('theme');
    isDark.value = savedMode !== 'light';

    // Миграция старых общих ключей (до разделения настроек темной и светлой тем)
    const legacyAccent = localStorage.getItem('pozitron_theme_accent');
    const legacyCustom = localStorage.getItem('pozitron_theme_custom_accent');
    const legacySurface = localStorage.getItem('pozitron_theme_surface') as SurfaceId | null;

    const loadAccent = (key: string, fallback: string) => {
      const val = localStorage.getItem(key);
      if (val && (val === 'custom' || ACCENT_PRESETS.some(p => p.id === val))) return val;
      return fallback;
    };
    const loadCustom = (key: string, fallback: string) => {
      const val = localStorage.getItem(key);
      return val && isValidHex(val) ? val : fallback;
    };
    const loadSurface = (key: string, fallback: SurfaceId): SurfaceId => {
      const val = localStorage.getItem(key) as SurfaceId | null;
      return val && SURFACE_PRESETS.some(s => s.id === val) ? val : fallback;
    };

    const validLegacyAccent = legacyAccent && (legacyAccent === 'custom' || ACCENT_PRESETS.some(p => p.id === legacyAccent))
      ? legacyAccent
      : 'cobalt';
    const validLegacyCustom = legacyCustom && isValidHex(legacyCustom) ? legacyCustom : '#5B8CFF';
    const validLegacySurface: SurfaceId = legacySurface && SURFACE_PRESETS.some(s => s.id === legacySurface)
      ? legacySurface
      : 'obsidian';

    darkAccentId.value = loadAccent('pozitron_theme_dark_accent', validLegacyAccent);
    darkCustomAccent.value = loadCustom('pozitron_theme_dark_custom_accent', validLegacyCustom);
    darkSurfaceId.value = loadSurface('pozitron_theme_dark_surface', validLegacySurface);

    lightAccentId.value = loadAccent('pozitron_theme_light_accent', 'cobalt');
    lightCustomAccent.value = loadCustom('pozitron_theme_light_custom_accent', '#2F5FE0');
    lightSurfaceId.value = loadSurface('pozitron_theme_light_surface', 'obsidian');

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
    if (isDark.value) {
      darkAccentId.value = id;
      localStorage.setItem('pozitron_theme_dark_accent', id);
    } else {
      lightAccentId.value = id;
      localStorage.setItem('pozitron_theme_light_accent', id);
    }
    applyThemeVariables();
  };

  const setCustomAccent = (hex: string) => {
    if (!isValidHex(hex)) return;
    if (isDark.value) {
      darkCustomAccent.value = hex;
      darkAccentId.value = 'custom';
      localStorage.setItem('pozitron_theme_dark_custom_accent', hex);
      localStorage.setItem('pozitron_theme_dark_accent', 'custom');
    } else {
      lightCustomAccent.value = hex;
      lightAccentId.value = 'custom';
      localStorage.setItem('pozitron_theme_light_custom_accent', hex);
      localStorage.setItem('pozitron_theme_light_accent', 'custom');
    }
    applyThemeVariables();
  };

  const setSurface = (id: SurfaceId) => {
    if (isDark.value) {
      darkSurfaceId.value = id;
      localStorage.setItem('pozitron_theme_dark_surface', id);
    } else {
      lightSurfaceId.value = id;
      localStorage.setItem('pozitron_theme_light_surface', id);
    }
    applyThemeVariables();
  };

  const resetTheme = () => {
    if (isDark.value) {
      darkAccentId.value = 'cobalt';
      darkSurfaceId.value = 'obsidian';
      localStorage.setItem('pozitron_theme_dark_accent', 'cobalt');
      localStorage.setItem('pozitron_theme_dark_surface', 'obsidian');
    } else {
      lightAccentId.value = 'cobalt';
      lightSurfaceId.value = 'obsidian';
      localStorage.setItem('pozitron_theme_light_accent', 'cobalt');
      localStorage.setItem('pozitron_theme_light_surface', 'obsidian');
    }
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
