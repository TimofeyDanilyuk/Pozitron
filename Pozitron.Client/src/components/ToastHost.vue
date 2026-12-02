<script setup lang="ts">
import { useToast } from '../composables/useToast';
import { X } from './icons';

const { toasts, removeToast } = useToast();
</script>

<template>
  <Teleport to="body">
    <div class="fixed bottom-4 right-4 z-120 flex flex-col gap-2 max-w-xs w-full pointer-events-none px-4 sm:px-0">
      <div
        v-for="t in toasts"
        :key="t.id"
        class="pointer-events-auto surface-sheet rounded-lg px-3.5 py-2.5 flex items-center justify-between gap-3 text-xs border"
        :class="t.type === 'error'
          ? 'border-red-500/40 text-red-500 dark:text-red-400'
          : t.type === 'success'
            ? 'border-(--chat-accent)/40 text-(--chat-accent)'
            : 'border-(--border-strong) text-(--text-ink)'"
      >
        <span class="leading-snug wrap-break-word">{{ t.message }}</span>
        <button
          type="button"
          @click="removeToast(t.id)"
          class="text-(--text-muted) hover:text-(--text-ink) shrink-0"
        >
          <X class="w-3.5 h-3.5" />
        </button>
      </div>
    </div>
  </Teleport>
</template>
