<script setup lang="ts">
import { X, ChevronLeft, ChevronRight } from './icons';

defineProps<{
  images: string[];
  index: number | null;
}>();

const emit = defineEmits<{
  close: [];
  'update:index': [index: number];
}>();
</script>

<template>
  <Transition name="fade">
    <div v-if="index !== null && images[index]" @click="emit('close')"
         class="fixed inset-0 z-70 bg-black/90 flex items-center justify-center p-4">
      <button @click.stop="emit('close')" class="absolute top-4 right-4 w-10 h-10 rounded-full bg-white/15 text-white flex items-center justify-center hover:bg-white/25">
        <X class="w-5 h-5" />
      </button>
      <button v-if="images.length > 1" @click.stop="emit('update:index', (index - 1 + images.length) % images.length)"
              class="absolute left-4 w-10 h-10 rounded-full bg-white/15 text-white flex items-center justify-center hover:bg-white/25">
        <ChevronLeft class="w-6 h-6" />
      </button>
      <img :src="images[index]" @click.stop class="max-w-full max-h-[85vh] rounded-lg object-contain">
      <button v-if="images.length > 1" @click.stop="emit('update:index', (index + 1) % images.length)"
              class="absolute right-4 w-10 h-10 rounded-full bg-white/15 text-white flex items-center justify-center hover:bg-white/25">
        <ChevronRight class="w-6 h-6" />
      </button>
      <div v-if="images.length > 1" class="absolute bottom-6 px-3 py-1 rounded-full bg-white/15 text-white text-xs font-mono">
        {{ index + 1 }} / {{ images.length }}
      </div>
    </div>
  </Transition>
</template>
