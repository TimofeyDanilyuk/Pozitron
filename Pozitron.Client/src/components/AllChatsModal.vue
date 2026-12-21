<script setup lang="ts">
import { ref, computed } from 'vue';
import { useChatStore, type Chat } from '../store/chat';
import ChatListItem from './ChatListItem.vue';
import { Users, UserPlus, LogOut, X } from './icons';

const props = defineProps<{
  open: boolean;
  orderedChats: Chat[];
  mutedChats: Set<string>;
}>();

const emit = defineEmits<{
  close: [];
  openChat: [chat: Chat];
  openSplit: [chat: Chat];
  openCreateGroup: [];
  openAddContacts: [];
  logout: [];
}>();

const chat = useChatStore();
const searchQuery = ref('');
const isSearchOpen = ref(false);
const activeTab = ref<'all' | 'unread' | 'groups'>('all');

const unreadChatsCount = computed(() => props.orderedChats.filter(c => c.unreadCount > 0).length);

const onSearch = async () => {
  if (searchQuery.value.trim()) {
    await chat.searchUsers(searchQuery.value);
    isSearchOpen.value = true;
  } else {
    isSearchOpen.value = false;
  }
};

const startDm = async (userId: string) => {
  searchQuery.value = '';
  isSearchOpen.value = false;
  emit('close');
  await chat.openDm(userId);
};

const isOnline = (userId?: string | null) => !!userId && chat.onlineUsers.includes(userId);

const filteredChats = computed(() => {
  const q = searchQuery.value.trim().toLowerCase();
  return props.orderedChats.filter(c => {
    if (activeTab.value === 'unread' && !(c.unreadCount > 0)) return false;
    if (activeTab.value === 'groups' && c.type !== 0 && c.type !== 2) return false;
    if (!q) return true;
    return (c.name || '').toLowerCase().includes(q);
  });
});

const contactChats = computed(() => filteredChats.value.filter(c => c.type === 1 && c.isContact));
const otherDirectChats = computed(() => filteredChats.value.filter(c => c.type === 1 && !c.isContact));
const groupChats = computed(() => filteredChats.value.filter(c => c.type === 0 || c.type === 2));
</script>

<template>
  <Transition name="fade">
    <div v-if="open" @click="emit('close')" class="fixed inset-0 z-50 bg-black/65 flex items-center justify-center p-4">
      <div @click.stop class="surface-sheet border border-(--border-hairline) rounded-xl w-full max-w-md max-h-[82vh] flex flex-col overflow-hidden">
        <div class="p-4 border-b border-(--border-hairline) flex items-center justify-between gap-2">
          <h3 class="font-semibold text-sm text-(--text-ink)">Все диалоги</h3>
          <div class="flex items-center gap-1.5">
            <button @click="emit('openAddContacts'); emit('close')" title="Добавить контакты"
                    class="flex items-center gap-1.5 px-2.5 py-1.5 rounded-lg bg-(--sheet-subtle) hover:bg-(--sheet-hover) text-(--text-ink) text-xs font-medium transition-colors">
              <UserPlus class="w-3.5 h-3.5 text-(--chat-accent)" />
              <span>Контакты</span>
            </button>
            <button @click="emit('openCreateGroup')" title="Создать группу"
                    class="flex items-center gap-1.5 px-2.5 py-1.5 rounded-lg bg-(--chat-accent)/15 text-(--chat-accent) text-xs font-medium hover:bg-(--chat-accent)/25 transition-colors">
              <Users class="w-3.5 h-3.5" />
              <span>Группа</span>
            </button>
            <button @click="emit('logout')" title="Выйти"
                    class="w-8 h-8 rounded-lg hover:bg-red-500/10 text-(--text-muted) hover:text-red-500 flex items-center justify-center transition-colors">
              <LogOut class="w-4 h-4" />
            </button>
            <button @click="emit('close')"
                    class="w-8 h-8 rounded-lg hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-muted)">
              <X class="w-4 h-4" />
            </button>
          </div>
        </div>

        <div class="p-3 border-b border-(--border-hairline) relative space-y-2.5">
          <div class="grid grid-cols-3 gap-1 p-1 rounded-lg surface-subtle border border-(--border-hairline)">
            <button @click="activeTab = 'all'"
                    :class="['py-1 rounded-md text-xs font-medium transition-colors',
                      activeTab === 'all' ? 'bg-(--sheet-bg) text-(--text-ink)' : 'text-(--text-muted) hover:text-(--text-ink)']">
              Все
            </button>
            <button @click="activeTab = 'unread'"
                    :class="['py-1 rounded-md text-xs font-medium transition-colors flex items-center justify-center gap-1.5',
                      activeTab === 'unread' ? 'bg-(--sheet-bg) text-(--text-ink)' : 'text-(--text-muted) hover:text-(--text-ink)']">
              <span>Непрочитанные</span>
              <span v-if="unreadChatsCount > 0" class="px-1.5 rounded bg-(--chat-accent) text-white text-[10px] font-bold leading-4">{{ unreadChatsCount }}</span>
            </button>
            <button @click="activeTab = 'groups'"
                    :class="['py-1 rounded-md text-xs font-medium transition-colors',
                      activeTab === 'groups' ? 'bg-(--sheet-bg) text-(--text-ink)' : 'text-(--text-muted) hover:text-(--text-ink)']">
              Группы
            </button>
          </div>
          <input v-model="searchQuery" @input="onSearch" type="text" placeholder="Найти пользователя или чат..."
                 class="w-full surface-subtle border border-(--border-hairline) rounded-lg px-3.5 py-2 text-sm outline-none focus:border-(--chat-accent) select-text text-(--text-ink)">
          <div v-if="isSearchOpen" class="mt-2 surface-subtle border border-(--border-hairline) rounded-lg overflow-hidden max-h-40 overflow-y-auto thin-scroll">
            <div v-for="user in chat.users" :key="user.id" @click="startDm(user.id)"
                 class="flex items-center gap-3 px-3.5 py-2.5 hover:bg-(--sheet-hover) cursor-pointer">
              <div :class="['w-2 h-2 rounded-full shrink-0', isOnline(user.id) ? 'bg-(--status-online)' : 'bg-(--text-muted)']"></div>
              <span class="text-sm">{{ user.emojiPrefix || '' }} {{ user.username }}</span>
            </div>
            <div v-if="chat.users.length === 0" class="px-3.5 py-2 text-xs text-(--text-muted) text-center">Пользователи не найдены</div>
          </div>
        </div>

        <div class="flex-1 overflow-y-auto thin-scroll p-2 space-y-1">
          <template v-if="contactChats.length > 0">
            <div class="px-3 pt-1 pb-1 text-[10px] font-bold uppercase tracking-wider text-(--text-muted)">Контакты</div>
            <ChatListItem
              v-for="c in contactChats"
              :key="c.id"
              :chat-item="c"
              :active="chat.activeChat?.id === c.id"
              :is-muted="mutedChats.has(c.id)"
              :is-online="isOnline(c.otherUserId)"
              :show-split-button="Boolean(chat.activeChat && chat.activeChat.id !== c.id)"
              @select="(item) => { emit('openChat', item); emit('close'); }"
              @open-split="(item) => { emit('openSplit', item); emit('close'); }"
            />
          </template>

          <template v-if="otherDirectChats.length > 0">
            <div class="px-3 pt-2 pb-1 text-[10px] font-bold uppercase tracking-wider text-(--text-muted)">Личные</div>
            <ChatListItem
              v-for="c in otherDirectChats"
              :key="c.id"
              :chat-item="c"
              :active="chat.activeChat?.id === c.id"
              :is-muted="mutedChats.has(c.id)"
              :is-online="isOnline(c.otherUserId)"
              :show-split-button="Boolean(chat.activeChat && chat.activeChat.id !== c.id)"
              @select="(item) => { emit('openChat', item); emit('close'); }"
              @open-split="(item) => { emit('openSplit', item); emit('close'); }"
            />
          </template>

          <template v-if="groupChats.length > 0">
            <div class="px-3 pt-2 pb-1 text-[10px] font-bold uppercase tracking-wider text-(--text-muted)">Группы и каналы</div>
            <ChatListItem
              v-for="c in groupChats"
              :key="c.id"
              :chat-item="c"
              :active="chat.activeChat?.id === c.id"
              :is-muted="mutedChats.has(c.id)"
              :show-split-button="Boolean(chat.activeChat && chat.activeChat.id !== c.id)"
              @select="(item) => { emit('openChat', item); emit('close'); }"
              @open-split="(item) => { emit('openSplit', item); emit('close'); }"
            />
          </template>

          <div v-if="filteredChats.length === 0" class="py-10 text-center text-xs text-(--text-muted)">
            Ничего не найдено
          </div>
        </div>
      </div>
    </div>
  </Transition>
</template>
