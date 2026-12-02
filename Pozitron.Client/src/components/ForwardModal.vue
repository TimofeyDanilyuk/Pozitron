<script setup lang="ts">
import type { Chat } from '../store/chat';
import { Globe, X } from './icons';

defineProps<{
  messages: any[] | null;
  chats: Chat[];
}>();

const emit = defineEmits<{
  close: [];
  select: [chatId: string];
}>();
</script>

<template>
  <Transition name="fade">
    <div v-if="messages" @click="emit('close')" class="fixed inset-0 z-[65] bg-black/65 flex items-center justify-center p-4">
      <div @click.stop class="surface-sheet rounded-xl w-full max-w-sm max-h-[75vh] flex flex-col overflow-hidden">
        <div class="p-4 border-b border-[var(--border-hairline)] flex items-center justify-between">
          <h3 class="font-semibold text-sm">Переслать ({{ messages.length }})</h3>
          <button @click="emit('close')" class="w-8 h-8 rounded-lg hover:bg-[var(--sheet-hover)] flex items-center justify-center text-[var(--text-muted)]">
            <X class="w-4 h-4" />
          </button>
        </div>
        <div class="flex-1 overflow-y-auto thin-scroll p-2 space-y-1">
          <div v-for="c in chats" :key="c.id" @click="emit('select', c.id)"
               class="flex items-center gap-3 px-3 py-2.5 rounded-lg cursor-pointer hover:bg-[var(--sheet-hover)] transition-colors">
            <img v-if="c.avatarUrl" :src="c.avatarUrl" class="w-9 h-9 rounded-lg object-cover shrink-0">
            <div v-else class="w-9 h-9 rounded-lg bg-[var(--chat-accent)]/15 text-[var(--chat-accent)] flex items-center justify-center text-xs font-bold shrink-0">
              <Globe v-if="c.type === 0 && !c.isContact" class="w-4 h-4" />
              <span v-else>{{ c.name?.[0]?.toUpperCase() || '?' }}</span>
            </div>
            <p class="text-sm font-medium truncate">{{ c.name || 'Чат' }}</p>
          </div>
        </div>
      </div>
    </div>
  </Transition>
</template>
