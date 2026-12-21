<script setup lang="ts">
import { ref, computed, watch } from 'vue';
import { useAuthStore } from '../store/auth';
import { useChatStore, type Chat } from '../store/chat';
import { useToast } from '../composables/useToast';
import { X, Search, Trash2, UserPlus } from './icons';

const props = defineProps<{
  open: boolean;
}>();

const emit = defineEmits<{
  close: [];
  openChat: [chat: Chat];
}>();

const auth = useAuthStore();
const chat = useChatStore();
const { showToast } = useToast();

const tab = ref<'mine' | 'find'>('mine');
const contactSearch = ref('');
const loadingUsers = ref(false);
const busyUserId = ref<string | null>(null);

watch(
  () => props.open,
  (val) => {
    if (val) {
      contactSearch.value = '';
      tab.value = chat.contactChats.length > 0 ? 'mine' : 'find';
    }
  }
);

watch(tab, async (val) => {
  if (val === 'find' && chat.allUsers.length === 0) {
    loadingUsers.value = true;
    try {
      await chat.loadAllUsers();
    } finally {
      loadingUsers.value = false;
    }
  }
});

const myContacts = computed(() => {
  const q = contactSearch.value.trim().toLowerCase();
  if (!q) return chat.contactChats;
  return chat.contactChats.filter(c => (c.name || '').toLowerCase().includes(q));
});

const searchResults = computed(() => {
  const q = contactSearch.value.trim().toLowerCase();
  if (q.length < 2) return [];
  const contactIds = new Set(chat.contactChats.map(c => c.otherUserId).filter(Boolean));
  return chat.allUsers
    .filter(u =>
      u.id !== auth.user?.id &&
      !contactIds.has(u.id) &&
      (u.username || '').toLowerCase().includes(q)
    )
    .slice(0, 20);
});

const isOnline = (userId?: string | null) => !!userId && chat.onlineUsers.includes(userId);

const onOpenContact = (c: Chat) => {
  emit('openChat', c);
  emit('close');
};

const onRemoveContact = async (c: Chat) => {
  if (!c.otherUserId || busyUserId.value) return;
  const removedId = c.otherUserId;
  busyUserId.value = removedId;
  try {
    await chat.removeContact(removedId);
    showToast('Контакт удалён', 'info', 5000, {
      label: 'Отменить',
      onClick: () => {
        chat.addContact(removedId).catch(() => {
          showToast('Не удалось вернуть контакт', 'error');
        });
      }
    });
  } catch {
    showToast('Не удалось удалить контакт', 'error');
  } finally {
    busyUserId.value = null;
  }
};

const onAddContact = async (userId: string) => {
  if (busyUserId.value) return;
  busyUserId.value = userId;
  try {
    await chat.addContact(userId);
    showToast('Контакт добавлен', 'success');
  } catch (e: any) {
    showToast(e?.response?.data || 'Не удалось добавить контакт', 'error');
  } finally {
    busyUserId.value = null;
  }
};
</script>

<template>
  <Transition name="fade">
    <div v-if="open" class="fixed inset-0 z-50 flex items-end sm:items-center justify-center sm:p-4">
      <div @click="emit('close')" class="absolute inset-0 bg-black/65"></div>
      <div @click.stop class="relative surface-sheet border border-(--border-hairline) w-full sm:max-w-sm rounded-t-xl sm:rounded-xl overflow-hidden flex flex-col max-h-[82vh]">
        <div class="px-5 py-4 border-b border-(--border-hairline) flex items-center justify-between">
          <p class="font-bold text-base text-(--text-ink)">Контакты</p>
          <button @click="emit('close')" class="w-8 h-8 rounded-lg hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-muted)">
            <X class="w-4 h-4" />
          </button>
        </div>

        <div class="px-4 pt-3 space-y-2.5">
          <div class="grid grid-cols-2 gap-1 p-1 rounded-lg surface-subtle border border-(--border-hairline)">
            <button
              type="button"
              @click="tab = 'mine'; contactSearch = ''"
              :class="[
                'py-1.5 rounded-md text-xs font-semibold transition-colors',
                tab === 'mine' ? 'bg-(--sheet-bg) text-(--text-ink) border border-(--border-hairline)' : 'text-(--text-secondary) hover:text-(--text-ink)'
              ]"
            >
              Мои ({{ chat.contactChats.length }})
            </button>
            <button
              type="button"
              @click="tab = 'find'; contactSearch = ''"
              :class="[
                'py-1.5 rounded-md text-xs font-semibold transition-colors',
                tab === 'find' ? 'bg-(--sheet-bg) text-(--text-ink) border border-(--border-hairline)' : 'text-(--text-secondary) hover:text-(--text-ink)'
              ]"
            >
              Найти
            </button>
          </div>

          <div class="relative">
            <Search class="w-4 h-4 text-(--text-muted) absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none" />
            <input
              v-model="contactSearch"
              type="text"
              :placeholder="tab === 'mine' ? 'Фильтр по контактам...' : 'Никнейм (от 2 символов)...'"
              class="w-full surface-subtle border border-(--border-hairline) rounded-lg pl-9 pr-3.5 py-2 text-sm outline-none focus:border-(--chat-accent) select-text text-(--text-ink)"
            >
          </div>
        </div>

        <div class="flex-1 overflow-y-auto thin-scroll p-2 mt-2 min-h-48 max-h-72">
          <template v-if="tab === 'mine'">
            <div v-if="myContacts.length === 0" class="flex flex-col items-center justify-center py-10 px-4 text-center text-(--text-muted) gap-2">
              <p class="text-xs">
                {{ contactSearch.trim() ? 'В контактах никого не найдено' : 'Список контактов пока пуст' }}
              </p>
              <button
                v-if="!contactSearch.trim()"
                @click="tab = 'find'"
                class="text-xs font-semibold text-(--chat-accent) hover:underline"
              >
                Найти пользователей
              </button>
            </div>
            <div
              v-else
              v-for="c in myContacts"
              :key="c.id"
              @click="onOpenContact(c)"
              class="flex items-center gap-3 px-3 py-2.5 rounded-lg cursor-pointer transition-colors hover:bg-(--sheet-hover) group"
            >
              <img v-if="c.avatarUrl" :src="c.avatarUrl" class="w-9 h-9 rounded-lg object-cover shrink-0">
              <div v-else class="w-9 h-9 rounded-lg bg-(--chat-accent) flex items-center justify-center text-sm font-bold shrink-0 text-white">
                {{ c.name?.[0]?.toUpperCase() || '?' }}
              </div>
              <div class="flex-1 min-w-0">
                <p class="text-sm font-semibold truncate text-(--text-ink)">{{ c.name }}</p>
                <div class="flex items-center gap-1.5 mt-0.5">
                  <span :class="['w-1.5 h-1.5 rounded-full', isOnline(c.otherUserId) ? 'bg-(--status-online)' : 'bg-(--text-muted)']"></span>
                  <span class="text-[11px] text-(--text-muted)">{{ isOnline(c.otherUserId) ? 'в сети' : 'не в сети' }}</span>
                </div>
              </div>
              <button
                @click.stop="onRemoveContact(c)"
                :disabled="busyUserId === c.otherUserId"
                title="Удалить из контактов"
                class="w-8 h-8 rounded-lg flex items-center justify-center text-(--text-muted) hover:text-(--danger) hover:bg-(--danger-subtle) transition-colors shrink-0 disabled:opacity-40"
              >
                <Trash2 class="w-4 h-4" />
              </button>
            </div>
          </template>

          <template v-else>
            <div v-if="loadingUsers" class="space-y-2 p-2">
              <div v-for="i in 3" :key="i" class="h-12 rounded-lg bg-(--sheet-subtle) animate-pulse"></div>
            </div>
            <div v-else-if="contactSearch.trim().length < 2" class="flex items-center justify-center py-10 px-4 text-center text-(--text-muted)">
              <p class="text-xs">Введите минимум 2 символа никнейма для поиска</p>
            </div>
            <div v-else-if="searchResults.length === 0" class="flex items-center justify-center py-10 px-4 text-center text-(--text-muted)">
              <p class="text-xs">Пользователи не найдены</p>
            </div>
            <div
              v-else
              v-for="user in searchResults"
              :key="user.id"
              class="flex items-center gap-3 px-3 py-2.5 rounded-lg hover:bg-(--sheet-hover) transition-colors"
            >
              <img v-if="user.avatarUrl" :src="user.avatarUrl" class="w-9 h-9 rounded-lg object-cover shrink-0">
              <div v-else class="w-9 h-9 rounded-lg bg-(--chat-accent) flex items-center justify-center text-sm font-bold shrink-0 text-white">
                {{ user.username?.[0]?.toUpperCase() }}
              </div>
              <div class="flex-1 min-w-0">
                <p class="text-sm font-semibold truncate text-(--text-ink)">{{ user.emojiPrefix || '' }} {{ user.username }}</p>
                <div class="flex items-center gap-1.5 mt-0.5">
                  <span :class="['w-1.5 h-1.5 rounded-full', isOnline(user.id) ? 'bg-(--status-online)' : 'bg-(--text-muted)']"></span>
                  <span class="text-[11px] text-(--text-muted)">{{ isOnline(user.id) ? 'в сети' : 'не в сети' }}</span>
                </div>
              </div>
              <button
                @click="onAddContact(user.id)"
                :disabled="busyUserId === user.id"
                class="flex items-center gap-1 px-2.5 py-1.5 rounded-lg bg-(--chat-accent) text-white text-xs font-semibold hover:opacity-90 transition-opacity shrink-0 disabled:opacity-40"
              >
                <UserPlus class="w-3.5 h-3.5" />
                <span>Добавить</span>
              </button>
            </div>
          </template>
        </div>
      </div>
    </div>
  </Transition>
</template>
