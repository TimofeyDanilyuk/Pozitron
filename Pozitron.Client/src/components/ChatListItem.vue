<script setup lang="ts">
import { computed } from 'vue';
import { useChatStore, type Chat } from '../store/chat';
import { parseLastMessage } from '../utils/chatFormat';
import {
  Globe,
  Users,
  Pin,
  BellOff,
  ImageIcon,
  Video,
  Mic,
  Sticker,
  FileText,
  Columns2
} from './icons';

const props = defineProps<{
  chatItem: Chat;
  active?: boolean;
  compact?: boolean;
  isMuted?: boolean;
  isOnline?: boolean;
  showContactTag?: boolean;
  showHoverActions?: boolean;
  showSplitButton?: boolean;
}>();

const emit = defineEmits<{
  select: [chat: Chat];
  togglePin: [chatId: string];
  openSplit: [chat: Chat];
}>();

const chat = useChatStore();
const lastMsg = computed(() => parseLastMessage(props.chatItem.lastMessage));
const draftText = computed(() => (!props.active ? (chat.drafts[props.chatItem.id] || '').trim() : ''));
</script>

<template>
  <div @click="emit('select', chatItem)"
       :class="[
         'group relative flex items-center gap-2.5 rounded-lg cursor-pointer transition-colors border',
         compact ? 'px-2.5 py-1.5 shrink-0' : 'px-3 py-2.5',
         active
           ? 'bg-(--chat-accent)/12 border-(--chat-accent)/30 text-(--chat-accent)'
           : 'border-transparent hover:bg-(--sheet-subtle) text-(--text-ink)'
       ]">
    <div class="relative shrink-0">
      <img v-if="chatItem.avatarUrl" :src="chatItem.avatarUrl"
           :class="[compact ? 'w-8 h-8' : 'w-9 h-9', 'rounded-lg object-cover']">
      <div v-else
           :class="[
             compact ? 'w-8 h-8 text-xs' : 'w-9 h-9 text-xs',
             'rounded-lg bg-(--chat-accent)/15 text-(--chat-accent) flex items-center justify-center font-bold'
           ]">
        <Globe v-if="chatItem.type === 0 && !chatItem.isContact" class="w-4 h-4" />
        <Users v-else-if="chatItem.type === 2" class="w-4 h-4" />
        <span v-else>{{ chatItem.name?.[0]?.toUpperCase() || '?' }}</span>
      </div>
      <span v-if="chatItem.unreadCount > 0"
            class="absolute -top-1 -right-1 min-w-4 h-4 px-1 bg-(--chat-accent) text-white text-[10px] font-bold rounded flex items-center justify-center">
        {{ chatItem.unreadCount > 9 ? '9+' : chatItem.unreadCount }}
      </span>
      <span v-else-if="isOnline && chatItem.type === 1"
            class="absolute -bottom-0.5 -right-0.5 w-2.5 h-2.5 rounded-full bg-(--status-online) ring-2 ring-(--sheet-bg)"></span>
    </div>

    <div class="min-w-0 flex-1">
      <div class="flex items-center gap-1">
        <Pin v-if="chatItem.isPinned" class="w-3 h-3 text-(--chat-accent) shrink-0" />
        <p :class="[compact ? 'text-xs font-semibold' : 'text-sm font-medium', 'truncate leading-tight text-(--text-ink)']">
          {{ chatItem.name || 'Чат' }}
        </p>
        <span v-if="showContactTag && chatItem.isContact"
              class="text-[10px] px-1.5 py-0.5 rounded bg-(--chat-accent)/15 text-(--chat-accent) font-medium shrink-0">
          контакт
        </span>
        <BellOff v-if="isMuted" class="w-3 h-3 text-(--text-muted) shrink-0" title="Уведомления отключены" />
      </div>
      <p :class="[compact ? 'text-[11px] leading-tight' : 'text-xs mt-0.5', 'text-(--text-muted) truncate flex items-center gap-1']">
        <template v-if="draftText">
          <span class="text-(--danger) font-medium shrink-0">Черновик:</span>
          <span class="truncate">{{ draftText }}</span>
        </template>
        <template v-else>
          <ImageIcon v-if="lastMsg.icon === 'image'" class="w-3 h-3 shrink-0" />
          <Video v-else-if="lastMsg.icon === 'video'" class="w-3 h-3 shrink-0" />
          <Mic v-else-if="lastMsg.icon === 'voice'" class="w-3 h-3 shrink-0" />
          <Sticker v-else-if="lastMsg.icon === 'sticker'" class="w-3 h-3 shrink-0" />
          <FileText v-else-if="lastMsg.icon === 'file'" class="w-3 h-3 shrink-0" />
          <span class="truncate">{{ lastMsg.label }}</span>
        </template>
      </p>
    </div>

    <div v-if="showHoverActions"
         class="hidden md:flex items-center gap-0.5 shrink-0 opacity-0 group-hover:opacity-100 transition-opacity">
      <button @click.stop="emit('togglePin', chatItem.id)"
              :title="chatItem.isPinned ? 'Открепить чат' : 'Закрепить чат'"
              :class="['w-6 h-6 rounded-md bg-(--sheet-bg) border border-(--border-hairline) flex items-center justify-center transition-colors', chatItem.isPinned ? 'text-(--chat-accent)' : 'text-(--text-muted) hover:text-(--chat-accent)']">
        <Pin class="w-3.5 h-3.5" />
      </button>
      <button v-if="showSplitButton" @click.stop="emit('openSplit', chatItem)" title="Открыть в Split View"
              class="w-6 h-6 rounded-md bg-(--sheet-bg) border border-(--border-hairline) hover:text-(--chat-accent) flex items-center justify-center text-(--text-muted) transition-colors">
        <Columns2 class="w-3.5 h-3.5" />
      </button>
    </div>

    <button v-else-if="showSplitButton" @click.stop="emit('openSplit', chatItem)" title="Split View"
            class="hidden md:flex w-7 h-7 rounded-lg hover:bg-(--sheet-hover) items-center justify-center text-(--text-muted) hover:text-(--chat-accent) shrink-0">
      <Columns2 class="w-4 h-4" />
    </button>
  </div>
</template>
