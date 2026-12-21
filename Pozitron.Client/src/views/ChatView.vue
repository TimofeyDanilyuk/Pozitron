<script setup lang="ts">
import { ref, computed, onMounted, onUnmounted, nextTick, watch } from 'vue';
import { useAuthStore } from '../store/auth';
import { useChatStore } from '../store/chat';
import api from '../api';
import { useRouter, useRoute } from 'vue-router';
import { useTheme } from '../composables/useTheme';
import { useBlobCache } from '../composables/useBlobCache';
import { useVoiceRecorder } from '../composables/useVoiceRecorder';
import { useToast } from '../composables/useToast';
import MessageBubble from '../components/MessageBubble.vue';
import AppUpdateModal from '../components/AppUpdateModal.vue';
import ForwardModal from '../components/ForwardModal.vue';
import DeleteConfirmModal from '../components/DeleteConfirmModal.vue';
import GroupInfoModal, { type GroupDetails } from '../components/GroupInfoModal.vue';
import ProfileModal from '../components/ProfileModal.vue';
import CreateGroupModal from '../components/CreateGroupModal.vue';
import AttachmentsModal, { type AttachmentsModalState } from '../components/AttachmentsModal.vue';
import AvatarCropModal from '../components/AvatarCropModal.vue';
import DesktopChatBar from '../components/DesktopChatBar.vue';
import MobileChatList from '../components/MobileChatList.vue';
import AllChatsModal from '../components/AllChatsModal.vue';
import AddContactsModal from '../components/AddContactsModal.vue';
import PeerProfileModal, { type PeerProfileState } from '../components/PeerProfileModal.vue';
import AvatarViewerModal from '../components/AvatarViewerModal.vue';
import SplitChatPane from '../components/SplitChatPane.vue';
import EmojiPicker from '../components/EmojiPicker.vue';
import StickerPicker from '../components/StickerPicker.vue';
import FormattedText from '../components/FormattedText.vue';
import {
  formatTime,
  formatDuration,
  formatDateDivider,
  groupMessagesForDisplay,
  isUnreadAnchorItem,
  parseForwarded,
  compressChatImage,
  appendPendingFiles,
  removePendingFileAt,
  type PendingFile
} from '../utils/chatFormat';
import {
  MessageSquare,
  Globe,
  Mic,
  ImageIcon,
  Video,
  Sticker,
  Smile,
  ChevronLeft,
  Paperclip,
  Send,
  X,
  Bell,
  BellOff,
  Trash2,
  FileText,
  Pin,
  ArrowDown,
  Forward,
  CornerUpLeft,
  Copy,
  Pencil,
  Search,
  ChevronUp,
  ChevronDown,
  Users
} from '../components/icons';

const auth = useAuthStore();
const chat = useChatStore();
const router = useRouter();
const route = useRoute();
const { showToast } = useToast();

const { initTheme } = useTheme();
const { resolveUrl, getResolvedUrl } = useBlobCache();

const isProfileOpen = ref(false);
const messageInput = ref('');
const composerInputRef = ref<HTMLTextAreaElement | null>(null);
const isDraggingFiles = ref(false);
let dragCounter = 0;
let replyNavIndex = -1;

// @упоминания в группах
const groupMembersByChat = ref<Record<string, Array<{ userId: string; username: string; avatarUrl?: string; emojiPrefix?: string }>>>({});
const mentionActive = ref(false);
const mentionQuery = ref('');
const mentionStart = ref(-1);
const mentionIndex = ref(0);

const ensureGroupMembers = async (chatId: string) => {
  if (groupMembersByChat.value[chatId]) return;
  try {
    const { data } = await api.get(`/chat/${chatId}/group`);
    groupMembersByChat.value[chatId] = data.members || [];
  } catch { /* ignore */ }
};

const mentionCandidates = computed(() => {
  if (!mentionActive.value || !chat.activeChat || chat.activeChat.type !== 2) return [];
  const members = groupMembersByChat.value[chat.activeChat.id] || [];
  const q = mentionQuery.value.toLowerCase();
  return members
    .filter(m => m.userId !== auth.user?.id && (!q || m.username.toLowerCase().includes(q)))
    .slice(0, 6);
});

const updateMentionState = () => {
  if (!chat.activeChat || chat.activeChat.type !== 2) {
    mentionActive.value = false;
    return;
  }
  const el = composerInputRef.value;
  const caret = el?.selectionStart ?? messageInput.value.length;
  const before = messageInput.value.slice(0, caret);
  const match = before.match(/(?:^|\s)@([^\s@]*)$/);
  if (match) {
    mentionActive.value = true;
    mentionQuery.value = match[1] || '';
    mentionStart.value = caret - (match[1]?.length ?? 0) - 1;
    mentionIndex.value = 0;
  } else {
    mentionActive.value = false;
  }
};

const selectMention = (username: string) => {
  const el = composerInputRef.value;
  const caret = el?.selectionStart ?? messageInput.value.length;
  const before = messageInput.value.slice(0, mentionStart.value);
  const after = messageInput.value.slice(caret);
  const inserted = `@${username} `;
  messageInput.value = `${before}${inserted}${after}`;
  mentionActive.value = false;
  nextTick(() => {
    if (el) {
      el.focus();
      const pos = before.length + inserted.length;
      el.setSelectionRange(pos, pos);
    }
  });
};

// Мини-панель форматирования при выделении текста
const formatBarVisible = ref(false);
const updateFormatBar = () => {
  const el = composerInputRef.value;
  if (!el) { formatBarVisible.value = false; return; }
  formatBarVisible.value = el.selectionEnd > el.selectionStart && !mentionActive.value;
};

const wrapSelection = (mode: 'bold' | 'code' | 'block') => {
  const el = composerInputRef.value;
  if (!el) return;
  const start = el.selectionStart;
  const end = el.selectionEnd;
  if (end <= start) return;
  const selected = messageInput.value.slice(start, end);
  const wrapped = mode === 'bold'
    ? `**${selected}**`
    : mode === 'code'
      ? `\`${selected}\``
      : `\`\`\`\n${selected}\n\`\`\``;
  messageInput.value = messageInput.value.slice(0, start) + wrapped + messageInput.value.slice(end);
  formatBarVisible.value = false;
  nextTick(() => {
    el.focus();
    const pos = start + wrapped.length;
    el.setSelectionRange(pos, pos);
  });
};

// Счётчик непрочитанного во вкладке браузера
watch(
  () => {
    const all = [...chat.contactChats, ...chat.otherChats];
    return all.reduce((sum, c) => sum + (mutedChats.value.has(c.id) ? 0 : (c.unreadCount || 0)), 0);
  },
  (total) => {
    document.title = total > 0 ? `(${total > 99 ? '99+' : total}) Pozitron` : 'Pozitron';
  },
  { immediate: true }
);

watch(() => chat.moderationNotice, (notice) => {
  if (notice?.originalText && chat.activeChat?.id === notice.chatId && !messageInput.value.trim()) {
    messageInput.value = notice.originalText;
  }
});

watch(() => chat.activeChat?.id, (newId) => {
  replyNavIndex = -1;
  mentionActive.value = false;
  formatBarVisible.value = false;
  if (!newId) {
    messageInput.value = '';
    return;
  }
  if (chat.activeChat?.type === 2) ensureGroupMembers(newId);
  if (!editingMessage.value) {
    messageInput.value = chat.drafts[newId] || '';
  }
});

watch(messageInput, (val) => {
  if (chat.activeChat && !editingMessage.value) {
    chat.setDraft(chat.activeChat.id, val);
  }
});

watch(() => chat.replyingTo, (val) => {
  if (!val) replyNavIndex = -1;
});
const messagesEnd = ref<HTMLElement | null>(null);
const messagesContainer = ref<HTMLElement | null>(null);
const showScrollButton = ref(false);
const isChatEmojiPickerOpen = ref(false);
const isStickerPickerOpen = ref(false);
const mobileView = ref<'list' | 'chat'>('list');
const uploadingAttachment = ref(false);

const savedPos = localStorage.getItem('chatListPosition');
const chatListPosition = ref<'top' | 'left'>(savedPos === 'left' ? 'left' : 'top');
const isAllChatsOpen = ref(false);
const splitChatId = ref<string | null>(null);
const splitDirection = ref<'horizontal' | 'vertical'>((localStorage.getItem('splitDirection') as 'horizontal' | 'vertical') || 'horizontal');

const toggleChatPin = async (chatId?: string | null) => {
  if (!chatId) return;
  await chat.togglePinChat(chatId);
};
const orderedChats = computed(() => {
  const all = [...chat.contactChats, ...chat.otherChats];
  const byTimeDesc = (a: any, b: any) => {
    const ta = a.lastMessageAt ? new Date(a.lastMessageAt).getTime() : 0;
    const tb = b.lastMessageAt ? new Date(b.lastMessageAt).getTime() : 0;
    return tb - ta;
  };
  return [
    ...all.filter(c => c.isPinned).sort(byTimeDesc),
    ...all.filter(c => !c.isPinned).sort(byTimeDesc)
  ];
});

const formatLastSeen = (iso?: string | null) => {
  if (!iso) return 'не в сети';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return 'не в сети';
  const diffMin = Math.floor((Date.now() - d.getTime()) / 60000);
  if (diffMin < 2) return 'был(а) только что';
  if (diffMin < 60) return `был(а) ${diffMin} мин. назад`;
  const now = new Date();
  const time = d.toLocaleTimeString('ru-RU', { hour: '2-digit', minute: '2-digit' });
  if (d.toDateString() === now.toDateString()) return `был(а) сегодня в ${time}`;
  const yesterday = new Date(now);
  yesterday.setDate(now.getDate() - 1);
  if (d.toDateString() === yesterday.toDateString()) return `был(а) вчера в ${time}`;
  return `был(а) ${d.toLocaleDateString('ru-RU', { day: 'numeric', month: 'short' })}`;
};

const mutedChats = ref<Set<string>>(new Set(JSON.parse(localStorage.getItem('mutedChats') || '[]')));
const isChatMuted = (chatId?: string | null) => !!chatId && mutedChats.value.has(chatId);
const toggleChatMute = (chatId?: string | null) => {
  if (!chatId) return;
  if (mutedChats.value.has(chatId)) mutedChats.value.delete(chatId);
  else mutedChats.value.add(chatId);
  mutedChats.value = new Set(mutedChats.value);
  localStorage.setItem('mutedChats', JSON.stringify([...mutedChats.value]));
};

const attachmentsModal = ref<AttachmentsModalState | null>(null);
const openAttachmentsModal = (chatId: string, chatName: string, tab: 'media' | 'files') => {
  attachmentsModal.value = { chatId, chatName, tab };
};

const toggleChatListPosition = () => {
  chatListPosition.value = chatListPosition.value === 'top' ? 'left' : 'top';
  localStorage.setItem('chatListPosition', chatListPosition.value);
};

const toggleSplitDirection = () => {
  splitDirection.value = splitDirection.value === 'horizontal' ? 'vertical' : 'horizontal';
  localStorage.setItem('splitDirection', splitDirection.value);
};

const openSplitChat = async (chatObj: any) => {
  if (chatObj.id === chat.activeChat?.id) return;
  splitChatId.value = chatObj.id;
  await chat.loadChatMessages(chatObj.id);
};

const closeSplitChat = () => {
  splitChatId.value = null;
};

const splitChatObj = computed(() => chat.chats.find(c => c.id === splitChatId.value) || null);

const isCreateGroupOpen = ref(false);
const openCreateGroup = () => {
  isAllChatsOpen.value = false;
  isCreateGroupOpen.value = true;
};

const isChatSearchOpen = ref(false);
const chatSearchQuery = ref('');
const chatSearchIndex = ref(0);
const chatSearchMatches = computed(() => {
  const q = chatSearchQuery.value.trim().toLowerCase();
  if (!q) return [];
  return currentMessages.value.filter(m => m.content?.toLowerCase().includes(q));
});
const toggleChatSearch = () => {
  isChatSearchOpen.value = !isChatSearchOpen.value;
  if (!isChatSearchOpen.value) {
    chatSearchQuery.value = '';
    chatSearchIndex.value = 0;
  }
};
const jumpToSearchMatch = (delta: number) => {
  const total = chatSearchMatches.value.length;
  if (total === 0) return;
  chatSearchIndex.value = (chatSearchIndex.value + delta + total) % total;
  const target = chatSearchMatches.value[chatSearchIndex.value];
  if (target) scrollToMessage(target.id);
};

const contextMenu = ref<{ x: number; y: number; msg: any } | null>(null);
const reactionPicker = ref<{ x: number; y: number; msgId: string } | null>(null);
const quickReactions = ['👍', '❤️', '😂', '😮', '😢', '🔥'];
const pressingMsgId = ref<string | null>(null);
const swipingMsgId = ref<string | null>(null);
const swipeOffset = ref(0);
let touchStartX = 0;
let touchStartY = 0;
let swipeTriggered = false;
let longPressTimer: ReturnType<typeof setTimeout> | null = null;

const onMessageLongPress = (event: TouchEvent | MouseEvent, msg: any) => {
  pressingMsgId.value = msg.id;
  if (event instanceof TouchEvent && event.touches[0]) {
    touchStartX = event.touches[0].clientX;
    touchStartY = event.touches[0].clientY;
    swipingMsgId.value = msg.id;
    swipeOffset.value = 0;
    swipeTriggered = false;
  }
  longPressTimer = setTimeout(() => {
    pressingMsgId.value = null;
    showContextMenu(event, msg);
  }, 500);
};
const onMessageTouchMove = (event: TouchEvent, msg: any) => {
  if (!event.touches[0] || swipingMsgId.value !== msg.id) return;
  const dx = event.touches[0].clientX - touchStartX;
  const dy = event.touches[0].clientY - touchStartY;
  if (Math.abs(dx) > 12 && Math.abs(dx) > Math.abs(dy) * 1.3) {
    pressingMsgId.value = null;
    if (longPressTimer) { clearTimeout(longPressTimer); longPressTimer = null; }
    // Свайп влево (или вправо) до 64px для ответа
    const clamped = Math.max(-68, Math.min(0, dx));
    swipeOffset.value = clamped;
    if (clamped <= -52 && !swipeTriggered) {
      swipeTriggered = true;
      navigator.vibrate?.(12);
      chat.setReply(msg);
    }
  } else if (Math.abs(dy) > 10) {
    onMessageLongPressCancel();
  }
};
const onMessageLongPressCancel = () => {
  pressingMsgId.value = null;
  swipingMsgId.value = null;
  swipeOffset.value = 0;
  if (longPressTimer) { clearTimeout(longPressTimer); longPressTimer = null; }
};
const showContextMenu = (event: TouchEvent | MouseEvent, msg: any) => {
  event.preventDefault();
  const isTouchEvent = event instanceof TouchEvent;
  const clientX = isTouchEvent ? (event.changedTouches[0]?.clientX ?? 0) : (event as MouseEvent).clientX;
  const clientY = isTouchEvent ? (event.changedTouches[0]?.clientY ?? 0) : (event as MouseEvent).clientY;
  contextMenu.value = {
    x: Math.max(12, Math.min(clientX, window.innerWidth - 190)),
    y: Math.max(12, Math.min(clientY, window.innerHeight - 310)),
    msg
  };
  reactionPicker.value = null;
};
const closeContextMenu = () => { contextMenu.value = null; reactionPicker.value = null; };
const onReplyFromMenu = () => {
  if (!contextMenu.value) return;
  chat.setReply(contextMenu.value.msg);
  closeContextMenu();
};
const sendReaction = async (emoji: string) => {
  if (!reactionPicker.value) return;
  await chat.addReaction(reactionPicker.value.msgId, emoji);
  reactionPicker.value = null;
};

const selectedMessages = ref<Set<string>>(new Set());
const isSelecting = ref(false);

const toggleSelectMessage = (msgId: string) => {
  if (selectedMessages.value.has(msgId)) selectedMessages.value.delete(msgId);
  else selectedMessages.value.add(msgId);
  selectedMessages.value = new Set(selectedMessages.value);
};

const toggleSelectAlbum = (items: any[]) => {
  const allSelected = items.every(m => selectedMessages.value.has(m.id));
  for (const m of items) {
    if (allSelected) selectedMessages.value.delete(m.id);
    else selectedMessages.value.add(m.id);
  }
  selectedMessages.value = new Set(selectedMessages.value);
};

const cancelSelection = () => {
  selectedMessages.value = new Set();
  isSelecting.value = false;
};

const canDeleteSelected = computed(() => {
  if (selectedMessages.value.size === 0) return false;
  if (chat.activeChat?.type === 2 && (chat.activeChat?.myRole ?? 0) >= 1) return true;
  return currentMessages.value
    .filter(m => selectedMessages.value.has(m.id))
    .every(m => m.userId === auth.user?.id);
});

const deleteConfirmModal = ref<string[] | null>(null);
const hiddenMessageIds = ref<Set<string>>(new Set(JSON.parse(localStorage.getItem('hiddenMessageIds') || '[]')));

const deleteSelected = () => {
  if (selectedMessages.value.size === 0 || !canDeleteSelected.value) return;
  deleteConfirmModal.value = [...selectedMessages.value];
};

const onDeleteFromMenu = () => {
  if (!contextMenu.value) return;
  const msgId = contextMenu.value.msg.id;
  closeContextMenu();
  if (isSelecting.value) {
    selectedMessages.value.add(msgId);
    selectedMessages.value = new Set(selectedMessages.value);
  } else {
    deleteConfirmModal.value = [msgId];
  }
};

const confirmDeleteForAll = async () => {
  if (!deleteConfirmModal.value) return;
  const ids = deleteConfirmModal.value;
  deleteConfirmModal.value = null;
  await chat.deleteMessages(ids);
  cancelSelection();
};

const confirmDeleteForMe = () => {
  if (!deleteConfirmModal.value) return;
  for (const id of deleteConfirmModal.value) {
    hiddenMessageIds.value.add(id);
  }
  hiddenMessageIds.value = new Set(hiddenMessageIds.value);
  localStorage.setItem('hiddenMessageIds', JSON.stringify([...hiddenMessageIds.value]));
  deleteConfirmModal.value = null;
  cancelSelection();
};

const onSelectFromMenu = () => {
  if (!contextMenu.value) return;
  const msgId = contextMenu.value.msg.id;
  isSelecting.value = true;
  selectedMessages.value = new Set([msgId]);
  closeContextMenu();
};
const forwardModalMessages = ref<any[] | null>(null);
const onForwardFromMenu = () => {
  if (!contextMenu.value) return;
  forwardModalMessages.value = [contextMenu.value.msg];
  closeContextMenu();
};
const forwardSelected = () => {
  if (selectedMessages.value.size === 0) return;
  const msgs = currentMessages.value.filter(m => selectedMessages.value.has(m.id));
  if (msgs.length > 0) forwardModalMessages.value = msgs;
};
const editingMessage = ref<{ id: string; chatId: string } | null>(null);
const onEditFromMenu = () => {
  if (!contextMenu.value) return;
  const msg = contextMenu.value.msg;
  editingMessage.value = { id: msg.id, chatId: msg.chatId };
  messageInput.value = msg.content || '';
  chat.setReply(null);
  closeContextMenu();
};
const cancelEditing = () => {
  editingMessage.value = null;
  messageInput.value = '';
};

let lastTypingSent = 0;
const onMessageInputTyping = () => {
  updateMentionState();
  updateFormatBar();
  if (!chat.activeChat || editingMessage.value) return;
  const now = Date.now();
  if (now - lastTypingSent > 1500) {
    lastTypingSent = now;
    chat.sendActivity(chat.activeChat.id, 'typing');
  }
};

const onCopyFromMenu = async () => {
  if (!contextMenu.value) return;
  const text = contextMenu.value.msg.content || '';
  closeContextMenu();
  if (text) {
    try {
      await navigator.clipboard.writeText(text);
      showToast('Скопировано', 'success', 2000);
    } catch { /* ignore */ }
  }
};

const onCopyMessageLink = async () => {
  if (!contextMenu.value || !chat.activeChat) return;
  const url = `${window.location.origin}/chat?c=${chat.activeChat.id}&m=${contextMenu.value.msg.id}`;
  closeContextMenu();
  try {
    await navigator.clipboard.writeText(url);
    showToast('Ссылка на сообщение скопирована', 'success', 2200);
  } catch {
    showToast('Не удалось скопировать ссылку', 'error');
  }
};

const confirmForwardToChat = async (targetChatId: string) => {
  if (!forwardModalMessages.value) return;
  const msgs = forwardModalMessages.value;
  forwardModalMessages.value = null;
  cancelSelection();
  for (const m of msgs) {
    const existingFwd = parseForwarded(m.content);
    if (existingFwd) {
      await chat.sendMessage(`Переслано (от ${existingFwd.author}):\n${existingFwd.body}`, targetChatId);
    } else {
      const body = m.content || (m.type === 'Image' ? 'Изображение' : m.type === 'Video' ? 'Видео' : m.type === 'Voice' ? 'Голосовое' : 'Сообщение');
      await chat.sendMessage(`Переслано от ${m.username || 'Пользователь'}:\n${body}`, targetChatId);
    }
  }
};

const expandedForwarded = ref<Set<string>>(new Set());
const toggleForwardedExpand = (id: string) => {
  if (expandedForwarded.value.has(id)) expandedForwarded.value.delete(id);
  else expandedForwarded.value.add(id);
  expandedForwarded.value = new Set(expandedForwarded.value);
};

const onPinFromMenu = async () => {
  if (!contextMenu.value) return;
  const msg = contextMenu.value.msg;
  closeContextMenu();
  const cid = (msg.chatId && msg.chatId !== '00000000-0000-0000-0000-000000000000')
    ? msg.chatId
    : chat.activeChat?.id;
  await chat.togglePinMessage(msg.id, cid);
};
const canPinInActiveChat = computed(() =>
  chat.activeChat?.type !== 2 || (chat.activeChat?.myRole ?? 0) >= 1
);
const canPinContextMsg = computed(() => {
  if (!contextMenu.value) return false;
  const cid = contextMenu.value.msg.chatId;
  const targetChat = cid ? chat.chats.find(c => c.id === cid) : chat.activeChat;
  return targetChat?.type !== 2 || (targetChat?.myRole ?? 0) >= 1;
});
const latestPinnedMain = computed(() => {
  const pinned = currentMessages.value.filter(m => m.isPinned);
  if (pinned.length > 0) return pinned[pinned.length - 1];
  return chat.activeChat?.pinnedMessage || null;
});
const stickerPackModal = ref<null | { id: string, name: string, coverUrl?: string, stickers: any[], isAdded: boolean, createdBy: string }>(null);
const stickerPackModalLoading = ref(false);

const onStickerClick = async (packId: string) => {
  stickerPackModalLoading.value = true;
  stickerPackModal.value = null;
  try { stickerPackModal.value = await chat.getPack(packId); }
  finally { stickerPackModalLoading.value = false; }
};
const togglePackFromModal = async () => {
  if (!stickerPackModal.value) return;
  if (stickerPackModal.value.isAdded) {
    await chat.removePack(stickerPackModal.value.id);
    stickerPackModal.value.isAdded = false;
  } else {
    await chat.addPack(stickerPackModal.value.id);
    stickerPackModal.value.isAdded = true;
  }
};
const handleSendSticker = async (stickerId: string) => {
  await chat.sendSticker(stickerId);
  isStickerPickerOpen.value = false;
};
const handleToggleStickerPicker = async () => {
  isStickerPickerOpen.value = !isStickerPickerOpen.value;
  isChatEmojiPickerOpen.value = false;
  if (isStickerPickerOpen.value && !chat.stickerPacksLoaded) await chat.loadMyPacks();
};

const { isRecording, recordingDuration, toggleRecording, cancelRecording } = useVoiceRecorder(async (file) => {
  uploadingAttachment.value = true;
  try {
    await chat.uploadAttachment(file);
    scrollToBottom();
  }
  finally { uploadingAttachment.value = false; }
});

const handleToggleRecording = async () => {
  if (!chat.activeChat) return;
  const next = isRecording.value ? 'idle' : 'recording';
  await toggleRecording();
  chat.sendActivity(chat.activeChat.id, next);
};
const handleCancelRecording = () => {
  cancelRecording();
  if (chat.activeChat) chat.sendActivity(chat.activeChat.id, 'idle');
};

const pendingFiles = ref<PendingFile[]>([]);

const triggerAttachmentInput = () => document.getElementById('attachmentInput')?.click();
const onAttachmentSelected = (event: Event) => {
  const target = event.target as HTMLInputElement;
  if (!appendPendingFiles(target.files, pendingFiles.value, 10)) {
    showToast('Можно прикрепить максимум 10 файлов', 'error');
  }
  target.value = '';
};

const onDragEnter = (e: DragEvent) => {
  if (!chat.activeChat || !e.dataTransfer?.types?.includes('Files')) return;
  dragCounter++;
  isDraggingFiles.value = true;
};

const onDragOver = (e: DragEvent) => {
  if (!chat.activeChat || !e.dataTransfer?.types?.includes('Files')) return;
  e.dataTransfer.dropEffect = 'copy';
};

const onDragLeave = () => {
  dragCounter = Math.max(0, dragCounter - 1);
  if (dragCounter === 0) isDraggingFiles.value = false;
};

const onDropFiles = (e: DragEvent) => {
  dragCounter = 0;
  isDraggingFiles.value = false;
  if (!chat.activeChat || !e.dataTransfer?.files?.length) return;
  if (!appendPendingFiles(e.dataTransfer.files, pendingFiles.value, 10)) {
    showToast('Можно прикрепить максимум 10 файлов', 'error');
  }
};

const onComposerPaste = (e: ClipboardEvent) => {
  const files = e.clipboardData?.files;
  if (!files || files.length === 0) return;
  e.preventDefault();
  if (!appendPendingFiles(files, pendingFiles.value, 10)) {
    showToast('Можно прикрепить максимум 10 файлов', 'error');
  }
};

const copyEmptyGroupInvite = async () => {
  if (!chat.activeChat || chat.activeChat.type !== 2) return;
  try {
    const { data } = await api.post(`/chat/${chat.activeChat.id}/invite`);
    const url = `${window.location.origin}/join/${data.inviteCode}`;
    await navigator.clipboard.writeText(url).catch(() => {});
    showToast('Ссылка-приглашение скопирована', 'success');
  } catch {
    showToast('Не удалось создать ссылку', 'error');
  }
};

const isCompactMessage = (idx: number): boolean => {
  if (idx <= 0) return false;
  const cur = groupedMainMessages.value[idx];
  const prev = groupedMainMessages.value[idx - 1];
  if (!cur || !prev || cur.kind !== 'single' || prev.kind !== 'single') return false;
  if (cur.msg.type === 'System' || prev.msg.type === 'System') return false;
  if (cur.msg.userId !== prev.msg.userId) return false;
  if (shouldShowDateDivider(idx)) return false;
  const diffMs = new Date(cur.msg.sentAt).getTime() - new Date(prev.msg.sentAt).getTime();
  return diffMs >= 0 && diffMs < 5 * 60 * 1000;
};

const isAddContactsOpen = ref(false);

const groupedMainMessages = computed(() =>
  groupMessagesForDisplay(currentMessages.value.filter(m => !hiddenMessageIds.value.has(m.id)))
);

const currentMessages = computed(() =>
  chat.activeChat ? (chat.messages[chat.activeChat.id] || []) : []
);
const isOnline = (userId: string) => chat.onlineUsers.includes(userId);
const activeChatPeerId = computed(() => {
  if (!chat.activeChat || chat.activeChat.type === 0) return null;
  if (chat.activeChat.otherUserId) return chat.activeChat.otherUserId;
  const msgs = chat.messages[chat.activeChat.id] || [];
  const fromMsg = msgs.find(m => m.userId !== auth.user?.id)?.userId;
  if (fromMsg) return fromMsg;
  return chat.allUsers.find(u => u.username === chat.activeChat?.name)?.id || null;
});
const isActiveChatOnline = computed(() => {
  if (!activeChatPeerId.value) return false;
  return isOnline(activeChatPeerId.value);
});
const scrollToBottom = () => nextTick(() => messagesEnd.value?.scrollIntoView({ behavior: 'smooth' }));
const scrollToBottomSmooth = () => messagesEnd.value?.scrollIntoView({ behavior: 'smooth' });
const scrollToMessage = (msgId: string) => {
  const el = document.getElementById(`msg-${msgId}`);
  if (!el) {
    showToast('Сообщение находится выше в истории переписки', 'info');
    return;
  }
  el.scrollIntoView({ behavior: 'smooth', block: 'center' });
  el.classList.add('highlight-message');
  setTimeout(() => el.classList.remove('highlight-message'), 1500);
};
let markReadTimeout: ReturnType<typeof setTimeout> | null = null;
const onMessagesScroll = async () => {
  if (!messagesContainer.value) return;
  const { scrollTop, scrollHeight, clientHeight } = messagesContainer.value;
  const distFromBottom = scrollHeight - scrollTop - clientHeight;
  showScrollButton.value = distFromBottom > 150;

  // Подгрузка старых сообщений при скролле вверх
  if (scrollTop <= 80 && chat.activeChat && chat.hasMoreMessages[chat.activeChat.id] && !chat.loadingMore) {
    const prevHeight = scrollHeight;
    await chat.loadMoreMessages(chat.activeChat.id);
    await nextTick();
    if (messagesContainer.value) {
      messagesContainer.value.scrollTop = messagesContainer.value.scrollHeight - prevHeight + scrollTop;
    }
  }
  if (distFromBottom <= 60 && chat.activeChat) {
    const hasUnread = currentMessages.value.some(m => !m.isRead && m.userId !== auth.user?.id);
    if (hasUnread && !markReadTimeout) {
      const chatId = chat.activeChat.id;
      markReadTimeout = setTimeout(async () => {
        markReadTimeout = null;
        try {
          await api.post(`/chat/${chatId}/read`);
          if (chat.activeChat?.id === chatId) chat.activeChat.unreadCount = 0;
        } catch { /* ignore */ }
      }, 300);
    }
  }
};

watch(() => currentMessages.value.length, (len, prevLen) => {
  if (len > (prevLen ?? 0)) {
    const lastMsg = currentMessages.value[len - 1];
    const isOwnLast = lastMsg?.userId === auth.user?.id;
    if (!showScrollButton.value || isOwnLast) {
      scrollToBottom();
    } else if (chat.activeChat && lastMsg && !lastMsg.isRead) {
      chat.activeChat.unreadCount = (chat.activeChat.unreadCount || 0) + 1;
    }
  }
  for (const msg of currentMessages.value) {
    if (msg.attachmentUrl) resolveUrl(msg.attachmentUrl);
  }
}, { immediate: true });

onMounted(async () => {
  initTheme();
  await chat.connect();
  await chat.loadChats();
  const qChatId = typeof route.query.c === 'string' ? route.query.c : '';
  const qMsgId = typeof route.query.m === 'string' ? route.query.m : '';
  if (qChatId) {
    const target = chat.chats.find(c => c.id === qChatId);
    if (target) {
      await openChat(target);
      if (qMsgId) nextTick(() => scrollToMessage(qMsgId));
    }
  }
  const inviteCode = (typeof route.params.code === 'string' && route.params.code)
    || sessionStorage.getItem('pendingInviteCode');
  if (inviteCode) {
    sessionStorage.removeItem('pendingInviteCode');
    try {
      const { data } = await api.post(`/chat/join/${inviteCode}`);
      await chat.loadChats();
      const target = chat.chats.find(c => c.id === data.chatId);
      if (target) await openChat(target);
      showToast(data.alreadyMember ? 'Вы уже состоите в этой группе' : 'Вы присоединились к группе', 'success');
    } catch (e: any) {
      showToast(e?.response?.data || 'Ссылка-приглашение недействительна', 'error');
    } finally {
      if (route.name === 'join') router.replace('/chat');
    }
  }
  if (notificationPermission.value === 'granted') {
    subscribeToWebPush();
  }
  checkAppUpdates();
  // Не открываем чат автоматически, чтобы пользователь выбирал сам

  window.addEventListener('keydown', (e) => {
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
      e.preventDefault();
      isAllChatsOpen.value = true;
      return;
    }
    if (e.key !== 'Escape') return;
    if (isProfileOpen.value || isAddContactsOpen.value || stickerPackModal.value || isCreateGroupOpen.value || avatarCropUrl.value || attachmentsModal.value || peerProfileModal.value || isAllChatsOpen.value) return;
    if (isChatEmojiPickerOpen.value || isStickerPickerOpen.value || contextMenu.value) {
      isChatEmojiPickerOpen.value = false;
      isStickerPickerOpen.value = false;
      closeContextMenu();
      return;
    }
    if (editingMessage.value) {
      cancelEditing();
      return;
    }
    if (chat.replyingTo) {
      chat.setReply(null);
      return;
    }
    if (isSelecting.value) {
      isSelecting.value = false;
      selectedMessages.value = new Set();
      return;
    }
    chat.activeChat = null;
    mobileView.value = 'list';
  });
});
onUnmounted(() => chat.disconnect());

const openChat = async (c: any) => {
  mobileView.value = 'chat';
  await chat.openChat(c);
  nextTick(() => {
    const unreadDivider = document.getElementById('unread-divider');
    if (unreadDivider) {
      unreadDivider.scrollIntoView({ block: 'center' });
      return;
    }
    const firstUnread = currentMessages.value.find(m => !m.isRead && m.userId !== auth.user?.id && m.type !== 'System');
    if (firstUnread) {
      document.getElementById(`msg-${firstUnread.id}`)?.scrollIntoView({ block: 'center' });
    } else {
      messagesEnd.value?.scrollIntoView();
    }
  });
};

const sendMessage = async () => {
  if (uploadingAttachment.value) return;
  if (editingMessage.value) {
    if (!messageInput.value.trim()) return;
    const { id, chatId } = editingMessage.value;
    const text = messageInput.value;
    editingMessage.value = null;
    messageInput.value = '';
    await chat.editMessage(id, text, chatId);
    return;
  }
  if (!messageInput.value.trim() && pendingFiles.value.length === 0) return;
  const filesToSend = [...pendingFiles.value];
  const captionText = messageInput.value.trim();
  if (filesToSend.length > 0) {
    uploadingAttachment.value = true;
    try {
      const prepared = await Promise.all(filesToSend.map(item => compressChatImage(item.file)));
      for (let i = 0; i < prepared.length; i++) {
        const isFirst = i === 0;
        await chat.uploadAttachment(prepared[i]!, undefined, isFirst ? captionText : undefined);
      }
      filesToSend.forEach(item => URL.revokeObjectURL(item.previewUrl));
      pendingFiles.value = [];
      if (captionText) {
        messageInput.value = '';
        if (chat.activeChat) {
          chat.setDraft(chat.activeChat.id, '');
          chat.sendActivity(chat.activeChat.id, 'idle');
        }
      }
      formatBarVisible.value = false;
      mentionActive.value = false;
    } catch (e: any) {
      const msg = typeof e?.response?.data === 'string' ? e.response.data : 'Ошибка при загрузке файла';
      showToast(msg, 'error');
    } finally {
      uploadingAttachment.value = false;
    }
    scrollToBottom();
    return;
  }
  if (messageInput.value.trim()) {
    const text = messageInput.value;
    messageInput.value = '';
    if (chat.activeChat) {
      chat.setDraft(chat.activeChat.id, '');
      chat.sendActivity(chat.activeChat.id, 'idle');
    }
    formatBarVisible.value = false;
    mentionActive.value = false;
    await chat.sendMessage(text);
  }
  replyNavIndex = -1;
  scrollToBottom();
};
const handleKeydown = (e: KeyboardEvent) => {
  if (mentionActive.value && mentionCandidates.value.length > 0) {
    if (e.key === 'ArrowDown') {
      e.preventDefault();
      mentionIndex.value = (mentionIndex.value + 1) % mentionCandidates.value.length;
      return;
    }
    if (e.key === 'ArrowUp') {
      e.preventDefault();
      mentionIndex.value = (mentionIndex.value - 1 + mentionCandidates.value.length) % mentionCandidates.value.length;
      return;
    }
    if (e.key === 'Enter' || e.key === 'Tab') {
      e.preventDefault();
      const target = mentionCandidates.value[mentionIndex.value];
      if (target) selectMention(target.username);
      return;
    }
    if (e.key === 'Escape') {
      e.preventDefault();
      mentionActive.value = false;
      return;
    }
  }
  if (e.key === 'Enter' && !e.shiftKey) {
    e.preventDefault();
    sendMessage();
    return;
  }
  if ((e.ctrlKey || e.metaKey) && (e.key === 'ArrowUp' || e.key === 'ArrowDown')) {
    e.preventDefault();
    const candidates = currentMessages.value.filter(m => m.type !== 'System');
    if (candidates.length === 0) return;
    if (e.key === 'ArrowUp') {
      replyNavIndex = replyNavIndex < 0 ? candidates.length - 1 : Math.max(0, replyNavIndex - 1);
    } else {
      if (replyNavIndex < 0) return;
      if (replyNavIndex >= candidates.length - 1) {
        replyNavIndex = -1;
        chat.setReply(null);
        return;
      }
      replyNavIndex++;
    }
    const target = candidates[replyNavIndex];
    if (target) {
      chat.setReply(target);
      scrollToMessage(target.id);
    }
    return;
  }
  if (e.key === 'ArrowUp' && !e.shiftKey && !e.ctrlKey && !e.metaKey && !messageInput.value.trim() && !editingMessage.value) {
    const myLast = [...currentMessages.value]
      .reverse()
      .find(m => m.userId === auth.user?.id && m.type === 'Text');
    if (myLast) {
      e.preventDefault();
      editingMessage.value = { id: myLast.id, chatId: myLast.chatId };
      messageInput.value = myLast.content || '';
    }
  }
};
const handleLogout = () => { chat.disconnect(); auth.logout(); router.push('/'); };
const startDm = async (userId: string) => {
  mobileView.value = 'chat';
  await chat.openDm(userId);
};
const openProfile = () => {
  loadUserAvatars();
  isProfileOpen.value = true;
};
const avatarCropUrl = ref<string | null>(null);
const onAvatarFileSelected = (file: File) => {
  if (avatarCropUrl.value) URL.revokeObjectURL(avatarCropUrl.value);
  avatarCropUrl.value = URL.createObjectURL(file);
};
const closeAvatarCrop = () => {
  if (avatarCropUrl.value) URL.revokeObjectURL(avatarCropUrl.value);
  avatarCropUrl.value = null;
};
const viewerAvatars = ref<string[]>([]);
const avatarViewerIndex = ref<number | null>(null);
const userAvatars = ref<string[]>([]);
const peerProfileModal = ref<PeerProfileState | null>(null);

const loadUserAvatars = async () => {
  if (!auth.user?.id) return;
  try {
    const { data } = await api.get<string[]>(`/user/${auth.user.id}/avatars`);
    userAvatars.value = data;
  } catch {
    userAvatars.value = auth.user.avatarUrl ? [auth.user.avatarUrl] : [];
  }
};

const openAvatarViewer = (list: string[], index: number) => {
  if (list.length === 0) return;
  viewerAvatars.value = list;
  avatarViewerIndex.value = index;
};

const openPeerDmFromModal = async (userId: string) => {
  peerProfileModal.value = null;
  mobileView.value = 'chat';
  await chat.openDm(userId);
};

const groupInfoModal = ref<GroupDetails | null>(null);
const refreshGroupDetails = async (chatId?: string) => {
  const id = chatId || groupInfoModal.value?.id;
  if (!id) return;
  try {
    groupInfoModal.value = await chat.getGroupDetails(id);
  } catch {
    groupInfoModal.value = null;
  }
};

const openPeerProfileFromChat = async (chatObj: any) => {
  if (!chatObj || chatObj.type === 0) return;
  if (chatObj.type === 2) {
    if (chat.allUsers.length === 0) await chat.loadAllUsers();
    await refreshGroupDetails(chatObj.id);
    return;
  }
  const msgs = chat.messages[chatObj.id] || [];
  let peerId = chatObj.otherUserId || msgs.find(m => m.userId !== auth.user?.id)?.userId;
  if (!peerId) {
    if (chat.allUsers.length === 0) await chat.loadAllUsers();
    peerId = chat.allUsers.find(u => u.username === chatObj.name)?.id;
  }
  if (!peerId) return;
  await openPeerProfile({
    userId: peerId,
    username: chatObj.name || 'Пользователь',
    avatarUrl: chatObj.avatarUrl
  });
};

const openPeerProfile = async (user: { userId: string; username: string; avatarUrl?: string; emojiPrefix?: string }) => {
  if (user.userId === auth.user?.id) {
    openProfile();
    return;
  }
  peerProfileModal.value = {
    ...user,
    avatars: user.avatarUrl ? [user.avatarUrl] : []
  };
  try {
    const { data } = await api.get<string[]>(`/user/${user.userId}/avatars`);
    if (peerProfileModal.value && peerProfileModal.value.userId === user.userId) {
      peerProfileModal.value.avatars = data;
    }
  } catch { /* fallback to single avatar */ }
};

const handleAvatarUploaded = async () => {
  await loadUserAvatars();
  closeAvatarCrop();
};
const shouldShowDateDivider = (index: number) => {
  if (index === 0) return true;
  const prevItem = groupedMainMessages.value[index - 1];
  const currItem = groupedMainMessages.value[index];
  if (!prevItem || !currItem) return false;
  const prevMsg = prevItem.kind === 'single' ? prevItem.msg : prevItem.primary;
  const currMsg = currItem.kind === 'single' ? currItem.msg : currItem.primary;
  return new Date(prevMsg.sentAt).toDateString() !== new Date(currMsg.sentAt).toDateString();
};
const urlBase64ToUint8Array = (base64String: string) => {
  const padding = '='.repeat((4 - (base64String.length % 4)) % 4);
  const base64 = (base64String + padding).replace(/-/g, '+').replace(/_/g, '/');
  const rawData = window.atob(base64);
  const outputArray = new Uint8Array(rawData.length);
  for (let i = 0; i < rawData.length; ++i) {
    outputArray[i] = rawData.charCodeAt(i);
  }
  return outputArray;
};

const subscribeToWebPush = async () => {
  if (!('serviceWorker' in navigator) || !('PushManager' in window)) return;
  try {
    const reg = await navigator.serviceWorker.ready;
    const { data } = await api.get<{ publicKey: string }>('/push/vapid-public-key');
    let sub = await reg.pushManager.getSubscription();
    if (!sub) {
      sub = await reg.pushManager.subscribe({
        userVisibleOnly: true,
        applicationServerKey: urlBase64ToUint8Array(data.publicKey)
      });
    }
    const json = sub.toJSON();
    if (json.endpoint && json.keys?.p256dh && json.keys?.auth) {
      await api.post('/push/subscribe', {
        endpoint: json.endpoint,
        p256dh: json.keys.p256dh,
        auth: json.keys.auth
      });
    }
  } catch (e) {
    console.error('Web Push subscribe error:', e);
  }
};

const appUpdateModal = ref<{ latestVersion: string; updates: { version: string; notes: string; createdAt: string }[] } | null>(null);
const isUpdatingApp = ref(false);

const checkAppUpdates = async () => {
  try {
    const { data } = await api.get<{ hasUpdates: boolean; latestVersion: string | null; updates: any[] }>('/app/updates');
    if (data.hasUpdates && data.latestVersion && data.updates.length > 0) {
      appUpdateModal.value = { latestVersion: data.latestVersion, updates: data.updates };
    }
  } catch { /* ignore */ }
};

const applyAppUpdate = async () => {
  if (!appUpdateModal.value || isUpdatingApp.value) return;
  isUpdatingApp.value = true;
  try {
    await api.post('/app/mark-seen', { version: appUpdateModal.value.latestVersion });
    if ('caches' in window) {
      const keys = await caches.keys();
      await Promise.all(keys.map(k => caches.delete(k)));
    }
    if ('serviceWorker' in navigator) {
      const reg = await navigator.serviceWorker.getRegistration();
      if (reg) await reg.update();
    }
  } catch { /* ignore */ }
  window.location.reload();
};

const notificationPermission = ref<NotificationPermission>(
  'Notification' in window ? Notification.permission : 'denied'
);
const requestNotificationPermission = async () => {
  if (!('Notification' in window)) return;
  const res = await Notification.requestPermission();
  notificationPermission.value = res;
  if (res === 'granted') {
    await subscribeToWebPush();
  }
};

</script>

<template>
  <div class="w-full h-dvh max-w-480 mx-auto p-2 sm:p-3 flex gap-2.5 text-(--text-ink) overflow-hidden font-sans select-none transition-colors duration-300 relative"
       :class="chatListPosition === 'left' ? 'flex-col md:flex-row' : 'flex-col'">

    <DesktopChatBar
      :chat-list-position="chatListPosition"
      :ordered-chats="orderedChats"
      :muted-chats="mutedChats"
      @open-all-chats="isAllChatsOpen = true"
      @open-add-contacts="isAddContactsOpen = true"
      @open-chat="openChat"
      @open-split="openSplitChat"
      @toggle-pin="toggleChatPin"
      @toggle-position="toggleChatListPosition"
      @open-profile="openProfile"
    />

    <!-- МОДАЛКА "ВСЕ ДИАЛОГИ" -->
    <AllChatsModal
      :open="isAllChatsOpen"
      :ordered-chats="orderedChats"
      :muted-chats="mutedChats"
      @close="isAllChatsOpen = false"
      @open-chat="openChat"
      @open-split="openSplitChat"
      @open-create-group="openCreateGroup"
      @open-add-contacts="isAddContactsOpen = true"
      @logout="handleLogout"
    />

    <!-- ОСНОВНАЯ ОБЛАСТЬ (С ПОДДЕРЖКОЙ SPLIT VIEW И МОБИЛЬНОГО СПИСКА) -->
    <div :class="['flex-1 flex min-w-0 min-h-0 gap-2.5 w-full relative z-10', splitDirection === 'horizontal' ? 'flex-col md:flex-row' : 'flex-col']">

    <!-- Полноэкранный список чатов для мобильных устройств -->
    <MobileChatList
      :visible="!chat.activeChat || mobileView === 'list'"
      :ordered-chats="orderedChats"
      :muted-chats="mutedChats"
      @open-chat="openChat"
      @open-create-group="openCreateGroup"
      @open-add-contacts="isAddContactsOpen = true"
      @start-dm="startDm"
    />

    <main
      @dragenter.prevent="onDragEnter"
      @dragover.prevent="onDragOver"
      @dragleave="onDragLeave"
      @drop.prevent="onDropFiles"
      :class="['flex-1 flex-col surface-sheet rounded-xl relative overflow-hidden min-w-0 min-h-0', (!chat.activeChat || mobileView === 'list') ? 'hidden md:flex' : 'flex']"
    >
      <div v-if="isDraggingFiles"
           class="absolute inset-0 z-40 bg-(--sheet-bg)/92 border-2 border-dashed border-(--chat-accent) rounded-xl flex items-center justify-center pointer-events-none">
        <div class="text-center space-y-1.5">
          <Paperclip class="w-8 h-8 text-(--chat-accent) mx-auto" />
          <p class="text-sm font-semibold text-(--text-ink)">Перетащите файлы сюда, чтобы прикрепить</p>
          <p class="text-xs text-(--text-muted)">До 10 файлов за раз</p>
        </div>
      </div>

      <header class="px-3 sm:px-4 py-3 border-b border-(--border-hairline) flex items-center justify-between gap-2 z-10 shrink-0">
        <div class="flex items-center gap-2 min-w-0">
          <button v-if="chat.activeChat" @click="mobileView = 'list'" title="К списку чатов"
                  class="md:hidden w-8 h-8 rounded-lg hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-secondary) shrink-0">
            <ChevronLeft class="w-5 h-5" />
          </button>
          <div v-if="chat.activeChat" @click="openPeerProfileFromChat(chat.activeChat)"
               :class="['flex items-center gap-2.5 min-w-0', (chat.activeChat.type === 1 || chat.activeChat.type === 2) ? 'cursor-pointer hover:opacity-85 transition-opacity' : '']">
            <img v-if="chat.activeChat.avatarUrl" :src="chat.activeChat.avatarUrl" class="w-9 h-9 rounded-lg object-cover shrink-0">
            <div v-else class="w-9 h-9 rounded-lg bg-(--chat-accent)/15 text-(--chat-accent) flex items-center justify-center text-sm font-bold shrink-0">
              <Globe v-if="chat.activeChat.type === 0 && !chat.activeChat.isContact" class="w-4 h-4" />
              <Users v-else-if="chat.activeChat.type === 2" class="w-4 h-4" />
              <span v-else>{{ chat.activeChat.name?.[0]?.toUpperCase() || '?' }}</span>
            </div>
            <div class="min-w-0">
              <p class="font-bold text-sm truncate">{{ chat.activeChat.name || 'Чат' }}</p>
              <div v-if="chat.typingUsers[chat.activeChat.id]" class="flex items-center gap-1.5 text-[11px] font-medium text-(--chat-accent) truncate">
                <span>{{ chat.typingUsers[chat.activeChat.id]?.activity === 'recording' ? `${chat.typingUsers[chat.activeChat.id]?.username} записывает` : `${chat.typingUsers[chat.activeChat.id]?.username} печатает` }}</span>
                <span class="inline-flex items-center gap-0.5 shrink-0">
                  <span class="typing-dot"></span>
                  <span class="typing-dot"></span>
                  <span class="typing-dot"></span>
                </span>
              </div>
              <div v-else-if="chat.activeChat.type === 0 && !chat.activeChat.isContact" class="text-[11px] text-(--text-muted)">
                общий канал
              </div>
              <div v-else-if="chat.activeChat.type === 2" class="text-[11px] text-(--text-muted)">
                {{ chat.activeChat.memberCount ? `${chat.activeChat.memberCount} участн.` : 'групповой чат' }}
              </div>
              <div v-else class="flex items-center gap-1.5 text-[11px] text-(--text-muted)">
                <span :class="['w-1.5 h-1.5 rounded-full', isActiveChatOnline ? 'bg-(--status-online)' : 'bg-(--text-muted)']"></span>
                <span>{{ isActiveChatOnline ? 'в сети' : formatLastSeen(chat.activeChat.otherUserLastSeenAt) }}</span>
              </div>
            </div>
          </div>
          <div v-else class="flex items-center gap-2 text-(--text-muted)">
            <span class="font-semibold text-xs">Выберите чат</span>
          </div>
        </div>
        <div v-if="chat.activeChat" class="flex items-center gap-1 sm:gap-1.5 shrink-0">
          <button @click="toggleChatSearch" title="Поиск по сообщениям"
                  :class="['w-8 h-8 rounded-lg flex items-center justify-center transition-colors',
                    isChatSearchOpen ? 'bg-(--chat-accent)/20 text-(--chat-accent)' : 'hover:bg-(--sheet-hover) text-(--text-muted) hover:text-(--text-ink)']">
            <Search class="w-4 h-4" />
          </button>
          <button @click="openAttachmentsModal(chat.activeChat.id, chat.activeChat.name || 'Чат', 'media')" title="Медиа" class="flex items-center gap-1 px-2 sm:px-2.5 py-1.5 rounded-lg bg-(--sheet-subtle) hover:bg-(--sheet-hover) text-xs text-(--text-secondary) transition-colors">
            <ImageIcon class="w-3.5 h-3.5" />
            <span class="hidden sm:inline">Медиа</span>
          </button>
          <button @click="openAttachmentsModal(chat.activeChat.id, chat.activeChat.name || 'Чат', 'files')" title="Файлы" class="flex items-center gap-1 px-2 sm:px-2.5 py-1.5 rounded-lg bg-(--sheet-subtle) hover:bg-(--sheet-hover) text-xs text-(--text-secondary) transition-colors">
            <FileText class="w-3.5 h-3.5" />
            <span class="hidden sm:inline">Файлы</span>
          </button>
          <button @click="toggleChatMute(chat.activeChat.id)" :title="isChatMuted(chat.activeChat.id) ? 'Включить уведомления' : 'Отключить уведомления'"
                  :class="['w-8 h-8 rounded-lg flex items-center justify-center transition-colors',
                    isChatMuted(chat.activeChat.id) ? 'bg-(--chat-accent)/20 text-(--chat-accent)' : 'hover:bg-(--sheet-hover) text-(--text-muted) hover:text-(--text-ink)']">
            <BellOff v-if="isChatMuted(chat.activeChat.id)" class="w-4 h-4" />
            <Bell v-else class="w-4 h-4" />
          </button>
          <button @click="chat.activeChat = null; mobileView = 'list'" title="Закрыть чат"
            class="hidden md:flex w-8 h-8 rounded-lg hover:bg-(--sheet-hover) items-center justify-center text-(--text-muted) hover:text-(--text-ink) transition-colors">
            <X class="w-4 h-4" />
          </button>
        </div>
      </header>

      <!-- Полоска поиска по сообщениям -->
      <div v-if="isChatSearchOpen && chat.activeChat"
           class="px-3 py-2 border-b border-(--border-hairline) bg-(--sheet-subtle) flex items-center gap-2 shrink-0">
        <Search class="w-4 h-4 text-(--text-muted) shrink-0" />
        <input v-model="chatSearchQuery" @input="chatSearchIndex = 0; if (chatSearchMatches[0]) scrollToMessage(chatSearchMatches[0].id)"
               @keydown.enter.prevent="jumpToSearchMatch(1)"
               type="text" placeholder="Поиск в чате..."
               class="flex-1 bg-transparent text-xs outline-none select-text text-(--text-ink) placeholder:text-(--text-muted)">
        <span v-if="chatSearchQuery.trim()" class="text-[11px] font-mono text-(--text-muted) shrink-0">
          {{ chatSearchMatches.length > 0 ? `${chatSearchIndex + 1}/${chatSearchMatches.length}` : '0' }}
        </span>
        <button @click="jumpToSearchMatch(-1)" :disabled="chatSearchMatches.length === 0" class="w-7 h-7 rounded-lg hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-muted) disabled:opacity-30">
          <ChevronUp class="w-4 h-4" />
        </button>
        <button @click="jumpToSearchMatch(1)" :disabled="chatSearchMatches.length === 0" class="w-7 h-7 rounded-lg hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-muted) disabled:opacity-30">
          <ChevronDown class="w-4 h-4" />
        </button>
        <button @click="toggleChatSearch" class="w-7 h-7 rounded-lg hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-muted)">
          <X class="w-4 h-4" />
        </button>
      </div>

      <!-- Полоска закреплённого сообщения -->
      <div v-if="latestPinnedMain" @click="scrollToMessage(latestPinnedMain.id)"
           class="px-4 py-2 border-b border-(--border-hairline) bg-(--chat-accent)/6 flex items-center gap-2.5 cursor-pointer hover:bg-(--chat-accent)/10 transition-colors shrink-0">
        <Pin class="w-3.5 h-3.5 text-(--chat-accent) shrink-0" />
        <div class="min-w-0 flex-1">
          <p class="text-[11px] font-semibold text-(--chat-accent) leading-tight">Закреплённое сообщение</p>
          <p class="text-xs text-(--text-secondary) truncate leading-tight">{{ latestPinnedMain.content || 'Вложение' }}</p>
        </div>
        <button v-if="canPinInActiveChat" @click.stop="chat.togglePinMessage(latestPinnedMain.id, chat.activeChat?.id)" title="Открепить"
                class="w-6 h-6 rounded-lg hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-muted) hover:text-(--text-ink) shrink-0">
          <X class="w-3.5 h-3.5" />
        </button>
      </div>

      <!-- Лента сообщений -->
      <div ref="messagesContainer" @scroll="onMessagesScroll" class="flex-1 px-3 sm:px-5 py-4 overflow-y-auto thin-scroll z-10 space-y-3 select-text relative">
        <div v-if="chat.activeChat && chat.loadingMessages[chat.activeChat.id]" class="space-y-4 py-2">
          <div v-for="i in 5" :key="i"
               :class="['flex gap-2 items-end animate-pulse', i % 2 === 0 ? 'flex-row-reverse' : '']">
            <div class="w-7 h-7 rounded-lg bg-(--sheet-subtle) shrink-0"></div>
            <div :class="['h-11 rounded-xl bg-(--sheet-subtle)', i % 3 === 0 ? 'w-56' : i % 2 === 0 ? 'w-44' : 'w-64']"></div>
          </div>
        </div>
        <div v-else-if="!chat.activeChat" class="flex h-full items-center justify-center text-(--text-muted) opacity-60">
          <div class="text-center"><MessageSquare class="w-9 h-9 mx-auto mb-2 stroke-[1.5]" /><p class="text-sm font-medium">Выберите чат</p></div>
        </div>

        <template v-else>
          <div v-if="chat.loadingMore" class="flex justify-center py-2">
            <div class="h-6 w-32 rounded-md bg-(--sheet-subtle) animate-pulse"></div>
          </div>
          <div v-if="currentMessages.length === 0" class="flex flex-col items-center justify-center pt-12 gap-3 text-(--text-muted)">
            <p class="text-sm opacity-75">Сообщений пока нет</p>
            <button v-if="chat.activeChat && chat.activeChat.type === 2 && (chat.activeChat.myRole ?? 0) === 2"
                    @click="copyEmptyGroupInvite"
                    class="px-3.5 py-2 rounded-lg bg-(--chat-accent)/15 text-(--chat-accent) hover:bg-(--chat-accent)/25 text-xs font-semibold transition-colors">
              Скопировать ссылку-приглашение
            </button>
          </div>

          <template v-for="(item, index) in groupedMainMessages" :key="item.id">
            <!-- Разделитель дней -->
            <div v-if="shouldShowDateDivider(index)" class="flex justify-center my-3">
              <span class="px-2.5 py-1 rounded-md text-[11px] font-medium bg-(--sheet-subtle) text-(--text-secondary)">
                {{ formatDateDivider((item.kind === 'single' ? item.msg : item.primary).sentAt) }}
              </span>
            </div>

            <!-- Разделитель непрочитанных сообщений -->
            <div v-if="chat.activeChat && isUnreadAnchorItem(item, chat.unreadAnchorByChat[chat.activeChat.id])"
                 id="unread-divider"
                 class="flex items-center gap-2.5 my-3 px-2 select-none">
              <div class="flex-1 h-px bg-(--chat-accent)/35"></div>
              <span class="px-2.5 py-0.5 rounded-full text-[11px] font-semibold bg-(--chat-accent)/12 text-(--chat-accent) border border-(--chat-accent)/25">
                Новые сообщения
              </span>
              <div class="flex-1 h-px bg-(--chat-accent)/35"></div>
            </div>

            <!-- Альбом (несколько фото/видео в одном сообщении) -->
            <div v-if="item.kind === 'album'" :id="`msg-${item.primary.id}`"
                 :class="['flex gap-2 items-start transition-colors rounded-xl px-1 select-none',
                   item.primary.userId === auth.user?.id ? 'flex-row-reverse' : '',
                   isSelecting && item.items.every((m: any) => selectedMessages.has(m.id)) ? 'bg-(--chat-accent)/15' : '']"
                 @click="isSelecting && item.primary.userId === auth.user?.id ? toggleSelectAlbum(item.items) : null">
              <div v-if="isSelecting && item.primary.userId === auth.user?.id"
                   :class="['shrink-0 self-center w-5 h-5 rounded-md border-2 flex items-center justify-center transition-colors cursor-pointer',
                     item.items.every((m: any) => selectedMessages.has(m.id)) ? 'bg-(--chat-accent) border-(--chat-accent)' : 'border-(--border-strong)']"
                   style="order: -1">
                <svg v-if="item.items.every((m: any) => selectedMessages.has(m.id))" viewBox="0 0 16 16" class="w-3 h-3 fill-white">
                  <path d="M13.5 3.5L6 11L2.5 7.5L1.5 8.5L6 13L14.5 4.5L13.5 3.5Z"/>
                </svg>
              </div>
              <img v-if="item.primary.avatarUrl" :src="item.primary.avatarUrl" @click.stop="openPeerProfile(item.primary)" class="w-7 h-7 rounded-lg object-cover shrink-0 mt-4.5 cursor-pointer">
              <div v-else @click.stop="openPeerProfile(item.primary)" class="w-7 h-7 rounded-lg bg-(--chat-accent) flex items-center justify-center text-xs font-bold shrink-0 mt-4.5 text-white cursor-pointer">{{ item.primary.username?.[0]?.toUpperCase() }}</div>
              <div :class="['flex flex-col gap-0.5 max-w-xs sm:max-w-sm', item.primary.userId === auth.user?.id ? 'items-end' : 'items-start']">
                <span class="text-[10px] leading-4 text-(--text-muted) px-1">{{ item.primary.emojiPrefix }} {{ item.primary.username }} · {{ formatTime(item.primary.sentAt) }}</span>
                <div @contextmenu.prevent="showContextMenu($event, item.primary)"
                     @touchstart="onMessageLongPress($event, item.primary)"
                     @touchend="onMessageLongPressCancel"
                     @touchmove="onMessageLongPressCancel"
                     style="-webkit-touch-callout: none; -webkit-user-select: none; user-select: none;"
                     :class="['grid grid-cols-2 gap-1 p-1.5 rounded-xl border border-(--border-hairline) bg-(--sheet-subtle) transition-opacity duration-150', pressingMsgId === item.primary.id ? 'opacity-85' : '']">
                  <div v-for="(m, mIdx) in item.items" :key="m.id"
                       @click="!isSelecting && m.type === 'Image' ? openAvatarViewer(item.items.filter((x: any) => x.type === 'Image').map((x: any) => getResolvedUrl(x.attachmentUrl)), item.items.filter((x: any) => x.type === 'Image').findIndex((x: any) => x.id === m.id)) : null"
                       :class="['rounded-lg overflow-hidden bg-black/10 cursor-pointer', item.items.length % 2 === 1 && mIdx === 0 ? 'col-span-2 aspect-16/10' : 'aspect-square']">
                    <img v-if="m.type === 'Image'" :src="getResolvedUrl(m.attachmentUrl)" draggable="false" class="w-full h-full object-cover" loading="lazy">
                    <video v-else :src="getResolvedUrl(m.attachmentUrl)" controls class="w-full h-full object-cover"></video>
                  </div>
                </div>
              </div>
            </div>

            <!-- Группа пересланных сообщений -->
            <div v-else-if="item.kind === 'forwarded'" :id="`msg-${item.primary.id}`"
                 :class="['flex gap-2 items-start transition-colors rounded-xl px-1',
                   item.primary.userId === auth.user?.id ? 'flex-row-reverse' : '',
                   isSelecting && item.items.every((s: any) => selectedMessages.has(s.msg.id)) ? 'bg-(--chat-accent)/15' : '']"
                 @click="isSelecting ? toggleSelectAlbum(item.items.map((s: any) => s.msg)) : null">
              <div v-if="isSelecting"
                   :class="['shrink-0 self-center w-5 h-5 rounded-md border-2 flex items-center justify-center transition-colors cursor-pointer',
                     item.items.every((s: any) => selectedMessages.has(s.msg.id)) ? 'bg-(--chat-accent) border-(--chat-accent)' : 'border-(--border-strong)']"
                   :style="item.primary.userId === auth.user?.id ? 'order: -1' : ''">
                <svg v-if="item.items.every((s: any) => selectedMessages.has(s.msg.id))" viewBox="0 0 16 16" class="w-3 h-3 fill-white">
                  <path d="M13.5 3.5L6 11L2.5 7.5L1.5 8.5L6 13L14.5 4.5L13.5 3.5Z"/>
                </svg>
              </div>
              <img v-if="item.primary.avatarUrl" :src="item.primary.avatarUrl" @click.stop="openPeerProfile(item.primary)" class="w-7 h-7 rounded-lg object-cover shrink-0 mt-4.5 cursor-pointer">
              <div v-else @click.stop="openPeerProfile(item.primary)" class="w-7 h-7 rounded-lg bg-(--chat-accent) flex items-center justify-center text-xs font-bold shrink-0 mt-4.5 text-white cursor-pointer">{{ item.primary.username?.[0]?.toUpperCase() }}</div>
              <div :class="['flex flex-col gap-0.5 max-w-xs sm:max-w-sm', item.primary.userId === auth.user?.id ? 'items-end' : 'items-start']">
                <span class="text-[10px] leading-4 text-(--text-muted) px-1">{{ item.primary.emojiPrefix }} {{ item.primary.username }} · {{ formatTime(item.primary.sentAt) }}</span>
                <div @contextmenu.prevent="showContextMenu($event, item.primary)"
                     @touchstart="onMessageLongPress($event, item.primary)"
                     @touchend="onMessageLongPressCancel"
                     @touchmove="onMessageTouchMove($event, item.primary)"
                     style="-webkit-touch-callout: none; -webkit-user-select: none; user-select: none;"
                     :class="['px-3.5 py-2.5 rounded-xl border border-(--chat-accent)/30 bg-(--own-msg-bg) space-y-1.5 select-none transition-opacity duration-150', pressingMsgId === item.primary.id ? 'opacity-85' : '']">
                  <div class="flex items-center gap-1.5 text-[11px] font-semibold text-(--chat-accent)">
                    <Forward class="w-3.5 h-3.5 shrink-0" />
                    <span>Переслано</span>
                  </div>
                  <div v-for="sub in (expandedForwarded.has(item.id) ? item.items : item.items.slice(0, 3))" :key="sub.msg.id"
                       class="px-2.5 py-1.5 rounded-lg bg-(--sheet-subtle) border border-(--border-hairline) text-sm">
                    <div class="flex items-center gap-1.5 mb-0.5">
                      <span class="w-4 h-4 rounded bg-(--chat-accent)/20 text-(--chat-accent) text-[9px] font-bold flex items-center justify-center shrink-0">
                        {{ sub.author[0]?.toUpperCase() }}
                      </span>
                      <span class="text-[11px] font-semibold text-(--chat-accent) truncate">
                        {{ sub.nested ? `Переслано от ${sub.author}` : sub.author }}
                      </span>
                    </div>
                    <div class="flex items-end justify-between gap-2">
                      <div class="min-w-0"><FormattedText :text="!expandedForwarded.has(item.id) && sub.body.length > 220 ? sub.body.slice(0, 220) + '...' : sub.body" /></div>
                      <span v-if="item.primary.userId === auth.user?.id && sub === item.items[item.items.length - 1]"
                            class="inline-flex items-center shrink-0 opacity-90 text-(--chat-accent)">
                        <svg v-if="!sub.msg.isRead" viewBox="0 0 24 24" class="w-3.5 h-3.5 fill-none stroke-current stroke-2"><path d="M4 12L9 17L20 6" stroke-linecap="round" stroke-linejoin="round"/></svg>
                        <svg v-else viewBox="0 0 24 24" class="w-4 h-3.5 fill-none stroke-current stroke-2"><path d="M2 12L7 17L18 6" stroke-linecap="round" stroke-linejoin="round"/><path d="M8 12L13 17L24 6" stroke-linecap="round" stroke-linejoin="round"/></svg>
                      </span>
                    </div>
                  </div>
                  <button v-if="item.items.length > 3 || item.items.some(s => s.body.length > 220)"
                          @click.stop="toggleForwardedExpand(item.id)"
                          class="text-[11px] font-semibold text-(--chat-accent) hover:underline pt-0.5">
                    {{ expandedForwarded.has(item.id) ? 'Свернуть' : `Показать полностью (${item.items.length})` }}
                  </button>
                </div>
              </div>
            </div>

            <!-- Системное событие -->
            <div v-else-if="item.msg.type === 'System'" :id="`msg-${item.msg.id}`" class="flex justify-center my-2 px-3">
              <span class="px-3 py-1 rounded-full text-[11px] text-(--text-secondary) bg-(--sheet-subtle) border border-(--border-hairline) text-center max-w-md">
                {{ item.msg.content }}
              </span>
            </div>

            <!-- Одиночное сообщение -->
            <div v-else :id="`msg-${item.msg.id}`"
                 :class="['flex gap-2 items-start transition-colors rounded-xl px-1 msg-appear',
                   isCompactMessage(index) ? '-mt-2' : '',
                   item.msg.userId === auth.user?.id ? 'flex-row-reverse' : '',
                   isSelecting && selectedMessages.has(item.msg.id) ? 'bg-(--chat-accent)/15' : '']"
                 @click="isSelecting ? toggleSelectMessage(item.msg.id) : null">

              <!-- Чекбокс выделения -->
              <div v-if="isSelecting"
                   :class="['shrink-0 self-center w-5 h-5 rounded-md border-2 flex items-center justify-center transition-colors cursor-pointer',
                     selectedMessages.has(item.msg.id) ? 'bg-(--chat-accent) border-(--chat-accent)' : 'border-(--border-strong)']"
                   :style="item.msg.userId === auth.user?.id ? 'order: -1' : ''">
                <svg v-if="selectedMessages.has(item.msg.id)" viewBox="0 0 16 16" class="w-3 h-3 fill-white">
                  <path d="M13.5 3.5L6 11L2.5 7.5L1.5 8.5L6 13L14.5 4.5L13.5 3.5Z"/>
                </svg>
              </div>
              <div v-if="isCompactMessage(index)" class="w-7 shrink-0"></div>
              <img v-else-if="item.msg.avatarUrl" :src="item.msg.avatarUrl" @click.stop="openPeerProfile(item.msg)" class="w-7 h-7 rounded-lg object-cover shrink-0 mt-4.5 cursor-pointer hover:opacity-85">
              <div v-else @click.stop="openPeerProfile(item.msg)" class="w-7 h-7 rounded-lg bg-(--chat-accent) flex items-center justify-center text-xs font-bold shrink-0 mt-4.5 text-white cursor-pointer hover:opacity-85">{{ item.msg.username?.[0]?.toUpperCase() }}</div>

              <div :class="['flex flex-col gap-0.5 max-w-xs sm:max-w-sm', item.msg.userId === auth.user?.id ? 'items-end' : 'items-start']">
                <span v-if="!isCompactMessage(index)" class="text-[10px] leading-4 text-(--text-muted) px-1">{{ item.msg.emojiPrefix }} {{ item.msg.username }} · {{ formatTime(item.msg.sentAt) }}</span>
                <div @contextmenu.prevent="showContextMenu($event, item.msg)"
                     @touchstart="onMessageLongPress($event, item.msg)"
                     @touchend="onMessageLongPressCancel"
                     @touchmove="onMessageTouchMove($event, item.msg)"
                     :class="['relative transition-opacity duration-150', pressingMsgId === item.msg.id ? 'opacity-85' : '']"
                     :style="{
                       transform: swipingMsgId === item.msg.id && swipeOffset !== 0 ? `translateX(${swipeOffset}px)` : undefined,
                       WebkitTouchCallout: 'none',
                       WebkitUserSelect: 'none',
                       userSelect: 'none'
                     }">
                  <CornerUpLeft v-if="swipingMsgId === item.msg.id && swipeOffset <= -24"
                                class="w-4 h-4 text-(--chat-accent) absolute -right-6 top-1/2 -translate-y-1/2" />
                  <MessageBubble
                    :msg="item.msg"
                    :is-own="item.msg.userId === auth.user?.id"
                    :on-sticker-click="onStickerClick"
                    :on-reply="chat.setReply"
                    :on-react="(id) => { reactionPicker = { x: 0, y: 0, msgId: id }; }"
                    :scroll-to-message="scrollToMessage"
                    :add-reaction="chat.addReaction"
                    :current-user-id="auth.user?.id ?? ''"
                  />
                </div>
              </div>
            </div>
          </template>
        </template>

        <div ref="messagesEnd"></div>
      </div>

      <!-- Кнопка вниз -->
      <Transition name="fade">
        <button v-if="showScrollButton && !isSelecting" @click="scrollToBottomSmooth"
                class="absolute bottom-24 right-5 z-20 w-10 h-10 rounded-full bg-(--chat-accent) hover:opacity-90 text-white shadow-(--shadow-float) flex items-center justify-center transition-transform active:scale-95">
          <span v-if="chat.activeChat && chat.activeChat.unreadCount > 0"
                class="absolute -top-2 -right-1 min-w-5 h-5 px-1 rounded-full bg-(--chat-accent) border border-(--sheet-bg) text-white text-[10px] font-bold flex items-center justify-center">
            {{ chat.activeChat.unreadCount > 99 ? '99+' : chat.activeChat.unreadCount }}
          </span>
          <ArrowDown class="w-5 h-5" />
        </button>
      </Transition>

      <!-- Панель выделения -->
      <Transition name="picker">
        <div v-if="isSelecting" class="px-3 pb-3 pt-1 z-20 shrink-0">
          <div class="max-w-3xl mx-auto surface-composer rounded-xl px-3 py-2 flex items-center justify-between gap-2">
            <div class="flex items-center gap-2.5 min-w-0">
              <button @click="cancelSelection" class="w-8 h-8 rounded-lg hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-secondary) transition-colors shrink-0">
                <X class="w-4 h-4" />
              </button>
              <span class="text-sm font-semibold text-(--text-ink) whitespace-nowrap">
                {{ selectedMessages.size > 0 ? `Выбрано: ${selectedMessages.size}` : 'Выберите' }}
              </span>
            </div>
            <div class="flex items-center gap-1.5 shrink-0">
              <button @click="forwardSelected" :disabled="selectedMessages.size === 0" title="Переслать"
                      class="w-9 h-9 rounded-lg bg-(--chat-accent)/15 hover:bg-(--chat-accent)/25 text-(--chat-accent) flex items-center justify-center transition-colors disabled:opacity-40">
                <Forward class="w-4 h-4" />
              </button>
              <button v-if="canDeleteSelected" @click="deleteSelected" title="Удалить"
                      class="w-9 h-9 rounded-lg bg-(--danger-subtle) hover:opacity-85 text-(--danger) flex items-center justify-center transition-opacity">
                <Trash2 class="w-4 h-4" />
              </button>
            </div>
          </div>
        </div>
      </Transition>

      <!-- Остров ввода сообщений -->
      <footer v-if="!isSelecting" class="px-3 pb-3 pt-1 z-10 shrink-0 relative">
        <div class="max-w-3xl mx-auto relative">
          <Transition name="picker">
            <StickerPicker v-if="isStickerPickerOpen" @send-sticker="handleSendSticker" @close="isStickerPickerOpen = false" />
          </Transition>
          <Transition name="picker">
            <EmojiPicker v-if="isChatEmojiPickerOpen" class="mb-2" @select="(e) => { messageInput += e; isChatEmojiPickerOpen = false; }" />
          </Transition>

          <!-- Плашка редактирования -->
          <Transition name="picker">
            <div v-if="editingMessage" class="mb-2">
              <div class="flex items-center gap-2 surface-composer rounded-xl px-3 py-2">
                <div class="w-0.5 h-8 bg-(--chat-accent) rounded-sm shrink-0"></div>
                <div class="flex-1 min-w-0">
                  <p class="text-xs font-bold text-(--chat-accent)">Редактирование сообщения</p>
                </div>
                <button @click="cancelEditing" class="shrink-0 w-6 h-6 flex items-center justify-center rounded-lg hover:bg-(--sheet-hover) text-(--text-muted) transition-colors">
                  <X class="w-4 h-4" />
                </button>
              </div>
            </div>
          </Transition>

          <!-- Превью ответа -->
          <Transition name="picker">
            <div v-if="chat.replyingTo" class="mb-2">
              <div class="flex items-center gap-2 surface-composer rounded-xl px-3 py-2">
                <div class="w-0.5 h-8 bg-(--chat-accent) rounded-sm shrink-0"></div>
                <div class="flex-1 min-w-0">
                  <p class="text-xs font-bold text-(--chat-accent)">{{ chat.replyingTo.username }}</p>
                  <p class="text-xs text-(--text-secondary) truncate flex items-center gap-1">
                    <template v-if="chat.replyingTo.type === 'Voice'"><Mic class="w-3.5 h-3.5 shrink-0" /><span>Голосовое</span></template>
                    <template v-else-if="chat.replyingTo.type === 'Image'"><ImageIcon class="w-3.5 h-3.5 shrink-0" /><span>Изображение</span></template>
                    <template v-else-if="chat.replyingTo.type === 'Video'"><Video class="w-3.5 h-3.5 shrink-0" /><span>Видео</span></template>
                    <template v-else-if="chat.replyingTo.type === 'Sticker'"><Sticker class="w-3.5 h-3.5 shrink-0" /><span>Стикер</span></template>
                    <template v-else>{{ chat.replyingTo.content }}</template>
                  </p>
                </div>
                <button @click="chat.setReply(null)" class="shrink-0 w-6 h-6 flex items-center justify-center rounded-lg hover:bg-(--sheet-hover) text-(--text-muted) transition-colors">
                  <X class="w-4 h-4" />
                </button>
              </div>
            </div>
          </Transition>

          <!-- Превью выбранных файлов (до 10) -->
          <div v-if="pendingFiles.length > 0" class="mb-2 flex items-center gap-2 overflow-x-auto thin-scroll pb-1">
            <div v-for="(item, idx) in pendingFiles" :key="item.previewUrl"
                 class="relative w-16 h-16 rounded-lg overflow-hidden shrink-0 border border-(--border-hairline) bg-(--sheet-subtle)">
              <img v-if="item.isImage" :src="item.previewUrl" class="w-full h-full object-cover">
              <div v-else-if="item.isVideo" class="w-full h-full flex items-center justify-center text-(--text-muted)">
                <Video class="w-6 h-6" />
              </div>
              <div v-else class="w-full h-full flex flex-col items-center justify-center gap-0.5 px-1 text-(--text-secondary)">
                <FileText class="w-5 h-5 text-(--chat-accent)" />
                <span class="text-[9px] truncate w-full text-center">{{ item.file.name }}</span>
              </div>
              <button v-if="!uploadingAttachment" @click="removePendingFileAt(idx, pendingFiles)"
                      class="absolute top-1 right-1 w-5 h-5 rounded-md bg-black/65 text-white flex items-center justify-center hover:bg-(--danger) transition-colors">
                <X class="w-3 h-3" />
              </button>
              <div v-else class="absolute inset-0 bg-black/50 flex items-center justify-center">
                <div class="w-4 h-4 rounded-sm bg-white/85 animate-pulse"></div>
              </div>
            </div>
            <span class="text-[11px] font-mono text-(--text-muted) px-1 shrink-0">{{ pendingFiles.length }}/10</span>
          </div>

          <!-- Режим записи голосового -->
          <div v-if="isRecording" class="surface-composer rounded-xl p-2 flex items-center gap-3">
            <button @click="handleCancelRecording" title="Отменить запись"
                    class="p-2 rounded-lg text-(--danger) hover:bg-(--danger-subtle) transition-colors shrink-0">
              <Trash2 class="w-5 h-5" />
            </button>
            <div class="flex items-center gap-2 flex-1 min-w-0">
              <span class="w-2.5 h-2.5 rounded-full bg-(--danger) animate-pulse shrink-0"></span>
              <span class="text-xs font-mono font-semibold tabular-nums text-(--text-ink)">{{ formatDuration(recordingDuration) }}</span>
              <div class="flex items-center gap-1 flex-1 h-6 overflow-hidden px-2">
                <span v-for="i in 16" :key="i" class="rec-wave-bar w-1 bg-(--chat-accent) rounded-sm" :style="{ animationDelay: `${(i % 5) * 0.12}s` }"></span>
              </div>
            </div>
            <button @click="handleToggleRecording" title="Отправить голосовое"
                    class="bg-(--chat-accent) hover:opacity-90 text-white p-2.5 rounded-lg transition-opacity shrink-0">
              <Send class="w-5 h-5" />
            </button>
          </div>

          <div v-if="!isRecording && chat.moderationNotice && chat.activeChat && chat.moderationNotice.chatId === chat.activeChat.id"
               role="alert"
               class="mb-2 flex items-start justify-between gap-2 rounded-lg bg-(--danger-subtle) border border-(--danger-border) px-3 py-2 text-xs text-(--danger)">
            <div class="min-w-0">
              <span class="font-semibold">Сообщение отклонено:</span>
              {{ chat.moderationNotice.reason || chat.moderationNotice.category }}
              <span class="opacity-80">(риск {{ chat.moderationNotice.score.toFixed(2) }})</span>
            </div>
            <button @click="chat.clearModerationNotice()" title="Закрыть"
                    class="shrink-0 w-5 h-5 flex items-center justify-center rounded-md hover:opacity-75 transition-opacity">
              <X class="w-3.5 h-3.5" />
            </button>
          </div>

          <!-- @упоминания в группах -->
          <div v-if="mentionActive && mentionCandidates.length > 0"
               class="mb-2 surface-sheet border border-(--border-strong) rounded-xl shadow-(--shadow-float) overflow-hidden max-h-48 overflow-y-auto thin-scroll">
            <button
              v-for="(m, idx) in mentionCandidates"
              :key="m.userId"
              type="button"
              @mousedown.prevent="selectMention(m.username)"
              :class="['w-full flex items-center gap-2.5 px-3 py-2 text-left text-xs transition-colors',
                idx === mentionIndex ? 'bg-(--chat-accent)/15 text-(--chat-accent)' : 'hover:bg-(--sheet-hover) text-(--text-ink)']"
            >
              <img v-if="m.avatarUrl" :src="m.avatarUrl" class="w-6 h-6 rounded-md object-cover shrink-0">
              <div v-else class="w-6 h-6 rounded-md bg-(--chat-accent) text-white text-[10px] font-bold flex items-center justify-center shrink-0">
                {{ m.username[0]?.toUpperCase() }}
              </div>
              <span class="font-medium truncate">{{ m.emojiPrefix }} @{{ m.username }}</span>
            </button>
          </div>

          <!-- Мини-панель форматирования при выделении -->
          <div v-if="!isRecording && formatBarVisible"
               class="mb-2 inline-flex items-center gap-1 surface-sheet border border-(--border-strong) rounded-lg shadow-(--shadow-float) p-1">
            <button type="button" @mousedown.prevent="wrapSelection('bold')"
                    class="px-2 py-1 rounded text-xs font-bold hover:bg-(--sheet-hover) text-(--text-ink)">
              Жирный
            </button>
            <button type="button" @mousedown.prevent="wrapSelection('code')"
                    class="px-2 py-1 rounded text-xs font-mono hover:bg-(--sheet-hover) text-(--text-ink)">
              Код
            </button>
            <button type="button" @mousedown.prevent="wrapSelection('block')"
                    class="px-2 py-1 rounded text-xs font-mono hover:bg-(--sheet-hover) text-(--text-ink)">
              Блок
            </button>
          </div>

          <!-- Обычный режим ввода -->
          <div v-if="!isRecording"
               :class="['surface-composer flex items-end gap-1.5 p-1.5 rounded-xl transition-colors',
                 chat.moderationNotice && chat.activeChat && chat.moderationNotice.chatId === chat.activeChat.id ? 'border-(--danger-border)!' : '']">
            <button @click="triggerAttachmentInput" :disabled="!chat.activeChat || uploadingAttachment"
                    :class="['w-10 h-10 flex items-center justify-center rounded-lg transition-colors shrink-0 self-end', !chat.activeChat ? 'opacity-40 cursor-not-allowed' : 'hover:bg-(--sheet-hover) text-(--text-secondary)']">
              <div v-if="uploadingAttachment" class="w-5 h-5 flex items-center justify-center">
                <div class="w-3.5 h-3.5 rounded-sm bg-(--chat-accent) animate-pulse"></div>
              </div>
              <Paperclip v-else class="w-5 h-5 text-(--chat-accent)" />
            </button>
            <input id="attachmentInput" type="file" multiple class="hidden" accept="image/png,image/jpeg,image/gif,image/webp,video/mp4,video/webm,.pdf,.doc,.docx,.xls,.xlsx,.ppt,.pptx,.txt,.csv,.md,.json,.zip,.rar,.7z,.xml" @change="onAttachmentSelected">

            <button @click.stop="handleToggleStickerPicker" :disabled="!chat.activeChat"
                    :class="['w-10 h-10 flex items-center justify-center rounded-lg transition-colors shrink-0 self-end',
                      isStickerPickerOpen ? 'bg-(--chat-accent)/20 text-(--chat-accent)' : 'hover:bg-(--sheet-hover) text-(--text-secondary)',
                      !chat.activeChat ? 'opacity-40 cursor-not-allowed' : '']">
              <Sticker class="w-5 h-5" />
            </button>

            <button @click.stop="isChatEmojiPickerOpen = !isChatEmojiPickerOpen; isStickerPickerOpen = false"
                    :class="['w-10 h-10 flex items-center justify-center rounded-lg transition-colors shrink-0 self-end',
                      isChatEmojiPickerOpen ? 'bg-(--chat-accent)/20 text-(--chat-accent)' : 'hover:bg-(--sheet-hover) text-(--text-secondary)']">
              <Smile class="w-5 h-5" />
            </button>

            <textarea ref="composerInputRef" v-model="messageInput"
                      @input="onMessageInputTyping" @keydown="handleKeydown" @paste="onComposerPaste"
                      @select="updateFormatBar" @mouseup="updateFormatBar" @keyup="updateFormatBar" @blur="formatBarVisible = false"
                      :placeholder="chat.activeChat ? (pendingFiles.length > 0 ? 'Подпись к вложению...' : 'Сообщение...') : 'Выберите чат...'"
                      :disabled="!chat.activeChat" rows="1"
                      class="flex-1 min-w-0 min-h-10 bg-transparent border-none px-2 py-2.5 outline-none text-sm leading-5 placeholder:text-(--text-muted) placeholder:truncate select-text disabled:opacity-40 resize-none max-h-32 overflow-y-auto thin-scroll text-(--text-ink)"
                      style="field-sizing: content;"></textarea>

            <button v-if="messageInput.trim() || pendingFiles.length > 0" @click="sendMessage" :disabled="!chat.activeChat || uploadingAttachment"
                    class="w-10 h-10 flex items-center justify-center bg-(--chat-accent) hover:opacity-90 text-white rounded-lg transition-opacity shrink-0 self-end disabled:opacity-50">
              <Send class="w-5 h-5" />
            </button>

            <button v-else-if="chat.activeChat" @click="handleToggleRecording"
                    class="w-10 h-10 flex items-center justify-center bg-(--chat-accent) hover:opacity-90 rounded-lg text-white transition-opacity shrink-0 self-end">
              <Mic class="w-5 h-5" />
            </button>
          </div>
        </div>
      </footer>
    </main>

    <!-- ВТОРОЙ ЧАТ (SPLIT VIEW) -->
    <SplitChatPane
      v-if="splitChatObj"
      :chat-obj="splitChatObj"
      :split-direction="splitDirection"
      :is-muted="isChatMuted(splitChatId)"
      @close="closeSplitChat"
      @toggle-direction="toggleSplitDirection"
      @toggle-mute="toggleChatMute"
      @open-peer-profile="openPeerProfileFromChat"
      @open-attachments="openAttachmentsModal"
      @open-avatar-viewer="openAvatarViewer"
      @sticker-click="onStickerClick"
    />
    </div>

    <!-- МОДАЛКА КОНТАКТОВ -->
    <AddContactsModal
      :open="isAddContactsOpen"
      @close="isAddContactsOpen = false"
      @open-chat="openChat"
    />

    <!-- МОДАЛКА ПАКА -->
    <Transition name="fade">
      <div v-if="stickerPackModal || stickerPackModalLoading" class="fixed inset-0 z-50 flex items-end sm:items-center justify-center p-4">
        <div @click="stickerPackModal = null; stickerPackModalLoading = false" class="absolute inset-0 bg-black/65"></div>
        <div class="relative surface-sheet w-full sm:max-w-sm rounded-t-xl sm:rounded-xl overflow-hidden">
          <div v-if="stickerPackModalLoading" class="p-5 space-y-4 animate-pulse">
            <div class="space-y-2">
              <div class="h-5 w-36 rounded bg-(--sheet-subtle)"></div>
              <div class="h-3 w-24 rounded bg-(--sheet-subtle)"></div>
            </div>
            <div class="grid grid-cols-4 gap-2">
              <div v-for="i in 8" :key="i" class="aspect-square rounded-lg bg-(--sheet-subtle)"></div>
            </div>
          </div>
          <div v-else-if="stickerPackModal">
            <div class="p-5 border-b border-(--border-hairline)">
              <p class="font-bold text-lg">{{ stickerPackModal.name }}</p>
              <p class="text-xs text-(--text-muted) mt-0.5">Автор: {{ stickerPackModal.createdBy }}</p>
            </div>
            <div class="p-3 grid grid-cols-4 gap-2 max-h-56 overflow-y-auto">
              <div v-for="s in stickerPackModal.stickers" :key="s.id" class="aspect-square rounded-lg overflow-hidden bg-(--sheet-subtle) p-1">
                <img :src="s.url" class="w-full h-full object-contain" draggable="false" oncontextmenu="return false">
              </div>
            </div>
            <div class="p-4 border-t border-(--border-hairline)">
              <button @click="togglePackFromModal"
                      :class="['w-full font-bold py-3 rounded-lg text-sm transition-colors', stickerPackModal.isAdded ? 'bg-(--danger-subtle) border border-(--danger-border) text-(--danger) hover:opacity-85' : 'bg-(--chat-accent) hover:opacity-90 text-white']">
                {{ stickerPackModal.isAdded ? 'Удалить пак' : 'Добавить пак' }}
              </button>
            </div>
          </div>
        </div>
      </div>
    </Transition>

    <!-- МОДАЛКА ПРОФИЛЯ -->
    <ProfileModal
      :open="isProfileOpen"
      :user-avatars="userAvatars"
      :chat-list-position="chatListPosition"
      :notification-permission="notificationPermission"
      @close="isProfileOpen = false"
      @open-avatar-viewer="openAvatarViewer"
      @select-avatar-file="onAvatarFileSelected"
      @toggle-chat-list-position="toggleChatListPosition"
      @request-notifications="requestNotificationPermission"
      @logout="handleLogout"
    />

    <!-- КОНТЕКСТНОЕ МЕНЮ -->
    <Transition name="fade">
      <div v-if="contextMenu" class="fixed inset-0 z-50" @click="closeContextMenu" @contextmenu.prevent="closeContextMenu">
        <!-- Мобильный режим -->
        <div class="md:hidden fixed inset-0 bg-[#F3F1EC]/95 dark:bg-[#141518]/95 flex flex-col items-center justify-center p-4 gap-3">
          <div class="surface-sheet rounded-full px-2.5 py-1.5 flex items-center gap-1 shadow-(--shadow-float) border border-(--border-strong)" @click.stop>
            <button v-for="emoji in quickReactions" :key="emoji"
                    @click="chat.addReaction(contextMenu.msg.id, emoji); closeContextMenu()"
                    class="w-9 h-9 flex items-center justify-center rounded-full text-xl hover:bg-(--sheet-hover) transition-colors">
              {{ emoji }}
            </button>
          </div>
          <div class="max-w-xs w-full flex justify-center select-text max-h-56 overflow-y-auto thin-scroll" @click.stop>
            <div class="rounded-xl bg-(--sheet-bg) shadow-(--shadow-float) border border-(--border-strong) p-0.5">
              <MessageBubble
                :msg="contextMenu.msg"
                :is-own="contextMenu.msg.userId === auth.user?.id"
                :on-sticker-click="(id) => { closeContextMenu(); onStickerClick(id); }"
                :on-reply="() => {}"
                :on-react="() => {}"
                :scroll-to-message="() => {}"
                :add-reaction="() => {}"
                :current-user-id="auth.user?.id ?? ''"
              />
            </div>
          </div>
          <div class="surface-sheet rounded-xl shadow-(--shadow-float) border border-(--border-strong) overflow-hidden w-56" @click.stop>
            <button @click="onReplyFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-(--text-ink) hover:bg-(--sheet-hover) transition-colors">
              <CornerUpLeft class="w-4 h-4 shrink-0" />
              Ответить
            </button>
            <button @click="onCopyFromMenu" v-if="contextMenu.msg.content" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-(--text-ink) hover:bg-(--sheet-hover) transition-colors border-t border-(--border-hairline)">
              <Copy class="w-4 h-4 shrink-0" />
              Копировать
            </button>
            <button @click="onCopyMessageLink" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-(--text-ink) hover:bg-(--sheet-hover) transition-colors border-t border-(--border-hairline)">
              <svg viewBox="0 0 24 24" class="w-4 h-4 shrink-0" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M10 13a5 5 0 0 0 7.54.54l3-3a5 5 0 0 0-7.07-7.07l-1.72 1.71"/><path d="M14 11a5 5 0 0 0-7.54-.54l-3 3a5 5 0 0 0 7.07 7.07l1.71-1.71"/></svg>
              Копировать ссылку
            </button>
            <button v-if="contextMenu.msg.userId === auth.user?.id && contextMenu.msg.type === 'Text'" @click="onEditFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-(--text-ink) hover:bg-(--sheet-hover) transition-colors border-t border-(--border-hairline)">
              <Pencil class="w-4 h-4 shrink-0" />
              Изменить
            </button>
            <button v-if="canPinContextMsg" @click="onPinFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-(--text-ink) hover:bg-(--sheet-hover) transition-colors border-t border-(--border-hairline)">
              <Pin class="w-4 h-4 shrink-0" />
              {{ contextMenu.msg.isPinned ? 'Открепить' : 'Закрепить' }}
            </button>
            <button @click="onForwardFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-(--text-ink) hover:bg-(--sheet-hover) transition-colors border-t border-(--border-hairline)">
              <Forward class="w-4 h-4 shrink-0" />
              Переслать
            </button>
            <button @click="onSelectFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-(--text-ink) hover:bg-(--sheet-hover) transition-colors border-t border-(--border-hairline)">
              <svg viewBox="0 0 24 24" class="w-4 h-4 shrink-0" fill="none" stroke="currentColor" stroke-width="2"><path d="M9 11l3 3L22 4"/><path d="M21 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11" stroke-linecap="round" stroke-linejoin="round"/></svg>
              Выбрать
            </button>
            <button v-if="contextMenu.msg.userId === auth.user?.id || (chat.activeChat?.type === 2 && (chat.activeChat?.myRole ?? 0) >= 1)" @click="onDeleteFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-(--danger) hover:bg-(--danger-subtle) transition-colors border-t border-(--border-hairline)">
              <Trash2 class="w-4 h-4 shrink-0" />
              Удалить
            </button>
          </div>
        </div>

        <!-- Десктопный режим -->
        <div :style="{ position: 'fixed', left: contextMenu.x + 'px', top: contextMenu.y + 'px' }"
             class="hidden md:flex flex-col gap-1.5" @click.stop>
          <div class="surface-sheet rounded-full px-2 py-1 flex items-center gap-0.5 shadow-(--shadow-float) border border-(--border-strong)">
            <button v-for="emoji in quickReactions" :key="emoji"
                    @click="chat.addReaction(contextMenu.msg.id, emoji); closeContextMenu()"
                    class="w-8 h-8 flex items-center justify-center rounded-full text-lg hover:bg-(--sheet-hover) transition-colors">
              {{ emoji }}
            </button>
          </div>
          <div class="surface-sheet rounded-xl shadow-(--shadow-float) border border-(--border-strong) overflow-hidden w-48">
            <button @click="onReplyFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-(--text-ink) hover:bg-(--sheet-hover) transition-colors">
              <CornerUpLeft class="w-4 h-4 shrink-0" />
              Ответить
            </button>
            <button @click="onCopyFromMenu" v-if="contextMenu.msg.content" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-(--text-ink) hover:bg-(--sheet-hover) transition-colors border-t border-(--border-hairline)">
              <Copy class="w-4 h-4 shrink-0" />
              Копировать
            </button>
            <button @click="onCopyMessageLink" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-(--text-ink) hover:bg-(--sheet-hover) transition-colors border-t border-(--border-hairline)">
              <svg viewBox="0 0 24 24" class="w-4 h-4 shrink-0" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M10 13a5 5 0 0 0 7.54.54l3-3a5 5 0 0 0-7.07-7.07l-1.72 1.71"/><path d="M14 11a5 5 0 0 0-7.54-.54l-3 3a5 5 0 0 0 7.07 7.07l1.71-1.71"/></svg>
              Копировать ссылку
            </button>
            <button v-if="contextMenu.msg.userId === auth.user?.id && contextMenu.msg.type === 'Text'" @click="onEditFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-(--text-ink) hover:bg-(--sheet-hover) transition-colors border-t border-(--border-hairline)">
              <Pencil class="w-4 h-4 shrink-0" />
              Изменить
            </button>
            <button v-if="canPinContextMsg" @click="onPinFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-(--text-ink) hover:bg-(--sheet-hover) transition-colors border-t border-(--border-hairline)">
              <Pin class="w-4 h-4 shrink-0" />
              {{ contextMenu.msg.isPinned ? 'Открепить' : 'Закрепить' }}
            </button>
            <button @click="onForwardFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-(--text-ink) hover:bg-(--sheet-hover) transition-colors border-t border-(--border-hairline)">
              <Forward class="w-4 h-4 shrink-0" />
              Переслать
            </button>
            <button @click="onSelectFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-(--text-ink) hover:bg-(--sheet-hover) transition-colors border-t border-(--border-hairline)">
              <svg viewBox="0 0 24 24" class="w-4 h-4 shrink-0" fill="none" stroke="currentColor" stroke-width="2"><path d="M9 11l3 3L22 4"/><path d="M21 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11" stroke-linecap="round" stroke-linejoin="round"/></svg>
              Выбрать
            </button>
            <button v-if="contextMenu.msg.userId === auth.user?.id || (chat.activeChat?.type === 2 && (chat.activeChat?.myRole ?? 0) >= 1)" @click="onDeleteFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-(--danger) hover:bg-(--danger-subtle) transition-colors border-t border-(--border-hairline)">
              <Trash2 class="w-4 h-4 shrink-0" />
              Удалить
            </button>
          </div>
        </div>
      </div>
    </Transition>

    <!-- ПИКЕР РЕАКЦИЙ -->
    <Transition name="fade">
      <div v-if="reactionPicker" class="fixed inset-0 z-50" @click="closeContextMenu">
        <div :style="{ position: 'fixed', left: reactionPicker.x + 'px', top: reactionPicker.y + 'px' }"
             class="surface-sheet rounded-xl shadow-(--shadow-float) border border-(--border-strong) p-2 flex gap-1" @click.stop>
          <button v-for="emoji in quickReactions" :key="emoji" @click="sendReaction(emoji)"
                  class="w-10 h-10 flex items-center justify-center rounded-lg text-xl hover:bg-(--sheet-hover) transition-colors">
            {{ emoji }}
          </button>
        </div>
      </div>
    </Transition>

    <!-- МОДАЛКА МЕДИА И ФАЙЛОВ -->
    <AttachmentsModal
      :modal="attachmentsModal"
      @close="attachmentsModal = null"
      @switch-tab="(tab) => { if (attachmentsModal) attachmentsModal.tab = tab; }"
      @jump-to-message="scrollToMessage"
    />

    <!-- МОДАЛКА ВЫБОРА МИНИАТЮРЫ АВАТАРА (DRAG + ZOOM) -->
    <AvatarCropModal
      :image-url="avatarCropUrl"
      @close="closeAvatarCrop"
      @uploaded="handleAvatarUploaded"
    />

    <!-- МОДАЛКА ПРОФИЛЯ СОБЕСЕДНИКА -->
    <PeerProfileModal
      :peer="peerProfileModal"
      :is-muted="isChatMuted"
      @close="peerProfileModal = null"
      @open-avatar-viewer="openAvatarViewer"
      @open-dm="openPeerDmFromModal"
      @toggle-mute="toggleChatMute"
    />

    <!-- ПОЛНОЭКРАННЫЙ ПРОСМОТР АВАТАРОВ -->
    <AvatarViewerModal
      :images="viewerAvatars"
      v-model:index="avatarViewerIndex"
      @close="avatarViewerIndex = null"
    />

    <!-- МОДАЛКА ПЕРЕСЫЛКИ СООБЩЕНИЙ -->
    <ForwardModal
      :messages="forwardModalMessages"
      :chats="orderedChats"
      @close="forwardModalMessages = null"
      @select="confirmForwardToChat"
    />

    <!-- МОДАЛКА ПОДТВЕРЖДЕНИЯ УДАЛЕНИЯ -->
    <DeleteConfirmModal
      :message-ids="deleteConfirmModal"
      @close="deleteConfirmModal = null"
      @delete-all="confirmDeleteForAll"
      @delete-me="confirmDeleteForMe"
    />

    <!-- МОДАЛКА СОЗДАНИЯ ГРУППЫ -->
    <CreateGroupModal
      :open="isCreateGroupOpen"
      @close="isCreateGroupOpen = false"
      @created="isCreateGroupOpen = false; mobileView = 'chat'"
    />

    <!-- МОДАЛКА ОБНОВЛЕНИЯ PWA -->
    <AppUpdateModal
      :modal="appUpdateModal"
      :is-updating="isUpdatingApp"
      @apply="applyAppUpdate"
    />

    <!-- МОДАЛКА УПРАВЛЕНИЯ ГРУППОЙ -->
    <GroupInfoModal
      :group="groupInfoModal"
      :online-users="chat.onlineUsers"
      @close="groupInfoModal = null"
      @updated="refreshGroupDetails()"
      @left-group="groupInfoModal = null; mobileView = 'list'"
    />

  </div>
</template>

<style scoped>
.fade-enter-active, .fade-leave-active { transition: opacity 0.2s ease; }
.fade-enter-from, .fade-leave-to { opacity: 0; }
.picker-enter-active, .picker-leave-active { transition: all 0.15s ease; }
.picker-enter-from, .picker-leave-to { opacity: 0; transform: translateY(-6px) scale(0.98); }
.highlight-message { animation: highlight 1.5s ease; }
@keyframes highlight {
  0%   { background-color: transparent; }
  20%  { background-color: rgba(61, 122, 94, 0.25); }
  100% { background-color: transparent; }
}
</style>