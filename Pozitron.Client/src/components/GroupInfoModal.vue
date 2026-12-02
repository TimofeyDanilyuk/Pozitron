<script setup lang="ts">
import { ref, computed, watch } from 'vue';
import { useChatStore } from '../store/chat';
import { useAuthStore } from '../store/auth';
import { useToast } from '../composables/useToast';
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
  members: GroupMemberInfo[];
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
        <div class="p-4 border-b border-[var(--border-hairline)] flex items-center justify-between">
          <div class="flex items-center gap-2">
            <Users class="w-4 h-4 text-[var(--chat-accent)]" />
            <h3 class="font-semibold text-sm">Информация о группе</h3>
          </div>
          <button @click="emit('close')" class="w-8 h-8 rounded-lg hover:bg-[var(--sheet-hover)] flex items-center justify-center text-[var(--text-muted)]">
            <X class="w-4 h-4" />
          </button>
        </div>

        <div class="p-4 space-y-4 overflow-y-auto thin-scroll flex-1">
          <!-- Аватар и название -->
          <div class="flex items-center gap-3">
            <label :class="['w-14 h-14 rounded-xl bg-[var(--chat-accent)]/15 text-[var(--chat-accent)] flex items-center justify-center overflow-hidden shrink-0 border border-[var(--chat-accent)]/30 relative', canEditInfo ? 'cursor-pointer' : '']">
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
                       class="flex-1 min-w-0 surface-subtle border border-[var(--border-hairline)] rounded-lg px-3 py-2 text-sm outline-none focus:border-[var(--chat-accent)] select-text">
                <button v-if="editName.trim() && editName.trim() !== group.name"
                        @click="saveName" :disabled="savingGroup"
                        class="px-3 py-2 rounded-lg bg-[var(--chat-accent)] text-white text-xs font-semibold shrink-0 disabled:opacity-50">
                  Ок
                </button>
              </div>
              <div v-else>
                <p class="font-bold text-base truncate">{{ group.name }}</p>
                <p class="text-xs text-[var(--text-muted)]">{{ group.members.length }} участн.</p>
              </div>
            </div>
          </div>

          <!-- Участники -->
          <div>
            <div class="flex items-center justify-between mb-2">
              <p class="text-[11px] font-bold uppercase tracking-wider text-[var(--text-muted)]">
                Участники ({{ group.members.length }})
              </p>
              <button v-if="isAdmin" @click="addOpen = !addOpen"
                      class="flex items-center gap-1 text-xs font-medium text-[var(--chat-accent)] hover:underline">
                <UserPlus class="w-3.5 h-3.5" />
                <span>Добавить</span>
              </button>
            </div>

            <!-- Добавление участника -->
            <div v-if="addOpen && isAdmin" class="mb-3 p-2.5 rounded-lg surface-subtle space-y-2">
              <div class="flex items-center justify-between gap-2">
                <span class="text-xs text-[var(--text-secondary)]">Роль для нового участника:</span>
                <select v-model.number="selectedAddRole"
                        class="text-xs surface-sheet border border-[var(--border-hairline)] rounded-md px-2 py-1 outline-none">
                  <option :value="0">Пользователь</option>
                  <option :value="1">Редактор</option>
                  <option :value="2">Админ</option>
                </select>
              </div>
              <div v-if="availableUsersToAdd.length === 0" class="text-xs text-[var(--text-muted)] py-2 text-center">
                Все пользователи уже в группе
              </div>
              <div v-else class="max-h-36 overflow-y-auto thin-scroll space-y-1">
                <div v-for="u in availableUsersToAdd" :key="u.id"
                     @click="onAddUser(u.id)"
                     class="flex items-center justify-between px-2.5 py-2 rounded-md hover:bg-[var(--sheet-hover)] cursor-pointer text-xs">
                  <span class="truncate">{{ u.emojiPrefix }} {{ u.username }}</span>
                  <span class="text-[var(--chat-accent)] font-medium shrink-0">+ Добавить</span>
                </div>
              </div>
            </div>

            <div class="space-y-1.5">
              <div v-for="m in group.members" :key="m.userId"
                   class="flex items-center gap-2.5 p-2 rounded-lg bg-[var(--sheet-subtle)]">
                <img v-if="m.avatarUrl" :src="m.avatarUrl" class="w-8 h-8 rounded-lg object-cover shrink-0">
                <div v-else class="w-8 h-8 rounded-lg bg-[var(--chat-accent)]/15 text-[var(--chat-accent)] flex items-center justify-center text-xs font-bold shrink-0">
                  {{ m.username?.[0]?.toUpperCase() }}
                </div>
                <div class="flex-1 min-w-0">
                  <div class="flex items-center gap-1.5">
                    <p class="text-sm font-medium truncate">{{ m.emojiPrefix }} {{ m.username }}</p>
                    <span v-if="m.userId === auth.user?.id" class="text-[10px] text-[var(--text-muted)]">(вы)</span>
                  </div>
                  <div class="flex items-center gap-1.5 text-[11px] text-[var(--text-muted)]">
                    <span :class="['w-1.5 h-1.5 rounded-full', onlineUsers.includes(m.userId) ? 'bg-[var(--status-online)]' : 'bg-[var(--text-muted)]']"></span>
                    <span>{{ onlineUsers.includes(m.userId) ? 'в сети' : 'оффлайн' }}</span>
                  </div>
                </div>

                <select v-if="isAdmin && m.userId !== auth.user?.id"
                        :value="m.role"
                        @change="onChangeRole(m, Number(($event.target as HTMLSelectElement).value))"
                        class="text-xs surface-sheet border border-[var(--border-hairline)] rounded-md px-2 py-1 outline-none">
                  <option :value="0">Пользователь</option>
                  <option :value="1">Редактор</option>
                  <option :value="2">Админ</option>
                </select>
                <span v-else class="text-[11px] px-2 py-0.5 rounded bg-[var(--sheet-bg)] text-[var(--text-secondary)]">
                  {{ roleLabel(m.role) }}
                </span>

                <button v-if="isAdmin && m.userId !== auth.user?.id"
                        @click="onRemoveMember(m.userId)"
                        title="Исключить из группы"
                        class="w-7 h-7 rounded-md hover:bg-red-500/15 text-[var(--text-muted)] hover:text-red-500 flex items-center justify-center transition-colors shrink-0">
                  <Trash2 class="w-3.5 h-3.5" />
                </button>
              </div>
            </div>
          </div>
        </div>

        <div class="p-4 border-t border-[var(--border-hairline)]">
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
