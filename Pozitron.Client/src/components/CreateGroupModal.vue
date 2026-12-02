<script setup lang="ts">
import { ref, computed, watch } from 'vue';
import { useAuthStore } from '../store/auth';
import { useChatStore } from '../store/chat';
import { useToast } from '../composables/useToast';
import { X, Camera, Search } from './icons';

const props = defineProps<{
  open: boolean;
}>();

const emit = defineEmits<{
  close: [];
  created: [];
}>();

const auth = useAuthStore();
const chat = useChatStore();
const { showToast } = useToast();

const groupName = ref('');
const memberSearch = ref('');
const groupAvatarFile = ref<File | undefined>(undefined);
const groupAvatarPreview = ref('');
const groupMemberRoles = ref<Record<string, number>>({});
const creatingGroup = ref(false);

const resetState = () => {
  if (groupAvatarPreview.value) {
    URL.revokeObjectURL(groupAvatarPreview.value);
  }
  groupName.value = '';
  memberSearch.value = '';
  groupAvatarFile.value = undefined;
  groupAvatarPreview.value = '';
  groupMemberRoles.value = {};
};

watch(
  () => props.open,
  async (val) => {
    if (val) {
      resetState();
      if (chat.allUsers.length === 0) {
        await chat.loadAllUsers();
      }
    } else {
      resetState();
    }
  }
);

const availableUsers = computed(() => {
  const q = memberSearch.value.trim().toLowerCase();
  return chat.allUsers.filter(u => {
    if (u.id === auth.user?.id) return false;
    if (!q) return true;
    return u.username?.toLowerCase().includes(q);
  });
});

const onGroupAvatarSelected = (e: Event) => {
  const target = e.target as HTMLInputElement;
  if (target.files && target.files[0]) {
    if (groupAvatarPreview.value) URL.revokeObjectURL(groupAvatarPreview.value);
    groupAvatarFile.value = target.files[0];
    groupAvatarPreview.value = URL.createObjectURL(target.files[0]);
    target.value = '';
  }
};

const toggleGroupMember = (userId: string) => {
  if (userId in groupMemberRoles.value) {
    delete groupMemberRoles.value[userId];
  } else {
    groupMemberRoles.value[userId] = 0;
  }
  groupMemberRoles.value = { ...groupMemberRoles.value };
};

const submitCreateGroup = async () => {
  if (!groupName.value.trim() || creatingGroup.value) return;
  creatingGroup.value = true;
  try {
    const members = Object.entries(groupMemberRoles.value).map(([userId, role]) => ({ userId, role }));
    await chat.createGroupChat(groupName.value.trim(), members, groupAvatarFile.value);
    emit('created');
  } catch (e: any) {
    showToast(e?.response?.data || 'Не удалось создать группу', 'error');
  } finally {
    creatingGroup.value = false;
  }
};
</script>

<template>
  <Transition name="fade">
    <div v-if="open" @click="emit('close')" class="fixed inset-0 z-75 bg-black/65 flex items-center justify-center p-4">
      <div @click.stop class="surface-sheet border border-(--border-hairline) rounded-xl w-full max-w-md max-h-[85vh] flex flex-col overflow-hidden">
        <div class="p-4 border-b border-(--border-hairline) flex items-center justify-between">
          <h3 class="font-semibold text-sm text-(--text-ink)">Создать группу</h3>
          <button @click="emit('close')" class="w-8 h-8 rounded-lg hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-muted)">
            <X class="w-4 h-4" />
          </button>
        </div>

        <div class="p-4 space-y-4 overflow-y-auto thin-scroll flex-1">
          <div class="flex items-center gap-3">
            <label class="w-14 h-14 rounded-xl bg-(--chat-accent)/15 text-(--chat-accent) flex items-center justify-center cursor-pointer overflow-hidden shrink-0 border border-(--chat-accent)/30">
              <img v-if="groupAvatarPreview" :src="groupAvatarPreview" class="w-full h-full object-cover">
              <Camera v-else class="w-5 h-5" />
              <input type="file" class="hidden" accept="image/*" @change="onGroupAvatarSelected">
            </label>
            <input v-model="groupName" type="text" placeholder="Название группы..."
                   class="flex-1 surface-subtle border border-(--border-hairline) rounded-lg px-3.5 py-2.5 text-sm outline-none focus:border-(--chat-accent) select-text text-(--text-ink)">
          </div>

          <div>
            <div class="flex items-center justify-between mb-2">
              <p class="text-[11px] font-bold uppercase tracking-wider text-(--text-muted)">Участники и права</p>
              <span v-if="Object.keys(groupMemberRoles).length > 0" class="text-[11px] text-(--chat-accent) font-medium">
                Выбрано: {{ Object.keys(groupMemberRoles).length }}
              </span>
            </div>

            <div class="relative mb-2">
              <Search class="w-3.5 h-3.5 text-(--text-muted) absolute left-3 top-1/2 -translate-y-1/2 pointer-events-none" />
              <input v-model="memberSearch" type="text" placeholder="Поиск людей..."
                     class="w-full surface-subtle border border-(--border-hairline) rounded-lg pl-8 pr-3 py-1.5 text-xs outline-none focus:border-(--chat-accent) select-text text-(--text-ink)">
            </div>

            <div class="space-y-1.5 max-h-60 overflow-y-auto thin-scroll">
              <div v-for="u in availableUsers" :key="u.id"
                   class="flex items-center gap-2.5 p-2 rounded-lg hover:bg-(--sheet-hover)">
                <input type="checkbox" :checked="u.id in groupMemberRoles" @change="toggleGroupMember(u.id)"
                       class="w-4 h-4 accent-(--chat-accent) rounded cursor-pointer">
                <span class="text-sm flex-1 truncate text-(--text-ink)">{{ u.emojiPrefix }} {{ u.username }}</span>
                <select v-if="u.id in groupMemberRoles" v-model.number="groupMemberRoles[u.id]"
                        class="text-xs surface-subtle border border-(--border-hairline) rounded-md px-2 py-1 outline-none text-(--text-ink)">
                  <option :value="0">Пользователь</option>
                  <option :value="1">Редактор</option>
                  <option :value="2">Админ</option>
                </select>
              </div>
              <p v-if="availableUsers.length === 0" class="py-4 text-center text-xs text-(--text-muted)">
                Никого не найдено
              </p>
            </div>
          </div>
        </div>

        <div class="p-4 border-t border-(--border-hairline)">
          <button @click="submitCreateGroup" :disabled="!groupName.trim() || creatingGroup"
                  class="w-full py-2.5 rounded-lg bg-(--chat-accent) hover:opacity-90 text-white text-sm font-semibold transition-opacity disabled:opacity-40">
            {{ creatingGroup ? 'Создание...' : 'Создать группу' }}
          </button>
        </div>
      </div>
    </div>
  </Transition>
</template>
