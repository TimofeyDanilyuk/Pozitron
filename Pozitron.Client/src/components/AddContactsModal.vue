<script setup lang="ts">
import { ref, computed, watch } from 'vue';
import { useAuthStore } from '../store/auth';
import { useChatStore } from '../store/chat';
import { useToast } from '../composables/useToast';
import { X, Search } from './icons';

const props = defineProps<{
  open: boolean;
}>();

const emit = defineEmits<{
  close: [];
}>();

const auth = useAuthStore();
const chat = useChatStore();
const { showToast } = useToast();

const contactSearch = ref('');
const selectedUserIds = ref<Set<string>>(new Set());
const addingContacts = ref(false);
const loadingUsers = ref(false);

watch(
  () => props.open,
  async (val) => {
    if (val) {
      contactSearch.value = '';
      selectedUserIds.value = new Set();
      if (chat.allUsers.length === 0) {
        loadingUsers.value = true;
        try {
          await chat.loadAllUsers();
        } finally {
          loadingUsers.value = false;
        }
      }
    }
  }
);

const availableUsers = computed(() => {
  const q = contactSearch.value.trim().toLowerCase();
  const contactNames = new Set(chat.contactChats.map(c => c.name?.toLowerCase()));
  const filtered = chat.allUsers.filter(u =>
    u.id !== auth.user?.id &&
    !contactNames.has(u.username?.toLowerCase()) &&
    (!q || u.username?.toLowerCase().includes(q))
  );
  return filtered.slice(0, 30);
});

const isOnline = (userId: string) => chat.onlineUsers.includes(userId);

const toggleSelectUser = (userId: string) => {
  if (selectedUserIds.value.has(userId)) selectedUserIds.value.delete(userId);
  else selectedUserIds.value.add(userId);
  selectedUserIds.value = new Set(selectedUserIds.value);
};

const confirmAddContacts = async () => {
  if (selectedUserIds.value.size === 0 || addingContacts.value) return;
  addingContacts.value = true;
  try {
    for (const userId of selectedUserIds.value) {
      await chat.addContact(userId);
    }
    showToast('Контакты добавлены', 'success');
    emit('close');
  } catch (e: any) {
    showToast(e?.response?.data || 'Не удалось добавить контакты', 'error');
  } finally {
    addingContacts.value = false;
  }
};
</script>

<template>
  <Transition name="fade">
    <div v-if="open" class="fixed inset-0 z-50 flex items-end sm:items-center justify-center sm:p-4">
      <div @click="emit('close')" class="absolute inset-0 bg-black/65"></div>
      <div @click.stop class="relative surface-sheet border border-(--border-hairline) w-full sm:max-w-sm rounded-t-xl sm:rounded-xl overflow-hidden">
        <div class="px-5 py-4 border-b border-(--border-hairline) flex items-center justify-between">
          <div>
            <p class="font-bold text-base text-(--text-ink)">Добавить контакты</p>
            <p class="text-xs text-(--text-muted) mt-0.5">Выберите пользователей из списка</p>
          </div>
          <button @click="emit('close')" class="w-8 h-8 rounded-lg hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-muted)">
            <X class="w-4 h-4" />
          </button>
        </div>

        <div class="px-4 pt-3 relative">
          <div class="relative">
            <Search class="w-4 h-4 text-(--text-muted) absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none" />
            <input v-model="contactSearch" type="text" placeholder="Поиск по нику..."
                   class="w-full surface-subtle border border-(--border-hairline) rounded-lg pl-9 pr-3.5 py-2 text-sm outline-none focus:border-(--chat-accent) select-text text-(--text-ink)">
          </div>
        </div>

        <div class="max-h-64 overflow-y-auto thin-scroll p-2 mt-2">
          <div v-if="loadingUsers" class="space-y-2 p-2">
            <div v-for="i in 3" :key="i" class="h-12 rounded-lg bg-(--sheet-subtle) animate-pulse"></div>
          </div>
          <div v-else-if="availableUsers.length === 0" class="flex items-center justify-center py-8 text-(--text-muted)">
            <p class="text-xs">{{ contactSearch.trim() ? 'Никого не найдено' : 'Все пользователи уже в контактах' }}</p>
          </div>
          <div v-else v-for="user in availableUsers" :key="user.id" @click="toggleSelectUser(user.id)"
               class="flex items-center gap-3 px-3 py-2.5 rounded-lg cursor-pointer transition-colors hover:bg-(--sheet-hover)">
            <img v-if="user.avatarUrl" :src="user.avatarUrl" class="w-10 h-10 rounded-lg object-cover shrink-0">
            <div v-else class="w-10 h-10 rounded-lg bg-(--chat-accent) flex items-center justify-center text-sm font-bold shrink-0 text-white">
              {{ user.username?.[0]?.toUpperCase() }}
            </div>
            <div class="flex-1 min-w-0">
              <p class="text-sm font-bold truncate text-(--text-ink)">{{ user.emojiPrefix || '' }} {{ user.username }}</p>
              <div class="flex items-center gap-1 mt-0.5">
                <div :class="['w-1.5 h-1.5 rounded-full', isOnline(user.id) ? 'bg-(--status-online)' : 'bg-(--text-muted)']"></div>
                <p class="text-xs text-(--text-muted)">{{ isOnline(user.id) ? 'в сети' : 'не в сети' }}</p>
              </div>
            </div>
            <div :class="['w-5 h-5 rounded-md border-2 flex items-center justify-center transition-colors shrink-0', selectedUserIds.has(user.id) ? 'bg-(--chat-accent) border-(--chat-accent)' : 'border-(--border-strong)']">
              <svg v-if="selectedUserIds.has(user.id)" viewBox="0 0 16 16" class="w-3 h-3 fill-white"><path d="M13.5 3.5L6 11L2.5 7.5L1.5 8.5L6 13L14.5 4.5L13.5 3.5Z"/></svg>
            </div>
          </div>
        </div>

        <div class="p-4 border-t border-(--border-hairline) flex gap-2.5">
          <button @click="emit('close')" class="flex-1 bg-(--sheet-subtle) hover:bg-(--sheet-hover) text-(--text-ink) font-semibold py-2.5 rounded-lg text-xs transition-colors">
            Отмена
          </button>
          <button @click="confirmAddContacts" :disabled="selectedUserIds.size === 0 || addingContacts"
                  class="flex-1 bg-(--chat-accent) hover:opacity-90 text-white font-semibold py-2.5 rounded-lg text-xs transition-opacity disabled:opacity-50">
            {{ addingContacts ? 'Добавляем...' : `Добавить${selectedUserIds.size > 0 ? ` (${selectedUserIds.size})` : ''}` }}
          </button>
        </div>
      </div>
    </div>
  </Transition>
</template>
