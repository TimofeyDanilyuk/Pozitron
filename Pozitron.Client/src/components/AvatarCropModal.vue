<script setup lang="ts">
import { ref, watch } from 'vue';
import { useAuthStore } from '../store/auth';
import { useToast } from '../composables/useToast';
import { X } from './icons';

const props = defineProps<{
  imageUrl: string | null;
}>();

const emit = defineEmits<{
  close: [];
  uploaded: [];
}>();

const auth = useAuthStore();
const { showToast } = useToast();

const zoom = ref(1);
const offsetX = ref(0);
const offsetY = ref(0);
const uploading = ref(false);

let dragging = false;
let startX = 0;
let startY = 0;
let baseX = 0;
let baseY = 0;

watch(
  () => props.imageUrl,
  () => {
    zoom.value = 1;
    offsetX.value = 0;
    offsetY.value = 0;
    uploading.value = false;
    dragging = false;
  }
);

const onPointerDown = (e: PointerEvent) => {
  if (!props.imageUrl) return;
  dragging = true;
  startX = e.clientX;
  startY = e.clientY;
  baseX = offsetX.value;
  baseY = offsetY.value;
  (e.currentTarget as HTMLElement)?.setPointerCapture?.(e.pointerId);
};

const onPointerMove = (e: PointerEvent) => {
  if (!dragging || !props.imageUrl) return;
  const dx = ((e.clientX - startX) / 224) * 100;
  const dy = ((e.clientY - startY) / 224) * 100;
  offsetX.value = Math.max(-45, Math.min(45, baseX + dx));
  offsetY.value = Math.max(-45, Math.min(45, baseY + dy));
};

const onPointerUp = () => {
  dragging = false;
};

const onWheel = (e: WheelEvent) => {
  if (!props.imageUrl) return;
  const delta = e.deltaY < 0 ? 0.1 : -0.1;
  zoom.value = Math.max(1, Math.min(3, +(zoom.value + delta).toFixed(2)));
};

const confirmCrop = async () => {
  if (!props.imageUrl || uploading.value) return;
  uploading.value = true;
  const url = props.imageUrl;
  const z = zoom.value;
  const ox = offsetX.value;
  const oy = offsetY.value;

  try {
    const file = await new Promise<File>((resolve, reject) => {
      const img = new Image();
      img.onload = () => {
        const size = 512;
        const canvas = document.createElement('canvas');
        canvas.width = size;
        canvas.height = size;
        const ctx = canvas.getContext('2d');
        if (!ctx) { reject(new Error('No canvas context')); return; }
        const minSide = Math.min(img.width, img.height);
        const cropSize = minSide / z;
        const sx = Math.max(0, Math.min(img.width - cropSize, (img.width - cropSize) / 2 - (ox * img.width) / 200));
        const sy = Math.max(0, Math.min(img.height - cropSize, (img.height - cropSize) / 2 - (oy * img.height) / 200));
        ctx.drawImage(img, sx, sy, cropSize, cropSize, 0, 0, size, size);
        canvas.toBlob((blob) => {
          if (!blob) { reject(new Error('Blob error')); return; }
          resolve(new File([blob], 'avatar.jpg', { type: 'image/jpeg' }));
        }, 'image/jpeg', 0.88);
      };
      img.onerror = () => reject(new Error('Image load error'));
      img.src = url;
    });
    await auth.uploadAvatar(file);
    emit('uploaded');
    emit('close');
  } catch (e: any) {
    showToast(e?.response?.data || 'Ошибка при загрузке фото', 'error');
  } finally {
    uploading.value = false;
  }
};
</script>

<template>
  <Transition name="fade">
    <div v-if="imageUrl" class="fixed inset-0 z-60 bg-black/80 flex items-center justify-center p-4">
      <div class="surface-sheet border border-(--border-hairline) rounded-xl w-full max-w-sm p-5 space-y-4">
        <div class="flex items-center justify-between">
          <h3 class="font-semibold text-sm text-(--text-ink)">Миниатюра аватара</h3>
          <button @click="emit('close')" class="w-8 h-8 rounded-lg hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-muted)">
            <X class="w-4 h-4" />
          </button>
        </div>

        <div @pointerdown="onPointerDown"
             @pointermove="onPointerMove"
             @pointerup="onPointerUp"
             @pointercancel="onPointerUp"
             @wheel.prevent="onWheel"
             class="w-60 h-60 mx-auto rounded-xl overflow-hidden bg-black/40 relative cursor-grab active:cursor-grabbing touch-none select-none">
          <img :src="imageUrl"
               class="w-full h-full object-cover pointer-events-none"
               :style="{ transform: `scale(${zoom}) translate(${offsetX}%, ${offsetY}%)` }">
          <div class="absolute inset-0 pointer-events-none rounded-full border-2 border-white/80 shadow-[0_0_0_9999px_rgba(0,0,0,0.45)]"></div>
        </div>

        <div class="flex items-center justify-between px-2">
          <span class="text-xs text-(--text-muted)">Перетащите фото</span>
          <div class="flex items-center gap-1.5">
            <button @click="zoom = Math.max(1, +(zoom - 0.2).toFixed(2))"
                    class="w-8 h-8 rounded-lg bg-(--sheet-subtle) hover:bg-(--sheet-hover) font-bold text-sm">−</button>
            <span class="text-xs font-mono w-10 text-center">{{ Math.round(zoom * 100) }}%</span>
            <button @click="zoom = Math.min(3, +(zoom + 0.2).toFixed(2))"
                    class="w-8 h-8 rounded-lg bg-(--sheet-subtle) hover:bg-(--sheet-hover) font-bold text-sm">+</button>
          </div>
        </div>

        <div class="flex gap-2">
          <button @click="emit('close')" :disabled="uploading"
                  class="flex-1 py-2.5 rounded-lg bg-(--sheet-subtle) hover:bg-(--sheet-hover) text-xs font-semibold">
            Отмена
          </button>
          <button @click="confirmCrop" :disabled="uploading"
                  class="flex-1 py-2.5 rounded-lg bg-(--chat-accent) hover:opacity-90 text-white text-xs font-semibold disabled:opacity-50">
            {{ uploading ? 'Загрузка...' : 'Сохранить' }}
          </button>
        </div>
      </div>
    </div>
  </Transition>
</template>
