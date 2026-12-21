<script setup lang="ts">
import { ref, computed, watch } from 'vue';
import { useAuthStore } from '../store/auth';
import { useTheme, ACCENT_PRESETS, SURFACE_PRESETS } from '../composables/useTheme';
import { useSound } from '../composables/useSound';
import { useToast } from '../composables/useToast';
import {
  X,
  Camera,
  User,
  Lock,
  Settings,
  Smile,
  Bell,
  BellOff,
  Sun,
  Moon,
  PanelTop,
  PanelLeft,
  Volume2,
  VolumeX,
  LogOut,
  Eye,
  EyeOff
} from './icons';

const props = defineProps<{
  open: boolean;
  userAvatars: string[];
  chatListPosition: 'top' | 'left';
  notificationPermission: NotificationPermission;
}>();

const emit = defineEmits<{
  close: [];
  openAvatarViewer: [list: string[], index: number];
  selectAvatarFile: [file: File];
  toggleChatListPosition: [];
  requestNotifications: [];
  logout: [];
}>();

const auth = useAuthStore();
const {
  isDark,
  accentId,
  customAccent,
  surfaceId,
  isCustomTheme,
  setDark,
  setAccent,
  setCustomAccent,
  setSurface,
  resetTheme
} = useTheme();
const { soundEnabled, toggleSound } = useSound();
const { showToast } = useToast();

type ProfileTab = 'profile' | 'security' | 'settings';
const activeTab = ref<ProfileTab>('profile');

const newUsername = ref('');
const userPrefix = ref('');
const usernameError = ref('');
const isSavingProfile = ref(false);
const isEmojiPickerOpen = ref(false);
const emojiSearch = ref('');

const emojiCategories = [
  { label: 'Смайлы', emojis: ['😀','😁','😂','🤣','😃','😄','😅','😆','😉','😊','😋','😎','😍','🥰','😘','🙂','🤗','🤩','🤔','😐','😶','🙄','😏','😢','😭','😤','😠','😡','🤬','😷','🤒','🥱'] },
  { label: 'Жесты', emojis: ['👋','✋','👌','✌️','🤞','👍','👎','✊','👏','🙌','🙏','💪','🦾'] },
  { label: 'Сердца', emojis: ['❤️','🧡','💛','💚','💙','💜','🖤','🤍','💔','💕','💞','💓','💗','💖','💘','💝'] },
  { label: 'Символы', emojis: ['✨','⭐','🌟','💫','⚡','🔥','🌈','☄️','🌊','💥','🎉','🎊','🎁','🏆','🎯','🎲','🎨'] }
];

const filteredProfileEmojis = computed(() => {
  if (!emojiSearch.value.trim()) return emojiCategories;
  const all = emojiCategories.flatMap(c => c.emojis);
  return [{ label: 'Все символы', emojis: all }];
});

const currentAvatar = computed(() => auth.user?.avatarUrl || '');

const hasProfileChanges = computed(() => {
  const curName = auth.user?.username || '';
  const curPrefix = auth.user?.emojiPrefix || '';
  return newUsername.value.trim() !== curName || userPrefix.value !== curPrefix;
});

const currentPassword = ref('');
const newPassword = ref('');
const confirmPassword = ref('');
const showCurrentPwd = ref(false);
const showNewPwd = ref(false);
const showConfirmPwd = ref(false);
const passwordError = ref('');
const isChangingPassword = ref(false);

const resetPasswordForm = () => {
  currentPassword.value = '';
  newPassword.value = '';
  confirmPassword.value = '';
  showCurrentPwd.value = false;
  showNewPwd.value = false;
  showConfirmPwd.value = false;
  passwordError.value = '';
};

watch(
  () => props.open,
  (val) => {
    if (val) {
      activeTab.value = 'profile';
      newUsername.value = auth.user?.username || '';
      userPrefix.value = auth.user?.emojiPrefix || '';
      usernameError.value = '';
      isEmojiPickerOpen.value = false;
      emojiSearch.value = '';
      resetPasswordForm();
    }
  }
);

const triggerAvatarUpload = () => {
  document.getElementById('profileAvatarFileInput')?.click();
};

const onFileChange = (e: Event) => {
  const target = e.target as HTMLInputElement;
  if (target.files && target.files[0]) {
    emit('selectAvatarFile', target.files[0]);
    target.value = '';
  }
};

const saveProfile = async () => {
  usernameError.value = '';
  const trimmed = newUsername.value.trim();
  if (trimmed.length < 3) {
    usernameError.value = 'Ник должен быть не короче 3 символов';
    return;
  }
  isSavingProfile.value = true;
  try {
    if (trimmed !== auth.user?.username) {
      await auth.changeUsername(trimmed);
    }
    await auth.updateProfile({ emojiPrefix: userPrefix.value, displayName: trimmed });
    showToast('Профиль обновлён', 'success');
    emit('close');
  } catch (e: any) {
    usernameError.value = e.response?.data || 'Не удалось сохранить профиль';
  } finally {
    isSavingProfile.value = false;
  }
};

const submitPasswordChange = async () => {
  passwordError.value = '';
  if (!currentPassword.value) {
    passwordError.value = 'Введите текущий пароль';
    return;
  }
  if (newPassword.value.length < 8) {
    passwordError.value = 'Новый пароль должен быть не короче 8 символов';
    return;
  }
  if (newPassword.value !== confirmPassword.value) {
    passwordError.value = 'Новые пароли не совпадают';
    return;
  }
  if (newPassword.value === currentPassword.value) {
    passwordError.value = 'Новый пароль должен отличаться от текущего';
    return;
  }
  isChangingPassword.value = true;
  try {
    await auth.changePassword(currentPassword.value, newPassword.value);
    showToast('Пароль успешно изменён', 'success');
    resetPasswordForm();
  } catch (e: any) {
    const msg = e.response?.data;
    passwordError.value = typeof msg === 'string' ? msg : 'Не удалось изменить пароль';
  } finally {
    isChangingPassword.value = false;
  }
};
</script>

<template>
  <Transition name="fade">
    <div v-if="open" class="fixed inset-0 z-50 flex items-end sm:items-center justify-center sm:p-4">
      <div @click="emit('close')" class="absolute inset-0 bg-black/65"></div>

      <div @click.stop class="relative surface-sheet border border-(--border-hairline) w-full sm:max-w-md rounded-t-2xl sm:rounded-xl overflow-hidden flex flex-col max-h-[90dvh]">
        <!-- Шапка модалки -->
        <div class="px-5 py-3.5 border-b border-(--border-hairline) flex items-center justify-between shrink-0">
          <h3 class="text-sm font-semibold text-(--text-ink)">Мой профиль</h3>
          <button @click="emit('close')" title="Закрыть"
                  class="w-8 h-8 rounded-lg hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-muted) transition-colors">
            <X class="w-4 h-4" />
          </button>
        </div>

        <!-- Карточка пользователя -->
        <div class="px-5 py-4 border-b border-(--border-hairline) bg-(--sheet-subtle)/60 flex items-center gap-4 shrink-0">
          <div class="relative shrink-0">
            <div @click="userAvatars.length > 0 ? emit('openAvatarViewer', userAvatars, 0) : triggerAvatarUpload()"
                 class="cursor-pointer group relative">
              <img v-if="currentAvatar" :src="currentAvatar" class="w-16 h-16 rounded-xl object-cover border border-(--border-hairline)">
              <div v-else class="w-16 h-16 rounded-xl bg-(--sheet-bg) border border-(--border-hairline) flex items-center justify-center text-xl font-bold uppercase text-(--text-ink)">
                {{ auth.user?.username?.[0] }}
              </div>
            </div>
            <button @click.stop="triggerAvatarUpload" title="Загрузить новое фото"
                    class="absolute -bottom-1.5 -right-1.5 w-7 h-7 rounded-full bg-(--chat-accent) text-white flex items-center justify-center border-2 border-(--sheet-bg) hover:opacity-90 transition-opacity">
              <Camera class="w-3.5 h-3.5" />
            </button>
            <input id="profileAvatarFileInput" type="file" class="hidden" accept="image/*" @change="onFileChange">
          </div>

          <div class="min-w-0 flex-1">
            <div class="flex items-center gap-1.5">
              <span v-if="userPrefix" class="text-lg leading-none shrink-0">{{ userPrefix }}</span>
              <p class="text-base font-bold text-(--text-ink) truncate">{{ newUsername.trim() || auth.user?.username }}</p>
            </div>
            <div class="flex items-center gap-1.5 mt-0.5 text-xs text-(--text-muted)">
              <span class="w-2 h-2 rounded-full bg-(--status-online) shrink-0"></span>
              <span>в сети</span>
              <span v-if="auth.user?.role === 1 || auth.user?.role === 'Admin'" class="ml-1 px-1.5 py-0.5 rounded text-[10px] font-semibold bg-(--chat-accent)/15 text-(--chat-accent)">
                Админ
              </span>
            </div>
            <div v-if="userAvatars.length > 1" class="flex items-center gap-1.5 mt-2 overflow-x-auto thin-scroll">
              <img v-for="(av, idx) in userAvatars" :key="av" :src="av" @click="emit('openAvatarViewer', userAvatars, idx)"
                   :class="['w-7 h-7 rounded-md object-cover cursor-pointer border transition-colors shrink-0', idx === 0 ? 'border-(--chat-accent)' : 'border-transparent opacity-70 hover:opacity-100']">
            </div>
          </div>
        </div>

        <!-- Сегментированные вкладки -->
        <div class="px-5 pt-3.5 shrink-0">
          <div class="grid grid-cols-3 gap-1 p-1 rounded-lg surface-subtle border border-(--border-hairline)">
            <button @click="activeTab = 'profile'"
                    :class="['flex items-center justify-center gap-1.5 py-1.5 rounded-md text-xs font-medium transition-colors', activeTab === 'profile' ? 'bg-(--sheet-bg) text-(--text-ink) border border-(--border-hairline)' : 'text-(--text-muted) hover:text-(--text-ink)']">
              <User class="w-3.5 h-3.5" />
              <span>Профиль</span>
            </button>
            <button @click="activeTab = 'security'; isEmojiPickerOpen = false"
                    :class="['flex items-center justify-center gap-1.5 py-1.5 rounded-md text-xs font-medium transition-colors', activeTab === 'security' ? 'bg-(--sheet-bg) text-(--text-ink) border border-(--border-hairline)' : 'text-(--text-muted) hover:text-(--text-ink)']">
              <Lock class="w-3.5 h-3.5" />
              <span>Пароль</span>
            </button>
            <button @click="activeTab = 'settings'; isEmojiPickerOpen = false"
                    :class="['flex items-center justify-center gap-1.5 py-1.5 rounded-md text-xs font-medium transition-colors', activeTab === 'settings' ? 'bg-(--sheet-bg) text-(--text-ink) border border-(--border-hairline)' : 'text-(--text-muted) hover:text-(--text-ink)']">
              <Settings class="w-3.5 h-3.5" />
              <span>Настройки</span>
            </button>
          </div>
        </div>

        <!-- Тело вкладок -->
        <div class="p-5 overflow-y-auto thin-scroll flex-1">
          <!-- ВКЛАДКА ПРОФИЛЯ -->
          <div v-if="activeTab === 'profile'" class="space-y-4">
            <div>
              <label class="text-[11px] font-semibold text-(--text-muted) uppercase tracking-wider mb-1.5 block">Никнейм</label>
              <input v-model="newUsername" type="text" placeholder="username" maxlength="32" @input="usernameError = ''"
                     :class="['w-full surface-subtle border rounded-lg px-3.5 py-2.5 text-sm outline-none transition-colors select-text text-(--text-ink)', usernameError ? 'border-red-500/70' : 'border-(--border-hairline) focus:border-(--chat-accent)']">
              <p v-if="usernameError" class="text-[11px] text-red-400 mt-1">{{ usernameError }}</p>
            </div>

            <div>
              <div class="flex items-center justify-between mb-1.5">
                <label class="text-[11px] font-semibold text-(--text-muted) uppercase tracking-wider">Префикс возле ника</label>
                <button v-if="userPrefix" @click="userPrefix = ''" class="text-[11px] text-(--text-muted) hover:text-(--text-ink)">
                  Очистить
                </button>
              </div>
              <div class="flex gap-2">
                <input v-model="userPrefix" type="text" placeholder="Нет" maxlength="2"
                       class="flex-1 surface-subtle border border-(--border-hairline) rounded-lg px-3.5 py-2 text-center text-xl outline-none focus:border-(--chat-accent) select-text text-(--text-ink)">
                <button @click.stop="isEmojiPickerOpen = !isEmojiPickerOpen"
                        :class="['px-3.5 rounded-lg border flex items-center gap-1.5 text-xs font-medium transition-colors', isEmojiPickerOpen ? 'bg-(--chat-accent)/15 border-(--chat-accent) text-(--chat-accent)' : 'surface-subtle border-(--border-hairline) text-(--text-secondary) hover:text-(--text-ink)']">
                  <Smile class="w-4 h-4" />
                  <span>Выбрать</span>
                </button>
              </div>

              <Transition name="picker">
                <div v-if="isEmojiPickerOpen" class="mt-2 surface-subtle border border-(--border-hairline) rounded-lg overflow-hidden" @click.stop>
                  <div class="p-2 border-b border-(--border-hairline)">
                    <input v-model="emojiSearch" type="text" placeholder="Поиск эмодзи..."
                           class="w-full surface-sheet border border-(--border-hairline) rounded-md px-3 py-1.5 text-xs outline-none select-text text-(--text-ink)">
                  </div>
                  <div class="max-h-40 overflow-y-auto thin-scroll p-2 space-y-2.5">
                    <div v-for="cat in filteredProfileEmojis" :key="cat.label">
                      <p class="text-[10px] font-bold text-(--text-muted) uppercase px-1 mb-1">{{ cat.label }}</p>
                      <div class="flex flex-wrap gap-0.5">
                        <button v-for="emoji in cat.emojis" :key="emoji" @click="userPrefix = emoji; isEmojiPickerOpen = false"
                                :class="['w-8 h-8 flex items-center justify-center rounded-md text-lg transition-colors', userPrefix === emoji ? 'bg-(--chat-accent)/25 ring-1 ring-(--chat-accent)' : 'hover:bg-(--sheet-hover)']">
                          {{ emoji }}
                        </button>
                      </div>
                    </div>
                  </div>
                </div>
              </Transition>
            </div>

            <div class="pt-2 flex gap-2.5">
              <button @click="emit('close')" class="flex-1 py-2.5 rounded-lg bg-(--sheet-subtle) hover:bg-(--sheet-hover) text-(--text-ink) text-xs font-semibold transition-colors">
                Отмена
              </button>
              <button @click="saveProfile" :disabled="isSavingProfile || !hasProfileChanges"
                      class="flex-1 py-2.5 rounded-lg bg-(--chat-accent) hover:opacity-90 text-white text-xs font-semibold transition-opacity disabled:opacity-45">
                {{ isSavingProfile ? 'Сохранение...' : 'Сохранить' }}
              </button>
            </div>
          </div>

          <!-- ВКЛАДКА СМЕНЫ ПАРОЛЯ -->
          <form v-else-if="activeTab === 'security'" @submit.prevent="submitPasswordChange" class="space-y-3.5">
            <div>
              <label class="text-[11px] font-semibold text-(--text-muted) uppercase tracking-wider mb-1.5 block">Текущий пароль</label>
              <div class="relative">
                <input v-model="currentPassword" :type="showCurrentPwd ? 'text' : 'password'" placeholder="Введите текущий пароль"
                       autocomplete="current-password"
                       class="w-full surface-subtle border border-(--border-hairline) focus:border-(--chat-accent) rounded-lg pl-3.5 pr-10 py-2.5 text-sm outline-none transition-colors select-text text-(--text-ink)">
                <button type="button" @click="showCurrentPwd = !showCurrentPwd"
                        class="absolute right-2.5 top-1/2 -translate-y-1/2 p-1 text-(--text-muted) hover:text-(--text-ink)">
                  <EyeOff v-if="showCurrentPwd" class="w-4 h-4" />
                  <Eye v-else class="w-4 h-4" />
                </button>
              </div>
            </div>

            <div>
              <label class="text-[11px] font-semibold text-(--text-muted) uppercase tracking-wider mb-1.5 block">Новый пароль</label>
              <div class="relative">
                <input v-model="newPassword" :type="showNewPwd ? 'text' : 'password'" placeholder="Минимум 8 символов"
                       autocomplete="new-password"
                       class="w-full surface-subtle border border-(--border-hairline) focus:border-(--chat-accent) rounded-lg pl-3.5 pr-10 py-2.5 text-sm outline-none transition-colors select-text text-(--text-ink)">
                <button type="button" @click="showNewPwd = !showNewPwd"
                        class="absolute right-2.5 top-1/2 -translate-y-1/2 p-1 text-(--text-muted) hover:text-(--text-ink)">
                  <EyeOff v-if="showNewPwd" class="w-4 h-4" />
                  <Eye v-else class="w-4 h-4" />
                </button>
              </div>
            </div>

            <div>
              <label class="text-[11px] font-semibold text-(--text-muted) uppercase tracking-wider mb-1.5 block">Повтор нового пароля</label>
              <div class="relative">
                <input v-model="confirmPassword" :type="showConfirmPwd ? 'text' : 'password'" placeholder="Повторите новый пароль"
                       autocomplete="new-password"
                       class="w-full surface-subtle border border-(--border-hairline) focus:border-(--chat-accent) rounded-lg pl-3.5 pr-10 py-2.5 text-sm outline-none transition-colors select-text text-(--text-ink)">
                <button type="button" @click="showConfirmPwd = !showConfirmPwd"
                        class="absolute right-2.5 top-1/2 -translate-y-1/2 p-1 text-(--text-muted) hover:text-(--text-ink)">
                  <EyeOff v-if="showConfirmPwd" class="w-4 h-4" />
                  <Eye v-else class="w-4 h-4" />
                </button>
              </div>
            </div>

            <p class="text-[11px] text-(--text-muted) leading-relaxed">
              Пароль должен быть от 8 символов и содержать заглавные буквы, цифры или спецсимволы.
            </p>

            <p v-if="passwordError" class="text-xs text-(--danger) bg-(--danger-subtle) border border-(--danger-border) rounded-lg px-3 py-2">
              {{ passwordError }}
            </p>

            <button type="submit" :disabled="isChangingPassword || !currentPassword || !newPassword || !confirmPassword"
                    class="w-full py-2.5 rounded-lg bg-(--chat-accent) hover:opacity-90 text-white text-xs font-semibold transition-opacity disabled:opacity-45">
              {{ isChangingPassword ? 'Обновление...' : 'Обновить пароль' }}
            </button>
          </form>

          <!-- ВКЛАДКА НАСТРОЕК -->
          <div v-else class="space-y-4">
            <!-- Оформление -->
            <div class="surface-subtle border border-(--border-hairline) rounded-xl p-3.5 space-y-3">
              <div class="flex items-center justify-between gap-2">
                <p class="text-xs font-semibold text-(--text-ink)">Оформление</p>
                <button v-if="isCustomTheme" @click="resetTheme"
                        class="text-[11px] font-medium text-(--chat-accent) hover:underline">
                  Сбросить
                </button>
              </div>

              <!-- Живое превью чата -->
              <div class="rounded-lg bg-(--canvas-bg) border border-(--border-hairline) p-2.5 space-y-1.5">
                <div class="flex justify-start">
                  <div class="px-2.5 py-1.5 rounded-lg rounded-bl-xs bg-(--sheet-bg) border border-(--border-hairline) text-[11px] text-(--text-ink) max-w-[80%]">
                    Привет! Как новая тема?
                  </div>
                </div>
                <div class="flex justify-end">
                  <div class="px-2.5 py-1.5 rounded-lg rounded-br-xs bg-(--own-msg-bg) border border-(--chat-accent)/25 text-[11px] text-(--text-ink) flex items-end gap-1.5 max-w-[80%]">
                    <span>Смотрится чисто</span>
                    <svg viewBox="0 0 24 24" class="w-3.5 h-3 fill-none stroke-(--chat-accent) stroke-2 shrink-0 mb-px">
                      <path d="M2 12L7 17L18 6" stroke-linecap="round" stroke-linejoin="round"/>
                      <path d="M8 12L13 17L24 6" stroke-linecap="round" stroke-linejoin="round"/>
                    </svg>
                  </div>
                </div>
              </div>

              <!-- Режим Светлая / Тёмная -->
              <div class="grid grid-cols-2 gap-1 p-1 rounded-lg bg-(--sheet-bg) border border-(--border-hairline)">
                <button type="button" @click="setDark(false)"
                        :class="[
                          'py-1.5 rounded-md text-xs font-medium flex items-center justify-center gap-1.5 transition-colors',
                          !isDark ? 'bg-(--sheet-subtle) text-(--text-ink) border border-(--border-hairline)' : 'text-(--text-muted) hover:text-(--text-ink)'
                        ]">
                  <Sun class="w-3.5 h-3.5" />
                  <span>Светлая</span>
                </button>
                <button type="button" @click="setDark(true)"
                        :class="[
                          'py-1.5 rounded-md text-xs font-medium flex items-center justify-center gap-1.5 transition-colors',
                          isDark ? 'bg-(--sheet-subtle) text-(--text-ink) border border-(--border-hairline)' : 'text-(--text-muted) hover:text-(--text-ink)'
                        ]">
                  <Moon class="w-3.5 h-3.5" />
                  <span>Тёмная</span>
                </button>
              </div>

              <!-- Цвет акцента -->
              <div class="space-y-1.5">
                <p class="text-[11px] font-medium text-(--text-muted)">Цвет акцента</p>
                <div class="flex items-center gap-2 flex-wrap">
                  <button
                    v-for="preset in ACCENT_PRESETS"
                    :key="preset.id"
                    type="button"
                    :title="preset.label"
                    @click="setAccent(preset.id)"
                    :class="[
                      'w-7 h-7 rounded-full transition-transform hover:scale-105 flex items-center justify-center',
                      accentId === preset.id ? 'ring-2 ring-(--text-ink) ring-offset-2 ring-offset-(--sheet-subtle)' : ''
                    ]"
                    :style="{ backgroundColor: isDark ? preset.dark : preset.light }"
                  >
                    <svg v-if="accentId === preset.id" viewBox="0 0 16 16" class="w-3 h-3 fill-white">
                      <path d="M13.5 3.5L6 11L2.5 7.5L1.5 8.5L6 13L14.5 4.5L13.5 3.5Z"/>
                    </svg>
                  </button>

                  <label
                    title="Свой цвет"
                    :class="[
                      'w-7 h-7 rounded-full cursor-pointer transition-transform hover:scale-105 flex items-center justify-center border border-(--border-strong) overflow-hidden relative',
                      accentId === 'custom' ? 'ring-2 ring-(--text-ink) ring-offset-2 ring-offset-(--sheet-subtle)' : 'bg-(--sheet-bg)'
                    ]"
                    :style="accentId === 'custom' ? { backgroundColor: customAccent } : undefined"
                  >
                    <input
                      type="color"
                      :value="customAccent"
                      @input="setCustomAccent(($event.target as HTMLInputElement).value)"
                      class="sr-only"
                    >
                    <svg v-if="accentId === 'custom'" viewBox="0 0 16 16" class="w-3 h-3 fill-white">
                      <path d="M13.5 3.5L6 11L2.5 7.5L1.5 8.5L6 13L14.5 4.5L13.5 3.5Z"/>
                    </svg>
                    <span v-else class="text-xs font-bold text-(--text-secondary) leading-none">+</span>
                  </label>
                </div>
              </div>

              <!-- Стиль фона -->
              <div class="space-y-1.5">
                <p class="text-[11px] font-medium text-(--text-muted)">Стиль фона</p>
                <div class="grid grid-cols-3 gap-1.5">
                  <button
                    v-for="s in SURFACE_PRESETS"
                    :key="s.id"
                    type="button"
                    @click="setSurface(s.id)"
                    :class="[
                      'py-1.5 px-2 rounded-lg text-[11px] font-medium transition-colors flex items-center justify-center gap-1.5 border',
                      surfaceId === s.id
                        ? 'bg-(--sheet-bg) text-(--text-ink) border-(--chat-accent)'
                        : 'bg-(--sheet-bg)/60 text-(--text-secondary) border-(--border-hairline) hover:bg-(--sheet-hover)'
                    ]"
                  >
                    <span
                      class="w-3 h-3 rounded-full border border-(--border-strong) shrink-0"
                      :style="{ backgroundColor: isDark ? s.dark['--canvas-bg'] : s.light['--canvas-bg'] }"
                    ></span>
                    <span class="truncate">{{ isDark ? s.labelDark : s.labelLight }}</span>
                  </button>
                </div>
              </div>
            </div>

            <div class="surface-subtle border border-(--border-hairline) rounded-xl divide-y divide-(--border-hairline)">
              <!-- Звук сообщений -->
              <button @click="toggleSound" class="w-full px-3.5 py-3 flex items-center justify-between text-left hover:bg-(--sheet-hover) transition-colors rounded-t-xl">
                <div class="flex items-center gap-3 min-w-0">
                  <Volume2 v-if="soundEnabled" class="w-4 h-4 text-(--chat-accent) shrink-0" />
                  <VolumeX v-else class="w-4 h-4 text-(--text-muted) shrink-0" />
                  <div>
                    <p class="text-xs font-semibold text-(--text-ink)">Звук входящих</p>
                    <p class="text-[11px] text-(--text-muted)">Короткий сигнал при новом сообщении</p>
                  </div>
                </div>
                <span :class="['w-9 h-5 rounded-full p-0.5 transition-colors shrink-0 flex items-center', soundEnabled ? 'bg-(--chat-accent) justify-end' : 'bg-(--border-hairline) justify-start']">
                  <span class="w-4 h-4 rounded-full bg-white"></span>
                </span>
              </button>

              <!-- Расположение списка чатов (на десктопе) -->
              <button @click="emit('toggleChatListPosition')" class="hidden md:flex w-full px-3.5 py-3 items-center justify-between text-left hover:bg-(--sheet-hover) transition-colors">
                <div class="flex items-center gap-3 min-w-0">
                  <PanelLeft v-if="chatListPosition === 'left'" class="w-4 h-4 text-(--chat-accent) shrink-0" />
                  <PanelTop v-else class="w-4 h-4 text-(--chat-accent) shrink-0" />
                  <div>
                    <p class="text-xs font-semibold text-(--text-ink)">Панель чатов</p>
                    <p class="text-[11px] text-(--text-muted)">{{ chatListPosition === 'left' ? 'Слева списком' : 'Сверху лентой' }}</p>
                  </div>
                </div>
                <span class="text-[11px] font-medium px-2 py-0.5 rounded bg-(--sheet-bg) border border-(--border-hairline) text-(--text-secondary)">
                  {{ chatListPosition === 'left' ? 'Слева' : 'Сверху' }}
                </span>
              </button>

              <!-- Push-уведомления -->
              <div class="px-3.5 py-3 flex items-center justify-between rounded-b-xl">
                <div class="flex items-center gap-3 min-w-0">
                  <Bell v-if="notificationPermission === 'granted'" class="w-4 h-4 text-(--chat-accent) shrink-0" />
                  <BellOff v-else class="w-4 h-4 text-(--text-muted) shrink-0" />
                  <div>
                    <p class="text-xs font-semibold text-(--text-ink)">Push-уведомления</p>
                    <p class="text-[11px] text-(--text-muted)">
                      {{ notificationPermission === 'granted' ? 'Разрешены в браузере' : notificationPermission === 'denied' ? 'Запрещены в браузере' : 'Отключены' }}
                    </p>
                  </div>
                </div>
                <button v-if="notificationPermission === 'default'" @click="emit('requestNotifications')"
                        class="px-2.5 py-1 rounded-md bg-(--chat-accent) text-white text-[11px] font-semibold hover:opacity-90 transition-opacity shrink-0">
                  Включить
                </button>
              </div>
            </div>

            <button @click="emit('logout')"
                    class="w-full flex items-center justify-center gap-2 py-2.5 rounded-lg bg-(--danger-subtle) hover:opacity-85 text-(--danger) text-xs font-semibold transition-opacity">
              <LogOut class="w-4 h-4" />
              <span>Выйти из аккаунта</span>
            </button>

            <div class="pt-2 border-t border-(--border-hairline) flex items-center justify-center gap-4 text-[11px] text-(--text-muted)">
              <router-link to="/terms" @click="emit('close')" class="hover:text-(--text-ink) underline">Оферта</router-link>
              <router-link to="/privacy" @click="emit('close')" class="hover:text-(--text-ink) underline">Политика данных</router-link>
            </div>
          </div>
        </div>
      </div>
    </div>
  </Transition>
</template>
