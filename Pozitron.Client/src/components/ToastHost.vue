<script setup lang="ts">
import { useToast, type ToastItem } from '../composables/useToast';
import { X } from './icons';

const { toasts, removeToast } = useToast();

const handleAction = (t: ToastItem) => {
  t.action?.onClick();
  removeToast(t.id);
};
</script>

<template>
  <Teleport to="body">
    <TransitionGroup
      tag="div"
      name="toast"
      class="fixed bottom-4 right-4 z-120 flex flex-col gap-2 max-w-xs w-full pointer-events-none px-4 sm:px-0"
    >
      <div
        v-for="t in toasts"
        :key="t.id"
        class="pointer-events-auto surface-sheet rounded-lg px-3.5 py-2.5 flex items-center justify-between gap-2.5 text-xs border shadow-(--shadow-float)"
        :class="t.type === 'error'
          ? 'border-(--danger-border) text-(--danger)'
          : t.type === 'success'
            ? 'border-(--chat-accent)/40 text-(--chat-accent)'
            : 'border-(--border-strong) text-(--text-ink)'"
      >
        <span class="leading-snug wrap-break-word flex-1 min-w-0">{{ t.message }}</span>
        <button
          v-if="t.action"
          type="button"
          @click="handleAction(t)"
          class="shrink-0 font-semibold text-(--chat-accent) hover:underline px-1"
        >
          {{ t.action.label }}
        </button>
        <button
          type="button"
          @click="removeToast(t.id)"
          class="text-(--text-muted) hover:text-(--text-ink) shrink-0"
        >
          <X class="w-3.5 h-3.5" />
        </button>
      </div>
    </TransitionGroup>
  </Teleport>
</template>
