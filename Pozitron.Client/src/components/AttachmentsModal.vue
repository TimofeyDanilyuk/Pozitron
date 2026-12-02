<script setup lang="ts">
import { computed } from 'vue';
import { useChatStore } from '../store/chat';
import { useBlobCache } from '../composables/useBlobCache';
import { X, Video, FileText } from './icons';

export interface AttachmentsModalState {
  chatId: string;
  chatName: string;
  tab: 'media' | 'files';
}

const props = defineProps<{
  modal: AttachmentsModalState | null;
}>();

const emit = defineEmits<{
  close: [];
  switchTab: [tab: 'media' | 'files'];
  jumpToMessage: [messageId: string];
}>();

const chat = useChatStore();
const { getResolvedUrl } = useBlobCache();

const items = computed(() => {
  if (!props.modal) return [];
  const msgs = chat.messages[props.modal.chatId] || [];
  if (props.modal.tab === 'media') {
    return msgs.filter(m => m.type === 'Image' || m.type === 'Video');
  }
  return msgs.filter(m => m.attachmentUrl && m.type !== 'Image' && m.type !== 'Video' && m.type !== 'Voice');
});

const formatTime = (dateStr: string) =>
  new Date(dateStr).toLocaleTimeString('ru-RU', { hour: '2-digit', minute: '2-digit' });
</script>

<template>
  <Transition name="fade">
    <div v-if="modal" @click="emit('close')" class="fixed inset-0 z-50 bg-black/65 flex items-center justify-center p-4">
      <div @click.stop class="surface-sheet border border-(--border-hairline) rounded-xl w-full max-w-md max-h-[80vh] flex flex-col overflow-hidden">
        <div class="p-4 border-b border-(--border-hairline) flex items-center justify-between">
          <div>
            <h3 class="font-semibold text-sm text-(--text-ink)">{{ modal.chatName }}</h3>
            <div class="flex gap-2 mt-2">
              <button @click="emit('switchTab', 'media')"
                      :class="['px-3 py-1 rounded-lg text-xs font-medium transition-colors', modal.tab === 'media' ? 'bg-(--chat-accent) text-white' : 'bg-(--sheet-subtle) text-(--text-secondary)']">
                Медиа
              </button>
              <button @click="emit('switchTab', 'files')"
                      :class="['px-3 py-1 rounded-lg text-xs font-medium transition-colors', modal.tab === 'files' ? 'bg-(--chat-accent) text-white' : 'bg-(--sheet-subtle) text-(--text-secondary)']">
                Файлы
              </button>
            </div>
          </div>
          <button @click="emit('close')" class="w-8 h-8 rounded-lg hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-muted)">
            <X class="w-4 h-4" />
          </button>
        </div>

        <div class="flex-1 overflow-y-auto thin-scroll p-3">
          <div v-if="items.length === 0" class="py-12 text-center text-xs text-(--text-muted)">
            {{ modal.tab === 'media' ? 'В этом чате пока нет фото и видео' : 'В этом чате пока нет файлов' }}
          </div>
          <div v-else-if="modal.tab === 'media'" class="grid grid-cols-4 gap-2">
            <div v-for="m in items" :key="m.id" @click="emit('jumpToMessage', m.id); emit('close')"
                 class="aspect-square rounded-lg overflow-hidden bg-black/10 cursor-pointer hover:opacity-85 transition-opacity">
              <img v-if="m.type === 'Image' && m.attachmentUrl" :src="getResolvedUrl(m.attachmentUrl)" class="w-full h-full object-cover">
              <div v-else class="w-full h-full flex items-center justify-center text-(--text-muted)">
                <Video class="w-6 h-6" />
              </div>
            </div>
          </div>
          <div v-else class="space-y-2">
            <div v-for="m in items" :key="m.id" @click="emit('jumpToMessage', m.id); emit('close')"
                 class="flex items-center gap-3 p-2.5 rounded-lg bg-(--sheet-subtle) hover:bg-(--sheet-hover) cursor-pointer">
              <FileText class="w-5 h-5 text-(--chat-accent) shrink-0" />
              <div class="min-w-0 flex-1">
                <p class="text-xs font-medium truncate text-(--text-ink)">{{ m.content || 'Файл' }}</p>
                <p class="text-[10px] text-(--text-muted)">{{ m.username }} · {{ formatTime(m.sentAt) }}</p>
              </div>
            </div>
          </div>
        </div>
      </div>
    </div>
  </Transition>
</template>
