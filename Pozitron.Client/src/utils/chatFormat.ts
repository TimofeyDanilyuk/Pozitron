import type { Chat, Message } from '../store/chat';

export function splitChatSections(chats: Chat[]) {
  const pinned = chats.filter(c => c.isPinned);
  const contacts = chats.filter(c => !c.isPinned && c.type === 1 && c.isContact);
  const directs = chats.filter(c => !c.isPinned && c.type === 1 && !c.isContact);
  const groups = chats.filter(c => !c.isPinned && (c.type === 0 || c.type === 2));
  return { pinned, contacts, directs, groups };
}

export function compressChatImage(file: File): Promise<File> {
  if (!file.type.startsWith('image/') || file.type === 'image/gif' || file.size <= 300 * 1024) {
    return Promise.resolve(file);
  }
  return new Promise((resolve) => {
    const img = new Image();
    const url = URL.createObjectURL(file);
    img.onload = () => {
      URL.revokeObjectURL(url);
      const max = 1920;
      let { width, height } = img;
      if (width > max || height > max) {
        if (width > height) {
          height = Math.round((height * max) / width);
          width = max;
        } else {
          width = Math.round((width * max) / height);
          height = max;
        }
      }
      const canvas = document.createElement('canvas');
      canvas.width = width;
      canvas.height = height;
      const ctx = canvas.getContext('2d');
      if (!ctx) { resolve(file); return; }
      ctx.drawImage(img, 0, 0, width, height);
      canvas.toBlob((blob) => {
        if (!blob || blob.size >= file.size) { resolve(file); return; }
        resolve(new File([blob], file.name.replace(/\.[^.]+$/, '.jpg'), { type: 'image/jpeg' }));
      }, 'image/jpeg', 0.85);
    };
    img.onerror = () => {
      URL.revokeObjectURL(url);
      resolve(file);
    };
    img.src = url;
  });
}

export interface PendingFile {
  file: File;
  previewUrl: string;
  isImage: boolean;
  isVideo: boolean;
}

export function appendPendingFiles(files: FileList | null, target: PendingFile[], maxCount = 10): boolean {
  if (!files) return true;
  const remaining = maxCount - target.length;
  if (remaining <= 0) return false;
  const toAdd = Array.from(files).slice(0, remaining);
  for (const file of toAdd) {
    target.push({
      file,
      previewUrl: URL.createObjectURL(file),
      isImage: file.type.startsWith('image/'),
      isVideo: file.type.startsWith('video/')
    });
  }
  return true;
}

export function removePendingFileAt(index: number, target: PendingFile[]) {
  const item = target[index];
  if (item) URL.revokeObjectURL(item.previewUrl);
  target.splice(index, 1);
}

export type LastMessageIcon = null | 'image' | 'video' | 'voice' | 'sticker' | 'file';

export function parseLastMessage(text?: string): { icon: LastMessageIcon; label: string } {
  if (!text) return { icon: null, label: 'Нет сообщений' };
  const clean = text.trim();
  if (clean === 'Изображение' || clean === 'Фото') return { icon: 'image', label: clean };
  if (clean === 'Видео') return { icon: 'video', label: clean };
  if (clean === 'Голосовое') return { icon: 'voice', label: clean };
  if (clean === 'Стикер' || /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(clean)) {
    return { icon: 'sticker', label: 'Стикер' };
  }
  if (/\.(pdf|docx?|xlsx?|pptx?|txt|csv|md|json|zip|rar|7z|xml)$/i.test(clean)) {
    return { icon: 'file', label: clean };
  }
  return { icon: null, label: text };
}

export function formatTime(dateStr: string): string {
  return new Date(dateStr).toLocaleTimeString('ru-RU', { hour: '2-digit', minute: '2-digit' });
}

export function formatDuration(sec: number): string {
  const m = Math.floor(sec / 60).toString().padStart(2, '0');
  const s = (sec % 60).toString().padStart(2, '0');
  return `${m}:${s}`;
}

export function formatDateDivider(dateStr: string): string {
  const d = new Date(dateStr);
  const today = new Date();
  const yesterday = new Date();
  yesterday.setDate(today.getDate() - 1);
  if (d.toDateString() === today.toDateString()) return 'Сегодня';
  if (d.toDateString() === yesterday.toDateString()) return 'Вчера';
  return d.toLocaleDateString('ru-RU', { day: 'numeric', month: 'long' });
}

export type DisplayItem =
  | { kind: 'single'; id: string; msg: Message }
  | { kind: 'album'; id: string; primary: Message; items: Message[] }
  | { kind: 'forwarded'; id: string; primary: Message; author: string; items: { msg: Message; author: string; body: string; nested: boolean }[] };

export function parseForwarded(content?: string) {
  if (!content) return null;
  const nested = content.match(/^Переслано \(от ([^)\n]+)\):\n([\s\S]*)$/);
  if (nested) return { author: nested[1]!.trim(), body: nested[2]!.trim(), nested: true };
  const match = content.match(/^(?:↪\s*)?Переслано от ([^:\n]+):\n([\s\S]*)$/);
  if (!match) return null;
  return { author: match[1]!.trim(), body: match[2]!.trim(), nested: false };
}

export function groupMessagesForDisplay(msgs: Message[]): DisplayItem[] {
  const result: DisplayItem[] = [];
  for (const msg of msgs) {
    if (msg.type === 'System') {
      result.push({ kind: 'single', id: msg.id, msg });
      continue;
    }
    const isMedia = (msg.type === 'Image' || msg.type === 'Video') && msg.attachmentUrl;
    const fwd = parseForwarded(msg.content);
    const prev = result[result.length - 1];

    if (fwd) {
      if (prev && prev.kind === 'forwarded') {
        const prevMsg = prev.primary;
        const sameSender = prevMsg.userId === msg.userId;
        const closeInTime = Math.abs(new Date(msg.sentAt).getTime() - new Date(prevMsg.sentAt).getTime()) <= 10000;
        if (sameSender && closeInTime) {
          prev.items.push({ msg, author: fwd.author, body: fwd.body, nested: fwd.nested });
          continue;
        }
      }
      result.push({
        kind: 'forwarded',
        id: `fwd-${msg.id}`,
        primary: msg,
        author: fwd.author,
        items: [{ msg, author: fwd.author, body: fwd.body, nested: fwd.nested }]
      });
      continue;
    }

    if (isMedia && prev && (prev.kind === 'single' || prev.kind === 'album')) {
      const prevMsg = prev.kind === 'single' ? prev.msg : prev.items[prev.items.length - 1]!;
      const prevIsMedia = (prevMsg.type === 'Image' || prevMsg.type === 'Video') && prevMsg.attachmentUrl;
      const sameUser = prevMsg.userId === msg.userId;
      const closeInTime = Math.abs(new Date(msg.sentAt).getTime() - new Date(prevMsg.sentAt).getTime()) <= 10000;
      if (prevIsMedia && sameUser && closeInTime && (prev.kind === 'single' || prev.items.length < 10)) {
        if (prev.kind === 'single') {
          result[result.length - 1] = {
            kind: 'album',
            id: `album-${prev.msg.id}`,
            primary: prev.msg,
            items: [prev.msg, msg]
          };
        } else {
          prev.items.push(msg);
        }
        continue;
      }
    }
    result.push({ kind: 'single', id: msg.id, msg });
  }
  return result;
}

export function isUnreadAnchorItem(item: DisplayItem, anchorId?: string | null): boolean {
  if (!anchorId) return false;
  if (item.kind === 'single') return item.msg.id === anchorId;
  if (item.kind === 'forwarded') return item.items.some(x => x.msg.id === anchorId);
  return item.items.some(x => x.id === anchorId);
}
