<script setup lang="ts">
defineProps<{
  messageIds: string[] | null;
}>();

const emit = defineEmits<{
  close: [];
  deleteAll: [];
  deleteMe: [];
}>();
</script>

<template>
  <Transition name="fade">
    <div v-if="messageIds" @click="emit('close')" class="fixed inset-0 z-[70] bg-black/65 flex items-center justify-center p-4">
      <div @click.stop class="surface-sheet rounded-xl w-full max-w-xs p-5 space-y-3">
        <h3 class="font-semibold text-sm">Удалить {{ messageIds.length > 1 ? `сообщения (${messageIds.length})` : 'сообщение' }}?</h3>
        <div class="flex flex-col gap-2 pt-1">
          <button @click="emit('deleteAll')" class="w-full py-2.5 rounded-lg bg-red-500 hover:bg-red-600 text-white text-xs font-semibold transition-colors">
            Удалить у всех
          </button>
          <button @click="emit('deleteMe')" class="w-full py-2.5 rounded-lg bg-[var(--sheet-subtle)] hover:bg-[var(--sheet-hover)] text-xs font-semibold transition-colors">
            Удалить у меня
          </button>
          <button @click="emit('close')" class="w-full py-2 rounded-lg text-xs text-[var(--text-muted)] hover:text-[var(--text-ink)]">
            Отмена
          </button>
        </div>
      </div>
    </div>
  </Transition>
</template>
