<script setup lang="ts">
import { ref, computed } from 'vue';
import { Forward, CornerUpLeft, FileText, ArrowDown } from './icons';
import AudioPlayer from './AudioPlayer.vue';
import MediaViewer from './MediaViewer.vue';
import FormattedText from './FormattedText.vue';
import { useBlobCache } from '../composables/useBlobCache';
import type { Message } from '../store/chat';

const props = defineProps<{
  msg: Message;
  isOwn: boolean;
  onStickerClick: (packId: string) => void;
  onReply: (msg: Message) => void;
  onReact: (msgId: string) => void;
  scrollToMessage: (msgId: string) => void;
  addReaction: (msgId: string, emoji: string) => void;
  currentUserId: string;
}>();

const { getResolvedUrl } = useBlobCache();

const viewer = ref<{ url: string; type: 'Image' | 'Video' } | null>(null);
const openMedia = (url: string, type: 'Image' | 'Video') => {
  viewer.value = { url, type };
};

const forwardedData = computed(() => {
  const text = props.msg.content || '';
  const match = text.match(/^(?:↪\s*)?Переслано от ([^:\n]+):\n([\s\S]*)$/);
  if (!match) return null;
  return { author: match[1]!.trim(), body: match[2]!.trim() };
});
</script>

<template>
  <div class="relative w-full">
    <!-- Превью ответа -->
    <div v-if="msg.replyToUsername"
         @click="msg.replyToMessageId && scrollToMessage(msg.replyToMessageId)"
         class="mb-1.5 px-3 py-1.5 rounded-lg text-xs opacity-85 max-w-full cursor-pointer hover:opacity-100 transition-opacity flex items-center gap-2 border border-hairline"
         :style="{
           background: isOwn ? 'rgba(var(--chat-accent-rgb), 0.12)' : 'var(--sheet-subtle)'
         }">
      <CornerUpLeft class="w-3.5 h-3.5 shrink-0" style="color: var(--chat-accent)" />
      <div class="min-w-0">
        <p class="font-semibold truncate text-[11.5px]" style="color: var(--chat-accent)">{{ msg.replyToUsername }}</p>
        <p class="truncate text-dim text-[11px]">{{ msg.replyToContent }}</p>
      </div>
    </div>

    <!-- Стикер -->
    <div v-if="msg.type === 'Sticker' && msg.attachmentUrl"
         @click="msg.packId && onStickerClick(msg.packId)"
         class="cursor-pointer relative inline-block">
      <img :src="msg.attachmentUrl" class="w-32 h-32 object-contain rounded-xl" draggable="false" oncontextmenu="return false">
      <span v-if="isOwn" class="absolute bottom-1 right-1 opacity-80" style="color: var(--chat-accent)">
        <svg v-if="!msg.isRead" viewBox="0 0 24 24" class="w-3.5 h-3.5 fill-none stroke-current stroke-2"><path d="M4 12L9 17L20 6" stroke-linecap="round" stroke-linejoin="round"/></svg>
        <svg v-else viewBox="0 0 24 24" class="w-4 h-3.5 fill-none stroke-current stroke-2"><path d="M2 12L7 17L18 6" stroke-linecap="round" stroke-linejoin="round"/><path d="M8 12L13 17L24 6" stroke-linecap="round" stroke-linejoin="round"/></svg>
      </span>
    </div>

    <!-- Изображение -->
    <div v-else-if="msg.type === 'Image' && msg.attachmentUrl"
         :class="['relative inline-block overflow-hidden', msg.content && msg.content !== 'Изображение' ? 'rounded-xl border max-w-xs' : '']"
         :style="msg.content && msg.content !== 'Изображение' ? (isOwn ? {
           background: 'var(--own-msg-bg)',
           borderColor: 'rgba(var(--chat-accent-rgb), 0.25)',
           color: 'var(--text-ink)'
         } : {
           background: 'var(--sheet-subtle)',
           borderColor: 'var(--border-hairline)',
           color: 'var(--text-ink)'
         }) : undefined">
      <div class="relative">
        <img v-if="getResolvedUrl(msg.attachmentUrl)"
             :src="getResolvedUrl(msg.attachmentUrl)"
             :class="['max-w-xs object-cover cursor-pointer block', msg.content && msg.content !== 'Изображение' ? 'w-full' : 'rounded-xl border border-hairline']"
             draggable="false" oncontextmenu="return false"
             @click="openMedia(getResolvedUrl(msg.attachmentUrl), 'Image')">
        <div v-else class="w-48 h-32 surface-subtle animate-pulse" :class="msg.content && msg.content !== 'Изображение' ? '' : 'rounded-xl'"></div>
        <span v-if="isOwn && !(msg.content && msg.content !== 'Изображение')" class="absolute bottom-1.5 right-1.5 bg-black/55 rounded-full px-1 py-0.5" style="color: var(--chat-accent)">
          <svg v-if="!msg.isRead" viewBox="0 0 24 24" class="w-3.5 h-3.5 fill-none stroke-white/80 stroke-2"><path d="M4 12L9 17L20 6" stroke-linecap="round" stroke-linejoin="round"/></svg>
          <svg v-else viewBox="0 0 24 24" class="w-4 h-3.5 fill-none stroke-current stroke-2"><path d="M2 12L7 17L18 6" stroke-linecap="round" stroke-linejoin="round"/><path d="M8 12L13 17L24 6" stroke-linecap="round" stroke-linejoin="round"/></svg>
        </span>
      </div>
      <div v-if="msg.content && msg.content !== 'Изображение'" class="px-3 py-2 text-sm flex items-end justify-between gap-2">
        <div class="min-w-0 wrap-break-word"><FormattedText :text="msg.content" /></div>
        <span v-if="isOwn" class="inline-flex items-center shrink-0 opacity-90" style="color: var(--chat-accent)">
          <svg v-if="!msg.isRead" viewBox="0 0 24 24" class="w-3.5 h-3.5 fill-none stroke-current stroke-2"><path d="M4 12L9 17L20 6" stroke-linecap="round" stroke-linejoin="round"/></svg>
          <svg v-else viewBox="0 0 24 24" class="w-4 h-3.5 fill-none stroke-current stroke-2"><path d="M2 12L7 17L18 6" stroke-linecap="round" stroke-linejoin="round"/><path d="M8 12L13 17L24 6" stroke-linecap="round" stroke-linejoin="round"/></svg>
        </span>
      </div>
    </div>

    <!-- Видео -->
    <div v-else-if="msg.type === 'Video' && msg.attachmentUrl"
         :class="['relative inline-block overflow-hidden', msg.content && msg.content !== 'Видео' ? 'rounded-xl border max-w-xs' : '']"
         :style="msg.content && msg.content !== 'Видео' ? (isOwn ? {
           background: 'var(--own-msg-bg)',
           borderColor: 'rgba(var(--chat-accent-rgb), 0.25)',
           color: 'var(--text-ink)'
         } : {
           background: 'var(--sheet-subtle)',
           borderColor: 'var(--border-hairline)',
           color: 'var(--text-ink)'
         }) : undefined">
      <div v-if="getResolvedUrl(msg.attachmentUrl)"
           class="relative max-w-xs cursor-pointer group"
           @click="openMedia(getResolvedUrl(msg.attachmentUrl), 'Video')">
        <video :src="getResolvedUrl(msg.attachmentUrl)"
               :class="['max-w-xs pointer-events-none block', msg.content && msg.content !== 'Видео' ? 'w-full' : 'rounded-xl border border-hairline']"></video>
        <div :class="['absolute inset-0 flex items-center justify-center bg-black/35 group-hover:bg-black/45 transition-colors', msg.content && msg.content !== 'Видео' ? '' : 'rounded-xl']">
          <div class="w-11 h-11 rounded-full bg-black/60 flex items-center justify-center text-white">
            <svg viewBox="0 0 24 24" class="w-5 h-5 fill-white ml-0.5"><path d="M8 5v14l11-7z"/></svg>
          </div>
        </div>
      </div>
      <div v-else class="w-48 h-32 surface-subtle animate-pulse" :class="msg.content && msg.content !== 'Видео' ? '' : 'rounded-xl'"></div>
      <div v-if="msg.content && msg.content !== 'Видео'" class="px-3 py-2 text-sm flex items-end justify-between gap-2">
        <div class="min-w-0 wrap-break-word"><FormattedText :text="msg.content" /></div>
        <span v-if="isOwn" class="inline-flex items-center shrink-0 opacity-90" style="color: var(--chat-accent)">
          <svg v-if="!msg.isRead" viewBox="0 0 24 24" class="w-3.5 h-3.5 fill-none stroke-current stroke-2"><path d="M4 12L9 17L20 6" stroke-linecap="round" stroke-linejoin="round"/></svg>
          <svg v-else viewBox="0 0 24 24" class="w-4 h-3.5 fill-none stroke-current stroke-2"><path d="M2 12L7 17L18 6" stroke-linecap="round" stroke-linejoin="round"/><path d="M8 12L13 17L24 6" stroke-linecap="round" stroke-linejoin="round"/></svg>
        </span>
      </div>
    </div>

    <!-- Голосовое -->
    <AudioPlayer
      v-else-if="msg.type === 'Voice' && msg.attachmentUrl"
      :url="msg.attachmentUrl"
      :is-own="isOwn"
      :is-read="msg.isRead ?? false"
    />

    <!-- Файл / Документ -->
    <a v-else-if="msg.type === 'File' && msg.attachmentUrl"
       :href="getResolvedUrl(msg.attachmentUrl)"
       :download="msg.content || 'file'"
       target="_blank"
       class="flex items-center gap-3 px-3.5 py-2.5 rounded-xl border transition-colors min-w-50 max-w-xs"
       :style="isOwn ? {
         background: 'var(--own-msg-bg)',
         borderColor: 'rgba(var(--chat-accent-rgb), 0.25)',
         color: 'var(--text-ink)'
       } : {
         background: 'var(--sheet-subtle)',
         borderColor: 'var(--border-hairline)',
         color: 'var(--text-ink)'
       }">
      <div class="w-9 h-9 rounded-lg bg-(--chat-accent)/15 text-(--chat-accent) flex items-center justify-center shrink-0">
        <FileText class="w-4 h-4" />
      </div>
      <div class="min-w-0 flex-1">
        <p class="text-xs font-semibold truncate">{{ msg.content || 'Документ' }}</p>
        <p class="text-[10px] text-(--text-muted)">Нажмите, чтобы скачать</p>
      </div>
      <ArrowDown class="w-4 h-4 text-(--text-muted) shrink-0" />
    </a>

    <!-- Обычное текстовое сообщение -->
    <div v-else
      class="px-3.5 py-2 rounded-xl text-[13.5px] wrap-break-word leading-relaxed transition-colors border"
      :style="isOwn ? {
        background: 'var(--own-msg-bg)',
        borderColor: 'rgba(var(--chat-accent-rgb), 0.25)',
        color: 'var(--text-ink)'
      } : {
        background: 'var(--sheet-subtle)',
        borderColor: 'var(--border-hairline)',
        color: 'var(--text-ink)'
      }">
      <template v-if="forwardedData">
        <div class="flex items-center gap-1.5 text-[11px] font-semibold mb-1.5 opacity-90" style="color: var(--chat-accent)">
          <Forward class="w-3.5 h-3.5 shrink-0" />
          <span>Переслано от {{ forwardedData.author }}</span>
        </div>
        <div class="px-2.5 py-1.5 rounded-xl bg-black/4 dark:bg-white/5 border border-black/5 dark:border-white/6 flex items-end justify-between gap-2">
          <div class="min-w-0"><FormattedText :text="forwardedData.body" /></div>
          <span v-if="isOwn" class="inline-flex items-center shrink-0 opacity-90" style="color: var(--chat-accent)">
            <svg v-if="!msg.isRead" viewBox="0 0 24 24" class="w-3.5 h-3.5 fill-none stroke-current stroke-2"><path d="M4 12L9 17L20 6" stroke-linecap="round" stroke-linejoin="round"/></svg>
            <svg v-else viewBox="0 0 24 24" class="w-4 h-3.5 fill-none stroke-current stroke-2"><path d="M2 12L7 17L18 6" stroke-linecap="round" stroke-linejoin="round"/><path d="M8 12L13 17L24 6" stroke-linecap="round" stroke-linejoin="round"/></svg>
          </span>
        </div>
      </template>
      <template v-else>
        <FormattedText :text="msg.content || ''" />
        <span v-if="msg.editedAt" class="text-[10px] opacity-55 ml-1.5">изм.</span>
        <!-- Индикатор прочтения для своих сообщений -->
        <span v-if="isOwn" class="inline-flex items-center ml-2.5 translate-y-0.5 opacity-90" style="color: var(--chat-accent)">
          <svg v-if="!msg.isRead" viewBox="0 0 24 24" class="w-3.5 h-3.5 fill-none stroke-current stroke-2"><path d="M4 12L9 17L20 6" stroke-linecap="round" stroke-linejoin="round"/></svg>
          <svg v-else viewBox="0 0 24 24" class="w-4 h-3.5 fill-none stroke-current stroke-2"><path d="M2 12L7 17L18 6" stroke-linecap="round" stroke-linejoin="round"/><path d="M8 12L13 17L24 6" stroke-linecap="round" stroke-linejoin="round"/></svg>
        </span>
      </template>
    </div>

    <!-- Реакции -->
    <div v-if="msg.reactions && msg.reactions.length > 0"
         :class="['flex flex-wrap gap-1 mt-1.5', isOwn ? 'justify-end' : 'justify-start']">
      <button v-for="r in msg.reactions" :key="r.emoji"
              @click="addReaction(msg.id, r.emoji)"
              :class="['flex items-center gap-1 px-2 py-0.5 rounded-lg text-xs transition-transform active:scale-95 border']"
              :style="r.userIds.some(id => id.toLowerCase() === currentUserId.toLowerCase()) ? {
                background: 'rgba(var(--chat-accent-rgb), 0.16)',
                borderColor: 'var(--chat-accent)',
                color: 'var(--text-ink)'
              } : {
                background: 'var(--sheet-subtle)',
                borderColor: 'var(--border-hairline)',
                color: 'var(--text-secondary)'
              }">
        <span class="text-[12px]">{{ r.emoji }}</span>
        <span class="font-bold text-[11px]">{{ r.count }}</span>
      </button>
    </div>

    <!-- Лайтбокс -->
    <MediaViewer v-if="viewer"
                 :url="viewer.url"
                 :type="viewer.type"
                 @close="viewer = null" />
  </div>
</template>
