<script setup lang="ts">
import { ref, computed, onMounted } from 'vue';
import { useRouter } from 'vue-router';
import { useAuthStore } from '../store/auth';
import api from '../api';
import { useToast } from '../composables/useToast';
import { ChevronLeft, Settings, BarChart3, Users, MessageSquare, User, Folder, Ban } from '../components/icons';

const router = useRouter();
const auth = useAuthStore();
const { showToast } = useToast();

const confirmModal = ref<{ title: string; onConfirm: () => Promise<void> } | null>(null);
const confirmRunning = ref(false);
const runConfirmedAction = async () => {
  if (!confirmModal.value) return;
  confirmRunning.value = true;
  try {
    await confirmModal.value.onConfirm();
    confirmModal.value = null;
  } finally {
    confirmRunning.value = false;
  }
};

// Активная вкладка: 'stats' | 'users' | 'messages'
const activeTab = ref<'stats' | 'users' | 'messages'>('stats');
const loading = ref(false);

// Данные
const stats = ref<any>(null);
const users = ref<any[]>([]);
const messages = ref<any[]>([]);
const userSearch = ref('');
const messageSearch = ref('');
const usersLimit = ref(30);
const messagesLimit = ref(30);

const filteredUsers = computed(() => {
  const q = userSearch.value.trim().toLowerCase();
  const list = q ? users.value.filter(u => u.username?.toLowerCase().includes(q)) : users.value;
  return list.slice(0, usersLimit.value);
});
const totalFilteredUsers = computed(() => {
  const q = userSearch.value.trim().toLowerCase();
  return q ? users.value.filter(u => u.username?.toLowerCase().includes(q)).length : users.value.length;
});
const filteredMessages = computed(() => {
  const q = messageSearch.value.trim().toLowerCase();
  const list = q
    ? messages.value.filter(m =>
        m.content?.toLowerCase().includes(q) ||
        m.username?.toLowerCase().includes(q) ||
        m.chatName?.toLowerCase().includes(q)
      )
    : messages.value;
  return list.slice(0, messagesLimit.value);
});
const totalFilteredMessages = computed(() => {
  const q = messageSearch.value.trim().toLowerCase();
  return q
    ? messages.value.filter(m =>
        m.content?.toLowerCase().includes(q) ||
        m.username?.toLowerCase().includes(q) ||
        m.chatName?.toLowerCase().includes(q)
      ).length
    : messages.value.length;
});

// Модалка сброса пароля
const resetPasswordModal = ref(false);
const resetPasswordUser = ref<any>(null);
const newPassword = ref('');
const resetLoading = ref(false);

// Загрузка статистики
const loadStats = async () => {
  loading.value = true;
  try {
    const { data } = await api.get('/admin/stats');
    console.log('stats:', data);
    stats.value = data;
  } catch (e) {
    console.error('stats error:', e);
  } finally {
    loading.value = false;
  }
};

// Загрузка пользователей
const loadUsers = async () => {
  loading.value = true;
  try {
    const { data } = await api.get('/admin/users');
    users.value = data;
  } finally {
    loading.value = false;
  }
};

// Загрузка сообщений
const loadMessages = async () => {
  loading.value = true;
  try {
    const { data } = await api.get('/admin/messages');
    messages.value = data;
  } finally {
    loading.value = false;
  }
};

// Переключение вкладки
const switchTab = async (tab: 'stats' | 'users' | 'messages') => {
  activeTab.value = tab;
  if (tab === 'stats') await loadStats();
  if (tab === 'users') await loadUsers();
  if (tab === 'messages') await loadMessages();
};

// Удалить пользователя
const deleteUser = (user: any) => {
  confirmModal.value = {
    title: `Удалить пользователя ${user.username}?`,
    onConfirm: async () => {
      try {
        await api.delete(`/admin/users/${user.id}`);
        users.value = users.value.filter(u => u.id !== user.id);
        showToast('Пользователь удалён', 'success');
      } catch (e: any) {
        showToast(e.response?.data || 'Ошибка при удалении', 'error');
      }
    }
  };
};

// Заблокировать / разблокировать
const toggleBan = async (user: any) => {
  try {
    const { data } = await api.post(`/admin/users/${user.id}/ban`);
    user.isBanned = data.isBanned;
  } catch (e: any) {
    showToast(e.response?.data || 'Ошибка', 'error');
  }
};

// Открыть модалку сброса пароля
const openResetPassword = (user: any) => {
  resetPasswordUser.value = user;
  newPassword.value = '';
  resetPasswordModal.value = true;
};

// Сбросить пароль
const submitResetPassword = async () => {
  if (!newPassword.value.trim()) return;
  resetLoading.value = true;
  try {
    await api.post(`/admin/users/${resetPasswordUser.value.id}/reset-password`, {
      newPassword: newPassword.value
    });
    resetPasswordModal.value = false;
    showToast('Пароль изменён', 'success');
  } catch (e: any) {
    showToast(e.response?.data || 'Ошибка', 'error');
  } finally {
    resetLoading.value = false;
  }
};

// Удалить сообщение
const deleteMessage = (messageId: string) => {
  confirmModal.value = {
    title: 'Удалить сообщение?',
    onConfirm: async () => {
      try {
        await api.delete(`/admin/messages/${messageId}`);
        messages.value = messages.value.filter(m => m.id !== messageId);
        showToast('Сообщение удалено', 'success');
      } catch (e: any) {
        showToast(e.response?.data || 'Ошибка', 'error');
      }
    }
  };
};

const formatDate = (d: string) =>
  new Date(d).toLocaleDateString('ru-RU', { day: '2-digit', month: '2-digit', year: '2-digit', hour: '2-digit', minute: '2-digit' });

const handleLogout = () => {
  auth.logout();
  router.push('/');
};

onMounted(() => loadStats());
</script>

<template>
  <div class="min-h-screen bg-[var(--canvas-bg)] text-[var(--text-ink)] font-sans overflow-y-auto">

    <!-- Шапка -->
    <header class="bg-[var(--sheet-bg)] border-b border-[var(--border-hairline)] px-6 py-4 flex items-center justify-between">
      <div class="flex items-center gap-3">
        <button @click="router.push('/chat')"
                class="w-9 h-9 flex items-center justify-center rounded-lg hover:bg-[var(--sheet-hover)] transition-colors text-[var(--chat-accent)]">
          <ChevronLeft class="w-5 h-5" />
        </button>
        <div>
          <h1 class="text-lg font-bold tracking-tight flex items-center gap-2">
            <Settings class="w-4 h-4 text-[var(--text-muted)]" />
            <span>Админ панель</span>
          </h1>
          <p class="text-xs text-[var(--text-muted)]">Pozitron</p>
        </div>
      </div>
      <button @click="handleLogout"
              class="px-3 py-2 rounded-lg bg-red-500/10 hover:bg-red-500/20 text-red-500 dark:text-red-400 text-xs font-bold transition-colors border border-red-500/20">
        Выйти
      </button>
    </header>

    <!-- Вкладки -->
    <div class="flex gap-1 px-6 pt-6">
      <button v-for="tab in [
        { key: 'stats', label: 'Статистика', icon: BarChart3 },
        { key: 'users', label: 'Пользователи', icon: Users },
        { key: 'messages', label: 'Сообщения', icon: MessageSquare }
      ]" :key="tab.key"
        @click="switchTab(tab.key as any)"
        :class="[
          'px-4 py-2 rounded-lg text-sm font-semibold transition-colors flex items-center gap-2',
          activeTab === tab.key
            ? 'bg-[var(--chat-accent)] text-white'
            : 'bg-[var(--sheet-subtle)] text-[var(--text-secondary)] hover:bg-[var(--sheet-hover)]'
        ]">
        <component :is="tab.icon" class="w-4 h-4" />
        <span>{{ tab.label }}</span>
      </button>
    </div>

    <div class="px-6 py-6">

      <!-- Скелетоны загрузки -->
      <div v-if="loading && activeTab === 'stats'" class="grid grid-cols-2 md:grid-cols-4 gap-4">
        <div v-for="i in 4" :key="i" class="surface-sheet rounded-xl p-5 space-y-3 animate-pulse">
          <div class="w-10 h-10 rounded-lg bg-[var(--sheet-subtle)]"></div>
          <div class="h-6 w-16 rounded bg-[var(--sheet-subtle)]"></div>
          <div class="h-3 w-24 rounded bg-[var(--sheet-subtle)]"></div>
        </div>
      </div>
      <div v-else-if="loading" class="space-y-3">
        <div v-for="i in 6" :key="i" class="surface-sheet rounded-xl p-4 flex items-center gap-4 animate-pulse">
          <div class="w-10 h-10 rounded-lg bg-[var(--sheet-subtle)] shrink-0"></div>
          <div class="flex-1 space-y-2">
            <div class="h-3.5 w-32 rounded bg-[var(--sheet-subtle)]"></div>
            <div class="h-3 w-48 rounded bg-[var(--sheet-subtle)]"></div>
          </div>
        </div>
      </div>

      <!-- ===== СТАТИСТИКА ===== -->
      <div v-if="!loading && activeTab === 'stats' && stats" class="grid grid-cols-2 md:grid-cols-4 gap-4">
        <div v-for="item in [
          { label: 'Пользователей', value: stats.totalUsers, icon: User },
          { label: 'Сообщений', value: stats.totalMessages, icon: MessageSquare },
          { label: 'Чатов', value: stats.totalChats, icon: Folder },
          { label: 'Заблокировано', value: stats.bannedUsers, icon: Ban },
        ]" :key="item.label"
          class="surface-sheet rounded-xl p-5">
          <div class="w-10 h-10 rounded-lg bg-[var(--sheet-subtle)] border border-[var(--border-hairline)] text-[var(--chat-accent)] flex items-center justify-center mb-3">
            <component :is="item.icon" class="w-5 h-5" />
          </div>
          <p class="text-2xl font-bold">{{ item.value }}</p>
          <p class="text-xs text-[var(--text-muted)] mt-1">{{ item.label }}</p>
        </div>
      </div>

      <!-- ===== ПОЛЬЗОВАТЕЛИ ===== -->
      <div v-if="!loading && activeTab === 'users'" class="space-y-3">
        <div class="flex items-center justify-between gap-3">
          <input v-model="userSearch" @input="usersLimit = 30" type="text" placeholder="Поиск по никнейму..."
                 class="w-full sm:max-w-xs surface-sheet border border-[var(--border-hairline)] rounded-lg px-3.5 py-2 text-xs outline-none focus:border-[var(--chat-accent)] select-text">
          <span class="text-xs text-[var(--text-muted)] shrink-0">Всего: {{ totalFilteredUsers }}</span>
        </div>
        <div v-for="user in filteredUsers" :key="user.id"
             class="surface-sheet rounded-xl p-4 flex items-center gap-4">

          <!-- Аватар -->
          <img v-if="user.avatarUrl" :src="user.avatarUrl" class="w-10 h-10 rounded-lg object-cover shrink-0">
          <div v-else class="w-10 h-10 rounded-lg bg-[var(--chat-accent)] text-white flex items-center justify-center font-bold text-sm shrink-0">
            {{ user.username?.[0]?.toUpperCase() }}
          </div>

          <!-- Инфо -->
          <div class="flex-1 min-w-0">
            <div class="flex items-center gap-2 flex-wrap">
              <span class="font-bold text-sm">{{ user.emojiPrefix }} {{ user.username }}</span>
              <span v-if="user.role === 1"
                    class="px-2 py-0.5 bg-[var(--chat-accent)]/15 text-[var(--chat-accent)] text-[10px] font-bold rounded border border-[var(--chat-accent)]/25">
                ADMIN
              </span>
              <span v-if="user.isBanned"
                    class="px-2 py-0.5 bg-red-500/15 text-red-400 text-[10px] font-bold rounded border border-red-500/25">
                БАН
              </span>
            </div>
            <p class="text-xs text-[var(--text-muted)] mt-0.5">
              {{ user.messageCount }} сообщ. · {{ formatDate(user.createdAt) }}
            </p>
          </div>

          <!-- Кнопки действий (только для не-админов) -->
          <div v-if="user.role !== 1" class="flex items-center gap-2 shrink-0">
            <button @click="openResetPassword(user)"
                    class="w-8 h-8 flex items-center justify-center rounded-lg bg-[var(--sheet-subtle)] hover:bg-[var(--sheet-hover)] text-[var(--text-secondary)] hover:text-[var(--text-ink)] transition-colors"
                    title="Сбросить пароль">
              <svg xmlns="http://www.w3.org/2000/svg" class="w-4 h-4" fill="none" viewBox="0 0 24 24" stroke="currentColor">
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M15 7a2 2 0 012 2m4 0a6 6 0 01-7.743 5.743L11 17H9v2H7v2H4a1 1 0 01-1-1v-2.586a1 1 0 01.293-.707l5.964-5.964A6 6 0 1121 9z" />
              </svg>
            </button>

            <button @click="toggleBan(user)"
                    :class="['w-8 h-8 flex items-center justify-center rounded-lg transition-colors',
                      user.isBanned
                        ? 'bg-[var(--chat-accent)]/15 hover:bg-[var(--chat-accent)]/25 text-[var(--chat-accent)]'
                        : 'bg-[var(--sheet-subtle)] hover:bg-amber-600/20 text-[var(--text-secondary)] hover:text-amber-400']"
                    :title="user.isBanned ? 'Разблокировать' : 'Заблокировать'">
              <svg v-if="!user.isBanned" xmlns="http://www.w3.org/2000/svg" class="w-4 h-4" fill="none" viewBox="0 0 24 24" stroke="currentColor">
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M18.364 18.364A9 9 0 005.636 5.636m12.728 12.728A9 9 0 015.636 5.636m12.728 12.728L5.636 5.636" />
              </svg>
              <svg v-else xmlns="http://www.w3.org/2000/svg" class="w-4 h-4" fill="none" viewBox="0 0 24 24" stroke="currentColor">
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 12l2 2 4-4m6 2a9 9 0 11-18 0 9 9 0 0118 0z" />
              </svg>
            </button>

            <button @click="deleteUser(user)"
                    class="w-8 h-8 flex items-center justify-center rounded-lg bg-[var(--sheet-subtle)] hover:bg-red-600/25 text-[var(--text-secondary)] hover:text-red-400 transition-colors"
                    title="Удалить">
              <svg xmlns="http://www.w3.org/2000/svg" class="w-4 h-4" fill="none" viewBox="0 0 24 24" stroke="currentColor">
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M19 7l-.867 12.142A2 2 0 0116.138 21H7.862a2 2 0 01-1.995-1.858L5 7m5 4v6m4-6v6m1-10V4a1 1 0 00-1-1h-4a1 1 0 00-1 1v3M4 7h16" />
              </svg>
            </button>
          </div>
        </div>
        <div v-if="filteredUsers.length < totalFilteredUsers" class="pt-2 text-center">
          <button @click="usersLimit += 30" class="px-4 py-2 rounded-lg surface-sheet hover:bg-[var(--sheet-hover)] text-xs font-medium text-[var(--text-secondary)]">
            Показать ещё ({{ totalFilteredUsers - filteredUsers.length }})
          </button>
        </div>
      </div>

      <!-- ===== СООБЩЕНИЯ ===== -->
      <div v-if="!loading && activeTab === 'messages'" class="space-y-2.5">
        <div class="flex items-center justify-between gap-3">
          <input v-model="messageSearch" @input="messagesLimit = 30" type="text" placeholder="Поиск по тексту, автору или чату..."
                 class="w-full sm:max-w-xs surface-sheet border border-[var(--border-hairline)] rounded-lg px-3.5 py-2 text-xs outline-none focus:border-[var(--chat-accent)] select-text">
          <span class="text-xs text-[var(--text-muted)] shrink-0">Всего: {{ totalFilteredMessages }}</span>
        </div>
        <div v-for="msg in filteredMessages" :key="msg.id"
             class="surface-sheet rounded-xl px-4 py-3 flex items-start gap-3">
          <div class="flex-1 min-w-0">
            <div class="flex items-center gap-2 mb-1">
              <span class="text-xs font-bold text-[var(--chat-accent)]">{{ msg.username }}</span>
              <span class="text-[10px] text-[var(--text-muted)]">в {{ msg.chatName }}</span>
              <span class="text-[10px] text-[var(--text-muted)]">· {{ formatDate(msg.sentAt) }}</span>
            </div>
            <p class="text-sm text-[var(--text-secondary)] break-words">{{ msg.content }}</p>
          </div>
          <button @click="deleteMessage(msg.id)"
                  class="w-7 h-7 flex items-center justify-center rounded-lg bg-[var(--sheet-subtle)] hover:bg-red-600/25 text-[var(--text-muted)] hover:text-red-400 transition-colors shrink-0 mt-0.5">
            <svg xmlns="http://www.w3.org/2000/svg" class="w-3.5 h-3.5" fill="none" viewBox="0 0 24 24" stroke="currentColor">
              <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M19 7l-.867 12.142A2 2 0 0116.138 21H7.862a2 2 0 01-1.995-1.858L5 7m5 4v6m4-6v6m1-10V4a1 1 0 00-1-1h-4a1 1 0 00-1 1v3M4 7h16" />
            </svg>
          </button>
        </div>
        <div v-if="filteredMessages.length < totalFilteredMessages" class="pt-2 text-center">
          <button @click="messagesLimit += 30" class="px-4 py-2 rounded-lg surface-sheet hover:bg-[var(--sheet-hover)] text-xs font-medium text-[var(--text-secondary)]">
            Показать ещё ({{ totalFilteredMessages - filteredMessages.length }})
          </button>
        </div>
      </div>

    </div>

    <!-- ===== МОДАЛКА СБРОСА ПАРОЛЯ ===== -->
    <Transition name="fade">
      <div v-if="resetPasswordModal" class="fixed inset-0 z-50 flex items-end sm:items-center justify-center p-4">
        <div @click="resetPasswordModal = false" class="absolute inset-0 bg-black/70"></div>
        <div class="relative surface-sheet w-full sm:max-w-sm rounded-t-xl sm:rounded-xl p-6">
          <h3 class="font-bold text-lg mb-1">Сброс пароля</h3>
          <p class="text-sm text-[var(--text-muted)] mb-4">Пользователь: <span class="text-[var(--text-ink)] font-bold">{{ resetPasswordUser?.username }}</span></p>
          <input v-model="newPassword" type="text" placeholder="Новый пароль"
                 class="w-full surface-subtle border border-[var(--border-hairline)] rounded-lg px-4 py-3 text-sm outline-none focus:border-[var(--chat-accent)] mb-4 select-text">
          <div class="flex gap-3">
            <button @click="resetPasswordModal = false"
                    class="flex-1 bg-[var(--sheet-subtle)] hover:bg-[var(--sheet-hover)] font-bold py-3 rounded-lg text-sm transition-colors">
              Отмена
            </button>
            <button @click="submitResetPassword" :disabled="resetLoading || !newPassword.trim()"
                    class="flex-1 bg-[var(--chat-accent)] text-white font-bold py-3 rounded-lg text-sm transition-opacity hover:opacity-90 disabled:opacity-50">
              {{ resetLoading ? 'Сохраняем...' : 'Сохранить' }}
            </button>
          </div>
        </div>
      </div>
    </Transition>

    <!-- ===== МОДАЛКА ПОДТВЕРЖДЕНИЯ ===== -->
    <Transition name="fade">
      <div v-if="confirmModal" class="fixed inset-0 z-50 flex items-center justify-center p-4">
        <div @click="confirmModal = null" class="absolute inset-0 bg-black/70"></div>
        <div class="relative surface-sheet w-full max-w-xs rounded-xl p-5 space-y-4">
          <p class="text-sm font-semibold text-[var(--text-ink)]">{{ confirmModal.title }}</p>
          <div class="flex gap-2.5">
            <button @click="confirmModal = null"
                    class="flex-1 bg-[var(--sheet-subtle)] hover:bg-[var(--sheet-hover)] font-semibold py-2.5 rounded-lg text-xs transition-colors">
              Отмена
            </button>
            <button @click="runConfirmedAction" :disabled="confirmRunning"
                    class="flex-1 bg-red-500 hover:bg-red-600 text-white font-semibold py-2.5 rounded-lg text-xs transition-colors disabled:opacity-50">
              {{ confirmRunning ? 'Удаление...' : 'Удалить' }}
            </button>
          </div>
        </div>
      </div>
    </Transition>

  </div>
</template>

<style scoped>
.fade-enter-active, .fade-leave-active { transition: opacity 0.2s ease; }
.fade-enter-from, .fade-leave-to { opacity: 0; }
</style>