<script setup lang="ts">
import { ref, computed } from 'vue';
import { useRouter } from 'vue-router';
import { useAuthStore } from '../store/auth';
import { useChatStore, type Chat } from '../store/chat';
import { useTheme } from '../composables/useTheme';
import { splitChatSections } from '../utils/chatFormat';
import ChatLogo from './ChatLogo.vue';
import ChatListItem from './ChatListItem.vue';
import {
  LayoutGrid,
  UserPlus,
  Search,
  X,
  PanelLeft,
  PanelTop,
  Sun,
  Moon,
  Shield
} from './icons';

const props = defineProps<{
  chatListPosition: 'top' | 'left';
  orderedChats: Chat[];
  mutedChats: Set<string>;
}>();

const emit = defineEmits<{
  openAllChats: [];
  openAddContacts: [];
  openChat: [chat: Chat];
  openSplit: [chat: Chat];
  togglePin: [chatId: string];
  togglePosition: [];
  openProfile: [];
}>();

const auth = useAuthStore();
const chat = useChatStore();
const router = useRouter();
const { isDark, toggleTheme } = useTheme();

const chatListFilter = ref('');
const activeTab = ref<'all' | 'unread' | 'groups'>('all');

const unreadChatsCount = computed(() => props.orderedChats.filter(c => c.unreadCount > 0).length);

const isOnline = (userId?: string | null) => !!userId && chat.onlineUsers.includes(userId);

const filteredPanelChats = computed(() => {
  const q = chatListFilter.value.trim().toLowerCase();
  return props.orderedChats.filter(c => {
    if (props.chatListPosition === 'left') {
      if (activeTab.value === 'unread' && !(c.unreadCount > 0)) return false;
      if (activeTab.value === 'groups' && c.type !== 0 && c.type !== 2) return false;
    }
    if (!q) return true;
    return (c.name || '').toLowerCase().includes(q) || (c.lastMessage || '').toLowerCase().includes(q);
  });
});

const sections = computed(() => splitChatSections(filteredPanelChats.value));
</script>

<template>
  <header :class="[
    'surface-strip rounded-xl flex gap-2.5 z-20 shrink-0',
    chatListPosition === 'left'
      ? 'w-full md:w-64 md:h-full md:flex-col px-3 py-2 md:py-3 md:px-2.5 items-center md:items-stretch'
      : 'w-full px-3 py-2 flex-row items-center'
  ]">
    <!-- Логотип -->
    <div :class="[
      'flex items-center gap-2 shrink-0',
      chatListPosition === 'left'
        ? 'pr-2 border-r md:pr-0 md:border-r-0 md:pb-2 md:border-b border-(--border-hairline) md:justify-between'
        : 'pr-2 border-r border-(--border-hairline)'
    ]">
      <div class="flex items-center gap-2">
        <div class="w-8 h-8 text-(--chat-accent) flex items-center justify-center">
          <ChatLogo class="w-7 h-7" />
        </div>
        <span class="hidden sm:inline font-bold text-sm tracking-tight">Pozitron</span>
      </div>
    </div>

    <!-- Кнопки "Все диалоги" и "Контакты" -->
    <div :class="[
      'flex items-center gap-1.5 shrink-0',
      chatListPosition === 'left' ? 'md:grid md:grid-cols-2 md:w-full' : ''
    ]">
      <button @click="emit('openAllChats')" title="Все диалоги"
              :class="[
                'flex items-center justify-center gap-1.5 px-3 py-1.5 rounded-lg bg-(--sheet-subtle) hover:bg-(--sheet-hover) text-xs font-medium transition-colors shrink-0',
                chatListPosition === 'left' ? 'md:px-2' : ''
              ]">
        <LayoutGrid class="w-3.5 h-3.5 text-(--text-secondary) shrink-0" />
        <span class="hidden sm:inline truncate">Диалоги</span>
      </button>
      <button @click="emit('openAddContacts')" title="Добавить контакты"
              :class="[
                'flex items-center justify-center gap-1.5 px-2.5 py-1.5 rounded-lg bg-(--sheet-subtle) hover:bg-(--sheet-hover) text-xs font-medium transition-colors shrink-0',
                chatListPosition === 'left' ? 'md:px-2' : ''
              ]">
        <UserPlus class="w-3.5 h-3.5 text-(--chat-accent) shrink-0" />
        <span class="hidden sm:inline truncate">Контакты</span>
      </button>
    </div>

    <!-- Поиск по панели чатов -->
    <div :class="[
      'hidden md:block relative shrink-0',
      chatListPosition === 'left' ? 'w-full' : 'w-36 lg:w-44'
    ]">
      <Search class="w-3.5 h-3.5 text-(--text-muted) absolute left-2.5 top-1/2 -translate-y-1/2 pointer-events-none" />
      <input v-model="chatListFilter" type="text" placeholder="Поиск чата..."
             class="w-full surface-subtle border border-(--border-hairline) focus:border-(--chat-accent) rounded-lg pl-8 pr-7 py-1.5 text-xs outline-none transition-colors select-text text-(--text-ink)">
      <button v-if="chatListFilter" @click="chatListFilter = ''" title="Очистить"
              class="absolute right-1.5 top-1/2 -translate-y-1/2 w-5 h-5 rounded hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-muted)">
        <X class="w-3 h-3" />
      </button>
    </div>

    <!-- Вкладки фильтрации в боковом режиме -->
    <div v-if="chatListPosition === 'left'" class="hidden md:grid grid-cols-3 gap-1 p-0.5 rounded-lg surface-subtle border border-(--border-hairline) shrink-0">
      <button @click="activeTab = 'all'"
              :class="['py-1 rounded-md text-[11px] font-medium transition-colors',
                activeTab === 'all' ? 'bg-(--sheet-bg) text-(--text-ink)' : 'text-(--text-muted) hover:text-(--text-ink)']">
        Все
      </button>
      <button @click="activeTab = 'unread'"
              :class="['py-1 rounded-md text-[11px] font-medium transition-colors flex items-center justify-center gap-1',
                activeTab === 'unread' ? 'bg-(--sheet-bg) text-(--text-ink)' : 'text-(--text-muted) hover:text-(--text-ink)']">
        <span>Новые</span>
        <span v-if="unreadChatsCount > 0" class="px-1 rounded bg-(--chat-accent) text-white text-[9px] font-bold leading-3.5">{{ unreadChatsCount }}</span>
      </button>
      <button @click="activeTab = 'groups'"
              :class="['py-1 rounded-md text-[11px] font-medium transition-colors',
                activeTab === 'groups' ? 'bg-(--sheet-bg) text-(--text-ink)' : 'text-(--text-muted) hover:text-(--text-ink)']">
        Группы
      </button>
    </div>

    <!-- Лента / боковой список живых чатов -->
    <div :class="[
      'flex-1 hidden md:flex py-0.5',
      chatListPosition === 'left'
        ? 'items-stretch overflow-x-hidden overflow-y-auto flex-col gap-1 thin-scroll'
        : 'items-center gap-2 overflow-x-auto no-scrollbar'
    ]">
      <template v-if="chat.loadingChats && orderedChats.length === 0">
        <div v-for="i in 5" :key="i"
             :class="['flex items-center gap-2.5 px-2.5 py-1.5 rounded-lg animate-pulse shrink-0', chatListPosition === 'left' ? 'w-full' : 'w-40']">
          <div class="w-8 h-8 rounded-lg bg-(--sheet-subtle) shrink-0"></div>
          <div class="flex-1 space-y-1.5 min-w-0">
            <div class="h-3 w-20 rounded bg-(--sheet-subtle)"></div>
            <div class="h-2.5 w-14 rounded bg-(--sheet-subtle)"></div>
          </div>
        </div>
      </template>

      <div v-else-if="chatListFilter.trim() && filteredPanelChats.length === 0"
           class="px-3 py-1.5 text-xs text-(--text-muted) shrink-0">
        Ничего не найдено
      </div>

      <!-- Боковой режим с секциями -->
      <template v-else-if="chatListPosition === 'left'">
        <template v-if="sections.pinned.length > 0">
          <div class="px-2 pt-1 pb-0.5 text-[10px] font-bold uppercase tracking-wider text-(--text-muted)">Закреплённые</div>
          <ChatListItem
            v-for="c in sections.pinned"
            :key="c.id"
            :chat-item="c"
            :compact="true"
            :active="chat.activeChat?.id === c.id"
            :is-muted="mutedChats.has(c.id)"
            :is-online="isOnline(c.otherUserId)"
            :show-hover-actions="true"
            :show-split-button="Boolean(chat.activeChat && chat.activeChat.id !== c.id)"
            class="w-full"
            @select="emit('openChat', $event)"
            @toggle-pin="emit('togglePin', $event)"
            @open-split="emit('openSplit', $event)"
          />
        </template>

        <template v-if="sections.contacts.length > 0 || !chatListFilter.trim()">
          <div class="px-2 pt-1.5 pb-0.5 flex items-center justify-between">
            <span class="text-[10px] font-bold uppercase tracking-wider text-(--text-muted)">Контакты</span>
            <button @click="emit('openAddContacts')" class="text-[10px] font-semibold text-(--chat-accent) hover:underline">
              + Добавить
            </button>
          </div>
          <p v-if="sections.contacts.length === 0" class="px-2 py-1 text-[11px] text-(--text-muted)">
            Нет добавленных контактов
          </p>
          <ChatListItem
            v-for="c in sections.contacts"
            :key="c.id"
            :chat-item="c"
            :compact="true"
            :active="chat.activeChat?.id === c.id"
            :is-muted="mutedChats.has(c.id)"
            :is-online="isOnline(c.otherUserId)"
            :show-hover-actions="true"
            :show-split-button="Boolean(chat.activeChat && chat.activeChat.id !== c.id)"
            class="w-full"
            @select="emit('openChat', $event)"
            @toggle-pin="emit('togglePin', $event)"
            @open-split="emit('openSplit', $event)"
          />
        </template>

        <template v-if="sections.directs.length > 0">
          <div class="px-2 pt-1.5 pb-0.5 text-[10px] font-bold uppercase tracking-wider text-(--text-muted)">Личные</div>
          <ChatListItem
            v-for="c in sections.directs"
            :key="c.id"
            :chat-item="c"
            :compact="true"
            :active="chat.activeChat?.id === c.id"
            :is-muted="mutedChats.has(c.id)"
            :is-online="isOnline(c.otherUserId)"
            :show-hover-actions="true"
            :show-split-button="Boolean(chat.activeChat && chat.activeChat.id !== c.id)"
            class="w-full"
            @select="emit('openChat', $event)"
            @toggle-pin="emit('togglePin', $event)"
            @open-split="emit('openSplit', $event)"
          />
        </template>

        <template v-if="sections.groups.length > 0">
          <div class="px-2 pt-1.5 pb-0.5 text-[10px] font-bold uppercase tracking-wider text-(--text-muted)">Группы и каналы</div>
          <ChatListItem
            v-for="c in sections.groups"
            :key="c.id"
            :chat-item="c"
            :compact="true"
            :active="chat.activeChat?.id === c.id"
            :is-muted="mutedChats.has(c.id)"
            :show-hover-actions="true"
            :show-split-button="Boolean(chat.activeChat && chat.activeChat.id !== c.id)"
            class="w-full"
            @select="emit('openChat', $event)"
            @toggle-pin="emit('togglePin', $event)"
            @open-split="emit('openSplit', $event)"
          />
        </template>
      </template>

      <!-- Верхняя горизонтальная лента -->
      <template v-else>
        <ChatListItem
          v-for="c in filteredPanelChats"
          :key="c.id"
          :chat-item="c"
          :compact="true"
          :active="chat.activeChat?.id === c.id"
          :is-muted="mutedChats.has(c.id)"
          :is-online="isOnline(c.otherUserId)"
          :show-contact-tag="true"
          :show-hover-actions="true"
          :show-split-button="Boolean(chat.activeChat && chat.activeChat.id !== c.id)"
          class="max-w-55"
          @select="emit('openChat', $event)"
          @toggle-pin="emit('togglePin', $event)"
          @open-split="emit('openSplit', $event)"
        />
      </template>
    </div>

    <!-- Правые / нижние контролы -->
    <div :class="[
      'flex items-center gap-1.5 shrink-0',
      chatListPosition === 'left'
        ? 'pl-2 border-l md:pl-0 md:border-l-0 md:pt-2 md:border-t border-(--border-hairline) md:justify-between'
        : 'pl-2 border-l border-(--border-hairline)'
    ]">
      <button @click="emit('togglePosition')" :title="chatListPosition === 'top' ? 'Закрепить панель слева' : 'Закрепить панель сверху'"
              class="hidden md:flex w-8 h-8 rounded-lg hover:bg-(--sheet-hover) items-center justify-center text-(--text-secondary) transition-colors">
        <PanelLeft v-if="chatListPosition === 'top'" class="w-4 h-4" />
        <PanelTop v-else class="w-4 h-4" />
      </button>
      <button @click="toggleTheme" :title="isDark ? 'Светлая тема' : 'Тёмная тема'"
              class="w-8 h-8 rounded-lg hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-secondary) transition-colors">
        <Sun v-if="isDark" class="w-4 h-4" />
        <Moon v-else class="w-4 h-4" />
      </button>
      <button v-if="auth.user?.role === 1" @click="router.push('/admin')" title="Админ панель"
              class="w-8 h-8 rounded-lg hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-secondary) transition-colors">
        <Shield class="w-4 h-4" />
      </button>
      <button @click="emit('openProfile')" title="Профиль" class="relative cursor-pointer ml-0.5">
        <img v-if="auth.user?.avatarUrl" :src="auth.user.avatarUrl" class="w-8 h-8 rounded-lg object-cover border border-(--border-strong)">
        <div v-else class="w-8 h-8 rounded-lg bg-(--chat-accent) flex items-center justify-center text-xs font-bold text-white">
          {{ auth.user?.username?.[0]?.toUpperCase() }}
        </div>
        <span class="absolute -bottom-0.5 -right-0.5 w-2.5 h-2.5 rounded-full bg-(--status-online) ring-2 ring-(--sheet-bg)"></span>
      </button>
    </div>
  </header>
</template>
