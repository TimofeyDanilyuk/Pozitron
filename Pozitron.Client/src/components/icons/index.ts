import { defineComponent, h } from 'vue';

type IconDef = Array<[string, Record<string, string | number>]>;

const makeIcon = (name: string, paths: IconDef, viewBox = '0 0 24 24') =>
  defineComponent({
    name,
    render() {
      return h(
        'svg',
        {
          xmlns: 'http://www.w3.org/2000/svg',
          viewBox,
          fill: 'none',
          stroke: 'currentColor',
          'stroke-width': 1.75,
          'stroke-linecap': 'square',
          'stroke-linejoin': 'miter',
          'aria-hidden': 'true'
        },
        paths.map(([tag, attrs]) => h(tag, attrs))
      );
    }
  });

export const MessageSquare = makeIcon('IconMessageSquare', [
  ['path', { d: 'M4 5h16v11H8l-4 4V5z' }]
]);

export const Globe = makeIcon('IconGlobe', [
  ['circle', { cx: 12, cy: 12, r: 9 }],
  ['path', { d: 'M3 12h18' }],
  ['ellipse', { cx: 12, cy: 12, rx: 4, ry: 9 }]
]);

export const Mic = makeIcon('IconMic', [
  ['rect', { x: 9, y: 3, width: 6, height: 11, rx: 3 }],
  ['path', { d: 'M5 11a7 7 0 0 0 14 0' }],
  ['path', { d: 'M12 18v3' }],
  ['path', { d: 'M8 21h8' }]
]);

export const ImageIcon = makeIcon('IconImage', [
  ['rect', { x: 3, y: 4, width: 18, height: 16 }],
  ['circle', { cx: 8.5, cy: 9.5, r: 1.5 }],
  ['path', { d: 'M21 16l-5-5-6 6-3-3-4 4' }]
]);

export const Video = makeIcon('IconVideo', [
  ['rect', { x: 3, y: 6, width: 13, height: 12 }],
  ['path', { d: 'M16 10l5-3v10l-5-3v-4z' }]
]);

export const Sticker = makeIcon('IconSticker', [
  ['path', { d: 'M14 3H5v18h10l6-6V3h-7z' }],
  ['path', { d: 'M15 21v-6h6' }]
]);

export const Smile = makeIcon('IconSmile', [
  ['circle', { cx: 12, cy: 12, r: 9 }],
  ['path', { d: 'M9 10h.01' }],
  ['path', { d: 'M15 10h.01' }],
  ['path', { d: 'M8.5 14.5c1 1.5 2.2 2 3.5 2s2.5-.5 3.5-2' }]
]);

export const ChevronLeft = makeIcon('IconChevronLeft', [
  ['path', { d: 'M15 6l-6 6 6 6' }]
]);

export const ChevronRight = makeIcon('IconChevronRight', [
  ['path', { d: 'M9 6l6 6-6 6' }]
]);

export const ChevronUp = makeIcon('IconChevronUp', [
  ['path', { d: 'M6 15l6-6 6 6' }]
]);

export const ChevronDown = makeIcon('IconChevronDown', [
  ['path', { d: 'M6 9l6 6 6-6' }]
]);

export const Camera = makeIcon('IconCamera', [
  ['path', { d: 'M4 8h3l2-3h6l2 3h3v11H4V8z' }],
  ['circle', { cx: 12, cy: 13, r: 3.5 }]
]);

export const Paperclip = makeIcon('IconPaperclip', [
  ['path', { d: 'M19 10l-7.5 7.5a4.2 4.2 0 0 1-6-6L13 4a2.8 2.8 0 0 1 4 4l-7.5 7.5a1.4 1.4 0 0 1-2-2L14 7' }]
]);

export const Send = makeIcon('IconSend', [
  ['path', { d: 'M21 3L10 14' }],
  ['path', { d: 'M21 3l-7 18-4-7-7-4 18-7z' }]
]);

export const Columns2 = makeIcon('IconColumns2', [
  ['rect', { x: 3, y: 4, width: 18, height: 16 }],
  ['path', { d: 'M12 4v16' }]
]);

export const Rows2 = makeIcon('IconRows2', [
  ['rect', { x: 3, y: 4, width: 18, height: 16 }],
  ['path', { d: 'M3 12h18' }]
]);

export const PanelTop = makeIcon('IconPanelTop', [
  ['rect', { x: 3, y: 4, width: 18, height: 16 }],
  ['path', { d: 'M3 9h18' }]
]);

export const PanelLeft = makeIcon('IconPanelLeft', [
  ['rect', { x: 3, y: 4, width: 18, height: 16 }],
  ['path', { d: 'M9 4v16' }]
]);

export const X = makeIcon('IconX', [
  ['path', { d: 'M6 6l12 12' }],
  ['path', { d: 'M18 6L6 18' }]
]);

export const LayoutGrid = makeIcon('IconLayoutGrid', [
  ['rect', { x: 4, y: 4, width: 6, height: 6 }],
  ['rect', { x: 14, y: 4, width: 6, height: 6 }],
  ['rect', { x: 4, y: 14, width: 6, height: 6 }],
  ['rect', { x: 14, y: 14, width: 6, height: 6 }]
]);

export const Sun = makeIcon('IconSun', [
  ['circle', { cx: 12, cy: 12, r: 4 }],
  ['path', { d: 'M12 2v3' }],
  ['path', { d: 'M12 19v3' }],
  ['path', { d: 'M2 12h3' }],
  ['path', { d: 'M19 12h3' }],
  ['path', { d: 'M4.9 4.9l2.1 2.1' }],
  ['path', { d: 'M17 17l2.1 2.1' }],
  ['path', { d: 'M19.1 4.9L17 7' }],
  ['path', { d: 'M7 17l-2.1 2.1' }]
]);

export const Moon = makeIcon('IconMoon', [
  ['path', { d: 'M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5z' }]
]);

export const LogOut = makeIcon('IconLogOut', [
  ['path', { d: 'M10 4H4v16h6' }],
  ['path', { d: 'M16 17l5-5-5-5' }],
  ['path', { d: 'M21 12H9' }]
]);

export const UserPlus = makeIcon('IconUserPlus', [
  ['circle', { cx: 9, cy: 8, r: 3.5 }],
  ['path', { d: 'M3 20c0-3.3 2.7-5.5 6-5.5s6 2.2 6 5.5' }],
  ['path', { d: 'M19 8v6' }],
  ['path', { d: 'M16 11h6' }]
]);

export const Shield = makeIcon('IconShield', [
  ['path', { d: 'M12 3l8 3v6c0 5-3.4 8.2-8 9.5C7.4 20.2 4 17 4 12V6l8-3z' }]
]);

export const Bell = makeIcon('IconBell', [
  ['path', { d: 'M18 16V10a6 6 0 0 0-12 0v6l-2 2h16l-2-2z' }],
  ['path', { d: 'M10 21h4' }]
]);

export const BellOff = makeIcon('IconBellOff', [
  ['path', { d: 'M18 16V10a6 6 0 0 0-9.6-4.8' }],
  ['path', { d: 'M6 10v6l-2 2h12' }],
  ['path', { d: 'M10 21h4' }],
  ['path', { d: 'M3 3l18 18' }]
]);

export const Trash2 = makeIcon('IconTrash', [
  ['path', { d: 'M4 7h16' }],
  ['path', { d: 'M9 4h6v3H9V4z' }],
  ['path', { d: 'M6 7l1 13h10l1-13' }],
  ['path', { d: 'M10 11v6' }],
  ['path', { d: 'M14 11v6' }]
]);

export const FileText = makeIcon('IconFileText', [
  ['path', { d: 'M14 3H6v18h12V7l-4-4z' }],
  ['path', { d: 'M14 3v4h4' }],
  ['path', { d: 'M9 12h6' }],
  ['path', { d: 'M9 16h6' }]
]);

export const Pin = makeIcon('IconPin', [
  ['path', { d: 'M15 4l5 5-4 4v4l-2 2-4-4-5 5-1-1 5-5-4-4 2-2h4l4-4z' }]
]);

export const ArrowDown = makeIcon('IconArrowDown', [
  ['path', { d: 'M12 4v15' }],
  ['path', { d: 'M6 13l6 6 6-6' }]
]);

export const ArrowLeft = makeIcon('IconArrowLeft', [
  ['path', { d: 'M20 12H5' }],
  ['path', { d: 'M11 6l-6 6 6 6' }]
]);

export const ArrowRight = makeIcon('IconArrowRight', [
  ['path', { d: 'M4 12h15' }],
  ['path', { d: 'M13 6l6 6-6 6' }]
]);

export const Forward = makeIcon('IconForward', [
  ['path', { d: 'M14 6l6 6-6 6' }],
  ['path', { d: 'M4 18v-3a5 5 0 0 1 5-5h11' }]
]);

export const CornerUpLeft = makeIcon('IconCornerUpLeft', [
  ['path', { d: 'M9 6L4 11l5 5' }],
  ['path', { d: 'M20 18v-3a4 4 0 0 0-4-4H4' }]
]);

export const Copy = makeIcon('IconCopy', [
  ['rect', { x: 9, y: 9, width: 11, height: 11 }],
  ['path', { d: 'M5 15H4V4h11v1' }]
]);

export const Pencil = makeIcon('IconPencil', [
  ['path', { d: 'M16 3l5 5-11 11H5v-5L16 3z' }]
]);

export const Search = makeIcon('IconSearch', [
  ['circle', { cx: 11, cy: 11, r: 7 }],
  ['path', { d: 'M16 16l5 5' }]
]);

export const Users = makeIcon('IconUsers', [
  ['circle', { cx: 9, cy: 8, r: 3.5 }],
  ['path', { d: 'M3 20c0-3.3 2.7-5.5 6-5.5s6 2.2 6 5.5' }],
  ['circle', { cx: 17, cy: 9, r: 2.5 }],
  ['path', { d: 'M16.5 14.5c2.5.4 4.5 2.2 4.5 5.5' }]
]);

export const User = makeIcon('IconUser', [
  ['circle', { cx: 12, cy: 8, r: 3.5 }],
  ['path', { d: 'M5 20c0-3.5 3.1-6 7-6s7 2.5 7 6' }]
]);

export const Settings = makeIcon('IconSettings', [
  ['circle', { cx: 12, cy: 12, r: 3 }],
  ['path', { d: 'M12 2v3m0 14v3M4.9 4.9l2.1 2.1m9.9 9.9l2.1 2.1M2 12h3m14 0h3M4.9 19.1l2.1-2.1m9.9-9.9l2.1-2.1' }]
]);

export const BarChart3 = makeIcon('IconBarChart', [
  ['path', { d: 'M4 20h16' }],
  ['path', { d: 'M7 16v-5' }],
  ['path', { d: 'M12 16V7' }],
  ['path', { d: 'M17 16v-8' }]
]);

export const Folder = makeIcon('IconFolder', [
  ['path', { d: 'M3 6h6l2 2h10v11H3V6z' }]
]);

export const Ban = makeIcon('IconBan', [
  ['circle', { cx: 12, cy: 12, r: 9 }],
  ['path', { d: 'M5.6 5.6l12.8 12.8' }]
]);

export const Eye = makeIcon('IconEye', [
  ['path', { d: 'M2 12s3.8-6 10-6 10 6 10 6-3.8 6-10 6-10-6-10-6z' }],
  ['circle', { cx: 12, cy: 12, r: 2.5 }]
]);

export const EyeOff = makeIcon('IconEyeOff', [
  ['path', { d: 'M2 12s3.8-6 10-6 10 6 10 6-3.8 6-10 6-10-6-10-6z' }],
  ['path', { d: 'M3 3l18 18' }]
]);

export const Check = makeIcon('IconCheck', [
  ['path', { d: 'M5 13l4 4L19 7' }]
]);

export const AlertCircle = makeIcon('IconAlertCircle', [
  ['circle', { cx: 12, cy: 12, r: 9 }],
  ['path', { d: 'M12 8v5' }],
  ['path', { d: 'M12 16.5h.01' }]
]);

export const CheckCircle2 = makeIcon('IconCheckCircle', [
  ['circle', { cx: 12, cy: 12, r: 9 }],
  ['path', { d: 'M8 12.5l2.5 2.5 5.5-5.5' }]
]);

export const Loader2 = makeIcon('IconLoader', [
  ['path', { d: 'M12 3a9 9 0 1 0 9 9' }]
]);

export const Lock = makeIcon('IconLock', [
  ['rect', { x: 4, y: 11, width: 16, height: 10 }],
  ['path', { d: 'M8 11V7a4 4 0 0 1 8 0v4' }]
]);

export const Volume2 = makeIcon('IconVolume2', [
  ['path', { d: 'M11 5L6 9H3v6h3l5 4V5z' }],
  ['path', { d: 'M15.5 8.5a5 5 0 0 1 0 7' }],
  ['path', { d: 'M18.5 5.5a9 9 0 0 1 0 13' }]
]);

export const VolumeX = makeIcon('IconVolumeX', [
  ['path', { d: 'M11 5L6 9H3v6h3l5 4V5z' }],
  ['path', { d: 'M16 9l5 6' }],
  ['path', { d: 'M21 9l-5 6' }]
]);
