<script setup lang="ts">
defineProps<{
  modal: { latestVersion: string; updates: { version: string; notes: string; createdAt: string }[] } | null;
  isUpdating: boolean;
}>();

const emit = defineEmits<{
  apply: [];
}>();
</script>

<template>
  <Transition name="fade">
    <div v-if="modal" class="fixed inset-0 z-[80] bg-black/70 flex items-center justify-center p-4">
      <div class="surface-sheet rounded-xl w-full max-w-sm p-5 space-y-4">
        <div>
          <p class="text-[11px] font-bold uppercase tracking-wider text-[var(--chat-accent)]">Доступно обновление</p>
          <h3 class="text-lg font-bold mt-0.5">Pozitron v{{ modal.latestVersion }}</h3>
        </div>
        <div class="max-h-60 overflow-y-auto thin-scroll space-y-3 pr-1">
          <div v-for="u in modal.updates" :key="u.version"
               class="p-3 rounded-lg surface-subtle space-y-1">
            <p class="text-xs font-bold text-[var(--chat-accent)]">Версия {{ u.version }}</p>
            <p class="text-xs text-[var(--text-secondary)] whitespace-pre-line leading-relaxed">{{ u.notes }}</p>
          </div>
        </div>
        <button @click="emit('apply')" :disabled="isUpdating"
                class="w-full py-3 rounded-lg bg-[var(--chat-accent)] hover:opacity-90 text-white text-sm font-semibold transition-opacity disabled:opacity-50">
          {{ isUpdating ? 'Обновление...' : 'Обновить сейчас' }}
        </button>
      </div>
    </div>
  </Transition>
</template>
