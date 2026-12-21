<script setup lang="ts">
import { ref, computed, watch } from 'vue';
import { useAuthStore } from '../store/auth';
import { useChatStore, type Chat } from '../store/chat';
import { useBlobCache } from '../composables/useBlobCache';
import { useVoiceRecorder } from '../composables/useVoiceRecorder';
import { useToast } from '../composables/useToast';
import {
  formatTime,
  formatDuration,
  groupMessagesForDisplay,
  compressChatImage,
  appendPendingFiles,
  removePendingFileAt,
  type PendingFile
} from '../utils/chatFormat';
import MessageBubble from './MessageBubble.vue';
import EmojiPicker from './EmojiPicker.vue';
import StickerPicker from './StickerPicker.vue';
import FormattedText from './FormattedText.vue';
import {
  Globe,
  Users,
  ImageIcon,
  FileText,
  Bell,
  BellOff,
  Rows2,
  Columns2,
  X,
  Pin,
  Forward,
  Video,
  Trash2,
  Send,
  Paperclip,
  Sticker,
  Smile,
  Mic
} from './icons';

const props = defineProps<{
  chatObj: Chat;
  splitDirection: 'horizontal' | 'vertical';
  isMuted: boolean;
}>();

const emit = defineEmits<{
  close: [];
  toggleDirection: [];
  toggleMute: [chatId: string];
  openPeerProfile: [chatObj: Chat];
  openAttachments: [chatId: string, chatName: string, tab: 'media' | 'files'];
  openAvatarViewer: [list: string[], index: number];
  stickerClick: [packId: string];
}>();

const auth = useAuthStore();
const chat = useChatStore();
const { resolveUrl, getResolvedUrl } = useBlobCache();
const { showToast } = useToast();

const messageInput = ref('');
const isEmojiPickerOpen = ref(false);
const isStickerPickerOpen = ref(false);
const uploadingAttachment = ref(false);
const pendingFiles = ref<PendingFile[]>([]);

const messages = computed(() => chat.messages[props.chatObj.id] || []);
const groupedMessages = computed(() => groupMessagesForDisplay(messages.value));

const latestPinned = computed(() => {
  const pinned = messages.value.filter(m => m.isPinned);
  const cached = pinned[pinned.length - 1];
  if (cached) return { id: cached.id, content: cached.content || 'Вложение' };
  return props.chatObj.pinnedMessage ?? null;
});

watch(
  () => messages.value.length,
  () => {
    for (const msg of messages.value) {
      if (msg.attachmentUrl) resolveUrl(msg.attachmentUrl);
    }
  },
  { immediate: true }
);

watch(
  () => props.chatObj.id,
  () => {
    pendingFiles.value.forEach(item => URL.revokeObjectURL(item.previewUrl));
    pendingFiles.value = [];
    messageInput.value = '';
    isEmojiPickerOpen.value = false;
    isStickerPickerOpen.value = false;
  }
);

const sendSplitMessage = async () => {
  if (uploadingAttachment.value) return;
  if (!messageInput.value.trim() && pendingFiles.value.length === 0) return;

  const filesToSend = [...pendingFiles.value];
  if (filesToSend.length > 0) {
    uploadingAttachment.value = true;
    try {
      const prepared = await Promise.all(filesToSend.map(item => compressChatImage(item.file)));
      await Promise.all(prepared.map(file => chat.uploadAttachment(file, props.chatObj.id)));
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
    await chat.sendMessage(text, props.chatObj.id);
  }
};

const handleKeydown = (e: KeyboardEvent) => {
  if (e.key === 'Enter' && !e.shiftKey) {
    e.preventDefault();
    sendSplitMessage();
  }
};

const handleSendSticker = async (stickerId: string) => {
  await chat.sendSticker(stickerId, props.chatObj.id);
  isStickerPickerOpen.value = false;
};

const handleToggleStickerPicker = async () => {
  isStickerPickerOpen.value = !isStickerPickerOpen.value;
  isEmojiPickerOpen.value = false;
  if (isStickerPickerOpen.value && !chat.stickerPacksLoaded) await chat.loadMyPacks();
};

const triggerAttachmentInput = () => document.getElementById('splitAttachmentInput')?.click();
const onAttachmentSelected = (event: Event) => {
  const target = event.target as HTMLInputElement;
  if (!appendPendingFiles(target.files, pendingFiles.value, 10)) {
    showToast('Можно прикрепить максимум 10 файлов', 'error');
  }
  target.value = '';
};

const {
  isRecording,
  recordingDuration,
  toggleRecording,
  cancelRecording
} = useVoiceRecorder(async (file) => {
  uploadingAttachment.value = true;
  try {
    await chat.uploadAttachment(file, props.chatObj.id);
  } finally {
    uploadingAttachment.value = false;
  }
});
</script>

<template>
  <section class="hidden md:flex flex-1 flex-col surface-sheet rounded-xl relative overflow-hidden min-w-0 min-h-0">
    <header class="px-4 py-3 border-b border-(--border-hairline) flex items-center justify-between shrink-0">
      <div @click="emit('openPeerProfile', chatObj)"
           :class="['flex items-center gap-2 min-w-0', (chatObj.type === 1 || chatObj.type === 2) ? 'cursor-pointer hover:opacity-85 transition-opacity' : '']">
        <img v-if="chatObj.avatarUrl" :src="chatObj.avatarUrl" class="w-8 h-8 rounded-lg object-cover shrink-0">
        <div v-else class="w-8 h-8 rounded-lg bg-(--sheet-subtle) flex items-center justify-center text-sm shrink-0">
          <Globe v-if="chatObj.type === 0" class="w-4 h-4 text-(--text-secondary)" />
          <Users v-else-if="chatObj.type === 2" class="w-4 h-4 text-(--chat-accent)" />
          <span v-else>{{ chatObj.name?.[0]?.toUpperCase() }}</span>
        </div>
        <p class="font-bold text-sm truncate">{{ chatObj.name || 'Чат' }}</p>
      </div>

      <div class="flex items-center gap-1.5">
        <button @click="emit('openAttachments', chatObj.id, chatObj.name || 'Чат', 'media')" title="Медиа"
                class="hidden sm:flex items-center gap-1 px-2 py-1 rounded-lg bg-(--sheet-subtle) hover:bg-(--sheet-hover) text-xs text-(--text-secondary) transition-colors">
          <ImageIcon class="w-3.5 h-3.5" />
        </button>
        <button @click="emit('openAttachments', chatObj.id, chatObj.name || 'Чат', 'files')" title="Файлы"
                class="hidden sm:flex items-center gap-1 px-2 py-1 rounded-lg bg-(--sheet-subtle) hover:bg-(--sheet-hover) text-xs text-(--text-secondary) transition-colors">
          <FileText class="w-3.5 h-3.5" />
        </button>
        <button @click="emit('toggleMute', chatObj.id)" :title="isMuted ? 'Включить уведомления' : 'Отключить уведомления'"
                :class="['w-8 h-8 rounded-lg flex items-center justify-center transition-colors',
                  isMuted ? 'bg-(--chat-accent)/20 text-(--chat-accent)' : 'hover:bg-(--sheet-hover) text-(--text-secondary)']">
          <BellOff v-if="isMuted" class="w-4 h-4" />
          <Bell v-else class="w-4 h-4" />
        </button>
        <button @click="emit('toggleDirection')" :title="splitDirection === 'horizontal' ? 'Расположить друг над другом' : 'Расположить рядом'"
                class="w-8 h-8 rounded-lg hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-secondary) transition-colors">
          <Rows2 v-if="splitDirection === 'horizontal'" class="w-4 h-4" />
          <Columns2 v-else class="w-4 h-4" />
        </button>
        <button @click="emit('close')" title="Закрыть второй чат"
                class="w-8 h-8 rounded-lg hover:bg-red-500/10 flex items-center justify-center text-(--text-muted) hover:text-red-500 transition-colors">
          <X class="w-4 h-4" />
        </button>
      </div>
    </header>

    <div v-if="latestPinned"
         class="px-4 py-2 border-b border-(--border-hairline) bg-(--chat-accent)/6 flex items-center gap-2.5 shrink-0">
      <Pin class="w-3.5 h-3.5 text-(--chat-accent) shrink-0" />
      <div class="min-w-0 flex-1">
        <p class="text-[11px] font-semibold text-(--chat-accent) leading-tight">Закреплённое сообщение</p>
        <p class="text-xs text-(--text-secondary) truncate leading-tight">{{ latestPinned.content || 'Вложение' }}</p>
      </div>
      <button @click.stop="chat.togglePinMessage(latestPinned.id, chatObj.id)" title="Открепить"
              class="w-6 h-6 rounded-lg hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-muted) hover:text-(--text-ink) shrink-0">
        <X class="w-3.5 h-3.5" />
      </button>
    </div>

    <div class="flex-1 px-3 sm:px-5 py-4 overflow-y-auto thin-scroll space-y-3 select-text">
      <div v-if="messages.length === 0" class="flex justify-center pt-10 text-(--text-muted) opacity-60">
        <p class="text-sm">Сообщений пока нет</p>
      </div>
      <template v-for="item in groupedMessages" :key="item.id">
        <div v-if="item.kind === 'album'"
             :class="['flex gap-2 items-start transition-colors rounded-xl px-1', item.primary.userId === auth.user?.id ? 'flex-row-reverse' : '']">
          <img v-if="item.primary.avatarUrl" :src="item.primary.avatarUrl" class="w-7 h-7 rounded-lg object-cover shrink-0 mt-4.5">
          <div v-else class="w-7 h-7 rounded-lg bg-(--chat-accent) flex items-center justify-center text-xs font-bold shrink-0 mt-4.5 text-white">{{ item.primary.username?.[0]?.toUpperCase() }}</div>
          <div :class="['flex flex-col gap-0.5 max-w-xs sm:max-w-sm', item.primary.userId === auth.user?.id ? 'items-end' : 'items-start']">
            <span class="text-[10px] leading-4 text-(--text-muted) px-1">{{ item.primary.emojiPrefix }} {{ item.primary.username }} · {{ formatTime(item.primary.sentAt) }}</span>
            <div class="grid grid-cols-2 gap-1 p-1.5 rounded-xl border border-(--border-hairline) bg-(--sheet-subtle)">
              <div v-for="(m, mIdx) in item.items" :key="m.id"
                   @click="m.type === 'Image' ? emit('openAvatarViewer', item.items.filter((x) => x.type === 'Image').map((x) => getResolvedUrl(x.attachmentUrl)), item.items.filter((x) => x.type === 'Image').findIndex((x) => x.id === m.id)) : null"
                   :class="['rounded-lg overflow-hidden bg-black/10 cursor-pointer', item.items.length % 2 === 1 && mIdx === 0 ? 'col-span-2 aspect-16/10' : 'aspect-square']">
                <img v-if="m.type === 'Image'" :src="getResolvedUrl(m.attachmentUrl)" class="w-full h-full object-cover" loading="lazy">
                <video v-else :src="getResolvedUrl(m.attachmentUrl)" controls class="w-full h-full object-cover"></video>
              </div>
            </div>
          </div>
        </div>

        <div v-else-if="item.kind === 'forwarded'"
             :class="['flex gap-2 items-start transition-colors rounded-xl px-1', item.primary.userId === auth.user?.id ? 'flex-row-reverse' : '']">
          <img v-if="item.primary.avatarUrl" :src="item.primary.avatarUrl" class="w-7 h-7 rounded-lg object-cover shrink-0 mt-4.5">
          <div v-else class="w-7 h-7 rounded-lg bg-(--chat-accent) flex items-center justify-center text-xs font-bold shrink-0 mt-4.5 text-white">{{ item.primary.username?.[0]?.toUpperCase() }}</div>
          <div :class="['flex flex-col gap-0.5 max-w-xs sm:max-w-sm', item.primary.userId === auth.user?.id ? 'items-end' : 'items-start']">
            <span class="text-[10px] leading-4 text-(--text-muted) px-1">{{ item.primary.emojiPrefix }} {{ item.primary.username }} · {{ formatTime(item.primary.sentAt) }}</span>
            <div class="px-3.5 py-2.5 rounded-xl border border-(--chat-accent)/30 bg-(--own-msg-bg) space-y-1.5">
              <div class="flex items-center gap-1.5 text-[11px] font-semibold text-(--chat-accent)">
                <Forward class="w-3.5 h-3.5 shrink-0" />
                <span>Переслано от {{ item.author }}</span>
              </div>
              <div v-for="sub in item.items" :key="sub.msg.id"
                   class="px-2.5 py-1.5 rounded-lg bg-(--sheet-subtle) border border-(--border-hairline) text-sm">
                <FormattedText :text="sub.body" />
              </div>
            </div>
          </div>
        </div>

        <div v-else-if="item.msg.type === 'System'" class="flex justify-center my-2 px-2">
          <span class="px-3 py-1 rounded-full text-[11px] text-(--text-secondary) bg-(--sheet-subtle) border border-(--border-hairline) text-center max-w-sm">
            {{ item.msg.content }}
          </span>
        </div>

        <div v-else :class="['flex gap-2 items-start transition-colors rounded-xl px-1', item.msg.userId === auth.user?.id ? 'flex-row-reverse' : '']">
          <img v-if="item.msg.avatarUrl" :src="item.msg.avatarUrl" class="w-7 h-7 rounded-lg object-cover shrink-0 mt-4.5">
          <div v-else class="w-7 h-7 rounded-lg bg-(--chat-accent) flex items-center justify-center text-xs font-bold shrink-0 mt-4.5 text-white">{{ item.msg.username?.[0]?.toUpperCase() }}</div>
          <div :class="['flex flex-col gap-0.5 max-w-xs sm:max-w-sm', item.msg.userId === auth.user?.id ? 'items-end' : 'items-start']">
            <span class="text-[10px] leading-4 text-(--text-muted) px-1">{{ item.msg.emojiPrefix }} {{ item.msg.username }} · {{ formatTime(item.msg.sentAt) }}</span>
            <MessageBubble
              :msg="item.msg"
              :is-own="item.msg.userId === auth.user?.id"
              :on-sticker-click="(id) => emit('stickerClick', id)"
              :on-reply="(m) => chat.setReply(m)"
              :on-react="() => {}"
              :scroll-to-message="() => {}"
              :add-reaction="(id, emoji) => chat.addReaction(id, emoji)"
              :current-user-id="auth.user?.id || ''"
            />
          </div>
        </div>
      </template>
    </div>

    <footer class="px-3 pb-3 pt-1 z-10 shrink-0 relative">
      <div class="relative">
        <Transition name="picker">
          <StickerPicker v-if="isStickerPickerOpen" @send-sticker="handleSendSticker" @close="isStickerPickerOpen = false" />
        </Transition>
        <Transition name="picker">
          <EmojiPicker v-if="isEmojiPickerOpen" class="mb-2" @select="(e) => { messageInput += e; isEmojiPickerOpen = false; }" />
        </Transition>

        <div v-if="pendingFiles.length > 0" class="mb-2 flex items-center gap-2 overflow-x-auto thin-scroll pb-1">
          <div v-for="(item, idx) in pendingFiles" :key="item.previewUrl"
               class="relative w-14 h-14 rounded-lg overflow-hidden shrink-0 border border-(--border-hairline) bg-(--sheet-subtle)">
            <img v-if="item.isImage" :src="item.previewUrl" class="w-full h-full object-cover">
            <div v-else-if="item.isVideo" class="w-full h-full flex items-center justify-center text-(--text-muted)">
              <Video class="w-5 h-5" />
            </div>
            <div v-else class="w-full h-full flex flex-col items-center justify-center gap-0.5 px-1 text-(--text-secondary)">
              <FileText class="w-4 h-4 text-(--chat-accent)" />
              <span class="text-[8px] truncate w-full text-center">{{ item.file.name }}</span>
            </div>
            <button v-if="!uploadingAttachment" @click="removePendingFileAt(idx, pendingFiles)"
                    class="absolute top-1 right-1 w-4 h-4 rounded bg-black/65 text-white flex items-center justify-center hover:bg-red-500 transition-colors">
              <X class="w-2.5 h-2.5" />
            </button>
            <div v-else class="absolute inset-0 bg-black/50 flex items-center justify-center">
              <div class="w-3.5 h-3.5 rounded-sm bg-white/85 animate-pulse"></div>
            </div>
          </div>
          <span class="text-[11px] font-mono text-(--text-muted) px-1 shrink-0">{{ pendingFiles.length }}/10</span>
        </div>

        <div v-if="isRecording" class="surface-composer rounded-xl p-2 flex items-center gap-3">
          <button @click="cancelRecording" title="Отменить запись"
                  class="p-2 rounded-lg text-red-500 hover:bg-red-500/10 transition-colors shrink-0">
            <Trash2 class="w-5 h-5" />
          </button>
          <div class="flex items-center gap-2 flex-1 min-w-0">
            <span class="w-2.5 h-2.5 rounded-full bg-red-500 animate-pulse shrink-0"></span>
            <span class="text-xs font-mono font-semibold tabular-nums text-(--text-ink)">{{ formatDuration(recordingDuration) }}</span>
            <div class="flex items-center gap-1 flex-1 h-6 overflow-hidden px-2">
              <span v-for="i in 12" :key="i" class="rec-wave-bar w-1 bg-(--chat-accent) rounded-sm" :style="{ animationDelay: `${(i % 5) * 0.12}s` }"></span>
            </div>
          </div>
          <button @click="toggleRecording" title="Отправить голосовое"
                  class="bg-(--chat-accent) hover:opacity-90 text-white p-2.5 rounded-lg transition-opacity shrink-0">
            <Send class="w-5 h-5" />
          </button>
        </div>

        <div v-else class="surface-composer flex items-end gap-1.5 p-1.5 rounded-xl transition-colors">
          <button @click="triggerAttachmentInput" :disabled="uploadingAttachment"
                  class="p-2 rounded-lg transition-colors shrink-0 self-end mb-0.5 hover:bg-(--sheet-hover) text-(--text-secondary)">
            <div v-if="uploadingAttachment" class="w-5 h-5 flex items-center justify-center">
              <div class="w-3.5 h-3.5 rounded-sm bg-(--chat-accent) animate-pulse"></div>
            </div>
            <Paperclip v-else class="w-5 h-5 text-(--chat-accent)" />
          </button>
          <input id="splitAttachmentInput" type="file" multiple class="hidden" accept="image/png,image/jpeg,image/gif,image/webp,video/mp4,video/webm,.pdf,.doc,.docx,.xls,.xlsx,.ppt,.pptx,.txt,.csv,.md,.json,.zip,.rar,.7z,.xml" @change="onAttachmentSelected">

          <button @click.stop="handleToggleStickerPicker"
                  :class="['p-2 rounded-lg transition-colors shrink-0 self-end mb-0.5',
                    isStickerPickerOpen ? 'bg-(--chat-accent)/20 text-(--chat-accent)' : 'hover:bg-(--sheet-hover) text-(--text-secondary)']">
            <Sticker class="w-5 h-5" />
          </button>

          <button @click.stop="isEmojiPickerOpen = !isEmojiPickerOpen; isStickerPickerOpen = false"
                  :class="['p-2 rounded-lg transition-colors shrink-0 self-end mb-0.5',
                    isEmojiPickerOpen ? 'bg-(--chat-accent)/20 text-(--chat-accent)' : 'hover:bg-(--sheet-hover) text-(--text-secondary)']">
            <Smile class="w-5 h-5" />
          </button>

          <textarea v-model="messageInput" @keydown="handleKeydown"
                    placeholder="Написать во второй чат..." rows="1"
                    class="flex-1 min-w-0 bg-transparent border-none px-2 py-2 outline-none text-sm leading-tight placeholder:text-(--text-muted) placeholder:truncate select-text resize-none max-h-32 overflow-y-auto thin-scroll text-(--text-ink)"
                    style="field-sizing: content;"></textarea>

          <button v-if="messageInput.trim() || pendingFiles.length > 0" @click="sendSplitMessage" :disabled="uploadingAttachment"
                  class="bg-(--chat-accent) hover:opacity-90 text-white p-2.5 rounded-lg transition-opacity shrink-0 self-end disabled:opacity-50">
            <Send class="w-5 h-5" />
          </button>

          <button v-else @click="toggleRecording"
                  class="bg-(--chat-accent) hover:opacity-90 p-2.5 rounded-lg text-white transition-opacity shrink-0 self-end">
            <Mic class="w-5 h-5" />
          </button>
        </div>
      </div>
    </footer>
  </section>
</template>
