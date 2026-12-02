<script setup lang="ts">
import { ref, computed, onMounted, onUnmounted, nextTick, watch } from 'vue';
import { useAuthStore } from '../store/auth';
import { useChatStore } from '../store/chat';
import api from '../api';
import { useRouter } from 'vue-router';
import { useTheme } from '../composables/useTheme';
import { useBlobCache } from '../composables/useBlobCache';
import { useVoiceRecorder } from '../composables/useVoiceRecorder';
import { useToast } from '../composables/useToast';
import ChatLogo from '../components/ChatLogo.vue';
import MessageBubble from '../components/MessageBubble.vue';
import AppUpdateModal from '../components/AppUpdateModal.vue';
import ForwardModal from '../components/ForwardModal.vue';
import DeleteConfirmModal from '../components/DeleteConfirmModal.vue';
import GroupInfoModal, { type GroupDetails } from '../components/GroupInfoModal.vue';
import EmojiPicker from '../components/EmojiPicker.vue';
import StickerPicker from '../components/StickerPicker.vue';
import {
  MessageSquare,
  Globe,
  Mic,
  ImageIcon,
  Video,
  Sticker,
  Smile,
  ChevronLeft,
  ChevronRight,
  Camera,
  Paperclip,
  Send,
  Columns2,
  Rows2,
  PanelTop,
  PanelLeft,
  X,
  LayoutGrid,
  Sun,
  Moon,
  LogOut,
  UserPlus,
  Shield,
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
const { showToast } = useToast();

const { isDark, initTheme, toggleTheme } = useTheme();
const { resolveUrl, getResolvedUrl } = useBlobCache();

const isProfileOpen = ref(false);
const isSaving = ref(false);
const messageInput = ref('');
const userPrefix = ref(auth.user?.emojiPrefix || '');
const newUsername = ref(auth.user?.username || '');
const usernameError = ref('');
const searchQuery = ref('');
const isSearchOpen = ref(false);
const messagesEnd = ref<HTMLElement | null>(null);
const messagesContainer = ref<HTMLElement | null>(null);
const showScrollButton = ref(false);
const isEmojiPickerOpen = ref(false);
const emojiSearch = ref('');
const isChatEmojiPickerOpen = ref(false);
const isStickerPickerOpen = ref(false);
const mobileView = ref<'list' | 'chat'>('list');
const chatsLoading = ref(false);
const messagesLoading = ref(false);
const uploadingAttachment = ref(false);

// ===== НАСТРОЙКИ РАСКЛАДКИ И SPLIT VIEW =====
const savedPos = localStorage.getItem('chatListPosition');
const chatListPosition = ref<'top' | 'left'>(savedPos === 'left' ? 'left' : 'top');
const isAllChatsOpen = ref(false);
const splitChatId = ref<string | null>(null);
const splitDirection = ref<'horizontal' | 'vertical'>((localStorage.getItem('splitDirection') as 'horizontal' | 'vertical') || 'horizontal');
const splitMessageInput = ref('');
const isSplitEmojiPickerOpen = ref(false);
const isSplitStickerPickerOpen = ref(false);
const uploadingSplitAttachment = ref(false);

// ===== ЗАКРЕПЛЕНИЕ ЧАТОВ (PIN) =====
const isChatPinned = (chatId?: string | null) => !!chatId && !!chat.chats.find(c => c.id === chatId)?.isPinned;
const toggleChatPin = async (chatId?: string | null) => {
  if (!chatId) return;
  await chat.togglePinChat(chatId);
};
const orderedChats = computed(() => {
  const all = [...chat.contactChats, ...chat.otherChats];
  return [
    ...all.filter(c => c.isPinned),
    ...all.filter(c => !c.isPinned)
  ];
});

// ===== УВЕДОМЛЕНИЯ (MUTE ПО ЧАТАМ) =====
const mutedChats = ref<Set<string>>(new Set(JSON.parse(localStorage.getItem('mutedChats') || '[]')));
const isChatMuted = (chatId?: string | null) => !!chatId && mutedChats.value.has(chatId);
const toggleChatMute = (chatId?: string | null) => {
  if (!chatId) return;
  if (mutedChats.value.has(chatId)) mutedChats.value.delete(chatId);
  else mutedChats.value.add(chatId);
  mutedChats.value = new Set(mutedChats.value);
  localStorage.setItem('mutedChats', JSON.stringify([...mutedChats.value]));
};

// ===== МОДАЛКА МЕДИА И ФАЙЛОВ =====
const attachmentsModal = ref<{ chatId: string; chatName: string; tab: 'media' | 'files' } | null>(null);
const openAttachmentsModal = (chatId: string, chatName: string, tab: 'media' | 'files') => {
  attachmentsModal.value = { chatId, chatName, tab };
};
const modalAttachmentMessages = computed(() => {
  if (!attachmentsModal.value) return [];
  const msgs = chat.messages[attachmentsModal.value.chatId] || [];
  if (attachmentsModal.value.tab === 'media') {
    return msgs.filter(m => m.type === 'Image' || m.type === 'Video');
  }
  return msgs.filter(m => m.attachmentUrl && m.type !== 'Image' && m.type !== 'Video' && m.type !== 'Voice');
});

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
  splitMessageInput.value = '';
  isSplitEmojiPickerOpen.value = false;
  isSplitStickerPickerOpen.value = false;
};

const sendSplitMessage = async () => {
  if (uploadingSplitAttachment.value) return;
  if ((!splitMessageInput.value.trim() && splitPendingFiles.value.length === 0) || !splitChatId.value) return;
  const filesToSend = [...splitPendingFiles.value];
  if (filesToSend.length > 0) {
    uploadingSplitAttachment.value = true;
    try {
      await Promise.all(filesToSend.map(item => chat.uploadAttachment(item.file, splitChatId.value!)));
      filesToSend.forEach(item => URL.revokeObjectURL(item.previewUrl));
      splitPendingFiles.value = [];
    } catch {
      showToast('Ошибка при загрузке файла', 'error');
    } finally {
      uploadingSplitAttachment.value = false;
    }
  }
  if (splitMessageInput.value.trim()) {
    await chat.sendMessage(splitMessageInput.value, splitChatId.value);
    splitMessageInput.value = '';
  }
};

const handleSplitKeydown = (e: KeyboardEvent) => {
  if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); sendSplitMessage(); }
};

const handleSendSplitSticker = async (stickerId: string) => {
  if (!splitChatId.value) return;
  await chat.sendSticker(stickerId, splitChatId.value);
  isSplitStickerPickerOpen.value = false;
};

const handleToggleSplitStickerPicker = async () => {
  isSplitStickerPickerOpen.value = !isSplitStickerPickerOpen.value;
  isSplitEmojiPickerOpen.value = false;
  if (isSplitStickerPickerOpen.value && !chat.stickerPacksLoaded) await chat.loadMyPacks();
};

const triggerSplitAttachmentInput = () => document.getElementById('splitAttachmentInput')?.click();
const onSplitAttachmentSelected = (event: Event) => {
  const target = event.target as HTMLInputElement;
  addFilesToQueue(target.files, splitPendingFiles);
  target.value = '';
};

const {
  isRecording: isSplitRecording,
  recordingDuration: splitRecordingDuration,
  toggleRecording: toggleSplitRecording,
  cancelRecording: cancelSplitRecording
} = useVoiceRecorder(async (file) => {
  if (!splitChatId.value) return;
  uploadingSplitAttachment.value = true;
  try {
    await chat.uploadAttachment(file, splitChatId.value);
  } finally { uploadingSplitAttachment.value = false; }
});

const splitChatObj = computed(() => chat.chats.find(c => c.id === splitChatId.value) || null);
const splitMessages = computed(() => splitChatId.value ? (chat.messages[splitChatId.value] || []) : []);

// ===== СОЗДАНИЕ ГРУППЫ =====
const isCreateGroupOpen = ref(false);
const groupName = ref('');
const groupAvatarFile = ref<File | undefined>(undefined);
const groupAvatarPreview = ref('');
const groupMemberRoles = ref<Record<string, number>>({});
const creatingGroup = ref(false);

const openCreateGroup = async () => {
  isAllChatsOpen.value = false;
  isCreateGroupOpen.value = true;
  groupName.value = '';
  groupAvatarFile.value = undefined;
  groupAvatarPreview.value = '';
  groupMemberRoles.value = {};
  if (chat.allUsers.length === 0) await chat.loadAllUsers();
};

const onGroupAvatarSelected = (e: Event) => {
  const target = e.target as HTMLInputElement;
  if (target.files && target.files[0]) {
    groupAvatarFile.value = target.files[0];
    groupAvatarPreview.value = URL.createObjectURL(target.files[0]);
    target.value = '';
  }
};

const toggleGroupMember = (userId: string) => {
  if (userId in groupMemberRoles.value) {
    delete groupMemberRoles.value[userId];
  } else {
    groupMemberRoles.value[userId] = 0; // Пользователь
  }
  groupMemberRoles.value = { ...groupMemberRoles.value };
};

const submitCreateGroup = async () => {
  if (!groupName.value.trim() || creatingGroup.value) return;
  creatingGroup.value = true;
  try {
    const members = Object.entries(groupMemberRoles.value).map(([userId, role]) => ({ userId, role }));
    await chat.createGroupChat(groupName.value.trim(), members, groupAvatarFile.value);
    isCreateGroupOpen.value = false;
    mobileView.value = 'chat';
  } finally {
    creatingGroup.value = false;
  }
};

// ===== ПОИСК ПО СООБЩЕНИЯМ ВНУТРИ ЧАТА =====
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

// ===== КОНТЕКСТНОЕ МЕНЮ =====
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

// ===== ВЫДЕЛЕНИЕ И УДАЛЕНИЕ =====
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
    try { await navigator.clipboard.writeText(text); } catch { /* ignore */ }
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
const latestPinnedSplit = computed(() => {
  const pinned = splitMessages.value.filter(m => m.isPinned);
  if (pinned.length > 0) return pinned[pinned.length - 1];
  return splitChatObj.value?.pinnedMessage || null;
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

// ===== ГОЛОСОВЫЕ =====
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

// ===== ФАЙЛЫ (ДО 10 ШТ. С ПРЕВЬЮ) =====
interface PendingFile {
  file: File;
  previewUrl: string;
  isImage: boolean;
  isVideo: boolean;
}
const pendingFiles = ref<PendingFile[]>([]);
const splitPendingFiles = ref<PendingFile[]>([]);

const addFilesToQueue = (files: FileList | null, queue: typeof pendingFiles) => {
  if (!files) return;
  const remaining = 10 - queue.value.length;
  if (remaining <= 0) {
    showToast('Можно прикрепить максимум 10 файлов', 'error');
    return;
  }
  const toAdd = Array.from(files).slice(0, remaining);
  for (const file of toAdd) {
    queue.value.push({
      file,
      previewUrl: URL.createObjectURL(file),
      isImage: file.type.startsWith('image/'),
      isVideo: file.type.startsWith('video/')
    });
  }
};

const removePendingFile = (index: number, queue: PendingFile[]) => {
  const item = queue[index];
  if (item) URL.revokeObjectURL(item.previewUrl);
  queue.splice(index, 1);
};

const triggerAttachmentInput = () => document.getElementById('attachmentInput')?.click();
const onAttachmentSelected = (event: Event) => {
  const target = event.target as HTMLInputElement;
  addFilesToQueue(target.files, pendingFiles);
  target.value = '';
};

// ===== КОНТАКТЫ =====
const isAddContactsOpen = ref(false);
const contactSearch = ref('');
const selectedUserIds = ref<Set<string>>(new Set());
const addingContacts = ref(false);

const filteredAllUsers = computed(() => {
  const q = contactSearch.value.trim().toLowerCase();
  if (!q) return [];
  const contactNames = new Set(chat.contactChats.map(c => c.name?.toLowerCase()));
  return chat.allUsers.filter(u =>
    u.id !== auth.user?.id &&
    !contactNames.has(u.username?.toLowerCase()) &&
    u.username.toLowerCase().includes(q)
  );
});

const parseLastMessage = (text?: string) => {
  if (!text) return { icon: null as null | 'image' | 'video' | 'voice' | 'sticker' | 'file', label: 'Нет сообщений' };
  const clean = text.trim();
  if (clean === 'Изображение' || clean === 'Фото') return { icon: 'image' as const, label: clean };
  if (clean === 'Видео') return { icon: 'video' as const, label: clean };
  if (clean === 'Голосовое') return { icon: 'voice' as const, label: clean };
  if (clean === 'Стикер' || /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(clean)) {
    return { icon: 'sticker' as const, label: 'Стикер' };
  }
  if (/\.(pdf|docx?|xlsx?|pptx?|txt|csv|md|json|zip|rar|7z|xml)$/i.test(clean)) {
    return { icon: 'file' as const, label: clean };
  }
  return { icon: null, label: text };
};
const toggleSelectUser = (userId: string) => {
  if (selectedUserIds.value.has(userId)) selectedUserIds.value.delete(userId);
  else selectedUserIds.value.add(userId);
  selectedUserIds.value = new Set(selectedUserIds.value);
};
const confirmAddContacts = async () => {
  if (selectedUserIds.value.size === 0) return;
  addingContacts.value = true;
  try {
    for (const userId of selectedUserIds.value) await chat.addContact(userId);
    isAddContactsOpen.value = false;
  } finally { addingContacts.value = false; }
};

type DisplayItem =
  | { kind: 'single'; id: string; msg: any }
  | { kind: 'album'; id: string; primary: any; items: any[] }
  | { kind: 'forwarded'; id: string; primary: any; author: string; items: { msg: any; author: string; body: string; nested: boolean }[] };

const parseForwarded = (content?: string) => {
  if (!content) return null;
  const nested = content.match(/^Переслано \(от ([^)\n]+)\):\n([\s\S]*)$/);
  if (nested) return { author: nested[1]!.trim(), body: nested[2]!.trim(), nested: true };
  const match = content.match(/^(?:↪\s*)?Переслано от ([^:\n]+):\n([\s\S]*)$/);
  if (!match) return null;
  return { author: match[1]!.trim(), body: match[2]!.trim(), nested: false };
};

const groupMessagesForDisplay = (msgs: any[]): DisplayItem[] => {
  const result: DisplayItem[] = [];
  for (const msg of msgs) {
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
      const prevMsg = prev.kind === 'single' ? prev.msg : prev.items[prev.items.length - 1];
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
};

const groupedMainMessages = computed(() =>
  groupMessagesForDisplay(currentMessages.value.filter(m => !hiddenMessageIds.value.has(m.id)))
);
const groupedSplitMessages = computed(() => groupMessagesForDisplay(splitMessages.value));
const emojiCategories = [
  { label: 'Смайлы', emojis: ['😀','😁','😂','🤣','😃','😄','😅','😆','😉','😊','😋','😎','😍','🥰','😘','🙂','🤗','🤩','🤔','😐','😶','🙄','😏','😢','😭','😤','😠','😡','🤬','😷','🤒','🥱'] },
  { label: 'Жесты', emojis: ['👋','✋','👌','✌️','🤞','👍','👎','✊','👏','🙌','🙏','💪','🦾'] },
  { label: 'Сердца', emojis: ['❤️','🧡','💛','💚','💙','💜','🖤','🤍','💔','💕','💞','💓','💗','💖','💘','💝'] },
  { label: 'Символы', emojis: ['✨','⭐','🌟','💫','⚡','🔥','🌈','☄️','🌊','💥','🎉','🎊','🎁','🏆','🎯','🎲','🎨'] },
];
const filteredProfileEmojis = computed(() => {
  if (!emojiSearch.value.trim()) return emojiCategories;
  const all = emojiCategories.flatMap(c => c.emojis);
  return [{ label: 'Результаты', emojis: all }];
});

// ===== СООБЩЕНИЯ =====
const currentMessages = computed(() =>
  chat.activeChat ? (chat.messages[chat.activeChat.id] || []) : []
);
const isOnline = (userId: string) => chat.onlineUsers.includes(userId);
const activeChatPeerId = computed(() => {
  if (!chat.activeChat || chat.activeChat.type === 0) return null;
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

watch(() => splitMessages.value.length, () => {
  for (const msg of splitMessages.value) {
    if (msg.attachmentUrl) resolveUrl(msg.attachmentUrl);
  }
}, { immediate: true });

onMounted(async () => {
  initTheme();
  chatsLoading.value = true;
  await chat.connect();
  await chat.loadChats();
  chatsLoading.value = false;
  if (notificationPermission.value === 'granted') {
    subscribeToWebPush();
  }
  checkAppUpdates();
  // Не открываем чат автоматически — пусть пользователь выбирает сам

  // Закрытие чата по Escape
  window.addEventListener('keydown', (e) => {
    if (e.key === 'Escape' && !isProfileOpen.value && !isAddContactsOpen.value && !stickerPackModal.value) {
      chat.activeChat = null;
      mobileView.value = 'list';
    }
  });
});
onUnmounted(() => chat.disconnect());

const openChat = async (c: any) => {
  messagesLoading.value = true;
  await chat.openChat(c);
  messagesLoading.value = false;
  mobileView.value = 'chat';
  nextTick(() => {
    const firstUnread = currentMessages.value.find(m => !m.isRead && m.userId !== auth.user?.id);
    if (firstUnread) {
      document.getElementById(`msg-${firstUnread.id}`)?.scrollIntoView({ block: 'center' });
    } else {
      messagesEnd.value?.scrollIntoView();
    }
  });
};
const compressChatImage = (file: File): Promise<File> => {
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
  if (filesToSend.length > 0) {
    uploadingAttachment.value = true;
    try {
      const prepared = await Promise.all(filesToSend.map(item => compressChatImage(item.file)));
      await Promise.all(prepared.map(file => chat.uploadAttachment(file)));
      filesToSend.forEach(item => URL.revokeObjectURL(item.previewUrl));
      pendingFiles.value = [];
    } catch {
      showToast('Ошибка при загрузке файла', 'error');
    } finally {
      uploadingAttachment.value = false;
    }
  }
  if (messageInput.value.trim()) {
    const text = messageInput.value;
    messageInput.value = '';
    if (chat.activeChat) chat.sendActivity(chat.activeChat.id, 'idle');
    await chat.sendMessage(text);
  }
  scrollToBottom();
};
const handleKeydown = (e: KeyboardEvent) => {
  if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); sendMessage(); }
};
const handleLogout = () => { chat.disconnect(); auth.logout(); router.push('/'); };
const onSearch = async () => {
  if (searchQuery.value.trim()) { await chat.searchUsers(searchQuery.value); isSearchOpen.value = true; }
  else isSearchOpen.value = false;
};
const startDm = async (userId: string) => {
  searchQuery.value = ''; isSearchOpen.value = false;
  await chat.openDm(userId); mobileView.value = 'chat';
};
const openProfile = () => {
  loadUserAvatars();
  newUsername.value = auth.user?.username || '';
  usernameError.value = '';
  userPrefix.value = auth.user?.emojiPrefix || '';
  isEmojiPickerOpen.value = false;
  isProfileOpen.value = true;
};
const saveProfile = async () => {
  usernameError.value = '';
  if (newUsername.value.trim().length < 3) { usernameError.value = 'Ник должен быть не короче 3 символов'; return; }
  isSaving.value = true;
  try {
    if (newUsername.value.trim() !== auth.user?.username) await auth.changeUsername(newUsername.value.trim());
    await auth.updateProfile({ emojiPrefix: userPrefix.value, displayName: newUsername.value.trim() });
    isProfileOpen.value = false;
  } catch (e: any) {
    usernameError.value = e.response?.data || 'Не удалось сохранить настройки';
  } finally { isSaving.value = false; }
};
const triggerFileInput = () => document.getElementById('avatarInput')?.click();
const avatarCropModal = ref<{ url: string; zoom: number; offsetX: number; offsetY: number } | null>(null);
let cropDragging = false;
let cropStartX = 0;
let cropStartY = 0;
let cropBaseX = 0;
let cropBaseY = 0;

const onCropPointerDown = (e: PointerEvent) => {
  if (!avatarCropModal.value) return;
  cropDragging = true;
  cropStartX = e.clientX;
  cropStartY = e.clientY;
  cropBaseX = avatarCropModal.value.offsetX;
  cropBaseY = avatarCropModal.value.offsetY;
  (e.currentTarget as HTMLElement)?.setPointerCapture?.(e.pointerId);
};
const onCropPointerMove = (e: PointerEvent) => {
  if (!cropDragging || !avatarCropModal.value) return;
  const dx = ((e.clientX - cropStartX) / 224) * 100;
  const dy = ((e.clientY - cropStartY) / 224) * 100;
  avatarCropModal.value.offsetX = Math.max(-45, Math.min(45, cropBaseX + dx));
  avatarCropModal.value.offsetY = Math.max(-45, Math.min(45, cropBaseY + dy));
};
const onCropPointerUp = () => { cropDragging = false; };
const onCropWheel = (e: WheelEvent) => {
  if (!avatarCropModal.value) return;
  const delta = e.deltaY < 0 ? 0.1 : -0.1;
  avatarCropModal.value.zoom = Math.max(1, Math.min(3, +(avatarCropModal.value.zoom + delta).toFixed(2)));
};
const viewerAvatars = ref<string[]>([]);
const avatarViewerIndex = ref<number | null>(null);
const userAvatars = ref<string[]>([]);
const peerProfileModal = ref<{ userId: string; username: string; avatarUrl?: string; emojiPrefix?: string; avatars: string[] } | null>(null);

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

const isPeerInContacts = computed(() => {
  if (!peerProfileModal.value) return false;
  return chat.contactChats.some(c => c.name?.toLowerCase() === peerProfileModal.value?.username?.toLowerCase());
});

const peerDmChat = computed(() => {
  if (!peerProfileModal.value) return null;
  return chat.chats.find(c => c.type === 1 && c.name?.toLowerCase() === peerProfileModal.value?.username?.toLowerCase()) || null;
});

const togglePeerContact = async () => {
  if (!peerProfileModal.value) return;
  const uid = peerProfileModal.value.userId;
  if (isPeerInContacts.value) {
    await api.delete(`/user/contacts/${uid}`);
    await chat.loadChats();
  } else {
    await chat.addContact(uid);
  }
};

const openPeerDmFromModal = async () => {
  if (!peerProfileModal.value) return;
  const uid = peerProfileModal.value.userId;
  peerProfileModal.value = null;
  await chat.openDm(uid);
  mobileView.value = 'chat';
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
  let peerId = msgs.find(m => m.userId !== auth.user?.id)?.userId;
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

const onFileSelected = (event: Event) => {
  const target = event.target as HTMLInputElement;
  if (target.files && target.files[0]) {
    const url = URL.createObjectURL(target.files[0]);
    avatarCropModal.value = { url, zoom: 1, offsetX: 0, offsetY: 0 };
    target.value = '';
  }
};

const confirmAvatarCrop = async () => {
  if (!avatarCropModal.value) return;
  const { url, zoom, offsetX, offsetY } = avatarCropModal.value;
  try {
    const file = await new Promise<File>((resolve, reject) => {
      const img = new Image();
      img.onload = () => {
        const size = 512;
        const canvas = document.createElement('canvas');
        canvas.width = size;
        canvas.height = size;
        const ctx = canvas.getContext('2d');
        if (!ctx) { reject(new Error('No canvas context')); return; }
        const minSide = Math.min(img.width, img.height);
        const cropSize = minSide / zoom;
        const sx = Math.max(0, Math.min(img.width - cropSize, (img.width - cropSize) / 2 - (offsetX * img.width) / 200));
        const sy = Math.max(0, Math.min(img.height - cropSize, (img.height - cropSize) / 2 - (offsetY * img.height) / 200));
        ctx.drawImage(img, sx, sy, cropSize, cropSize, 0, 0, size, size);
        canvas.toBlob((blob) => {
          if (!blob) { reject(new Error('Blob error')); return; }
          resolve(new File([blob], 'avatar.jpg', { type: 'image/jpeg' }));
        }, 'image/jpeg', 0.88);
      };
      img.onerror = () => reject(new Error('Image load error'));
      img.src = url;
    });
    await auth.uploadAvatar(file);
    await loadUserAvatars();
    URL.revokeObjectURL(url);
    avatarCropModal.value = null;
  } catch (e: any) {
    showToast(e?.response?.data || 'Ошибка при загрузке фото', 'error');
  }
};
const formatTime = (dateStr: string) =>
  new Date(dateStr).toLocaleTimeString('ru-RU', { hour: '2-digit', minute: '2-digit' });
const formatDuration = (sec: number) => {
  const m = Math.floor(sec / 60).toString().padStart(2, '0');
  const s = (sec % 60).toString().padStart(2, '0');
  return `${m}:${s}`;
};
const formatDateDivider = (dateStr: string) => {
  const d = new Date(dateStr);
  const today = new Date();
  const yesterday = new Date();
  yesterday.setDate(today.getDate() - 1);
  if (d.toDateString() === today.toDateString()) return 'Сегодня';
  if (d.toDateString() === yesterday.toDateString()) return 'Вчера';
  return d.toLocaleDateString('ru-RU', { day: 'numeric', month: 'long' });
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

const currentAvatar = computed(() => auth.user?.avatarUrl || '');
</script>

<template>
  <div class="w-full h-dvh max-w-[1920px] mx-auto p-2 sm:p-3 flex gap-2.5 text-[var(--text-ink)] overflow-hidden font-sans select-none transition-colors duration-300 relative"
       :class="chatListPosition === 'left' ? 'flex-col md:flex-row' : 'flex-col'">

    <!-- ===== ВЕРХНЯЯ / ЛЕВАЯ ЛЕНТА ЧАТОВ ===== -->
    <header :class="[
      'surface-strip rounded-xl flex gap-2.5 z-20 shrink-0',
      chatListPosition === 'left'
        ? 'w-full md:w-64 md:h-full md:flex-col px-3 py-2 md:py-3 md:px-2.5 items-center md:items-stretch'
        : 'w-full px-3 py-2 flex-row items-center'
    ]">
      <!-- Логотип -->
      <div :class="[
        'flex items-center gap-2 shrink-0',
        chatListPosition === 'left'
          ? 'pr-2 border-r md:pr-0 md:border-r-0 md:pb-2 md:border-b border-[var(--border-hairline)] md:justify-between'
          : 'pr-2 border-r border-[var(--border-hairline)]'
      ]">
        <div class="flex items-center gap-2">
          <div class="w-8 h-8 text-[var(--chat-accent)] flex items-center justify-center">
            <ChatLogo class="w-7 h-7" />
          </div>
          <span class="hidden sm:inline font-bold text-sm tracking-tight">Pozitron</span>
        </div>
      </div>

      <!-- Кнопка "Все диалоги" -->
      <button @click="isAllChatsOpen = true"
        :class="[
          'flex items-center gap-2 px-3 py-1.5 rounded-lg bg-[var(--sheet-subtle)] hover:bg-[var(--sheet-hover)] text-xs font-medium transition-colors shrink-0',
          chatListPosition === 'left' ? 'md:w-full md:justify-center' : ''
        ]">
        <LayoutGrid class="w-3.5 h-3.5 text-[var(--text-secondary)]" />
        <span class="hidden sm:inline">Все диалоги</span>
      </button>

      <!-- Лента живых чатов -->
      <div :class="[
        'flex-1 hidden md:flex gap-2 py-0.5',
        chatListPosition === 'left'
          ? 'items-stretch overflow-x-hidden overflow-y-auto flex-col thin-scroll no-scrollbar'
          : 'items-center overflow-x-auto no-scrollbar'
      ]">
        <template v-if="chat.loadingChats && orderedChats.length === 0">
          <div v-for="i in 5" :key="i"
               :class="['flex items-center gap-2.5 px-2.5 py-1.5 rounded-lg animate-pulse shrink-0', chatListPosition === 'left' ? 'w-full' : 'w-40']">
            <div class="w-8 h-8 rounded-lg bg-[var(--sheet-subtle)] shrink-0"></div>
            <div class="flex-1 space-y-1.5 min-w-0">
              <div class="h-3 w-20 rounded bg-[var(--sheet-subtle)]"></div>
              <div class="h-2.5 w-14 rounded bg-[var(--sheet-subtle)]"></div>
            </div>
          </div>
        </template>
        <div v-else v-for="c in orderedChats" :key="c.id" @click="openChat(c)"
             :class="[
               'group relative flex items-center gap-2.5 px-2.5 py-1.5 rounded-lg cursor-pointer transition-colors shrink-0 border',
               chatListPosition === 'left' ? 'w-full' : 'max-w-[210px]',
               chat.activeChat?.id === c.id
                 ? 'bg-[var(--chat-accent)]/[0.12] border-[var(--chat-accent)]/30'
                 : 'border-transparent hover:bg-[var(--sheet-subtle)]'
             ]">
          <div class="relative shrink-0">
            <img v-if="c.avatarUrl && (c.isContact || c.type === 1)" :src="c.avatarUrl" class="w-8 h-8 rounded-lg object-cover">
            <div v-else class="w-8 h-8 rounded-lg bg-[var(--chat-accent)]/15 text-[var(--chat-accent)] flex items-center justify-center text-xs font-bold">
              <Globe v-if="c.type === 0 && !c.isContact" class="w-4 h-4" />
              <Users v-else-if="c.type === 2" class="w-4 h-4" />
              <span v-else>{{ c.name?.[0]?.toUpperCase() || '?' }}</span>
            </div>
            <span v-if="c.unreadCount > 0" class="absolute -top-1 -right-1 min-w-4 h-4 px-1 bg-[var(--chat-accent)] text-white text-[10px] font-bold rounded flex items-center justify-center">
              {{ c.unreadCount > 9 ? '9+' : c.unreadCount }}
            </span>
          </div>
          <div class="min-w-0 flex-1">
            <div class="flex items-center gap-1">
              <Pin v-if="isChatPinned(c.id)" class="w-3 h-3 text-[var(--chat-accent)] shrink-0" />
              <p class="text-xs font-semibold truncate leading-tight">{{ c.name || 'Чат' }}</p>
              <BellOff v-if="isChatMuted(c.id)" class="w-3 h-3 text-[var(--text-muted)] shrink-0" title="Уведомления отключены" />
            </div>
            <p class="text-[11px] text-[var(--text-muted)] truncate leading-tight flex items-center gap-1">
              <ImageIcon v-if="parseLastMessage(c.lastMessage).icon === 'image'" class="w-3 h-3 shrink-0" />
              <Video v-else-if="parseLastMessage(c.lastMessage).icon === 'video'" class="w-3 h-3 shrink-0" />
              <Mic v-else-if="parseLastMessage(c.lastMessage).icon === 'voice'" class="w-3 h-3 shrink-0" />
              <Sticker v-else-if="parseLastMessage(c.lastMessage).icon === 'sticker'" class="w-3 h-3 shrink-0" />
              <FileText v-else-if="parseLastMessage(c.lastMessage).icon === 'file'" class="w-3 h-3 shrink-0" />
              <span class="truncate">{{ parseLastMessage(c.lastMessage).label }}</span>
            </p>
          </div>
          <!-- Кнопки Pin и Split View при наведении -->
          <div class="hidden md:flex items-center gap-0.5 shrink-0 opacity-0 group-hover:opacity-100 transition-opacity">
            <button @click.stop="toggleChatPin(c.id)" :title="isChatPinned(c.id) ? 'Открепить чат' : 'Закрепить чат'"
              :class="['w-6 h-6 rounded-md bg-[var(--sheet-bg)] border border-[var(--border-hairline)] flex items-center justify-center transition-colors', isChatPinned(c.id) ? 'text-[var(--chat-accent)]' : 'text-[var(--text-muted)] hover:text-[var(--chat-accent)]']">
              <Pin class="w-3.5 h-3.5" />
            </button>
            <button v-if="chat.activeChat && chat.activeChat.id !== c.id" @click.stop="openSplitChat(c)" title="Открыть в Split View"
              class="w-6 h-6 rounded-md bg-[var(--sheet-bg)] border border-[var(--border-hairline)] hover:text-[var(--chat-accent)] flex items-center justify-center text-[var(--text-muted)] transition-colors">
              <Columns2 class="w-3.5 h-3.5" />
            </button>
          </div>
        </div>
      </div>

      <!-- Правые / нижние контролы -->
      <div :class="[
        'flex items-center gap-1.5 shrink-0',
        chatListPosition === 'left'
          ? 'pl-2 border-l md:pl-0 md:border-l-0 md:pt-2 md:border-t border-[var(--border-hairline)] md:justify-between'
          : 'pl-2 border-l border-[var(--border-hairline)]'
      ]">
        <button @click="toggleChatListPosition" :title="chatListPosition === 'top' ? 'Закрепить панель слева' : 'Закрепить панель сверху'"
          class="hidden md:flex w-8 h-8 rounded-lg hover:bg-[var(--sheet-hover)] items-center justify-center text-[var(--text-secondary)] transition-colors">
          <PanelLeft v-if="chatListPosition === 'top'" class="w-4 h-4" />
          <PanelTop v-else class="w-4 h-4" />
        </button>
        <button @click="toggleTheme" :title="isDark ? 'Светлая тема' : 'Тёмная тема'"
          class="w-8 h-8 rounded-lg hover:bg-[var(--sheet-hover)] flex items-center justify-center text-[var(--text-secondary)] transition-colors">
          <Sun v-if="isDark" class="w-4 h-4" />
          <Moon v-else class="w-4 h-4" />
        </button>
        <button v-if="auth.user?.role === 1" @click="router.push('/admin')" title="Админ панель"
          class="w-8 h-8 rounded-lg hover:bg-[var(--sheet-hover)] flex items-center justify-center text-[var(--text-secondary)] transition-colors">
          <Shield class="w-4 h-4" />
        </button>
        <button @click="openProfile" title="Профиль" class="relative cursor-pointer ml-0.5">
          <img v-if="auth.user?.avatarUrl" :src="auth.user.avatarUrl" class="w-8 h-8 rounded-lg object-cover border border-[var(--border-strong)]">
          <div v-else class="w-8 h-8 rounded-lg bg-[var(--chat-accent)] flex items-center justify-center text-xs font-bold text-white">{{ auth.user?.username?.[0]?.toUpperCase() }}</div>
          <span class="absolute -bottom-0.5 -right-0.5 w-2.5 h-2.5 rounded-full bg-[var(--status-online)] ring-2 ring-[var(--sheet-bg)]"></span>
        </button>
      </div>
    </header>

    <!-- МОДАЛКА "ВСЕ ДИАЛОГИ" -->
    <div v-if="isAllChatsOpen" @click="isAllChatsOpen = false" class="fixed inset-0 z-50 bg-black/65 flex items-center justify-center p-4">
      <div @click.stop class="surface-sheet rounded-xl w-full max-w-md max-h-[80vh] flex flex-col overflow-hidden">
        <div class="p-4 border-b border-[var(--border-hairline)] flex items-center justify-between">
          <h3 class="font-semibold text-sm">Все диалоги</h3>
          <div class="flex items-center gap-2">
            <button @click="openCreateGroup" title="Создать группу"
                    class="flex items-center gap-1.5 px-2.5 py-1.5 rounded-lg bg-[var(--chat-accent)]/15 text-[var(--chat-accent)] text-xs font-medium hover:bg-[var(--chat-accent)]/25 transition-colors">
              <Users class="w-3.5 h-3.5" />
              <span>Группа</span>
            </button>
            <button @click="handleLogout" title="Выйти" class="w-8 h-8 rounded-lg hover:bg-red-500/10 text-[var(--text-muted)] hover:text-red-500 flex items-center justify-center transition-colors">
              <LogOut class="w-4 h-4" />
            </button>
            <button @click="isAllChatsOpen = false" class="w-8 h-8 rounded-lg hover:bg-[var(--sheet-hover)] flex items-center justify-center text-[var(--text-muted)]">
              <X class="w-4 h-4" />
            </button>
          </div>
        </div>
        <div class="p-3 border-b border-[var(--border-hairline)] relative">
          <input v-model="searchQuery" @input="onSearch" type="text" placeholder="Найти пользователя..."
                 class="w-full surface-subtle border border-[var(--border-hairline)] rounded-lg px-3.5 py-2 text-sm outline-none focus:border-[var(--chat-accent)] select-text">
          <div v-if="isSearchOpen" class="mt-2 surface-subtle border border-[var(--border-hairline)] rounded-lg overflow-hidden max-h-40 overflow-y-auto">
            <div v-for="user in chat.users" :key="user.id" @click="startDm(user.id); isAllChatsOpen = false" class="flex items-center gap-3 px-3.5 py-2.5 hover:bg-[var(--sheet-hover)] cursor-pointer">
              <div :class="['w-2 h-2 rounded-full shrink-0', isOnline(user.id) ? 'bg-[var(--status-online)]' : 'bg-[var(--text-muted)]']"></div>
              <span class="text-sm">{{ user.emojiPrefix || '' }} {{ user.username }}</span>
            </div>
            <div v-if="chat.users.length === 0" class="px-3.5 py-2 text-xs text-[var(--text-muted)] text-center">Не найдено</div>
          </div>
        </div>
        <div class="flex-1 overflow-y-auto thin-scroll p-2 space-y-1">
          <div v-if="orderedChats.some(c => c.type === 1)" class="px-3 pt-1 pb-1 text-[10px] font-bold uppercase tracking-wider text-[var(--text-muted)]">Личные</div>
          <div v-for="c in orderedChats.filter(c => c.type === 1)" :key="c.id" @click="openChat(c); isAllChatsOpen = false"
               :class="['flex items-center gap-3 px-3 py-2.5 rounded-lg cursor-pointer transition-colors', chat.activeChat?.id === c.id ? 'bg-[var(--chat-accent)]/15 text-[var(--chat-accent)]' : 'hover:bg-[var(--sheet-subtle)]']">
            <div class="relative shrink-0">
              <img v-if="c.avatarUrl" :src="c.avatarUrl" class="w-9 h-9 rounded-lg object-cover">
              <div v-else class="w-9 h-9 rounded-lg bg-[var(--chat-accent)]/15 text-[var(--chat-accent)] flex items-center justify-center text-xs font-bold">
                <span>{{ c.name?.[0]?.toUpperCase() || '?' }}</span>
              </div>
              <span v-if="c.unreadCount > 0" class="absolute -top-1 -right-1 min-w-4 h-4 px-1 bg-[var(--chat-accent)] text-white text-[10px] font-bold rounded flex items-center justify-center">
                {{ c.unreadCount > 9 ? '9+' : c.unreadCount }}
              </span>
            </div>
            <div class="min-w-0 flex-1">
              <div class="flex items-center gap-1">
                <p class="text-sm font-medium truncate">{{ c.name || 'Чат' }}</p>
                <span v-if="c.isContact" class="text-[10px] px-1.5 py-0.5 rounded bg-[var(--chat-accent)]/15 text-[var(--chat-accent)] font-medium shrink-0">контакт</span>
              </div>
              <p class="text-xs text-[var(--text-muted)] truncate flex items-center gap-1">
                <ImageIcon v-if="parseLastMessage(c.lastMessage).icon === 'image'" class="w-3 h-3 shrink-0" />
                <Video v-else-if="parseLastMessage(c.lastMessage).icon === 'video'" class="w-3 h-3 shrink-0" />
                <Mic v-else-if="parseLastMessage(c.lastMessage).icon === 'voice'" class="w-3 h-3 shrink-0" />
                <Sticker v-else-if="parseLastMessage(c.lastMessage).icon === 'sticker'" class="w-3 h-3 shrink-0" />
                <FileText v-else-if="parseLastMessage(c.lastMessage).icon === 'file'" class="w-3 h-3 shrink-0" />
                <span class="truncate">{{ parseLastMessage(c.lastMessage).label }}</span>
              </p>
            </div>
            <button v-if="chat.activeChat && chat.activeChat.id !== c.id" @click.stop="openSplitChat(c); isAllChatsOpen = false" title="Split View"
              class="hidden md:flex w-7 h-7 rounded-lg hover:bg-[var(--sheet-hover)] items-center justify-center text-[var(--text-muted)] hover:text-[var(--chat-accent)]">
              <Columns2 class="w-4 h-4" />
            </button>
          </div>
          <div v-if="orderedChats.some(c => c.type === 0 || c.type === 2)" class="px-3 pt-2 pb-1 text-[10px] font-bold uppercase tracking-wider text-[var(--text-muted)]">Групповые</div>
          <div v-for="c in orderedChats.filter(c => c.type === 0 || c.type === 2)" :key="c.id" @click="openChat(c); isAllChatsOpen = false"
               :class="['flex items-center gap-3 px-3 py-2.5 rounded-lg cursor-pointer transition-colors', chat.activeChat?.id === c.id ? 'bg-[var(--chat-accent)]/15 text-[var(--chat-accent)]' : 'hover:bg-[var(--sheet-subtle)]']">
            <div class="relative shrink-0">
              <img v-if="c.avatarUrl" :src="c.avatarUrl" class="w-9 h-9 rounded-lg object-cover">
              <div v-else class="w-9 h-9 rounded-lg bg-[var(--sheet-subtle)] flex items-center justify-center text-xs font-bold">
                <Globe v-if="c.type === 0 && !c.isContact" class="w-4 h-4" />
                <Users v-else-if="c.type === 2" class="w-4 h-4 text-[var(--chat-accent)]" />
                <span v-else>{{ c.name?.[0]?.toUpperCase() || '?' }}</span>
              </div>
              <span v-if="c.unreadCount > 0" class="absolute -top-1 -right-1 min-w-4 h-4 px-1 bg-[var(--chat-accent)] text-white text-[10px] font-bold rounded flex items-center justify-center">
                {{ c.unreadCount > 9 ? '9+' : c.unreadCount }}
              </span>
            </div>
            <div class="min-w-0 flex-1">
              <p class="text-sm font-medium truncate">{{ c.name || 'Чат' }}</p>
              <p class="text-xs text-[var(--text-muted)] truncate flex items-center gap-1">
                <ImageIcon v-if="parseLastMessage(c.lastMessage).icon === 'image'" class="w-3 h-3 shrink-0" />
                <Video v-else-if="parseLastMessage(c.lastMessage).icon === 'video'" class="w-3 h-3 shrink-0" />
                <Mic v-else-if="parseLastMessage(c.lastMessage).icon === 'voice'" class="w-3 h-3 shrink-0" />
                <Sticker v-else-if="parseLastMessage(c.lastMessage).icon === 'sticker'" class="w-3 h-3 shrink-0" />
                <FileText v-else-if="parseLastMessage(c.lastMessage).icon === 'file'" class="w-3 h-3 shrink-0" />
                <span class="truncate">{{ parseLastMessage(c.lastMessage).label }}</span>
              </p>
            </div>
            <button v-if="chat.activeChat && chat.activeChat.id !== c.id" @click.stop="openSplitChat(c); isAllChatsOpen = false" title="Split View"
              class="hidden md:flex w-7 h-7 rounded-lg hover:bg-[var(--sheet-hover)] items-center justify-center text-[var(--text-muted)] hover:text-[var(--chat-accent)]">
              <Columns2 class="w-4 h-4" />
            </button>
          </div>
        </div>
      </div>
    </div>

    <!-- ОСНОВНАЯ ОБЛАСТЬ (С ПОДДЕРЖКОЙ SPLIT VIEW И МОБИЛЬНОГО СПИСКА) -->
    <div :class="['flex-1 flex min-w-0 min-h-0 gap-2.5 w-full relative z-10', splitDirection === 'horizontal' ? 'flex-col md:flex-row' : 'flex-col']">

    <!-- Полноэкранный список чатов для мобильных устройств -->
    <section v-if="!chat.activeChat || mobileView === 'list'"
             class="md:hidden flex-1 flex flex-col surface-sheet rounded-xl overflow-hidden min-h-0">
      <div class="p-3 border-b border-[var(--border-hairline)] flex items-center gap-2">
        <input v-model="searchQuery" @input="onSearch" type="text" placeholder="Поиск диалогов и людей..."
               class="flex-1 surface-subtle border border-[var(--border-hairline)] rounded-lg px-3 py-2 text-xs outline-none focus:border-[var(--chat-accent)] select-text">
        <button @click="openCreateGroup" title="Создать группу"
                class="flex items-center gap-1.5 px-3 py-2 rounded-lg bg-[var(--chat-accent)]/15 text-[var(--chat-accent)] text-xs font-medium shrink-0">
          <Users class="w-3.5 h-3.5" />
          <span>Группа</span>
        </button>
      </div>
      <div v-if="isSearchOpen" class="p-2 border-b border-[var(--border-hairline)] bg-[var(--sheet-subtle)] max-h-48 overflow-y-auto thin-scroll">
        <div v-for="user in chat.users" :key="user.id" @click="startDm(user.id)"
             class="flex items-center gap-3 px-3 py-2 rounded-lg hover:bg-[var(--sheet-hover)] cursor-pointer">
          <div :class="['w-2 h-2 rounded-full shrink-0', isOnline(user.id) ? 'bg-[var(--status-online)]' : 'bg-[var(--text-muted)]']"></div>
          <span class="text-sm">{{ user.emojiPrefix || '' }} {{ user.username }}</span>
        </div>
        <div v-if="chat.users.length === 0" class="py-2 text-xs text-[var(--text-muted)] text-center">Не найдено</div>
      </div>
      <div class="flex-1 overflow-y-auto thin-scroll p-2 space-y-1">
        <template v-if="chat.loadingChats && orderedChats.length === 0">
          <div v-for="i in 6" :key="i" class="flex items-center gap-3 p-2.5 rounded-lg animate-pulse">
            <div class="w-10 h-10 rounded-lg bg-[var(--sheet-subtle)] shrink-0"></div>
            <div class="flex-1 space-y-2">
              <div class="h-3.5 w-28 rounded bg-[var(--sheet-subtle)]"></div>
              <div class="h-3 w-40 rounded bg-[var(--sheet-subtle)]"></div>
            </div>
          </div>
        </template>
        <div v-else v-for="c in orderedChats" :key="c.id" @click="openChat(c)"
             class="flex items-center gap-3 px-3 py-2.5 rounded-lg cursor-pointer hover:bg-[var(--sheet-subtle)] transition-colors">
          <div class="relative shrink-0">
            <img v-if="c.avatarUrl" :src="c.avatarUrl" class="w-10 h-10 rounded-lg object-cover">
            <div v-else class="w-10 h-10 rounded-lg bg-[var(--chat-accent)]/15 text-[var(--chat-accent)] flex items-center justify-center text-sm font-bold">
              <Globe v-if="c.type === 0 && !c.isContact" class="w-4 h-4" />
              <Users v-else-if="c.type === 2" class="w-4 h-4" />
              <span v-else>{{ c.name?.[0]?.toUpperCase() || '?' }}</span>
            </div>
            <span v-if="c.unreadCount > 0" class="absolute -top-1 -right-1 min-w-4 h-4 px-1 bg-[var(--chat-accent)] text-white text-[10px] font-bold rounded flex items-center justify-center">
              {{ c.unreadCount > 9 ? '9+' : c.unreadCount }}
            </span>
          </div>
          <div class="min-w-0 flex-1">
            <div class="flex items-center gap-1.5">
              <Pin v-if="isChatPinned(c.id)" class="w-3 h-3 text-[var(--chat-accent)] shrink-0" />
              <p class="text-sm font-semibold truncate">{{ c.name || 'Чат' }}</p>
              <BellOff v-if="isChatMuted(c.id)" class="w-3 h-3 text-[var(--text-muted)] shrink-0" />
            </div>
            <p class="text-xs text-[var(--text-muted)] truncate flex items-center gap-1 mt-0.5">
              <ImageIcon v-if="parseLastMessage(c.lastMessage).icon === 'image'" class="w-3 h-3 shrink-0" />
              <Video v-else-if="parseLastMessage(c.lastMessage).icon === 'video'" class="w-3 h-3 shrink-0" />
              <Mic v-else-if="parseLastMessage(c.lastMessage).icon === 'voice'" class="w-3 h-3 shrink-0" />
              <Sticker v-else-if="parseLastMessage(c.lastMessage).icon === 'sticker'" class="w-3 h-3 shrink-0" />
              <FileText v-else-if="parseLastMessage(c.lastMessage).icon === 'file'" class="w-3 h-3 shrink-0" />
              <span class="truncate">{{ parseLastMessage(c.lastMessage).label }}</span>
            </p>
          </div>
        </div>
      </div>
    </section>

    <main :class="['flex-1 flex-col surface-sheet rounded-xl relative overflow-hidden min-w-0 min-h-0', (!chat.activeChat || mobileView === 'list') ? 'hidden md:flex' : 'flex']">

      <header class="px-3 sm:px-4 py-3 border-b border-[var(--border-hairline)] flex items-center justify-between gap-2 z-10 shrink-0">
        <div class="flex items-center gap-2 min-w-0">
          <button v-if="chat.activeChat" @click="mobileView = 'list'" title="К списку чатов"
                  class="md:hidden w-8 h-8 rounded-lg hover:bg-[var(--sheet-hover)] flex items-center justify-center text-[var(--text-secondary)] shrink-0">
            <ChevronLeft class="w-5 h-5" />
          </button>
          <div v-if="chat.activeChat" @click="openPeerProfileFromChat(chat.activeChat)"
               :class="['flex items-center gap-2.5 min-w-0', (chat.activeChat.type === 1 || chat.activeChat.type === 2) ? 'cursor-pointer hover:opacity-85 transition-opacity' : '']">
            <img v-if="chat.activeChat.avatarUrl" :src="chat.activeChat.avatarUrl" class="w-9 h-9 rounded-lg object-cover shrink-0">
            <div v-else class="w-9 h-9 rounded-lg bg-[var(--chat-accent)]/15 text-[var(--chat-accent)] flex items-center justify-center text-sm font-bold shrink-0">
              <Globe v-if="chat.activeChat.type === 0 && !chat.activeChat.isContact" class="w-4 h-4" />
              <Users v-else-if="chat.activeChat.type === 2" class="w-4 h-4" />
              <span v-else>{{ chat.activeChat.name?.[0]?.toUpperCase() || '?' }}</span>
            </div>
            <div class="min-w-0">
              <p class="font-bold text-sm truncate">{{ chat.activeChat.name || 'Чат' }}</p>
              <div v-if="chat.typingUsers[chat.activeChat.id]" class="text-[11px] font-medium text-[var(--chat-accent)] animate-pulse truncate">
                {{ chat.typingUsers[chat.activeChat.id]?.activity === 'recording' ? `${chat.typingUsers[chat.activeChat.id]?.username} записывает голосовое...` : `${chat.typingUsers[chat.activeChat.id]?.username} печатает...` }}
              </div>
              <div v-else-if="chat.activeChat.type === 0 && !chat.activeChat.isContact" class="text-[11px] text-[var(--text-muted)]">
                общий канал
              </div>
              <div v-else-if="chat.activeChat.type === 2" class="text-[11px] text-[var(--text-muted)]">
                {{ chat.activeChat.memberCount ? `${chat.activeChat.memberCount} участн.` : 'групповой чат' }}
              </div>
              <div v-else class="flex items-center gap-1.5 text-[11px] text-[var(--text-muted)]">
                <span :class="['w-1.5 h-1.5 rounded-full', isActiveChatOnline ? 'bg-[var(--status-online)]' : 'bg-[var(--text-muted)]']"></span>
                <span>{{ isActiveChatOnline ? 'в сети' : 'не в сети' }}</span>
              </div>
            </div>
          </div>
          <div v-else class="flex items-center gap-2 text-[var(--text-muted)]">
            <span class="font-semibold text-xs">Выберите чат</span>
          </div>
        </div>
        <div v-if="chat.activeChat" class="flex items-center gap-1 sm:gap-1.5 shrink-0">
          <button @click="toggleChatSearch" title="Поиск по сообщениям"
                  :class="['w-8 h-8 rounded-lg flex items-center justify-center transition-colors',
                    isChatSearchOpen ? 'bg-[var(--chat-accent)]/20 text-[var(--chat-accent)]' : 'hover:bg-[var(--sheet-hover)] text-[var(--text-muted)] hover:text-[var(--text-ink)]']">
            <Search class="w-4 h-4" />
          </button>
          <button @click="openAttachmentsModal(chat.activeChat.id, chat.activeChat.name || 'Чат', 'media')" title="Медиа" class="flex items-center gap-1 px-2 sm:px-2.5 py-1.5 rounded-lg bg-[var(--sheet-subtle)] hover:bg-[var(--sheet-hover)] text-xs text-[var(--text-secondary)] transition-colors">
            <ImageIcon class="w-3.5 h-3.5" />
            <span class="hidden sm:inline">Медиа</span>
          </button>
          <button @click="openAttachmentsModal(chat.activeChat.id, chat.activeChat.name || 'Чат', 'files')" title="Файлы" class="flex items-center gap-1 px-2 sm:px-2.5 py-1.5 rounded-lg bg-[var(--sheet-subtle)] hover:bg-[var(--sheet-hover)] text-xs text-[var(--text-secondary)] transition-colors">
            <FileText class="w-3.5 h-3.5" />
            <span class="hidden sm:inline">Файлы</span>
          </button>
          <button @click="toggleChatMute(chat.activeChat.id)" :title="isChatMuted(chat.activeChat.id) ? 'Включить уведомления' : 'Отключить уведомления'"
                  :class="['w-8 h-8 rounded-lg flex items-center justify-center transition-colors',
                    isChatMuted(chat.activeChat.id) ? 'bg-[var(--chat-accent)]/20 text-[var(--chat-accent)]' : 'hover:bg-[var(--sheet-hover)] text-[var(--text-muted)] hover:text-[var(--text-ink)]']">
            <BellOff v-if="isChatMuted(chat.activeChat.id)" class="w-4 h-4" />
            <Bell v-else class="w-4 h-4" />
          </button>
          <button @click="chat.activeChat = null; mobileView = 'list'" title="Закрыть чат"
            class="hidden md:flex w-8 h-8 rounded-lg hover:bg-[var(--sheet-hover)] items-center justify-center text-[var(--text-muted)] hover:text-[var(--text-ink)] transition-colors">
            <X class="w-4 h-4" />
          </button>
        </div>
      </header>

      <!-- Полоска поиска по сообщениям -->
      <div v-if="isChatSearchOpen && chat.activeChat"
           class="px-3 py-2 border-b border-[var(--border-hairline)] bg-[var(--sheet-subtle)] flex items-center gap-2 shrink-0">
        <Search class="w-4 h-4 text-[var(--text-muted)] shrink-0" />
        <input v-model="chatSearchQuery" @input="chatSearchIndex = 0; if (chatSearchMatches[0]) scrollToMessage(chatSearchMatches[0].id)"
               @keydown.enter.prevent="jumpToSearchMatch(1)"
               type="text" placeholder="Поиск в чате..."
               class="flex-1 bg-transparent text-xs outline-none select-text text-[var(--text-ink)] placeholder:text-[var(--text-muted)]">
        <span v-if="chatSearchQuery.trim()" class="text-[11px] font-mono text-[var(--text-muted)] shrink-0">
          {{ chatSearchMatches.length > 0 ? `${chatSearchIndex + 1}/${chatSearchMatches.length}` : '0' }}
        </span>
        <button @click="jumpToSearchMatch(-1)" :disabled="chatSearchMatches.length === 0" class="w-7 h-7 rounded-lg hover:bg-[var(--sheet-hover)] flex items-center justify-center text-[var(--text-muted)] disabled:opacity-30">
          <ChevronUp class="w-4 h-4" />
        </button>
        <button @click="jumpToSearchMatch(1)" :disabled="chatSearchMatches.length === 0" class="w-7 h-7 rounded-lg hover:bg-[var(--sheet-hover)] flex items-center justify-center text-[var(--text-muted)] disabled:opacity-30">
          <ChevronDown class="w-4 h-4" />
        </button>
        <button @click="toggleChatSearch" class="w-7 h-7 rounded-lg hover:bg-[var(--sheet-hover)] flex items-center justify-center text-[var(--text-muted)]">
          <X class="w-4 h-4" />
        </button>
      </div>

      <!-- Полоска закреплённого сообщения -->
      <div v-if="latestPinnedMain" @click="scrollToMessage(latestPinnedMain.id)"
           class="px-4 py-2 border-b border-[var(--border-hairline)] bg-[var(--chat-accent)]/[0.06] flex items-center gap-2.5 cursor-pointer hover:bg-[var(--chat-accent)]/[0.1] transition-colors shrink-0">
        <Pin class="w-3.5 h-3.5 text-[var(--chat-accent)] shrink-0" />
        <div class="min-w-0 flex-1">
          <p class="text-[11px] font-semibold text-[var(--chat-accent)] leading-tight">Закреплённое сообщение</p>
          <p class="text-xs text-[var(--text-secondary)] truncate leading-tight">{{ latestPinnedMain.content || 'Вложение' }}</p>
        </div>
        <button v-if="canPinInActiveChat" @click.stop="chat.togglePinMessage(latestPinnedMain.id, chat.activeChat?.id)" title="Открепить"
                class="w-6 h-6 rounded-lg hover:bg-[var(--sheet-hover)] flex items-center justify-center text-[var(--text-muted)] hover:text-[var(--text-ink)] shrink-0">
          <X class="w-3.5 h-3.5" />
        </button>
      </div>

      <!-- Лента сообщений -->
      <div ref="messagesContainer" @scroll="onMessagesScroll" class="flex-1 px-3 sm:px-5 py-4 overflow-y-auto thin-scroll z-10 space-y-3 select-text relative">
        <div v-if="messagesLoading || (chat.activeChat && chat.loadingMessages[chat.activeChat.id])" class="space-y-4 py-2">
          <div v-for="i in 5" :key="i"
               :class="['flex gap-2 items-end animate-pulse', i % 2 === 0 ? 'flex-row-reverse' : '']">
            <div class="w-7 h-7 rounded-lg bg-[var(--sheet-subtle)] shrink-0"></div>
            <div :class="['h-11 rounded-xl bg-[var(--sheet-subtle)]', i % 3 === 0 ? 'w-56' : i % 2 === 0 ? 'w-44' : 'w-64']"></div>
          </div>
        </div>
        <div v-else-if="!chat.activeChat" class="flex h-full items-center justify-center text-[var(--text-muted)] opacity-60">
          <div class="text-center"><MessageSquare class="w-9 h-9 mx-auto mb-2 stroke-[1.5]" /><p class="text-sm font-medium">Выберите чат</p></div>
        </div>

        <template v-else>
          <div v-if="chat.loadingMore" class="flex justify-center py-2">
            <div class="h-6 w-32 rounded-md bg-[var(--sheet-subtle)] animate-pulse"></div>
          </div>
          <div v-if="currentMessages.length === 0" class="flex justify-center pt-10 text-[var(--text-muted)] opacity-60">
            <p class="text-sm">Сообщений пока нет</p>
          </div>

          <template v-for="(item, index) in groupedMainMessages" :key="item.id">
            <!-- Разделитель дней -->
            <div v-if="shouldShowDateDivider(index)" class="flex justify-center my-3">
              <span class="px-2.5 py-1 rounded-md text-[11px] font-medium bg-[var(--sheet-subtle)] text-[var(--text-secondary)]">
                {{ formatDateDivider((item.kind === 'single' ? item.msg : item.primary).sentAt) }}
              </span>
            </div>

            <!-- Альбом (несколько фото/видео в одном сообщении) -->
            <div v-if="item.kind === 'album'" :id="`msg-${item.primary.id}`"
                 :class="['flex gap-2 items-end transition-colors rounded-xl px-1 select-none',
                   item.primary.userId === auth.user?.id ? 'flex-row-reverse' : '',
                   isSelecting && item.items.every((m: any) => selectedMessages.has(m.id)) ? 'bg-[var(--chat-accent)]/15' : '']"
                 @click="isSelecting && item.primary.userId === auth.user?.id ? toggleSelectAlbum(item.items) : null">
              <div v-if="isSelecting && item.primary.userId === auth.user?.id"
                   :class="['shrink-0 self-center w-5 h-5 rounded-md border-2 flex items-center justify-center transition-colors cursor-pointer',
                     item.items.every((m: any) => selectedMessages.has(m.id)) ? 'bg-[var(--chat-accent)] border-[var(--chat-accent)]' : 'border-[var(--border-strong)]']"
                   style="order: -1">
                <svg v-if="item.items.every((m: any) => selectedMessages.has(m.id))" viewBox="0 0 16 16" class="w-3 h-3 fill-white">
                  <path d="M13.5 3.5L6 11L2.5 7.5L1.5 8.5L6 13L14.5 4.5L13.5 3.5Z"/>
                </svg>
              </div>
              <img v-if="item.primary.avatarUrl" :src="item.primary.avatarUrl" @click.stop="openPeerProfile(item.primary)" class="w-7 h-7 rounded-lg object-cover shrink-0 mb-5 cursor-pointer">
              <div v-else @click.stop="openPeerProfile(item.primary)" class="w-7 h-7 rounded-lg bg-[var(--chat-accent)] flex items-center justify-center text-xs font-bold shrink-0 mb-5 text-white cursor-pointer">{{ item.primary.username?.[0]?.toUpperCase() }}</div>
              <div :class="['flex flex-col gap-0.5 max-w-xs sm:max-w-sm', item.primary.userId === auth.user?.id ? 'items-end' : 'items-start']">
                <span class="text-[10px] text-[var(--text-muted)] px-1">{{ item.primary.emojiPrefix }} {{ item.primary.username }} · {{ formatTime(item.primary.sentAt) }}</span>
                <div @contextmenu.prevent="showContextMenu($event, item.primary)"
                     @touchstart="onMessageLongPress($event, item.primary)"
                     @touchend="onMessageLongPressCancel"
                     @touchmove="onMessageLongPressCancel"
                     style="-webkit-touch-callout: none; -webkit-user-select: none; user-select: none;"
                     :class="['grid grid-cols-2 gap-1 p-1.5 rounded-xl border border-[var(--border-hairline)] bg-[var(--sheet-subtle)] transition-opacity duration-150', pressingMsgId === item.primary.id ? 'opacity-85' : '']">
                  <div v-for="(m, mIdx) in item.items" :key="m.id"
                       @click="!isSelecting && m.type === 'Image' ? openAvatarViewer(item.items.filter((x: any) => x.type === 'Image').map((x: any) => getResolvedUrl(x.attachmentUrl)), item.items.filter((x: any) => x.type === 'Image').findIndex((x: any) => x.id === m.id)) : null"
                       :class="['rounded-lg overflow-hidden bg-black/10 cursor-pointer', item.items.length % 2 === 1 && mIdx === 0 ? 'col-span-2 aspect-[16/10]' : 'aspect-square']">
                    <img v-if="m.type === 'Image'" :src="getResolvedUrl(m.attachmentUrl)" draggable="false" class="w-full h-full object-cover" loading="lazy">
                    <video v-else :src="getResolvedUrl(m.attachmentUrl)" controls class="w-full h-full object-cover"></video>
                  </div>
                </div>
              </div>
            </div>

            <!-- Группа пересланных сообщений -->
            <div v-else-if="item.kind === 'forwarded'" :id="`msg-${item.primary.id}`"
                 :class="['flex gap-2 items-end transition-colors rounded-xl px-1',
                   item.primary.userId === auth.user?.id ? 'flex-row-reverse' : '',
                   isSelecting && item.items.every((s: any) => selectedMessages.has(s.msg.id)) ? 'bg-[var(--chat-accent)]/15' : '']"
                 @click="isSelecting ? toggleSelectAlbum(item.items.map((s: any) => s.msg)) : null">
              <div v-if="isSelecting"
                   :class="['shrink-0 self-center w-5 h-5 rounded-md border-2 flex items-center justify-center transition-colors cursor-pointer',
                     item.items.every((s: any) => selectedMessages.has(s.msg.id)) ? 'bg-[var(--chat-accent)] border-[var(--chat-accent)]' : 'border-[var(--border-strong)]']"
                   :style="item.primary.userId === auth.user?.id ? 'order: -1' : ''">
                <svg v-if="item.items.every((s: any) => selectedMessages.has(s.msg.id))" viewBox="0 0 16 16" class="w-3 h-3 fill-white">
                  <path d="M13.5 3.5L6 11L2.5 7.5L1.5 8.5L6 13L14.5 4.5L13.5 3.5Z"/>
                </svg>
              </div>
              <img v-if="item.primary.avatarUrl" :src="item.primary.avatarUrl" @click.stop="openPeerProfile(item.primary)" class="w-7 h-7 rounded-lg object-cover shrink-0 mb-5 cursor-pointer">
              <div v-else @click.stop="openPeerProfile(item.primary)" class="w-7 h-7 rounded-lg bg-[var(--chat-accent)] flex items-center justify-center text-xs font-bold shrink-0 mb-5 text-white cursor-pointer">{{ item.primary.username?.[0]?.toUpperCase() }}</div>
              <div :class="['flex flex-col gap-0.5 max-w-xs sm:max-w-sm', item.primary.userId === auth.user?.id ? 'items-end' : 'items-start']">
                <span class="text-[10px] text-[var(--text-muted)] px-1">{{ item.primary.emojiPrefix }} {{ item.primary.username }} · {{ formatTime(item.primary.sentAt) }}</span>
                <div @contextmenu.prevent="showContextMenu($event, item.primary)"
                     @touchstart="onMessageLongPress($event, item.primary)"
                     @touchend="onMessageLongPressCancel"
                     @touchmove="onMessageTouchMove($event, item.primary)"
                     style="-webkit-touch-callout: none; -webkit-user-select: none; user-select: none;"
                     :class="['px-3.5 py-2.5 rounded-xl border border-[var(--chat-accent)]/30 bg-[var(--own-msg-bg)] space-y-1.5 select-none transition-opacity duration-150', pressingMsgId === item.primary.id ? 'opacity-85' : '']">
                  <div class="flex items-center gap-1.5 text-[11px] font-semibold text-[var(--chat-accent)]">
                    <Forward class="w-3.5 h-3.5 shrink-0" />
                    <span>Переслано</span>
                  </div>
                  <div v-for="sub in (expandedForwarded.has(item.id) ? item.items : item.items.slice(0, 3))" :key="sub.msg.id"
                       class="px-2.5 py-1.5 rounded-lg bg-[var(--sheet-subtle)] border border-[var(--border-hairline)] text-sm">
                    <div class="flex items-center gap-1.5 mb-0.5">
                      <span class="w-4 h-4 rounded bg-[var(--chat-accent)]/20 text-[var(--chat-accent)] text-[9px] font-bold flex items-center justify-center shrink-0">
                        {{ sub.author[0]?.toUpperCase() }}
                      </span>
                      <span class="text-[11px] font-semibold text-[var(--chat-accent)] truncate">
                        {{ sub.nested ? `Переслано от ${sub.author}` : sub.author }}
                      </span>
                    </div>
                    <div class="flex items-end justify-between gap-2">
                      <span>{{ !expandedForwarded.has(item.id) && sub.body.length > 220 ? sub.body.slice(0, 220) + '...' : sub.body }}</span>
                      <span v-if="item.primary.userId === auth.user?.id && sub === item.items[item.items.length - 1]"
                            class="inline-flex items-center shrink-0 opacity-90 text-[var(--chat-accent)]">
                        <svg v-if="!sub.msg.isRead" viewBox="0 0 24 24" class="w-3.5 h-3.5 fill-none stroke-current stroke-2"><path d="M4 12L9 17L20 6" stroke-linecap="round" stroke-linejoin="round"/></svg>
                        <svg v-else viewBox="0 0 24 24" class="w-4 h-3.5 fill-none stroke-current stroke-2"><path d="M2 12L7 17L18 6" stroke-linecap="round" stroke-linejoin="round"/><path d="M8 12L13 17L24 6" stroke-linecap="round" stroke-linejoin="round"/></svg>
                      </span>
                    </div>
                  </div>
                  <button v-if="item.items.length > 3 || item.items.some(s => s.body.length > 220)"
                          @click.stop="toggleForwardedExpand(item.id)"
                          class="text-[11px] font-semibold text-[var(--chat-accent)] hover:underline pt-0.5">
                    {{ expandedForwarded.has(item.id) ? 'Свернуть' : `Показать полностью (${item.items.length})` }}
                  </button>
                </div>
              </div>
            </div>

            <!-- Одиночное сообщение -->
            <div v-else :id="`msg-${item.msg.id}`"
                 :class="['flex gap-2 items-end transition-colors rounded-xl px-1',
                   item.msg.userId === auth.user?.id ? 'flex-row-reverse' : '',
                   isSelecting && selectedMessages.has(item.msg.id) ? 'bg-[var(--chat-accent)]/15' : '']"
                 @click="isSelecting ? toggleSelectMessage(item.msg.id) : null">

              <!-- Чекбокс выделения -->
              <div v-if="isSelecting"
                   :class="['shrink-0 self-center w-5 h-5 rounded-md border-2 flex items-center justify-center transition-colors cursor-pointer',
                     selectedMessages.has(item.msg.id) ? 'bg-[var(--chat-accent)] border-[var(--chat-accent)]' : 'border-[var(--border-strong)]']"
                   :style="item.msg.userId === auth.user?.id ? 'order: -1' : ''">
                <svg v-if="selectedMessages.has(item.msg.id)" viewBox="0 0 16 16" class="w-3 h-3 fill-white">
                  <path d="M13.5 3.5L6 11L2.5 7.5L1.5 8.5L6 13L14.5 4.5L13.5 3.5Z"/>
                </svg>
              </div>
              <img v-if="item.msg.avatarUrl" :src="item.msg.avatarUrl" @click.stop="openPeerProfile(item.msg)" class="w-7 h-7 rounded-lg object-cover shrink-0 mb-5 cursor-pointer hover:opacity-85">
              <div v-else @click.stop="openPeerProfile(item.msg)" class="w-7 h-7 rounded-lg bg-[var(--chat-accent)] flex items-center justify-center text-xs font-bold shrink-0 mb-5 text-white cursor-pointer hover:opacity-85">{{ item.msg.username?.[0]?.toUpperCase() }}</div>

              <div :class="['flex flex-col gap-0.5 max-w-xs sm:max-w-sm', item.msg.userId === auth.user?.id ? 'items-end' : 'items-start']">
                <span class="text-[10px] text-[var(--text-muted)] px-1">{{ item.msg.emojiPrefix }} {{ item.msg.username }} · {{ formatTime(item.msg.sentAt) }}</span>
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
                                class="w-4 h-4 text-[var(--chat-accent)] absolute -right-6 top-1/2 -translate-y-1/2" />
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
        <button v-if="showScrollButton && !isSelecting && !chat.replyingTo" @click="scrollToBottomSmooth"
                class="absolute bottom-24 right-5 z-20 w-10 h-10 rounded-full bg-[var(--chat-accent)] hover:opacity-90 text-white flex items-center justify-center transition-opacity">
          <span v-if="chat.activeChat && chat.activeChat.unreadCount > 0"
                class="absolute -top-2 -right-1 min-w-5 h-5 px-1 rounded bg-[var(--chat-accent)] border border-[var(--sheet-bg)] text-white text-[10px] font-bold flex items-center justify-center">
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
              <button @click="cancelSelection" class="w-8 h-8 rounded-lg hover:bg-[var(--sheet-hover)] flex items-center justify-center text-[var(--text-secondary)] transition-colors shrink-0">
                <X class="w-4 h-4" />
              </button>
              <span class="text-sm font-semibold text-[var(--text-ink)] whitespace-nowrap">
                {{ selectedMessages.size > 0 ? `Выбрано: ${selectedMessages.size}` : 'Выберите' }}
              </span>
            </div>
            <div class="flex items-center gap-1.5 shrink-0">
              <button @click="forwardSelected" :disabled="selectedMessages.size === 0" title="Переслать"
                      class="w-9 h-9 rounded-lg bg-[var(--chat-accent)]/15 hover:bg-[var(--chat-accent)]/25 text-[var(--chat-accent)] flex items-center justify-center transition-colors disabled:opacity-40">
                <Forward class="w-4 h-4" />
              </button>
              <button v-if="canDeleteSelected" @click="deleteSelected" title="Удалить"
                      class="w-9 h-9 rounded-lg bg-red-500/15 hover:bg-red-500/25 text-red-500 flex items-center justify-center transition-colors">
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
                <div class="w-0.5 h-8 bg-[var(--chat-accent)] rounded-sm shrink-0"></div>
                <div class="flex-1 min-w-0">
                  <p class="text-xs font-bold text-[var(--chat-accent)]">Редактирование сообщения</p>
                </div>
                <button @click="cancelEditing" class="shrink-0 w-6 h-6 flex items-center justify-center rounded-lg hover:bg-[var(--sheet-hover)] text-[var(--text-muted)] transition-colors">
                  <X class="w-4 h-4" />
                </button>
              </div>
            </div>
          </Transition>

          <!-- Превью ответа -->
          <Transition name="picker">
            <div v-if="chat.replyingTo" class="mb-2">
              <div class="flex items-center gap-2 surface-composer rounded-xl px-3 py-2">
                <div class="w-0.5 h-8 bg-[var(--chat-accent)] rounded-sm shrink-0"></div>
                <div class="flex-1 min-w-0">
                  <p class="text-xs font-bold text-[var(--chat-accent)]">{{ chat.replyingTo.username }}</p>
                  <p class="text-xs text-[var(--text-secondary)] truncate flex items-center gap-1">
                    <template v-if="chat.replyingTo.type === 'Voice'"><Mic class="w-3.5 h-3.5 shrink-0" /><span>Голосовое</span></template>
                    <template v-else-if="chat.replyingTo.type === 'Image'"><ImageIcon class="w-3.5 h-3.5 shrink-0" /><span>Изображение</span></template>
                    <template v-else-if="chat.replyingTo.type === 'Video'"><Video class="w-3.5 h-3.5 shrink-0" /><span>Видео</span></template>
                    <template v-else-if="chat.replyingTo.type === 'Sticker'"><Sticker class="w-3.5 h-3.5 shrink-0" /><span>Стикер</span></template>
                    <template v-else>{{ chat.replyingTo.content }}</template>
                  </p>
                </div>
                <button @click="chat.setReply(null)" class="shrink-0 w-6 h-6 flex items-center justify-center rounded-lg hover:bg-[var(--sheet-hover)] text-[var(--text-muted)] transition-colors">
                  <X class="w-4 h-4" />
                </button>
              </div>
            </div>
          </Transition>

          <!-- Превью выбранных файлов (до 10) -->
          <div v-if="pendingFiles.length > 0" class="mb-2 flex items-center gap-2 overflow-x-auto thin-scroll pb-1">
            <div v-for="(item, idx) in pendingFiles" :key="item.previewUrl"
                 class="relative w-16 h-16 rounded-lg overflow-hidden shrink-0 border border-[var(--border-hairline)] bg-[var(--sheet-subtle)]">
              <img v-if="item.isImage" :src="item.previewUrl" class="w-full h-full object-cover">
              <div v-else-if="item.isVideo" class="w-full h-full flex items-center justify-center text-[var(--text-muted)]">
                <Video class="w-6 h-6" />
              </div>
              <div v-else class="w-full h-full flex flex-col items-center justify-center gap-0.5 px-1 text-[var(--text-secondary)]">
                <FileText class="w-5 h-5 text-[var(--chat-accent)]" />
                <span class="text-[9px] truncate w-full text-center">{{ item.file.name }}</span>
              </div>
              <button v-if="!uploadingAttachment" @click="removePendingFile(idx, pendingFiles)"
                      class="absolute top-1 right-1 w-5 h-5 rounded-md bg-black/65 text-white flex items-center justify-center hover:bg-red-500 transition-colors">
                <X class="w-3 h-3" />
              </button>
              <div v-else class="absolute inset-0 bg-black/50 flex items-center justify-center">
                <div class="w-4 h-4 rounded-sm bg-white/85 animate-pulse"></div>
              </div>
            </div>
            <span class="text-[11px] font-mono text-[var(--text-muted)] px-1 shrink-0">{{ pendingFiles.length }}/10</span>
          </div>

          <!-- Режим записи голосового -->
          <div v-if="isRecording" class="surface-composer rounded-xl p-2 flex items-center gap-3">
            <button @click="handleCancelRecording" title="Отменить запись"
                    class="p-2 rounded-lg text-red-500 hover:bg-red-500/10 transition-colors shrink-0">
              <Trash2 class="w-5 h-5" />
            </button>
            <div class="flex items-center gap-2 flex-1 min-w-0">
              <span class="w-2.5 h-2.5 rounded-full bg-red-500 animate-pulse shrink-0"></span>
              <span class="text-xs font-mono font-semibold tabular-nums text-[var(--text-ink)]">{{ formatDuration(recordingDuration) }}</span>
              <div class="flex items-center gap-1 flex-1 h-6 overflow-hidden px-2">
                <span v-for="i in 16" :key="i" class="rec-wave-bar w-1 bg-[var(--chat-accent)] rounded-sm" :style="{ animationDelay: `${(i % 5) * 0.12}s` }"></span>
              </div>
            </div>
            <button @click="handleToggleRecording" title="Отправить голосовое"
                    class="bg-[var(--chat-accent)] hover:opacity-90 text-white p-2.5 rounded-lg transition-opacity shrink-0">
              <Send class="w-5 h-5" />
            </button>
          </div>

          <!-- Обычный режим ввода -->
          <div v-else class="surface-composer flex items-end gap-1.5 p-1.5 rounded-xl transition-colors">
            <button @click="triggerAttachmentInput" :disabled="!chat.activeChat || uploadingAttachment"
                    :class="['p-2 rounded-lg transition-colors shrink-0 self-end mb-0.5', !chat.activeChat ? 'opacity-40 cursor-not-allowed' : 'hover:bg-[var(--sheet-hover)] text-[var(--text-secondary)]']">
              <div v-if="uploadingAttachment" class="w-5 h-5 flex items-center justify-center">
                <div class="w-3.5 h-3.5 rounded-sm bg-[var(--chat-accent)] animate-pulse"></div>
              </div>
              <Paperclip v-else class="w-5 h-5 text-[var(--chat-accent)]" />
            </button>
            <input id="attachmentInput" type="file" multiple class="hidden" accept="image/png,image/jpeg,image/gif,image/webp,video/mp4,video/webm,.pdf,.doc,.docx,.xls,.xlsx,.ppt,.pptx,.txt,.csv,.md,.json,.zip,.rar,.7z,.xml" @change="onAttachmentSelected">

            <button @click.stop="handleToggleStickerPicker" :disabled="!chat.activeChat"
                    :class="['p-2 rounded-lg transition-colors shrink-0 self-end mb-0.5',
                      isStickerPickerOpen ? 'bg-[var(--chat-accent)]/20 text-[var(--chat-accent)]' : 'hover:bg-[var(--sheet-hover)] text-[var(--text-secondary)]',
                      !chat.activeChat ? 'opacity-40 cursor-not-allowed' : '']">
              <Sticker class="w-5 h-5" />
            </button>

            <button @click.stop="isChatEmojiPickerOpen = !isChatEmojiPickerOpen; isStickerPickerOpen = false"
                    :class="['p-2 rounded-lg transition-colors shrink-0 self-end mb-0.5',
                      isChatEmojiPickerOpen ? 'bg-[var(--chat-accent)]/20 text-[var(--chat-accent)]' : 'hover:bg-[var(--sheet-hover)] text-[var(--text-secondary)]']">
              <Smile class="w-5 h-5" />
            </button>

            <textarea v-model="messageInput" @input="onMessageInputTyping" @keydown="handleKeydown"
                      :placeholder="chat.activeChat ? 'Сообщение...' : 'Выберите чат...'"
                      :disabled="!chat.activeChat" rows="1"
                      class="flex-1 min-w-0 bg-transparent border-none px-2 py-2 outline-none text-sm leading-tight placeholder:text-[var(--text-muted)] placeholder:truncate select-text disabled:opacity-40 resize-none max-h-32 overflow-y-auto thin-scroll text-[var(--text-ink)]"
                      style="field-sizing: content;"></textarea>

            <button v-if="messageInput.trim() || pendingFiles.length > 0" @click="sendMessage" :disabled="!chat.activeChat || uploadingAttachment"
                    class="bg-[var(--chat-accent)] hover:opacity-90 text-white p-2.5 rounded-lg transition-opacity shrink-0 self-end disabled:opacity-50">
              <Send class="w-5 h-5" />
            </button>

            <button v-else-if="chat.activeChat" @click="handleToggleRecording"
                    class="bg-[var(--chat-accent)] hover:opacity-90 p-2.5 rounded-lg text-white transition-opacity shrink-0 self-end">
              <Mic class="w-5 h-5" />
            </button>
          </div>
        </div>
      </footer>
    </main>

    <!-- ВТОРОЙ ЧАТ (SPLIT VIEW) -->
    <section v-if="splitChatObj" class="hidden md:flex flex-1 flex-col surface-sheet rounded-xl relative overflow-hidden min-w-0 min-h-0">
      <header class="px-4 py-3 border-b border-[var(--border-hairline)] flex items-center justify-between shrink-0">
        <div @click="openPeerProfileFromChat(splitChatObj)"
             :class="['flex items-center gap-2 min-w-0', splitChatObj.type === 1 ? 'cursor-pointer hover:opacity-85 transition-opacity' : '']">
          <img v-if="splitChatObj.avatarUrl" :src="splitChatObj.avatarUrl" class="w-8 h-8 rounded-lg object-cover shrink-0">
          <div v-else class="w-8 h-8 rounded-lg bg-[var(--sheet-subtle)] flex items-center justify-center text-sm shrink-0">
            <Globe v-if="splitChatObj.type === 0" class="w-4 h-4 text-[var(--text-secondary)]" />
            <Users v-else-if="splitChatObj.type === 2" class="w-4 h-4 text-[var(--chat-accent)]" />
            <span v-else>{{ splitChatObj.name?.[0]?.toUpperCase() }}</span>
          </div>
          <p class="font-bold text-sm truncate">{{ splitChatObj.name || 'Чат' }}</p>
        </div>
        <div class="flex items-center gap-1.5">
          <button @click="openAttachmentsModal(splitChatObj.id, splitChatObj.name || 'Чат', 'media')" title="Медиа"
            class="hidden sm:flex items-center gap-1 px-2 py-1 rounded-lg bg-[var(--sheet-subtle)] hover:bg-[var(--sheet-hover)] text-xs text-[var(--text-secondary)] transition-colors">
            <ImageIcon class="w-3.5 h-3.5" />
          </button>
          <button @click="openAttachmentsModal(splitChatObj.id, splitChatObj.name || 'Чат', 'files')" title="Файлы"
            class="hidden sm:flex items-center gap-1 px-2 py-1 rounded-lg bg-[var(--sheet-subtle)] hover:bg-[var(--sheet-hover)] text-xs text-[var(--text-secondary)] transition-colors">
            <FileText class="w-3.5 h-3.5" />
          </button>
          <button @click="toggleChatMute(splitChatId)" :title="isChatMuted(splitChatId) ? 'Включить уведомления' : 'Отключить уведомления'"
                  :class="['w-8 h-8 rounded-lg flex items-center justify-center transition-colors',
                    isChatMuted(splitChatId) ? 'bg-[var(--chat-accent)]/20 text-[var(--chat-accent)]' : 'hover:bg-[var(--sheet-hover)] text-[var(--text-secondary)]']">
            <BellOff v-if="isChatMuted(splitChatId)" class="w-4 h-4" />
            <Bell v-else class="w-4 h-4" />
          </button>
          <button @click="toggleSplitDirection" :title="splitDirection === 'horizontal' ? 'Расположить друг над другом' : 'Расположить рядом'"
            class="w-8 h-8 rounded-lg hover:bg-[var(--sheet-hover)] flex items-center justify-center text-[var(--text-secondary)] transition-colors">
            <Rows2 v-if="splitDirection === 'horizontal'" class="w-4 h-4" />
            <Columns2 v-else class="w-4 h-4" />
          </button>
          <button @click="closeSplitChat" title="Закрыть второй чат"
            class="w-8 h-8 rounded-lg hover:bg-red-500/10 flex items-center justify-center text-[var(--text-muted)] hover:text-red-500 transition-colors">
            <X class="w-4 h-4" />
          </button>
        </div>
      </header>
      <!-- Полоска закреплённого сообщения (Split View) -->
      <div v-if="latestPinnedSplit"
           class="px-4 py-2 border-b border-[var(--border-hairline)] bg-[var(--chat-accent)]/[0.06] flex items-center gap-2.5 shrink-0">
        <Pin class="w-3.5 h-3.5 text-[var(--chat-accent)] shrink-0" />
        <div class="min-w-0 flex-1">
          <p class="text-[11px] font-semibold text-[var(--chat-accent)] leading-tight">Закреплённое сообщение</p>
          <p class="text-xs text-[var(--text-secondary)] truncate leading-tight">{{ latestPinnedSplit.content || 'Вложение' }}</p>
        </div>
        <button @click.stop="chat.togglePinMessage(latestPinnedSplit.id, splitChatId || undefined)" title="Открепить"
                class="w-6 h-6 rounded-lg hover:bg-[var(--sheet-hover)] flex items-center justify-center text-[var(--text-muted)] hover:text-[var(--text-ink)] shrink-0">
          <X class="w-3.5 h-3.5" />
        </button>
      </div>

      <div class="flex-1 px-3 sm:px-5 py-4 overflow-y-auto thin-scroll space-y-3 select-text">
        <div v-if="splitMessages.length === 0" class="flex justify-center pt-10 text-[var(--text-muted)] opacity-60">
          <p class="text-sm">Сообщений пока нет</p>
        </div>
        <template v-for="item in groupedSplitMessages" :key="item.id">
          <div v-if="item.kind === 'album'"
               :class="['flex gap-2 items-end transition-colors rounded-xl px-1', item.primary.userId === auth.user?.id ? 'flex-row-reverse' : '']">
            <img v-if="item.primary.avatarUrl" :src="item.primary.avatarUrl" class="w-7 h-7 rounded-lg object-cover shrink-0 mb-5">
            <div v-else class="w-7 h-7 rounded-lg bg-[var(--chat-accent)] flex items-center justify-center text-xs font-bold shrink-0 mb-5 text-white">{{ item.primary.username?.[0]?.toUpperCase() }}</div>
            <div :class="['flex flex-col gap-0.5 max-w-xs sm:max-w-sm', item.primary.userId === auth.user?.id ? 'items-end' : 'items-start']">
              <span class="text-[10px] text-[var(--text-muted)] px-1">{{ item.primary.emojiPrefix }} {{ item.primary.username }} · {{ formatTime(item.primary.sentAt) }}</span>
              <div class="grid grid-cols-2 gap-1 p-1.5 rounded-xl border border-[var(--border-hairline)] bg-[var(--sheet-subtle)]">
                <div v-for="(m, mIdx) in item.items" :key="m.id"
                     @click="m.type === 'Image' ? openAvatarViewer(item.items.filter((x: any) => x.type === 'Image').map((x: any) => getResolvedUrl(x.attachmentUrl)), item.items.filter((x: any) => x.type === 'Image').findIndex((x: any) => x.id === m.id)) : null"
                     :class="['rounded-lg overflow-hidden bg-black/10 cursor-pointer', item.items.length % 2 === 1 && mIdx === 0 ? 'col-span-2 aspect-[16/10]' : 'aspect-square']">
                  <img v-if="m.type === 'Image'" :src="getResolvedUrl(m.attachmentUrl)" class="w-full h-full object-cover" loading="lazy">
                  <video v-else :src="getResolvedUrl(m.attachmentUrl)" controls class="w-full h-full object-cover"></video>
                </div>
              </div>
            </div>
          </div>
          <div v-else-if="item.kind === 'forwarded'"
               :class="['flex gap-2 items-end transition-colors rounded-xl px-1', item.primary.userId === auth.user?.id ? 'flex-row-reverse' : '']">
            <img v-if="item.primary.avatarUrl" :src="item.primary.avatarUrl" class="w-7 h-7 rounded-lg object-cover shrink-0 mb-5">
            <div v-else class="w-7 h-7 rounded-lg bg-[var(--chat-accent)] flex items-center justify-center text-xs font-bold shrink-0 mb-5 text-white">{{ item.primary.username?.[0]?.toUpperCase() }}</div>
            <div :class="['flex flex-col gap-0.5 max-w-xs sm:max-w-sm', item.primary.userId === auth.user?.id ? 'items-end' : 'items-start']">
              <span class="text-[10px] text-[var(--text-muted)] px-1">{{ item.primary.emojiPrefix }} {{ item.primary.username }} · {{ formatTime(item.primary.sentAt) }}</span>
              <div class="px-3.5 py-2.5 rounded-xl border border-[var(--chat-accent)]/30 bg-[var(--own-msg-bg)] space-y-1.5">
                <div class="flex items-center gap-1.5 text-[11px] font-semibold text-[var(--chat-accent)]">
                  <Forward class="w-3.5 h-3.5 shrink-0" />
                  <span>Переслано от {{ item.author }}</span>
                </div>
                <div v-for="sub in item.items" :key="sub.msg.id"
                     class="px-2.5 py-1.5 rounded-lg bg-[var(--sheet-subtle)] border border-[var(--border-hairline)] text-sm">
                  {{ sub.body }}
                </div>
              </div>
            </div>
          </div>
          <div v-else :class="['flex gap-2 items-end transition-colors rounded-xl px-1', item.msg.userId === auth.user?.id ? 'flex-row-reverse' : '']">
            <img v-if="item.msg.avatarUrl" :src="item.msg.avatarUrl" class="w-7 h-7 rounded-lg object-cover shrink-0 mb-5">
            <div v-else class="w-7 h-7 rounded-lg bg-[var(--chat-accent)] flex items-center justify-center text-xs font-bold shrink-0 mb-5 text-white">{{ item.msg.username?.[0]?.toUpperCase() }}</div>
            <div :class="['flex flex-col gap-0.5 max-w-xs sm:max-w-sm', item.msg.userId === auth.user?.id ? 'items-end' : 'items-start']">
              <span class="text-[10px] text-[var(--text-muted)] px-1">{{ item.msg.emojiPrefix }} {{ item.msg.username }} · {{ formatTime(item.msg.sentAt) }}</span>
              <MessageBubble
                :msg="item.msg"
                :is-own="item.msg.userId === auth.user?.id"
                :on-sticker-click="onStickerClick"
                :on-reply="(m: any) => chat.setReply(m)"
                :on-react="() => {}"
                :scroll-to-message="() => {}"
                :add-reaction="(id: string, emoji: string) => chat.addReaction(id, emoji)"
                :current-user-id="auth.user?.id || ''"
              />
            </div>
          </div>
        </template>
      </div>
      <!-- Остров ввода второго чата -->
      <footer class="px-3 pb-3 pt-1 z-10 shrink-0 relative">
        <div class="relative">
          <Transition name="picker">
            <StickerPicker v-if="isSplitStickerPickerOpen" @send-sticker="handleSendSplitSticker" @close="isSplitStickerPickerOpen = false" />
          </Transition>
          <Transition name="picker">
            <EmojiPicker v-if="isSplitEmojiPickerOpen" class="mb-2" @select="(e) => { splitMessageInput += e; isSplitEmojiPickerOpen = false; }" />
          </Transition>

          <!-- Превью выбранных файлов (до 10) во втором чате -->
          <div v-if="splitPendingFiles.length > 0" class="mb-2 flex items-center gap-2 overflow-x-auto thin-scroll pb-1">
            <div v-for="(item, idx) in splitPendingFiles" :key="item.previewUrl"
                 class="relative w-14 h-14 rounded-lg overflow-hidden shrink-0 border border-[var(--border-hairline)] bg-[var(--sheet-subtle)]">
              <img v-if="item.isImage" :src="item.previewUrl" class="w-full h-full object-cover">
              <div v-else-if="item.isVideo" class="w-full h-full flex items-center justify-center text-[var(--text-muted)]">
                <Video class="w-5 h-5" />
              </div>
              <div v-else class="w-full h-full flex flex-col items-center justify-center gap-0.5 px-1 text-[var(--text-secondary)]">
                <FileText class="w-4 h-4 text-[var(--chat-accent)]" />
                <span class="text-[8px] truncate w-full text-center">{{ item.file.name }}</span>
              </div>
              <button v-if="!uploadingSplitAttachment" @click="removePendingFile(idx, splitPendingFiles)"
                      class="absolute top-1 right-1 w-4 h-4 rounded bg-black/65 text-white flex items-center justify-center hover:bg-red-500 transition-colors">
                <X class="w-2.5 h-2.5" />
              </button>
              <div v-else class="absolute inset-0 bg-black/50 flex items-center justify-center">
                <div class="w-3.5 h-3.5 rounded-sm bg-white/85 animate-pulse"></div>
              </div>
            </div>
            <span class="text-[11px] font-mono text-[var(--text-muted)] px-1 shrink-0">{{ splitPendingFiles.length }}/10</span>
          </div>

          <!-- Режим записи голосового во втором чате -->
          <div v-if="isSplitRecording" class="surface-composer rounded-xl p-2 flex items-center gap-3">
            <button @click="cancelSplitRecording" title="Отменить запись"
                    class="p-2 rounded-lg text-red-500 hover:bg-red-500/10 transition-colors shrink-0">
              <Trash2 class="w-5 h-5" />
            </button>
            <div class="flex items-center gap-2 flex-1 min-w-0">
              <span class="w-2.5 h-2.5 rounded-full bg-red-500 animate-pulse shrink-0"></span>
              <span class="text-xs font-mono font-semibold tabular-nums text-[var(--text-ink)]">{{ formatDuration(splitRecordingDuration) }}</span>
              <div class="flex items-center gap-1 flex-1 h-6 overflow-hidden px-2">
                <span v-for="i in 12" :key="i" class="rec-wave-bar w-1 bg-[var(--chat-accent)] rounded-sm" :style="{ animationDelay: `${(i % 5) * 0.12}s` }"></span>
              </div>
            </div>
            <button @click="toggleSplitRecording" title="Отправить голосовое"
                    class="bg-[var(--chat-accent)] hover:opacity-90 text-white p-2.5 rounded-lg transition-opacity shrink-0">
              <Send class="w-5 h-5" />
            </button>
          </div>

          <!-- Обычный режим ввода во втором чате -->
          <div v-else class="surface-composer flex items-end gap-1.5 p-1.5 rounded-xl transition-colors">
            <button @click="triggerSplitAttachmentInput" :disabled="uploadingSplitAttachment"
                    class="p-2 rounded-lg transition-colors shrink-0 self-end mb-0.5 hover:bg-[var(--sheet-hover)] text-[var(--text-secondary)]">
              <div v-if="uploadingSplitAttachment" class="w-5 h-5 flex items-center justify-center">
                <div class="w-3.5 h-3.5 rounded-sm bg-[var(--chat-accent)] animate-pulse"></div>
              </div>
              <Paperclip v-else class="w-5 h-5 text-[var(--chat-accent)]" />
            </button>
            <input id="splitAttachmentInput" type="file" multiple class="hidden" accept="image/png,image/jpeg,image/gif,image/webp,video/mp4,video/webm,.pdf,.doc,.docx,.xls,.xlsx,.ppt,.pptx,.txt,.csv,.md,.json,.zip,.rar,.7z,.xml" @change="onSplitAttachmentSelected">

            <button @click.stop="handleToggleSplitStickerPicker"
                    :class="['p-2 rounded-lg transition-colors shrink-0 self-end mb-0.5',
                      isSplitStickerPickerOpen ? 'bg-[var(--chat-accent)]/20 text-[var(--chat-accent)]' : 'hover:bg-[var(--sheet-hover)] text-[var(--text-secondary)]']">
              <Sticker class="w-5 h-5" />
            </button>

            <button @click.stop="isSplitEmojiPickerOpen = !isSplitEmojiPickerOpen; isSplitStickerPickerOpen = false"
                    :class="['p-2 rounded-lg transition-colors shrink-0 self-end mb-0.5',
                      isSplitEmojiPickerOpen ? 'bg-[var(--chat-accent)]/20 text-[var(--chat-accent)]' : 'hover:bg-[var(--sheet-hover)] text-[var(--text-secondary)]']">
              <Smile class="w-5 h-5" />
            </button>

            <textarea v-model="splitMessageInput" @keydown="handleSplitKeydown"
                      placeholder="Написать во второй чат..." rows="1"
                      class="flex-1 min-w-0 bg-transparent border-none px-2 py-2 outline-none text-sm leading-tight placeholder:text-[var(--text-muted)] placeholder:truncate select-text resize-none max-h-32 overflow-y-auto thin-scroll text-[var(--text-ink)]"
                      style="field-sizing: content;"></textarea>

            <button v-if="splitMessageInput.trim() || splitPendingFiles.length > 0" @click="sendSplitMessage" :disabled="uploadingSplitAttachment"
                    class="bg-[var(--chat-accent)] hover:opacity-90 text-white p-2.5 rounded-lg transition-opacity shrink-0 self-end disabled:opacity-50">
              <Send class="w-5 h-5" />
            </button>

            <button v-else @click="toggleSplitRecording"
                    class="bg-[var(--chat-accent)] hover:opacity-90 p-2.5 rounded-lg text-white transition-opacity shrink-0 self-end">
              <Mic class="w-5 h-5" />
            </button>
          </div>
        </div>
      </footer>
    </section>
    </div>

    <!-- МОДАЛКА КОНТАКТОВ -->
    <Transition name="fade">
      <div v-if="isAddContactsOpen" class="fixed inset-0 z-50 flex items-end sm:items-center justify-center p-4">
        <div @click="isAddContactsOpen = false" class="absolute inset-0 bg-black/65"></div>
        <div class="relative surface-sheet w-full sm:max-w-sm rounded-t-xl sm:rounded-xl overflow-hidden">
          <div class="p-5 border-b border-[var(--border-hairline)]">
            <p class="font-bold text-lg">Добавить контакты</p>
            <p class="text-xs text-[var(--text-muted)] mt-0.5">Выбери пользователей</p>
          </div>
          <div class="px-4 pt-3">
            <input v-model="contactSearch" type="text" placeholder="Поиск..." class="w-full surface-subtle border border-[var(--border-hairline)] rounded-lg px-4 py-2.5 text-sm outline-none focus:border-[var(--chat-accent)] select-text text-[var(--text-ink)]">
          </div>
          <div class="max-h-64 overflow-y-auto thin-scroll p-2 mt-2">
            <div v-if="!contactSearch.trim()" class="flex items-center justify-center py-8 opacity-40">
              <p class="text-xs">Введите никнейм для поиска</p>
            </div>
            <div v-else-if="filteredAllUsers.length === 0" class="flex items-center justify-center py-8 opacity-40">
              <p class="text-xs">Никого не найдено</p>
            </div>
            <div v-for="user in filteredAllUsers" :key="user.id" @click="toggleSelectUser(user.id)"
                 class="flex items-center gap-3 px-3 py-2.5 rounded-lg cursor-pointer transition-colors hover:bg-[var(--sheet-hover)]">
              <img v-if="user.avatarUrl" :src="user.avatarUrl" class="w-10 h-10 rounded-lg object-cover shrink-0">
              <div v-else class="w-10 h-10 rounded-lg bg-[var(--chat-accent)] flex items-center justify-center text-sm font-bold shrink-0 text-white">{{ user.username?.[0]?.toUpperCase() }}</div>
              <div class="flex-1 min-w-0">
                <p class="text-sm font-bold truncate">{{ user.emojiPrefix || '' }} {{ user.username }}</p>
                <div class="flex items-center gap-1 mt-0.5">
                  <div :class="['w-1.5 h-1.5 rounded-full', isOnline(user.id) ? 'bg-[var(--status-online)]' : 'bg-[var(--text-muted)]']"></div>
                  <p class="text-xs text-[var(--text-muted)]">{{ isOnline(user.id) ? 'онлайн' : 'оффлайн' }}</p>
                </div>
              </div>
              <div :class="['w-6 h-6 rounded-md border-2 flex items-center justify-center transition-colors shrink-0', selectedUserIds.has(user.id) ? 'bg-[var(--chat-accent)] border-[var(--chat-accent)]' : 'border-[var(--border-strong)]']">
                <svg v-if="selectedUserIds.has(user.id)" viewBox="0 0 16 16" class="w-3.5 h-3.5 fill-white"><path d="M13.5 3.5L6 11L2.5 7.5L1.5 8.5L6 13L14.5 4.5L13.5 3.5Z"/></svg>
              </div>
            </div>
          </div>
          <div class="p-4 border-t border-[var(--border-hairline)] flex gap-3">
            <button @click="isAddContactsOpen = false" class="flex-1 bg-[var(--sheet-subtle)] hover:bg-[var(--sheet-hover)] text-[var(--text-ink)] font-bold py-3 rounded-lg text-sm transition-colors">Отмена</button>
            <button @click="confirmAddContacts" :disabled="selectedUserIds.size === 0 || addingContacts"
                    class="flex-1 bg-[var(--chat-accent)] hover:opacity-90 text-white font-bold py-3 rounded-lg text-sm transition-opacity disabled:opacity-50">
              {{ addingContacts ? 'Добавляем...' : `Добавить${selectedUserIds.size > 0 ? ` (${selectedUserIds.size})` : ''}` }}
            </button>
          </div>
        </div>
      </div>
    </Transition>

    <!-- МОДАЛКА ПАКА -->
    <Transition name="fade">
      <div v-if="stickerPackModal || stickerPackModalLoading" class="fixed inset-0 z-50 flex items-end sm:items-center justify-center p-4">
        <div @click="stickerPackModal = null; stickerPackModalLoading = false" class="absolute inset-0 bg-black/65"></div>
        <div class="relative surface-sheet w-full sm:max-w-sm rounded-t-xl sm:rounded-xl overflow-hidden">
          <div v-if="stickerPackModalLoading" class="p-5 space-y-4 animate-pulse">
            <div class="space-y-2">
              <div class="h-5 w-36 rounded bg-[var(--sheet-subtle)]"></div>
              <div class="h-3 w-24 rounded bg-[var(--sheet-subtle)]"></div>
            </div>
            <div class="grid grid-cols-4 gap-2">
              <div v-for="i in 8" :key="i" class="aspect-square rounded-lg bg-[var(--sheet-subtle)]"></div>
            </div>
          </div>
          <div v-else-if="stickerPackModal">
            <div class="p-5 border-b border-[var(--border-hairline)]">
              <p class="font-bold text-lg">{{ stickerPackModal.name }}</p>
              <p class="text-xs text-[var(--text-muted)] mt-0.5">Автор: {{ stickerPackModal.createdBy }}</p>
            </div>
            <div class="p-3 grid grid-cols-4 gap-2 max-h-56 overflow-y-auto">
              <div v-for="s in stickerPackModal.stickers" :key="s.id" class="aspect-square rounded-lg overflow-hidden bg-[var(--sheet-subtle)] p-1">
                <img :src="s.url" class="w-full h-full object-contain" draggable="false" oncontextmenu="return false">
              </div>
            </div>
            <div class="p-4 border-t border-[var(--border-hairline)]">
              <button @click="togglePackFromModal"
                      :class="['w-full font-bold py-3 rounded-lg text-sm transition-colors', stickerPackModal.isAdded ? 'bg-red-500/10 border border-red-500/20 text-red-500 dark:text-red-400 hover:bg-red-500/20' : 'bg-[var(--chat-accent)] hover:opacity-90 text-white']">
                {{ stickerPackModal.isAdded ? 'Удалить пак' : 'Добавить пак' }}
              </button>
            </div>
          </div>
        </div>
      </div>
    </Transition>

    <!-- МОДАЛКА ПРОФИЛЯ -->
    <Transition name="fade">
      <div v-if="isProfileOpen" class="fixed inset-0 z-50 flex items-end sm:items-center justify-center">
        <div @click="isProfileOpen = false; isEmojiPickerOpen = false" class="absolute inset-0 bg-black/65"></div>
        <div class="relative surface-sheet w-full sm:max-w-sm rounded-t-xl sm:rounded-xl overflow-hidden">
          <div class="h-20 bg-[var(--chat-accent)]"></div>
          <div class="px-6 pb-8">
            <div class="relative -mt-10 mb-3 flex justify-center">
              <div class="relative">
                <div @click="userAvatars.length > 0 ? openAvatarViewer(userAvatars, 0) : triggerFileInput()" class="cursor-pointer">
                  <img v-if="currentAvatar" :src="currentAvatar" class="w-20 h-20 rounded-xl border-4 border-[var(--sheet-bg)] object-cover">
                  <div v-else class="w-20 h-20 rounded-xl border-4 border-[var(--sheet-bg)] bg-[var(--sheet-subtle)] flex items-center justify-center text-2xl font-bold uppercase">{{ auth.user?.username?.[0] }}</div>
                </div>
                <button @click.stop="triggerFileInput" title="Загрузить новый аватар"
                        class="absolute -bottom-1 -right-1 w-7 h-7 rounded-full bg-[var(--chat-accent)] text-white flex items-center justify-center hover:opacity-90 transition-opacity">
                  <Camera class="w-3.5 h-3.5" />
                </button>
                <input id="avatarInput" type="file" class="hidden" accept="image/*" @change="onFileSelected">
              </div>
            </div>
            <!-- Миниатюры всех загруженных аватаров -->
            <div v-if="userAvatars.length > 1" class="flex justify-center gap-1.5 mb-3 overflow-x-auto thin-scroll py-1">
              <img v-for="(av, idx) in userAvatars" :key="av" :src="av" @click="openAvatarViewer(userAvatars, idx)"
                   :class="['w-8 h-8 rounded-lg object-cover cursor-pointer border transition-colors', idx === 0 ? 'border-[var(--chat-accent)] ring-1 ring-[var(--chat-accent)]' : 'border-transparent opacity-70 hover:opacity-100']">
            </div>
            <div class="text-center mb-5"><h3 class="text-xl font-bold">{{ auth.user?.username }}</h3></div>
            <div class="space-y-4">
              <div>
                <label class="text-[10px] font-bold text-[var(--text-muted)] uppercase ml-1 mb-1 block">Никнейм</label>
                <input v-model="newUsername" type="text" placeholder="username" maxlength="32" @input="usernameError = ''"
                       :class="['w-full surface-subtle border rounded-lg px-4 py-3 text-sm outline-none transition-colors select-text text-[var(--text-ink)]', usernameError ? 'border-red-500/70' : 'border-[var(--border-hairline)] focus:border-[var(--chat-accent)]']">
                <p v-if="usernameError" class="text-[10px] text-red-400 ml-1 mt-1">{{ usernameError }}</p>
              </div>
              <div>
                <label class="text-[10px] font-bold text-[var(--text-muted)] uppercase ml-1 mb-1 block">Префикс (символ)</label>
                <div class="flex gap-2">
                  <input v-model="userPrefix" type="text" placeholder="*" maxlength="2" class="flex-1 surface-subtle border border-[var(--border-hairline)] rounded-lg px-4 py-3 text-center text-2xl outline-none focus:border-[var(--chat-accent)] select-text">
                  <button @click.stop="isEmojiPickerOpen = !isEmojiPickerOpen"
                          :class="['px-4 rounded-lg border flex items-center justify-center transition-colors', isEmojiPickerOpen ? 'bg-[var(--chat-accent)]/15 border-[var(--chat-accent)] text-[var(--chat-accent)]' : 'surface-subtle border-[var(--border-hairline)] text-[var(--text-secondary)]']">
                    <Smile class="w-5 h-5" />
                  </button>
                </div>
                <Transition name="picker">
                  <div v-if="isEmojiPickerOpen" class="mt-2 surface-sheet rounded-xl overflow-hidden" @click.stop>
                    <div class="p-2 border-b border-[var(--border-hairline)]">
                      <input v-model="emojiSearch" type="text" placeholder="Поиск..." class="w-full surface-subtle border border-[var(--border-hairline)] rounded-lg px-3 py-2 text-xs outline-none select-text text-[var(--text-ink)]">
                    </div>
                    <div class="max-h-44 overflow-y-auto p-2 space-y-3">
                      <div v-for="cat in filteredProfileEmojis" :key="cat.label">
                        <p class="text-[10px] font-bold text-[var(--text-muted)] uppercase px-1 mb-1">{{ cat.label }}</p>
                        <div class="flex flex-wrap gap-0.5">
                          <button v-for="emoji in cat.emojis" :key="emoji" @click="userPrefix = emoji; isEmojiPickerOpen = false"
                                  :class="['w-9 h-9 flex items-center justify-center rounded-lg text-xl transition-colors', userPrefix === emoji ? 'bg-[var(--chat-accent)]/25 ring-1 ring-[var(--chat-accent)]' : 'hover:bg-[var(--sheet-hover)]']">
                            {{ emoji }}
                          </button>
                        </div>
                      </div>
                    </div>
                  </div>
                </Transition>
              </div>
            </div>
            <div class="mt-4">
              <button v-if="notificationPermission === 'default'" @click="requestNotificationPermission"
                      class="w-full flex items-center justify-center gap-2 py-2.5 rounded-lg bg-[var(--chat-accent)]/15 hover:bg-[var(--chat-accent)]/25 text-[var(--chat-accent)] text-xs font-bold transition-colors">
                <Bell class="w-4 h-4" />
                <span>Включить уведомления</span>
              </button>
              <div v-else-if="notificationPermission === 'granted'"
                   class="w-full flex items-center justify-center gap-2 py-2 rounded-lg bg-[var(--chat-accent)]/10 text-[var(--chat-accent)] text-xs font-medium">
                <Bell class="w-3.5 h-3.5" />
                <span>Уведомления включены</span>
              </div>
              <div v-else
                   class="w-full flex items-center justify-center gap-2 py-2 rounded-lg surface-subtle text-[var(--text-muted)] text-xs">
                <BellOff class="w-3.5 h-3.5" />
                <span>Уведомления запрещены в браузере</span>
              </div>
            </div>
            <div class="mt-4 flex gap-3">
              <button @click="isProfileOpen = false; isEmojiPickerOpen = false" class="flex-1 bg-[var(--sheet-subtle)] hover:bg-[var(--sheet-hover)] text-[var(--text-ink)] font-bold py-3 rounded-lg text-sm transition-colors">Отмена</button>
              <button @click="saveProfile" :disabled="isSaving" class="flex-1 bg-[var(--chat-accent)] hover:opacity-90 text-white font-bold py-3 rounded-lg text-sm transition-opacity disabled:opacity-50">{{ isSaving ? 'Ждем...' : 'Сохранить' }}</button>
            </div>
            <button @click="handleLogout" class="mt-3 w-full flex items-center justify-center gap-2 py-2.5 rounded-lg bg-red-500/10 hover:bg-red-500/20 text-red-500 text-xs font-bold transition-colors">
              <LogOut class="w-4 h-4" />
              <span>Выйти из аккаунта</span>
            </button>
            <div class="mt-3 pt-3 border-t border-[var(--border-hairline)] flex items-center justify-center gap-4 text-[11px] text-[var(--text-muted)]">
              <router-link to="/terms" @click="isProfileOpen = false" class="hover:text-[var(--text-ink)] underline">Оферта</router-link>
              <router-link to="/privacy" @click="isProfileOpen = false" class="hover:text-[var(--text-ink)] underline">Политика данных</router-link>
            </div>
          </div>
        </div>
      </div>
    </Transition>

    <!-- КОНТЕКСТНОЕ МЕНЮ -->
    <Transition name="fade">
      <div v-if="contextMenu" class="fixed inset-0 z-50" @click="closeContextMenu" @contextmenu.prevent="closeContextMenu">
        <!-- Мобильный режим -->
        <div class="md:hidden fixed inset-0 bg-[#F3F1EC]/95 dark:bg-[#141518]/95 flex flex-col items-center justify-center p-4 gap-3">
          <div class="surface-sheet rounded-full px-2.5 py-1.5 flex items-center gap-1 shadow-sm" @click.stop>
            <button v-for="emoji in quickReactions" :key="emoji"
                    @click="chat.addReaction(contextMenu.msg.id, emoji); closeContextMenu()"
                    class="w-9 h-9 flex items-center justify-center rounded-full text-xl hover:bg-[var(--sheet-hover)] transition-colors">
              {{ emoji }}
            </button>
          </div>
          <div class="max-w-xs w-full flex justify-center select-text max-h-56 overflow-y-auto thin-scroll" @click.stop>
            <div class="rounded-xl bg-[var(--sheet-bg)] shadow-sm p-0.5">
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
          <div class="surface-sheet rounded-xl shadow-sm overflow-hidden w-56" @click.stop>
            <button @click="onReplyFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-[var(--text-ink)] hover:bg-[var(--sheet-hover)] transition-colors">
              <CornerUpLeft class="w-4 h-4 shrink-0" />
              Ответить
            </button>
            <button @click="onCopyFromMenu" v-if="contextMenu.msg.content" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-[var(--text-ink)] hover:bg-[var(--sheet-hover)] transition-colors border-t border-[var(--border-hairline)]">
              <Copy class="w-4 h-4 shrink-0" />
              Копировать
            </button>
            <button v-if="contextMenu.msg.userId === auth.user?.id && contextMenu.msg.type === 'Text'" @click="onEditFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-[var(--text-ink)] hover:bg-[var(--sheet-hover)] transition-colors border-t border-[var(--border-hairline)]">
              <Pencil class="w-4 h-4 shrink-0" />
              Изменить
            </button>
            <button v-if="canPinContextMsg" @click="onPinFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-[var(--text-ink)] hover:bg-[var(--sheet-hover)] transition-colors border-t border-[var(--border-hairline)]">
              <Pin class="w-4 h-4 shrink-0" />
              {{ contextMenu.msg.isPinned ? 'Открепить' : 'Закрепить' }}
            </button>
            <button @click="onForwardFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-[var(--text-ink)] hover:bg-[var(--sheet-hover)] transition-colors border-t border-[var(--border-hairline)]">
              <Forward class="w-4 h-4 shrink-0" />
              Переслать
            </button>
            <button @click="onSelectFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-[var(--text-ink)] hover:bg-[var(--sheet-hover)] transition-colors border-t border-[var(--border-hairline)]">
              <svg viewBox="0 0 24 24" class="w-4 h-4 shrink-0" fill="none" stroke="currentColor" stroke-width="2"><path d="M9 11l3 3L22 4"/><path d="M21 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11" stroke-linecap="round" stroke-linejoin="round"/></svg>
              Выбрать
            </button>
            <button v-if="contextMenu.msg.userId === auth.user?.id || (chat.activeChat?.type === 2 && (chat.activeChat?.myRole ?? 0) >= 1)" @click="onDeleteFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-red-500 hover:bg-red-500/10 transition-colors border-t border-[var(--border-hairline)]">
              <Trash2 class="w-4 h-4 shrink-0" />
              Удалить
            </button>
          </div>
        </div>

        <!-- Десктопный режим -->
        <div :style="{ position: 'fixed', left: contextMenu.x + 'px', top: contextMenu.y + 'px' }"
             class="hidden md:flex flex-col gap-1.5" @click.stop>
          <div class="surface-sheet rounded-full px-2 py-1 flex items-center gap-0.5 shadow-sm">
            <button v-for="emoji in quickReactions" :key="emoji"
                    @click="chat.addReaction(contextMenu.msg.id, emoji); closeContextMenu()"
                    class="w-8 h-8 flex items-center justify-center rounded-full text-lg hover:bg-[var(--sheet-hover)] transition-colors">
              {{ emoji }}
            </button>
          </div>
          <div class="surface-sheet rounded-xl shadow-sm overflow-hidden w-48">
            <button @click="onReplyFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-[var(--text-ink)] hover:bg-[var(--sheet-hover)] transition-colors">
              <CornerUpLeft class="w-4 h-4 shrink-0" />
              Ответить
            </button>
            <button @click="onCopyFromMenu" v-if="contextMenu.msg.content" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-[var(--text-ink)] hover:bg-[var(--sheet-hover)] transition-colors border-t border-[var(--border-hairline)]">
              <Copy class="w-4 h-4 shrink-0" />
              Копировать
            </button>
            <button v-if="contextMenu.msg.userId === auth.user?.id && contextMenu.msg.type === 'Text'" @click="onEditFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-[var(--text-ink)] hover:bg-[var(--sheet-hover)] transition-colors border-t border-[var(--border-hairline)]">
              <Pencil class="w-4 h-4 shrink-0" />
              Изменить
            </button>
            <button v-if="canPinContextMsg" @click="onPinFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-[var(--text-ink)] hover:bg-[var(--sheet-hover)] transition-colors border-t border-[var(--border-hairline)]">
              <Pin class="w-4 h-4 shrink-0" />
              {{ contextMenu.msg.isPinned ? 'Открепить' : 'Закрепить' }}
            </button>
            <button @click="onForwardFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-[var(--text-ink)] hover:bg-[var(--sheet-hover)] transition-colors border-t border-[var(--border-hairline)]">
              <Forward class="w-4 h-4 shrink-0" />
              Переслать
            </button>
            <button @click="onSelectFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-[var(--text-ink)] hover:bg-[var(--sheet-hover)] transition-colors border-t border-[var(--border-hairline)]">
              <svg viewBox="0 0 24 24" class="w-4 h-4 shrink-0" fill="none" stroke="currentColor" stroke-width="2"><path d="M9 11l3 3L22 4"/><path d="M21 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11" stroke-linecap="round" stroke-linejoin="round"/></svg>
              Выбрать
            </button>
            <button v-if="contextMenu.msg.userId === auth.user?.id || (chat.activeChat?.type === 2 && (chat.activeChat?.myRole ?? 0) >= 1)" @click="onDeleteFromMenu" class="w-full flex items-center gap-3 px-4 py-2.5 text-sm text-red-500 hover:bg-red-500/10 transition-colors border-t border-[var(--border-hairline)]">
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
             class="surface-sheet rounded-xl shadow-sm p-2 flex gap-1" @click.stop>
          <button v-for="emoji in quickReactions" :key="emoji" @click="sendReaction(emoji)"
                  class="w-10 h-10 flex items-center justify-center rounded-lg text-xl hover:bg-[var(--sheet-hover)] transition-colors">
            {{ emoji }}
          </button>
        </div>
      </div>
    </Transition>

    <!-- МОДАЛКА МЕДИА И ФАЙЛОВ -->
    <Transition name="fade">
      <div v-if="attachmentsModal" @click="attachmentsModal = null" class="fixed inset-0 z-50 bg-black/65 flex items-center justify-center p-4">
        <div @click.stop class="surface-sheet rounded-xl w-full max-w-md max-h-[80vh] flex flex-col overflow-hidden">
          <div class="p-4 border-b border-[var(--border-hairline)] flex items-center justify-between">
            <div>
              <h3 class="font-semibold text-sm">{{ attachmentsModal.chatName }}</h3>
              <div class="flex gap-2 mt-2">
                <button @click="attachmentsModal.tab = 'media'"
                        :class="['px-3 py-1 rounded-lg text-xs font-medium transition-colors', attachmentsModal.tab === 'media' ? 'bg-[var(--chat-accent)] text-white' : 'bg-[var(--sheet-subtle)] text-[var(--text-secondary)]']">
                  Медиа
                </button>
                <button @click="attachmentsModal.tab = 'files'"
                        :class="['px-3 py-1 rounded-lg text-xs font-medium transition-colors', attachmentsModal.tab === 'files' ? 'bg-[var(--chat-accent)] text-white' : 'bg-[var(--sheet-subtle)] text-[var(--text-secondary)]']">
                  Файлы
                </button>
              </div>
            </div>
            <button @click="attachmentsModal = null" class="w-8 h-8 rounded-lg hover:bg-[var(--sheet-hover)] flex items-center justify-center text-[var(--text-muted)]">
              <X class="w-4 h-4" />
            </button>
          </div>
          <div class="flex-1 overflow-y-auto thin-scroll p-3">
            <div v-if="modalAttachmentMessages.length === 0" class="py-12 text-center text-xs text-[var(--text-muted)]">
              {{ attachmentsModal.tab === 'media' ? 'В этом чате пока нет фото и видео' : 'В этом чате пока нет файлов' }}
            </div>
            <div v-else-if="attachmentsModal.tab === 'media'" class="grid grid-cols-4 gap-2">
              <div v-for="m in modalAttachmentMessages" :key="m.id" @click="scrollToMessage(m.id); attachmentsModal = null"
                   class="aspect-square rounded-lg overflow-hidden bg-black/10 cursor-pointer hover:opacity-85 transition-opacity">
                <img v-if="m.type === 'Image' && m.attachmentUrl" :src="getResolvedUrl(m.attachmentUrl)" class="w-full h-full object-cover">
                <div v-else class="w-full h-full flex items-center justify-center text-[var(--text-muted)]">
                  <Video class="w-6 h-6" />
                </div>
              </div>
            </div>
            <div v-else class="space-y-2">
              <div v-for="m in modalAttachmentMessages" :key="m.id" @click="scrollToMessage(m.id); attachmentsModal = null"
                   class="flex items-center gap-3 p-2.5 rounded-lg bg-[var(--sheet-subtle)] hover:bg-[var(--sheet-hover)] cursor-pointer">
                <FileText class="w-5 h-5 text-[var(--chat-accent)] shrink-0" />
                <div class="min-w-0 flex-1">
                  <p class="text-xs font-medium truncate">{{ m.content || 'Файл' }}</p>
                  <p class="text-[10px] text-[var(--text-muted)]">{{ m.username }} · {{ formatTime(m.sentAt) }}</p>
                </div>
              </div>
            </div>
          </div>
        </div>
      </div>
    </Transition>

    <!-- МОДАЛКА ВЫБОРА МИНИАТЮРЫ АВАТАРА (DRAG + ZOOM) -->
    <Transition name="fade">
      <div v-if="avatarCropModal" class="fixed inset-0 z-[60] bg-black/80 flex items-center justify-center p-4">
        <div class="surface-sheet rounded-xl w-full max-w-sm p-5 space-y-4">
          <div class="flex items-center justify-between">
            <h3 class="font-semibold text-sm">Миниатюра аватара</h3>
            <button @click="avatarCropModal = null" class="w-8 h-8 rounded-lg hover:bg-[var(--sheet-hover)] flex items-center justify-center text-[var(--text-muted)]">
              <X class="w-4 h-4" />
            </button>
          </div>
          <div @pointerdown="onCropPointerDown"
               @pointermove="onCropPointerMove"
               @pointerup="onCropPointerUp"
               @pointercancel="onCropPointerUp"
               @wheel.prevent="onCropWheel"
               class="w-60 h-60 mx-auto rounded-xl overflow-hidden bg-black/40 relative cursor-grab active:cursor-grabbing touch-none select-none">
            <img :src="avatarCropModal.url"
                 class="w-full h-full object-cover pointer-events-none"
                 :style="{ transform: `scale(${avatarCropModal.zoom}) translate(${avatarCropModal.offsetX}%, ${avatarCropModal.offsetY}%)` }">
            <div class="absolute inset-0 pointer-events-none rounded-full border-2 border-white/80 shadow-[0_0_0_9999px_rgba(0,0,0,0.45)]"></div>
          </div>
          <div class="flex items-center justify-between px-2">
            <span class="text-xs text-[var(--text-muted)]">Перетащите фото</span>
            <div class="flex items-center gap-1.5">
              <button @click="avatarCropModal.zoom = Math.max(1, +(avatarCropModal.zoom - 0.2).toFixed(2))"
                      class="w-8 h-8 rounded-lg bg-[var(--sheet-subtle)] hover:bg-[var(--sheet-hover)] font-bold text-sm">−</button>
              <span class="text-xs font-mono w-10 text-center">{{ Math.round(avatarCropModal.zoom * 100) }}%</span>
              <button @click="avatarCropModal.zoom = Math.min(3, +(avatarCropModal.zoom + 0.2).toFixed(2))"
                      class="w-8 h-8 rounded-lg bg-[var(--sheet-subtle)] hover:bg-[var(--sheet-hover)] font-bold text-sm">+</button>
            </div>
          </div>
          <div class="flex gap-2">
            <button @click="avatarCropModal = null" class="flex-1 py-2.5 rounded-lg bg-[var(--sheet-subtle)] hover:bg-[var(--sheet-hover)] text-xs font-semibold">Отмена</button>
            <button @click="confirmAvatarCrop" class="flex-1 py-2.5 rounded-lg bg-[var(--chat-accent)] hover:opacity-90 text-white text-xs font-semibold">Сохранить</button>
          </div>
        </div>
      </div>
    </Transition>

    <!-- МОДАЛКА ПРОФИЛЯ СОБЕСЕДНИКА -->
    <Transition name="fade">
      <div v-if="peerProfileModal" @click="peerProfileModal = null" class="fixed inset-0 z-50 bg-black/65 flex items-center justify-center p-4">
        <div @click.stop class="surface-sheet rounded-xl w-full max-w-sm overflow-hidden">
          <div class="h-20 bg-[var(--chat-accent)] relative">
            <button @click="peerProfileModal = null" class="absolute top-3 right-3 w-8 h-8 rounded-full bg-black/25 text-white flex items-center justify-center hover:bg-black/45">
              <X class="w-4 h-4" />
            </button>
          </div>
          <div class="px-6 pb-6">
            <div class="relative -mt-10 mb-3 flex justify-center">
              <div @click="peerProfileModal.avatars.length > 0 && openAvatarViewer(peerProfileModal.avatars, 0)" class="cursor-pointer">
                <img v-if="peerProfileModal.avatarUrl" :src="peerProfileModal.avatarUrl" class="w-20 h-20 rounded-xl border-4 border-[var(--sheet-bg)] object-cover">
                <div v-else class="w-20 h-20 rounded-xl border-4 border-[var(--sheet-bg)] bg-[var(--sheet-subtle)] flex items-center justify-center text-2xl font-bold uppercase">{{ peerProfileModal.username?.[0] }}</div>
              </div>
            </div>
            <div v-if="peerProfileModal.avatars.length > 1" class="flex justify-center gap-1.5 mb-3 overflow-x-auto thin-scroll py-1">
              <img v-for="(av, idx) in peerProfileModal.avatars" :key="av" :src="av" @click="openAvatarViewer(peerProfileModal.avatars, idx)"
                   :class="['w-8 h-8 rounded-lg object-cover cursor-pointer border transition-colors', idx === 0 ? 'border-[var(--chat-accent)] ring-1 ring-[var(--chat-accent)]' : 'border-transparent opacity-70 hover:opacity-100']">
            </div>
            <div class="text-center mb-4">
              <h3 class="text-lg font-bold">{{ peerProfileModal.emojiPrefix }} {{ peerProfileModal.username }}</h3>
              <div class="flex items-center justify-center gap-1.5 text-xs text-[var(--text-muted)] mt-1">
                <span :class="['w-2 h-2 rounded-full', isOnline(peerProfileModal.userId) ? 'bg-[var(--status-online)]' : 'bg-[var(--text-muted)]']"></span>
                <span>{{ isOnline(peerProfileModal.userId) ? 'в сети' : 'не в сети' }}</span>
              </div>
            </div>
            <div class="space-y-2">
              <button @click="openPeerDmFromModal"
                      class="w-full py-2.5 rounded-lg bg-[var(--chat-accent)] hover:opacity-90 text-white text-xs font-semibold flex items-center justify-center gap-2 transition-opacity">
                <MessageSquare class="w-4 h-4" />
                <span>Открыть чат</span>
              </button>
              <button @click="togglePeerContact"
                      :class="['w-full py-2.5 rounded-lg text-xs font-semibold flex items-center justify-center gap-2 transition-colors',
                        isPeerInContacts ? 'bg-red-500/10 hover:bg-red-500/20 text-red-500' : 'bg-[var(--sheet-subtle)] hover:bg-[var(--sheet-hover)] text-[var(--text-ink)]']">
                <UserPlus class="w-4 h-4" />
                <span>{{ isPeerInContacts ? 'Удалить из контактов' : 'Добавить в контакты' }}</span>
              </button>
              <button v-if="peerDmChat" @click="toggleChatMute(peerDmChat.id)"
                      class="w-full py-2.5 rounded-lg bg-[var(--sheet-subtle)] hover:bg-[var(--sheet-hover)] text-xs font-semibold flex items-center justify-center gap-2 transition-colors text-[var(--text-ink)]">
                <BellOff v-if="isChatMuted(peerDmChat.id)" class="w-4 h-4 text-[var(--chat-accent)]" />
                <Bell v-else class="w-4 h-4" />
                <span>{{ isChatMuted(peerDmChat.id) ? 'Включить уведомления' : 'Отключить уведомления' }}</span>
              </button>
            </div>
          </div>
        </div>
      </div>
    </Transition>

    <!-- ПОЛНОЭКРАННЫЙ ПРОСМОТР АВАТАРОВ -->
    <Transition name="fade">
      <div v-if="avatarViewerIndex !== null && viewerAvatars[avatarViewerIndex]" @click="avatarViewerIndex = null"
           class="fixed inset-0 z-[70] bg-black/90 flex items-center justify-center p-4">
        <button @click.stop="avatarViewerIndex = null" class="absolute top-4 right-4 w-10 h-10 rounded-full bg-white/15 text-white flex items-center justify-center hover:bg-white/25">
          <X class="w-5 h-5" />
        </button>
        <button v-if="viewerAvatars.length > 1" @click.stop="avatarViewerIndex = (avatarViewerIndex - 1 + viewerAvatars.length) % viewerAvatars.length"
                class="absolute left-4 w-10 h-10 rounded-full bg-white/15 text-white flex items-center justify-center hover:bg-white/25">
          <ChevronLeft class="w-6 h-6" />
        </button>
        <img :src="viewerAvatars[avatarViewerIndex]" @click.stop class="max-w-full max-h-[85vh] rounded-lg object-contain">
        <button v-if="viewerAvatars.length > 1" @click.stop="avatarViewerIndex = (avatarViewerIndex + 1) % viewerAvatars.length"
                class="absolute right-4 w-10 h-10 rounded-full bg-white/15 text-white flex items-center justify-center hover:bg-white/25">
          <ChevronRight class="w-6 h-6" />
        </button>
        <div v-if="viewerAvatars.length > 1" class="absolute bottom-6 px-3 py-1 rounded-full bg-white/15 text-white text-xs font-mono">
          {{ avatarViewerIndex + 1 }} / {{ viewerAvatars.length }}
        </div>
      </div>
    </Transition>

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
    <Transition name="fade">
      <div v-if="isCreateGroupOpen" @click="isCreateGroupOpen = false" class="fixed inset-0 z-[75] bg-black/65 flex items-center justify-center p-4">
        <div @click.stop class="surface-sheet rounded-xl w-full max-w-md max-h-[85vh] flex flex-col overflow-hidden">
          <div class="p-4 border-b border-[var(--border-hairline)] flex items-center justify-between">
            <h3 class="font-semibold text-sm">Создать группу</h3>
            <button @click="isCreateGroupOpen = false" class="w-8 h-8 rounded-lg hover:bg-[var(--sheet-hover)] flex items-center justify-center text-[var(--text-muted)]">
              <X class="w-4 h-4" />
            </button>
          </div>
          <div class="p-4 space-y-4 overflow-y-auto thin-scroll flex-1">
            <div class="flex items-center gap-3">
              <label class="w-14 h-14 rounded-xl bg-[var(--chat-accent)]/15 text-[var(--chat-accent)] flex items-center justify-center cursor-pointer overflow-hidden shrink-0 border border-[var(--chat-accent)]/30">
                <img v-if="groupAvatarPreview" :src="groupAvatarPreview" class="w-full h-full object-cover">
                <Camera v-else class="w-5 h-5" />
                <input type="file" class="hidden" accept="image/*" @change="onGroupAvatarSelected">
              </label>
              <input v-model="groupName" type="text" placeholder="Название группы..."
                     class="flex-1 surface-subtle border border-[var(--border-hairline)] rounded-lg px-3.5 py-2.5 text-sm outline-none focus:border-[var(--chat-accent)] select-text">
            </div>
            <div>
              <p class="text-[11px] font-bold uppercase tracking-wider text-[var(--text-muted)] mb-2">Участники и права</p>
              <div class="space-y-1.5 max-h-60 overflow-y-auto thin-scroll">
                <div v-for="u in chat.allUsers.filter(x => x.id !== auth.user?.id)" :key="u.id"
                     class="flex items-center gap-2.5 p-2 rounded-lg hover:bg-[var(--sheet-hover)]">
                  <input type="checkbox" :checked="u.id in groupMemberRoles" @change="toggleGroupMember(u.id)"
                         class="w-4 h-4 accent-[var(--chat-accent)] rounded cursor-pointer">
                  <span class="text-sm flex-1 truncate">{{ u.emojiPrefix }} {{ u.username }}</span>
                  <select v-if="u.id in groupMemberRoles" v-model.number="groupMemberRoles[u.id]"
                          class="text-xs surface-subtle border border-[var(--border-hairline)] rounded-md px-2 py-1 outline-none">
                    <option :value="0">Пользователь</option>
                    <option :value="1">Редактор</option>
                    <option :value="2">Админ</option>
                  </select>
                </div>
              </div>
            </div>
          </div>
          <div class="p-4 border-t border-[var(--border-hairline)]">
            <button @click="submitCreateGroup" :disabled="!groupName.trim() || creatingGroup"
                    class="w-full py-2.5 rounded-lg bg-[var(--chat-accent)] hover:opacity-90 text-white text-sm font-semibold transition-opacity disabled:opacity-40">
              {{ creatingGroup ? 'Создание...' : 'Создать группу' }}
            </button>
          </div>
        </div>
      </div>
    </Transition>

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