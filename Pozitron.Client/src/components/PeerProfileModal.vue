<script setup lang="ts">
import { computed } from 'vue';
import api from '../api';
import { useChatStore } from '../store/chat';
import { X, MessageSquare, UserPlus, Bell, BellOff } from './icons';

export interface PeerProfileState {
  userId: string;
  username: string;
  avatarUrl?: string;
  emojiPrefix?: string;
  avatars: string[];
}

const props = defineProps<{
  peer: PeerProfileState | null;
  isMuted: (chatId?: string | null) => boolean;
}>();

const emit = defineEmits<{
  close: [];
  openAvatarViewer: [list: string[], index: number];
  openDm: [userId: string];
  toggleMute: [chatId: string];
}>();

const chat = useChatStore();

const isOnline = computed(() => !!props.peer && chat.onlineUsers.includes(props.peer.userId));

const isPeerInContacts = computed(() => {
  if (!props.peer) return false;
  return chat.contactChats.some(c => c.name?.toLowerCase() === props.peer?.username?.toLowerCase());
});

const peerDmChat = computed(() => {
  if (!props.peer) return null;
  return chat.chats.find(c => c.type === 1 && c.name?.toLowerCase() === props.peer?.username?.toLowerCase()) || null;
});

const togglePeerContact = async () => {
  if (!props.peer) return;
  const uid = props.peer.userId;
  if (isPeerInContacts.value) {
    await api.delete(`/user/contacts/${uid}`);
    await chat.loadChats();
  } else {
    await chat.addContact(uid);
  }
};
</script>

<template>
  <Transition name="fade">
    <div v-if="peer" @click="emit('close')" class="fixed inset-0 z-50 bg-black/65 flex items-center justify-center p-4">
      <div @click.stop class="surface-sheet border border-(--border-hairline) rounded-xl w-full max-w-sm overflow-hidden">
        <div class="px-5 py-3.5 border-b border-(--border-hairline) flex items-center justify-between">
          <h3 class="text-sm font-semibold text-(--text-ink)">Профиль</h3>
          <button @click="emit('close')" class="w-8 h-8 rounded-lg hover:bg-(--sheet-hover) flex items-center justify-center text-(--text-muted)">
            <X class="w-4 h-4" />
          </button>
        </div>

        <div class="p-5">
          <div class="flex items-center gap-4 mb-4">
            <div @click="peer.avatars.length > 0 && emit('openAvatarViewer', peer.avatars, 0)" class="cursor-pointer shrink-0">
              <img v-if="peer.avatarUrl" :src="peer.avatarUrl" class="w-16 h-16 rounded-xl border border-(--border-hairline) object-cover">
              <div v-else class="w-16 h-16 rounded-xl bg-(--sheet-subtle) border border-(--border-hairline) flex items-center justify-center text-xl font-bold uppercase text-(--text-ink)">
                {{ peer.username?.[0] }}
              </div>
            </div>
            <div class="min-w-0 flex-1">
              <h4 class="text-base font-bold text-(--text-ink) truncate">{{ peer.emojiPrefix }} {{ peer.username }}</h4>
              <div class="flex items-center gap-1.5 text-xs text-(--text-muted) mt-0.5">
                <span :class="['w-2 h-2 rounded-full', isOnline ? 'bg-(--status-online)' : 'bg-(--text-muted)']"></span>
                <span>{{ isOnline ? 'в сети' : 'не в сети' }}</span>
              </div>
              <div v-if="peer.avatars.length > 1" class="flex gap-1.5 mt-2 overflow-x-auto thin-scroll">
                <img v-for="(av, idx) in peer.avatars" :key="av" :src="av" @click="emit('openAvatarViewer', peer.avatars, idx)"
                     :class="['w-7 h-7 rounded-md object-cover cursor-pointer border transition-colors shrink-0', idx === 0 ? 'border-(--chat-accent)' : 'border-transparent opacity-70 hover:opacity-100']">
              </div>
            </div>
          </div>

          <div class="space-y-2">
            <button @click="emit('openDm', peer.userId)"
                    class="w-full py-2.5 rounded-lg bg-(--chat-accent) hover:opacity-90 text-white text-xs font-semibold flex items-center justify-center gap-2 transition-opacity">
              <MessageSquare class="w-4 h-4" />
              <span>Открыть чат</span>
            </button>
            <button @click="togglePeerContact"
                    :class="['w-full py-2.5 rounded-lg text-xs font-semibold flex items-center justify-center gap-2 transition-colors',
                      isPeerInContacts ? 'bg-red-500/10 hover:bg-red-500/20 text-red-500' : 'bg-(--sheet-subtle) hover:bg-(--sheet-hover) text-(--text-ink)']">
              <UserPlus class="w-4 h-4" />
              <span>{{ isPeerInContacts ? 'Удалить из контактов' : 'Добавить в контакты' }}</span>
            </button>
            <button v-if="peerDmChat" @click="emit('toggleMute', peerDmChat.id)"
                    class="w-full py-2.5 rounded-lg bg-(--sheet-subtle) hover:bg-(--sheet-hover) text-xs font-semibold flex items-center justify-center gap-2 transition-colors text-(--text-ink)">
              <BellOff v-if="isMuted(peerDmChat.id)" class="w-4 h-4 text-(--chat-accent)" />
              <Bell v-else class="w-4 h-4" />
              <span>{{ isMuted(peerDmChat.id) ? 'Включить уведомления' : 'Отключить уведомления' }}</span>
            </button>
          </div>
        </div>
      </div>
    </div>
  </Transition>
</template>
