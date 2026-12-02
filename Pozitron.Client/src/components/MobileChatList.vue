<script setup lang="ts">
import { ref, computed } from 'vue';
import { useChatStore, type Chat } from '../store/chat';
import { splitChatSections } from '../utils/chatFormat';
import ChatListItem from './ChatListItem.vue';
import { Users, UserPlus, Search, X } from './icons';

const props = defineProps<{
  visible: boolean;
  orderedChats: Chat[];
  mutedChats: Set<string>;
}>();

const emit = defineEmits<{
  openChat: [chat: Chat];
  openCreateGroup: [];
  openAddContacts: [];
  startDm: [userId: string];
}>();

const chat = useChatStore();
const searchQuery = ref('');
const isSearchOpen = ref(false);

const onSearch = async () => {
  if (searchQuery.value.trim()) {
    await chat.searchUsers(searchQuery.value);
    isSearchOpen.value = true;
  } else {
    isSearchOpen.value = false;
  }
};

const clearSearch = () => {
  searchQuery.value = '';
  isSearchOpen.value = false;
};

const onSelectUser = (userId: string) => {
  clearSearch();
  emit('startDm', userId);
};

const isOnline = (userId?: string | null) => !!userId && chat.onlineUsers.includes(userId);

const filteredChats = computed(() => {
  const q = searchQuery.value.trim().toLowerCase();
  if (!q) return props.orderedChats;
  return props.orderedChats.filter(
    c => (c.name || '').toLowerCase().includes(q) || (c.lastMessage || '').toLowerCase().includes(q)
  );
});

const sections = computed(() => splitChatSections(filteredChats.value));
</script>

<template>
  <section v-if="visible"
           class="md:hidden flex-1 flex flex-col surface-sheet rounded-xl overflow-hidden min-h-0">
    <div class="p-3 border-b border-(--border-hairline) flex items-center gap-2">
      <div class="relative flex-1 min-w-0">
        <Search class="w-3.5 h-3.5 text-(--text-muted) absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none" />
        <input v-model="searchQuery" @input="onSearch" type="text" placeholder="Поиск чатов и людей..."
               class="w-full surface-subtle border border-(--border-hairline) rounded-lg pl-8 pr-7 py-2 text-xs outline-none focus:border-(--chat-accent) select-text text-(--text-ink)">
        <button v-if="searchQuery" @click="clearSearch" title="Очистить"
                class="absolute right-1.5 top-1/2 -translate-y-1/2 w-5 h-5 rounded hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-muted)">
          <X class="w-3 h-3" />
        </button>
      </div>
      <button @click="emit('openAddContacts')" title="Добавить контакты"
              class="flex items-center gap-1 px-2.5 py-2 rounded-lg bg-(--sheet-subtle) hover:bg-(--sheet-hover) text-(--text-ink) text-xs font-medium shrink-0">
        <UserPlus class="w-3.5 h-3.5 text-(--chat-accent)" />
        <span>Контакты</span>
      </button>
      <button @click="emit('openCreateGroup')" title="Создать группу"
              class="flex items-center gap-1 px-2.5 py-2 rounded-lg bg-(--chat-accent)/15 text-(--chat-accent) text-xs font-medium shrink-0">
        <Users class="w-3.5 h-3.5" />
        <span>Группа</span>
      </button>
    </div>

    <div v-if="isSearchOpen" class="p-2 border-b border-(--border-hairline) bg-(--sheet-subtle) max-h-44 overflow-y-auto thin-scroll">
      <p class="px-2 py-1 text-[10px] font-bold uppercase tracking-wider text-(--text-muted)">Люди</p>
      <div v-for="user in chat.users" :key="user.id" @click="onSelectUser(user.id)"
           class="flex items-center gap-3 px-3 py-2 rounded-lg hover:bg-(--sheet-hover) cursor-pointer">
        <div :class="['w-2 h-2 rounded-full shrink-0', isOnline(user.id) ? 'bg-(--status-online)' : 'bg-(--text-muted)']"></div>
        <span class="text-sm">{{ user.emojiPrefix || '' }} {{ user.username }}</span>
      </div>
      <div v-if="chat.users.length === 0" class="py-2 text-xs text-(--text-muted) text-center">Пользователи не найдены</div>
    </div>

    <div class="flex-1 overflow-y-auto thin-scroll p-2 space-y-1">
      <template v-if="chat.loadingChats && orderedChats.length === 0">
        <div v-for="i in 6" :key="i" class="flex items-center gap-3 p-2.5 rounded-lg animate-pulse">
          <div class="w-10 h-10 rounded-lg bg-(--sheet-subtle) shrink-0"></div>
          <div class="flex-1 space-y-2">
            <div class="h-3.5 w-28 rounded bg-(--sheet-subtle)"></div>
            <div class="h-3 w-40 rounded bg-(--sheet-subtle)"></div>
          </div>
        </div>
      </template>

      <template v-else>
        <template v-if="sections.pinned.length > 0">
          <div class="px-3 pt-1 pb-0.5 text-[10px] font-bold uppercase tracking-wider text-(--text-muted)">Закреплённые</div>
          <ChatListItem
            v-for="c in sections.pinned"
            :key="c.id"
            :chat-item="c"
            :active="chat.activeChat?.id === c.id"
            :is-muted="mutedChats.has(c.id)"
            :is-online="isOnline(c.otherUserId)"
            @select="emit('openChat', $event)"
          />
        </template>

        <template v-if="sections.contacts.length > 0 || !searchQuery.trim()">
          <div class="px-3 pt-2 pb-0.5 flex items-center justify-between">
            <span class="text-[10px] font-bold uppercase tracking-wider text-(--text-muted)">Контакты</span>
            <button @click="emit('openAddContacts')" class="text-[11px] font-semibold text-(--chat-accent)">
              + Добавить
            </button>
          </div>
          <p v-if="sections.contacts.length === 0" class="px-3 py-1.5 text-xs text-(--text-muted)">
            Контактов пока нет
          </p>
          <ChatListItem
            v-for="c in sections.contacts"
            :key="c.id"
            :chat-item="c"
            :active="chat.activeChat?.id === c.id"
            :is-muted="mutedChats.has(c.id)"
            :is-online="isOnline(c.otherUserId)"
            @select="emit('openChat', $event)"
          />
        </template>

        <template v-if="sections.directs.length > 0">
          <div class="px-3 pt-2 pb-0.5 text-[10px] font-bold uppercase tracking-wider text-(--text-muted)">Личные</div>
          <ChatListItem
            v-for="c in sections.directs"
            :key="c.id"
            :chat-item="c"
            :active="chat.activeChat?.id === c.id"
            :is-muted="mutedChats.has(c.id)"
            :is-online="isOnline(c.otherUserId)"
            @select="emit('openChat', $event)"
          />
        </template>

        <template v-if="sections.groups.length > 0">
          <div class="px-3 pt-2 pb-0.5 text-[10px] font-bold uppercase tracking-wider text-(--text-muted)">Группы и каналы</div>
          <ChatListItem
            v-for="c in sections.groups"
            :key="c.id"
            :chat-item="c"
            :active="chat.activeChat?.id === c.id"
            :is-muted="mutedChats.has(c.id)"
            @select="emit('openChat', $event)"
          />
        </template>

        <div v-if="searchQuery.trim() && filteredChats.length === 0" class="py-8 text-center text-xs text-(--text-muted)">
          Ничего не найдено
        </div>
      </template>
    </div>
  </section>
</template>
