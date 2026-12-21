<script setup lang="ts">
import { ref, computed, watch } from 'vue';
import { useChatStore } from '../store/chat';
import { useAuthStore } from '../store/auth';
import { useToast } from '../composables/useToast';
import api from '../api';
import { Camera, Users, UserPlus, Trash2, LogOut, X } from './icons';

export interface GroupMemberInfo {
  userId: string;
  username: string;
  avatarUrl?: string;
  emojiPrefix?: string;
  role: number;
}

export interface GroupDetails {
  id: string;
  name: string;
  avatarUrl?: string;
  myRole: number;
  autoModerationEnabled?: boolean;
  moderationThreshold?: number;
  blockProfanity?: boolean;
  inviteCode?: string | null;
  members: GroupMemberInfo[];
}

interface ModerationLogItem {
  id: string;
  userId: string;
  username: string;
  contentPreview: string;
  category: string;
  score: number;
  reason: string;
  isFalsePositive?: boolean;
  createdAt: string;
}

const props = defineProps<{
  group: GroupDetails | null;
  onlineUsers: string[];
}>();

const emit = defineEmits<{
  close: [];
  updated: [];
  leftGroup: [];
}>();

const chat = useChatStore();
const auth = useAuthStore();
const { showToast } = useToast();

const editName = ref('');
const savingGroup = ref(false);
const addOpen = ref(false);
const selectedAddRole = ref(0);

watch(() => props.group, (g) => {
  if (g) {
    editName.value = g.name;
    addOpen.value = false;
    logsOpen.value = false;
    moderationLogs.value = [];
  }
}, { immediate: true });

const canEditInfo = computed(() => (props.group?.myRole ?? 0) >= 1);
const isAdmin = computed(() => (props.group?.myRole ?? 0) === 2);

const availableUsersToAdd = computed(() => {
  if (!props.group) return [];
  const existing = new Set(props.group.members.map(m => m.userId));
  return chat.allUsers.filter(u => !existing.has(u.id));
});

const saveName = async () => {
  if (!props.group || !editName.value.trim() || savingGroup.value) return;
  savingGroup.value = true;
  try {
    await chat.updateGroup(props.group.id, editName.value.trim());
    emit('updated');
    showToast('Группа обновлена', 'success');
  } catch {
    showToast('Не удалось обновить группу', 'error');
  } finally {
    savingGroup.value = false;
  }
};

const onAvatarChange = async (e: Event) => {
  const file = (e.target as HTMLInputElement).files?.[0];
  if (!file || !props.group) return;
  savingGroup.value = true;
  try {
    await chat.updateGroup(props.group.id, undefined, file);
    emit('updated');
    showToast('Аватар группы обновлён', 'success');
  } catch {
    showToast('Не удалось обновить аватар', 'error');
  } finally {
    savingGroup.value = false;
  }
};

const onChangeRole = async (member: GroupMemberInfo, newRole: number) => {
  if (!props.group) return;
  try {
    await chat.updateGroupMemberRole(props.group.id, member.userId, newRole);
    member.role = newRole;
    emit('updated');
  } catch {
    showToast('Не удалось изменить роль', 'error');
  }
};

const togglingModeration = ref(false);
const logsOpen = ref(false);
const logsLoading = ref(false);
const moderationLogs = ref<ModerationLogItem[]>([]);

const saveModerationSettings = async (enabled: boolean, threshold?: number, blockProfanity?: boolean) => {
  if (!props.group || !isAdmin.value || togglingModeration.value) return;
  togglingModeration.value = true;
  try {
    const { data } = await api.put(`/chat/${props.group.id}/moderation`, {
      enabled,
      threshold,
      blockProfanity
    });
    props.group.autoModerationEnabled = data.autoModerationEnabled;
    props.group.moderationThreshold = data.moderationThreshold;
    props.group.blockProfanity = data.blockProfanity;
    showToast(
      blockProfanity !== undefined
        ? (data.blockProfanity ? 'Фильтр мата включён' : 'Фильтр мата выключен')
        : threshold !== undefined
          ? 'Порог автомодерации обновлён'
          : data.autoModerationEnabled
            ? 'Автомодерация включена'
            : 'Автомодерация выключена',
      'success'
    );
  } catch {
    showToast('Не удалось изменить настройку модерации', 'error');
  } finally {
    togglingModeration.value = false;
  }
};

const onToggleAutoModeration = () => {
  if (!props.group) return;
  const next = !(props.group.autoModerationEnabled ?? true);
  saveModerationSettings(next, props.group.moderationThreshold ?? 0.65, undefined);
};

const onThresholdChange = (e: Event) => {
  if (!props.group) return;
  const val = Number((e.target as HTMLSelectElement).value);
  saveModerationSettings(props.group.autoModerationEnabled ?? true, val, undefined);
};

const generatingInvite = ref(false);
const inviteUrl = computed(() =>
  props.group?.inviteCode ? `${window.location.origin}/join/${props.group.inviteCode}` : ''
);

const onCopyInvite = async () => {
  if (!props.group) return;
  if (!props.group.inviteCode) {
    await onRegenerateInvite(true);
    return;
  }
  try {
    await navigator.clipboard.writeText(inviteUrl.value);
    showToast('Ссылка-приглашение скопирована', 'success');
  } catch {
    showToast('Не удалось скопировать ссылку', 'error');
  }
};

const onRegenerateInvite = async (copyAfter = false) => {
  if (!props.group || !isAdmin.value || generatingInvite.value) return;
  generatingInvite.value = true;
  try {
    const { data } = await api.post(`/chat/${props.group.id}/invite`);
    props.group.inviteCode = data.inviteCode;
    if (copyAfter) {
      await navigator.clipboard.writeText(`${window.location.origin}/join/${data.inviteCode}`).catch(() => {});
      showToast('Ссылка создана и скопирована', 'success');
    } else {
      showToast('Ссылка-приглашение обновлена', 'success');
    }
  } catch {
    showToast('Не удалось создать ссылку', 'error');
  } finally {
    generatingInvite.value = false;
  }
};

const onToggleBlockProfanity = () => {
  if (!props.group) return;
  const next = !(props.group.blockProfanity ?? false);
  saveModerationSettings(props.group.autoModerationEnabled ?? true, undefined, next);
};

const toggleModerationLogs = async () => {
  if (!props.group || !isAdmin.value) return;
  logsOpen.value = !logsOpen.value;
  if (!logsOpen.value) return;
  logsLoading.value = true;
  try {
    const { data } = await api.get<ModerationLogItem[]>(`/chat/${props.group.id}/moderation/logs`);
    moderationLogs.value = data;
  } catch {
    showToast('Не удалось загрузить журнал модерации', 'error');
  } finally {
    logsLoading.value = false;
  }
};

const togglingLogId = ref<string | null>(null);
const onToggleFalsePositive = async (item: ModerationLogItem) => {
  if (!props.group || togglingLogId.value) return;
  togglingLogId.value = item.id;
  try {
    const { data } = await api.post(`/chat/${props.group.id}/moderation/logs/${item.id}/false-positive`);
    item.isFalsePositive = data.isFalsePositive;
    showToast(
      data.isFalsePositive ? 'Отмечено как ложное срабатывание' : 'Отметка снята',
      'info'
    );
  } catch {
    showToast('Не удалось обновить запись', 'error');
  } finally {
    togglingLogId.value = null;
  }
};

const onExportModerationCsv = async () => {
  if (!props.group) return;
  try {
    const res = await api.get(`/chat/${props.group.id}/moderation/logs/export`, { responseType: 'blob' });
    const url = URL.createObjectURL(res.data);
    const a = document.createElement('a');
    a.href = url;
    a.download = `moderation_${props.group.id.slice(0, 8)}.csv`;
    a.click();
    URL.revokeObjectURL(url);
  } catch {
    showToast('Не удалось экспортировать журнал', 'error');
  }
};

const formatLogTime = (iso: string) => {
  const d = new Date(iso);
  return d.toLocaleString('ru-RU', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' });
};

const onAddUser = async (userId: string) => {
  if (!props.group) return;
  try {
    await chat.addGroupMember(props.group.id, userId, selectedAddRole.value);
    addOpen.value = false;
    emit('updated');
  } catch {
    showToast('Не удалось добавить участника', 'error');
  }
};

const onRemoveMember = async (userId: string) => {
  if (!props.group) return;
  try {
    await chat.removeGroupMember(props.group.id, userId);
    if (userId === auth.user?.id) {
      emit('leftGroup');
    } else {
      emit('updated');
    }
  } catch {
    showToast('Не удалось удалить участника', 'error');
  }
};

const roleLabel = (role: number) =>
  role === 2 ? 'Админ' : role === 1 ? 'Редактор' : 'Участник';
</script>

<template>
  <Transition name="fade">
    <div v-if="group" @click="emit('close')" class="fixed inset-0 z-50 bg-black/65 flex items-center justify-center p-4">
      <div @click.stop class="surface-sheet rounded-xl w-full max-w-md max-h-[85vh] flex flex-col overflow-hidden">
        <div class="p-4 border-b border-(--border-hairline) flex items-center justify-between">
          <div class="flex items-center gap-2">
            <Users class="w-4 h-4 text-(--chat-accent)" />
            <h3 class="font-semibold text-sm">Информация о группе</h3>
          </div>
          <button @click="emit('close')" class="w-8 h-8 rounded-lg hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-muted)">
            <X class="w-4 h-4" />
          </button>
        </div>

        <div class="p-4 space-y-4 overflow-y-auto thin-scroll flex-1">
          <!-- Аватар и название -->
          <div class="flex items-center gap-3">
            <label :class="['w-14 h-14 rounded-xl bg-(--chat-accent)/15 text-(--chat-accent) flex items-center justify-center overflow-hidden shrink-0 border border-(--chat-accent)/30 relative', canEditInfo ? 'cursor-pointer' : '']">
              <img v-if="group.avatarUrl" :src="group.avatarUrl" class="w-full h-full object-cover">
              <Users v-else class="w-6 h-6" />
              <div v-if="canEditInfo" class="absolute inset-0 bg-black/35 opacity-0 hover:opacity-100 flex items-center justify-center text-white transition-opacity">
                <Camera class="w-4 h-4" />
              </div>
              <input v-if="canEditInfo" type="file" class="hidden" accept="image/*" @change="onAvatarChange">
            </label>

            <div class="flex-1 min-w-0">
              <div v-if="canEditInfo" class="flex gap-2">
                <input v-model="editName" type="text"
                       class="flex-1 min-w-0 surface-subtle border border-(--border-hairline) rounded-lg px-3 py-2 text-sm outline-none focus:border-(--chat-accent) select-text">
                <button v-if="editName.trim() && editName.trim() !== group.name"
                        @click="saveName" :disabled="savingGroup"
                        class="px-3 py-2 rounded-lg bg-(--chat-accent) text-white text-xs font-semibold shrink-0 disabled:opacity-50">
                  Ок
                </button>
              </div>
              <div v-else>
                <p class="font-bold text-base truncate">{{ group.name }}</p>
                <p class="text-xs text-(--text-muted)">{{ group.members.length }} участн.</p>
              </div>
            </div>
          </div>

          <!-- Ссылка-приглашение -->
          <div v-if="isAdmin" class="p-3 rounded-lg surface-subtle border border-(--border-hairline) space-y-2">
            <div class="flex items-center justify-between gap-2">
              <p class="text-xs font-semibold">Ссылка-приглашение</p>
              <button v-if="group.inviteCode"
                      @click="onRegenerateInvite(false)"
                      :disabled="generatingInvite"
                      class="text-[11px] font-medium text-(--text-muted) hover:text-(--text-ink) disabled:opacity-50">
                Сбросить
              </button>
            </div>
            <div v-if="group.inviteCode" class="text-[11px] font-mono text-(--text-secondary) truncate px-2.5 py-1.5 rounded-md surface-sheet border border-(--border-hairline) select-text">
              {{ inviteUrl }}
            </div>
            <button @click="onCopyInvite"
                    :disabled="generatingInvite"
                    class="w-full py-1.5 rounded-lg bg-(--chat-accent)/15 text-(--chat-accent) hover:bg-(--chat-accent)/25 text-xs font-semibold transition-colors disabled:opacity-50">
              {{ group.inviteCode ? 'Скопировать ссылку' : 'Создать ссылку' }}
            </button>
          </div>

          <!-- Автоматическая модерация -->
          <div class="p-3 rounded-lg surface-subtle border border-(--border-hairline) space-y-2.5">
            <div class="flex items-center justify-between gap-3">
              <div class="min-w-0">
                <p class="text-xs font-semibold">Автоматическая модерация</p>
                <p class="text-[11px] text-(--text-muted)">
                  Блокировка спама и токсичных сообщений в реальном времени
                </p>
              </div>
              <button v-if="isAdmin"
                      @click="onToggleAutoModeration"
                      :disabled="togglingModeration"
                      :class="[
                        'px-3 py-1.5 rounded-lg text-xs font-semibold shrink-0 transition-colors disabled:opacity-50',
                        (group.autoModerationEnabled ?? true)
                          ? 'bg-(--chat-accent) text-white'
                          : 'surface-sheet border border-(--border-hairline) text-(--text-secondary)'
                      ]">
                {{ (group.autoModerationEnabled ?? true) ? 'Включена' : 'Выключена' }}
              </button>
              <span v-else class="text-xs px-2.5 py-1 rounded-lg surface-sheet border border-(--border-hairline) text-(--text-muted) shrink-0">
                {{ (group.autoModerationEnabled ?? true) ? 'Включена' : 'Выключена' }}
              </span>
            </div>

            <div class="flex items-center justify-between gap-3 pt-2 border-t border-(--border-hairline)">
              <div class="min-w-0">
                <p class="text-xs font-medium">Фильтр нецензурной лексики</p>
                <p class="text-[11px] text-(--text-muted)">
                  Жёсткая блокировка мата независимо от порога ML
                </p>
              </div>
              <button v-if="isAdmin"
                      @click="onToggleBlockProfanity"
                      :disabled="togglingModeration"
                      :class="[
                        'px-3 py-1 rounded-lg text-xs font-semibold shrink-0 transition-colors disabled:opacity-50',
                        (group.blockProfanity ?? false)
                          ? 'bg-(--chat-accent) text-white'
                          : 'surface-sheet border border-(--border-hairline) text-(--text-secondary)'
                      ]">
                {{ (group.blockProfanity ?? false) ? 'Включён' : 'Выключен' }}
              </button>
              <span v-else class="text-xs px-2.5 py-1 rounded-lg surface-sheet border border-(--border-hairline) text-(--text-muted) shrink-0">
                {{ (group.blockProfanity ?? false) ? 'Включён' : 'Выключен' }}
              </span>
            </div>

            <div v-if="isAdmin" class="flex items-center justify-between gap-2 pt-2 border-t border-(--border-hairline)">
              <span class="text-xs text-(--text-secondary)">Строгость фильтра:</span>
              <select :value="group.moderationThreshold ?? 0.65"
                      :disabled="togglingModeration"
                      @change="onThresholdChange"
                      class="text-xs surface-sheet border border-(--border-hairline) rounded-md px-2 py-1 outline-none disabled:opacity-50">
                <option :value="0.8">Мягкий (0.80)</option>
                <option :value="0.65">Стандартный (0.65)</option>
                <option :value="0.5">Строгий (0.50)</option>
              </select>
            </div>

            <div v-if="isAdmin" class="pt-1">
              <div class="flex items-center justify-between gap-2">
                <button @click="toggleModerationLogs"
                        class="text-xs font-medium text-(--chat-accent) hover:underline">
                  {{ logsOpen ? 'Скрыть журнал модерации' : 'Журнал модерации' }}
                </button>
                <button v-if="logsOpen && moderationLogs.length > 0"
                        @click="onExportModerationCsv"
                        class="text-[11px] font-medium text-(--text-secondary) hover:text-(--text-ink) hover:underline">
                  Экспорт CSV
                </button>
              </div>

              <div v-if="logsOpen" class="mt-2 space-y-1.5 max-h-48 overflow-y-auto thin-scroll">
                <div v-if="logsLoading" class="text-xs text-(--text-muted) py-2 text-center">
                  Загрузка журнала...
                </div>
                <div v-else-if="moderationLogs.length === 0" class="text-xs text-(--text-muted) py-2 text-center">
                  Заблокированных сообщений пока нет
                </div>
                <div v-else v-for="item in moderationLogs" :key="item.id"
                     class="p-2 rounded-md surface-sheet border border-(--border-hairline) text-xs space-y-1">
                  <div class="flex items-center justify-between gap-2">
                    <span class="font-semibold truncate">{{ item.username }}</span>
                    <span class="text-[11px] text-(--text-muted) shrink-0">
                      {{ formatLogTime(item.createdAt) }} · риск {{ item.score.toFixed(2) }}
                    </span>
                  </div>
                  <p class="text-(--text-secondary) wrap-break-word">{{ item.contentPreview }}</p>
                  <div class="flex items-center justify-end pt-0.5">
                    <button
                      @click="onToggleFalsePositive(item)"
                      :disabled="togglingLogId === item.id"
                      :class="[
                        'text-[10px] font-semibold px-2 py-0.5 rounded border transition-colors disabled:opacity-50',
                        item.isFalsePositive
                          ? 'bg-(--chat-accent)/15 border-(--chat-accent)/35 text-(--chat-accent)'
                          : 'surface-subtle border-(--border-hairline) text-(--text-muted) hover:text-(--text-ink)'
                      ]"
                    >
                      {{ item.isFalsePositive ? 'Отмечено ложным' : 'Ложное срабатывание' }}
                    </button>
                  </div>
                </div>
              </div>
            </div>
          </div>

          <!-- Участники -->
          <div>
            <div class="flex items-center justify-between mb-2">
              <p class="text-[11px] font-bold uppercase tracking-wider text-(--text-muted)">
                Участники ({{ group.members.length }})
              </p>
              <button v-if="isAdmin" @click="addOpen = !addOpen"
                      class="flex items-center gap-1 text-xs font-medium text-(--chat-accent) hover:underline">
                <UserPlus class="w-3.5 h-3.5" />
                <span>Добавить</span>
              </button>
            </div>

            <!-- Добавление участника -->
            <div v-if="addOpen && isAdmin" class="mb-3 p-2.5 rounded-lg surface-subtle space-y-2">
              <div class="flex items-center justify-between gap-2">
                <span class="text-xs text-(--text-secondary)">Роль для нового участника:</span>
                <select v-model.number="selectedAddRole"
                        class="text-xs surface-sheet border border-(--border-hairline) rounded-md px-2 py-1 outline-none">
                  <option :value="0">Пользователь</option>
                  <option :value="1">Редактор</option>
                  <option :value="2">Админ</option>
                </select>
              </div>
              <div v-if="availableUsersToAdd.length === 0" class="text-xs text-(--text-muted) py-2 text-center">
                Все пользователи уже в группе
              </div>
              <div v-else class="max-h-36 overflow-y-auto thin-scroll space-y-1">
                <div v-for="u in availableUsersToAdd" :key="u.id"
                     @click="onAddUser(u.id)"
                     class="flex items-center justify-between px-2.5 py-2 rounded-md hover:bg-(--sheet-hover) cursor-pointer text-xs">
                  <span class="truncate">{{ u.emojiPrefix }} {{ u.username }}</span>
                  <span class="text-(--chat-accent) font-medium shrink-0">+ Добавить</span>
                </div>
              </div>
            </div>

            <div class="space-y-1.5">
              <div v-for="m in group.members" :key="m.userId"
                   class="flex items-center gap-2.5 p-2 rounded-lg bg-(--sheet-subtle)">
                <img v-if="m.avatarUrl" :src="m.avatarUrl" class="w-8 h-8 rounded-lg object-cover shrink-0">
                <div v-else class="w-8 h-8 rounded-lg bg-(--chat-accent)/15 text-(--chat-accent) flex items-center justify-center text-xs font-bold shrink-0">
                  {{ m.username?.[0]?.toUpperCase() }}
                </div>
                <div class="flex-1 min-w-0">
                  <div class="flex items-center gap-1.5">
                    <p class="text-sm font-medium truncate">{{ m.emojiPrefix }} {{ m.username }}</p>
                    <span v-if="m.userId === auth.user?.id" class="text-[10px] text-(--text-muted)">(вы)</span>
                  </div>
                  <div class="flex items-center gap-1.5 text-[11px] text-(--text-muted)">
                    <span :class="['w-1.5 h-1.5 rounded-full', onlineUsers.includes(m.userId) ? 'bg-(--status-online)' : 'bg-(--text-muted)']"></span>
                    <span>{{ onlineUsers.includes(m.userId) ? 'в сети' : 'оффлайн' }}</span>
                  </div>
                </div>

                <select v-if="isAdmin && m.userId !== auth.user?.id"
                        :value="m.role"
                        @change="onChangeRole(m, Number(($event.target as HTMLSelectElement).value))"
                        class="text-xs surface-sheet border border-(--border-hairline) rounded-md px-2 py-1 outline-none">
                  <option :value="0">Пользователь</option>
                  <option :value="1">Редактор</option>
                  <option :value="2">Админ</option>
                </select>
                <span v-else class="text-[11px] px-2 py-0.5 rounded bg-(--sheet-bg) text-(--text-secondary)">
                  {{ roleLabel(m.role) }}
                </span>

                <button v-if="isAdmin && m.userId !== auth.user?.id"
                        @click="onRemoveMember(m.userId)"
                        title="Исключить из группы"
                        class="w-7 h-7 rounded-md hover:bg-red-500/15 text-(--text-muted) hover:text-red-500 flex items-center justify-center transition-colors shrink-0">
                  <Trash2 class="w-3.5 h-3.5" />
                </button>
              </div>
            </div>
          </div>
        </div>

        <div class="p-4 border-t border-(--border-hairline)">
          <button @click="auth.user && onRemoveMember(auth.user.id)"
                  class="w-full py-2.5 rounded-lg bg-red-500/10 hover:bg-red-500/20 text-red-500 text-xs font-semibold flex items-center justify-center gap-2 transition-colors">
            <LogOut class="w-4 h-4" />
            <span>Выйти из группы</span>
          </button>
        </div>
      </div>
    </div>
  </Transition>
</template>
