import { defineStore } from 'pinia';
import api from '../api';
import * as signalR from '@microsoft/signalr';
import { useAuthStore } from './auth';
import { useToast } from '../composables/useToast';
import { playMessageSound } from '../composables/useSound';

export interface Reaction {
  emoji: string;
  count: number;
  userIds: string[];
}

export interface Message {
  id: string;
  chatId: string;
  content: string;
  attachmentUrl?: string;
  type?: string;
  packId?: string;
  sentAt: string;
  editedAt?: string | null;
  userId: string;
  username: string;
  avatarUrl?: string;
  emojiPrefix?: string;
  isRead?: boolean;
  isPinned?: boolean;
  replyToMessageId?: string;
  replyToContent?: string;
  replyToUsername?: string;
  reactions: Reaction[];
}

export interface Chat {
  id: string;
  type: number;
  name?: string;
  avatarUrl?: string;
  lastMessage?: string;
  lastMessageAt?: string | null;
  otherUserLastSeenAt?: string | null;
  unreadCount: number;
  isPinned?: boolean;
  myRole?: number;
  memberCount?: number;
  pinnedMessage?: { id: string; content: string } | null;
  otherUserId?: string | null;
  isContact?: boolean;
}

export interface Sticker {
  id: string;
  url: string;
}

export interface StickerPack {
  id: string;
  name: string;
  coverUrl?: string;
  createdByMe: boolean;
  stickers: Sticker[];
}

export const useChatStore = defineStore('chat', {
  state: () => ({
    chats: [] as Chat[],
    messages: {} as Record<string, Message[]>,
    activeChat: null as Chat | null,
    onlineUsers: [] as string[],
    connection: null as signalR.HubConnection | null,
    users: [] as any[],
    allUsers: [] as any[],
    stickerPacks: [] as StickerPack[],
    stickerPacksLoaded: false,
    replyingTo: null as Message | null,
    typingUsers: {} as Record<string, { userId: string; username: string; activity: string; timeout?: ReturnType<typeof setTimeout> }>,
    hasMoreMessages: {} as Record<string, boolean>,
    loadingMore: false,
    loadingChats: false,
    loadingMessages: {} as Record<string, boolean>,
    unreadAnchorByChat: {} as Record<string, string | null>,
    lastSentDraft: null as { chatId: string; text: string } | null,
    drafts: JSON.parse(localStorage.getItem('pozitron_drafts') || '{}') as Record<string, string>,
    moderationNotice: null as { chatId: string; category: string; score: number; reason: string; originalText?: string } | null,
  }),

  getters: {
    contactChats: (state) => state.chats.filter(c => c.type === 1 && c.isContact),
    otherChats: (state) => state.chats.filter(c => c.type === 0 || c.type === 2 || (c.type === 1 && !c.isContact)),
  },

  actions: {
    async connect() {
      const auth = useAuthStore();
      const token = auth.token;

      this.connection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/chat', {
          accessTokenFactory: () => token
        })
        .withAutomaticReconnect()
        .build();

      this.connection.on('ReceiveMessage', (msg: Message) => {
        if (!this.messages[msg.chatId]) this.messages[msg.chatId] = [];
        const already = this.messages[msg.chatId]!.find(m => m.id === msg.id);
        if (!already) {
          if (!msg.reactions) msg.reactions = [];
          this.messages[msg.chatId]!.push(msg);

          const myId = (auth.user?.id || '').toLowerCase();
          if (msg.type !== 'System' && msg.userId.toLowerCase() !== myId) {
            let isMuted = false;
            try {
              const list = JSON.parse(localStorage.getItem('mutedChats') || '[]');
              isMuted = Array.isArray(list) && list.includes(msg.chatId);
            } catch {
              isMuted = false;
            }
            if (!isMuted) {
              playMessageSound();
            }
          }
        }
        const chat = this.chats.find(c => c.id === msg.chatId);
        if (chat) {
          chat.lastMessage = msg.type === 'Sticker' ? 'Стикер' : msg.type === 'File' ? (msg.content || 'Файл') : msg.content;
          chat.lastMessageAt = msg.sentAt;
        }
      });

      this.connection.on('UserLastSeen', ({ userId, lastSeenAt }: { userId: string; lastSeenAt: string }) => {
        for (const c of this.chats) {
          if (c.otherUserId === userId) {
            c.otherUserLastSeenAt = lastSeenAt;
          }
        }
      });

      this.connection.on('MessageModerated', (notice: { chatId: string; category: string; score: number; reason: string }) => {
        const originalText = this.lastSentDraft?.chatId === notice.chatId ? this.lastSentDraft.text : undefined;
        this.moderationNotice = { ...notice, originalText };
      });

      this.connection.on('OnlineUsers', (userIds: string[]) => {
        this.onlineUsers = userIds;
      });

      this.connection.on('UserOnline', (userId: string) => {
        if (!this.onlineUsers.includes(userId)) this.onlineUsers.push(userId);
      });

      this.connection.on('UserOffline', (userId: string) => {
        this.onlineUsers = this.onlineUsers.filter(id => id !== userId);
      });

      this.connection.on('NewDmChat', (incomingChat: Chat) => {
        const existing = this.chats.find(c => c.id === incomingChat.id);
        if (!existing) {
          this.chats.push(incomingChat);
        } else if (incomingChat.isContact) {
          existing.isContact = true;
        }
      });

      this.connection.on('UnreadUpdated', ({ chatId, unreadCount }: { chatId: string, unreadCount: number }) => {
        const chat = this.chats.find(c => c.id === chatId);
        if (chat) chat.unreadCount = unreadCount;
      });

      this.connection.on('MessagesRead', ({ chatId }: { chatId: string }) => {
        const key = Object.keys(this.messages).find(k => k.toLowerCase() === chatId.toLowerCase());
        if (key) {
          const auth = useAuthStore();
          this.messages[key]!.forEach(m => {
            if (m.userId.toLowerCase() === auth.user?.id?.toLowerCase()) {
              m.isRead = true;
            }
          });
        }
      });

      this.connection.on('ReactionUpdated', ({ messageId, reactions }: { messageId: string, reactions: Reaction[] }) => {
        for (const msgs of Object.values(this.messages)) {
          const msg = msgs.find(m => m.id.toLowerCase() === messageId.toLowerCase());
          if (msg) {
            msg.reactions = reactions;
            break;
          }
        }
      });

      this.connection.on('MessagesDeleted', ({ chatId, messageIds }: { chatId: string, messageIds: string[] }) => {
        const key = Object.keys(this.messages).find(k => k.toLowerCase() === chatId.toLowerCase());
        if (key) {
          this.messages[key] = this.messages[key]!.filter(
            m => !messageIds.some(id => id.toLowerCase() === m.id.toLowerCase())
          );
        }
      });

      this.connection.on('MessagePinned', ({ chatId, messageId, isPinned, latestPinned }: { chatId: string, messageId: string, isPinned: boolean, latestPinned?: { id: string; content: string } | null }) => {
        const key = Object.keys(this.messages).find(k => k.toLowerCase() === chatId.toLowerCase());
        const msg = key ? this.messages[key]?.find(m => m.id.toLowerCase() === messageId.toLowerCase()) : undefined;
        if (msg) msg.isPinned = isPinned;
        const c = this.chats.find(x => x.id.toLowerCase() === chatId.toLowerCase());
        if (c && latestPinned !== undefined) {
          c.pinnedMessage = latestPinned;
          if (this.activeChat?.id.toLowerCase() === chatId.toLowerCase()) {
            this.activeChat.pinnedMessage = latestPinned;
          }
        }
      });

      this.connection.on('ChatsUpdated', async () => {
        await this.loadChats();
      });

      this.connection.on('MessageEdited', ({ chatId, messageId, content, editedAt }: { chatId: string, messageId: string, content: string, editedAt: string }) => {
        const key = Object.keys(this.messages).find(k => k.toLowerCase() === chatId.toLowerCase());
        const msg = key ? this.messages[key]?.find(m => m.id.toLowerCase() === messageId.toLowerCase()) : undefined;
        if (msg) {
          msg.content = content;
          msg.editedAt = editedAt;
        }
      });

      this.connection.on('UserActivity', ({ chatId, userId, username, activity }: { chatId: string, userId: string, username: string, activity: string }) => {
        const prev = this.typingUsers[chatId];
        if (prev?.timeout) clearTimeout(prev.timeout);
        if (activity === 'idle') {
          delete this.typingUsers[chatId];
          return;
        }
        const timeout = setTimeout(() => {
          delete this.typingUsers[chatId];
        }, 3500);
        this.typingUsers[chatId] = { userId, username, activity, timeout };
      });

      this.connection.onreconnected(async () => {
        await this._joinAllChats();
        if (this.activeChat) {
          const { data } = await api.get(`/chat/${this.activeChat.id}/messages`);
          this.messages[this.activeChat.id] = data;
        }
      });

      await this.connection.start();
      await this._joinAllChats();

      document.addEventListener('visibilitychange', async () => {
        if (document.visibilityState === 'visible') {
          if (this.connection?.state === signalR.HubConnectionState.Disconnected) {
            await this.connection.start();
            await this._joinAllChats();
            await this.loadChats();
            if (this.activeChat) {
              const { data } = await api.get(`/chat/${this.activeChat.id}/messages`);
              this.messages[this.activeChat.id] = data;
            }
          }
        }
      });
    },

    async _joinAllChats() {
      for (const chat of this.chats) {
        await this.connection?.invoke('JoinChat', chat.id);
      }
    },

    async disconnect() {
      await this.connection?.stop();
    },

    async loadChats() {
      if (this.chats.length === 0) this.loadingChats = true;
      try {
        const { data } = await api.get('/chat');
        this.chats = data;
        if (this.activeChat) {
          const updated = this.chats.find(c => c.id === this.activeChat!.id);
          this.activeChat = updated || null;
        }
        await this._joinAllChats();
      } finally {
        this.loadingChats = false;
      }
    },

    async openChat(chat: Chat) {
      if (this.activeChat?.id === chat.id) return;
      const prevUnread = chat.unreadCount || 0;
      this.activeChat = chat;
      chat.unreadCount = 0;
      this.replyingTo = null;

      if (this.connection?.state === signalR.HubConnectionState.Connected) {
        this.connection.invoke('JoinChat', chat.id).catch(() => {});
      }

      if (!this.messages[chat.id]) {
        this.loadingMessages[chat.id] = true;
        try {
          const { data } = await api.get(`/chat/${chat.id}/messages?skip=0&take=50`);
          this.messages[chat.id] = data;
          this.hasMoreMessages[chat.id] = data.length >= 50;
        } finally {
          this.loadingMessages[chat.id] = false;
        }
      }

      const msgs = this.messages[chat.id] || [];
      const myId = (useAuthStore().user?.id || '').toLowerCase();
      if (prevUnread > 0 && msgs.length > 0) {
        const firstUnread = msgs.find(
          m => !m.isRead && m.type !== 'System' && m.userId.toLowerCase() !== myId
        );
        if (firstUnread) {
          this.unreadAnchorByChat[chat.id] = firstUnread.id;
        } else {
          const others = msgs.filter(m => m.type !== 'System' && m.userId.toLowerCase() !== myId);
          const fallback = others[Math.max(0, others.length - prevUnread)];
          this.unreadAnchorByChat[chat.id] = fallback?.id || null;
        }
      } else {
        this.unreadAnchorByChat[chat.id] = null;
      }

      const hasUnreadOnServer = prevUnread > 0 || msgs.some(
        m => !m.isRead && m.type !== 'System' && m.userId.toLowerCase() !== myId
      );
      if (hasUnreadOnServer) {
        api.post(`/chat/${chat.id}/read`).then(() => {
          msgs.forEach(m => {
            if (m.userId.toLowerCase() !== myId) m.isRead = true;
          });
        }).catch(() => {});
      }
    },

    async loadChatMessages(chatId: string) {
      if (!this.messages[chatId]) {
        const { data } = await api.get(`/chat/${chatId}/messages`);
        this.messages[chatId] = data;
      }
      return this.messages[chatId];
    },

    async loadMoreMessages(chatId: string) {
      if (this.loadingMore || this.hasMoreMessages[chatId] === false) return;
      this.loadingMore = true;
      try {
        const current = this.messages[chatId] || [];
        const { data } = await api.get<Message[]>(`/chat/${chatId}/messages?skip=${current.length}&take=50`);
        this.hasMoreMessages[chatId] = data.length >= 50;
        if (data.length > 0) {
          const existingIds = new Set(current.map(m => m.id));
          const older = data.filter(m => !existingIds.has(m.id));
          this.messages[chatId] = [...older, ...current];
        }
      } finally {
        this.loadingMore = false;
      }
    },

    async sendMessage(content: string, targetChatId?: string) {
      const chatId = targetChatId || this.activeChat?.id;
      if (!chatId || !content.trim()) return;
      this.unreadAnchorByChat[chatId] = null;
      this.lastSentDraft = { chatId, text: content };
      this.moderationNotice = null;
      const replyId = this.replyingTo?.id ?? null;
      await this.connection?.invoke('SendMessage', chatId, content, replyId);
      this.replyingTo = null;
    },

    clearModerationNotice() {
      this.moderationNotice = null;
    },

    setDraft(chatId: string, text: string) {
      if (text && text.trim().length > 0) {
        this.drafts[chatId] = text;
      } else {
        delete this.drafts[chatId];
      }
      localStorage.setItem('pozitron_drafts', JSON.stringify(this.drafts));
    },

    async sendSticker(stickerId: string, targetChatId?: string) {
      const chatId = targetChatId || this.activeChat?.id;
      if (!chatId) return;
      await this.connection?.invoke('SendSticker', chatId, stickerId);
    },

    setReply(message: Message | null) {
      this.replyingTo = message;
    },

    async addReaction(messageId: string, emoji: string) {
      await this.connection?.invoke('AddReaction', messageId, emoji);
    },

    async loadAllUsers() {
      const { data } = await api.get('/chat/users', { params: { search: '' } });
      this.allUsers = data;
    },

    async addContact(contactId: string) {
      await api.post(`/user/contacts/${contactId}`);
      await this.loadChats();
    },

    async removeContact(contactId: string) {
      await api.delete(`/user/contacts/${contactId}`);
      await this.loadChats();
    },

    async loadMyPacks() {
      const { data } = await api.get('/sticker/my');
      this.stickerPacks = data;
      this.stickerPacksLoaded = true;
    },

    async createPack(name: string): Promise<StickerPack> {
      const { data } = await api.post('/sticker', { name });
      const newPack: StickerPack = { ...data, stickers: [], createdByMe: true };
      this.stickerPacks.push(newPack);
      return newPack;
    },

    async addStickerToPack(packId: string, file: File): Promise<Sticker> {
      const formData = new FormData();
      formData.append('file', file);
      const { data } = await api.post(`/sticker/${packId}/stickers`, formData, {
        headers: { 'Content-Type': 'multipart/form-data' }
      });
      const pack = this.stickerPacks.find(p => p.id === packId);
      if (pack) {
        pack.stickers.push(data);
        if (!pack.coverUrl) pack.coverUrl = data.url;
      }
      return data;
    },

    async deleteStickerFromPack(packId: string, stickerId: string) {
      await api.delete(`/sticker/${packId}/stickers/${stickerId}`);
      const pack = this.stickerPacks.find(p => p.id === packId);
      if (pack) pack.stickers = pack.stickers.filter(s => s.id !== stickerId);
    },

    async getPack(packId: string) {
      const { data } = await api.get(`/sticker/${packId}`);
      return data;
    },

    async addPack(packId: string) {
      await api.post(`/sticker/${packId}/add`);
      await this.loadMyPacks();
    },

    async removePack(packId: string) {
      await api.delete(`/sticker/${packId}/remove`);
      this.stickerPacks = this.stickerPacks.filter(p => p.id !== packId);
    },

    async searchUsers(query: string) {
      const { data } = await api.get('/chat/users', { params: { search: query } });
      this.users = data;
    },

    async openDm(targetUserId: string) {
      const { data } = await api.post(`/chat/dm/${targetUserId}`);
      await this.loadChats();
      const chat = this.chats.find(c => c.id === data.id);
      if (chat) await this.openChat(chat);
    },

    async uploadAttachment(file: File, targetChatId?: string, caption?: string) {
      const chatId = targetChatId || this.activeChat?.id;
      if (!chatId) return;
      const formData = new FormData();
      formData.append('file', file);
      if (caption && caption.trim()) {
        formData.append('caption', caption.trim());
      }
      if (this.replyingTo) {
        formData.append('replyToMessageId', this.replyingTo.id);
      }
      await api.post(`/chat/${chatId}/upload`, formData, {
        headers: { 'Content-Type': 'multipart/form-data' }
      });
      this.replyingTo = null;
    },

    async deleteMessages(messageIds: string[]) {
      if (!this.activeChat) return;
      if (messageIds.length === 1) {
        await api.delete(`/chat/${this.activeChat.id}/messages/${messageIds[0]}`);
      } else {
        await api.delete(`/chat/${this.activeChat.id}/messages`, { data: messageIds });
      }
    },

    async togglePinMessage(messageId: string, targetChatId?: string) {
      const chatId = targetChatId || this.activeChat?.id;
      if (!chatId) return;
      const { showToast } = useToast();
      try {
        const { data } = await api.post(`/chat/${chatId}/messages/${messageId}/pin`);
        const key = Object.keys(this.messages).find(k => k.toLowerCase() === chatId.toLowerCase());
        const msg = key ? this.messages[key]?.find(m => m.id.toLowerCase() === messageId.toLowerCase()) : undefined;
        if (msg) msg.isPinned = data.isPinned;
        const c = this.chats.find(x => x.id.toLowerCase() === chatId.toLowerCase());
        if (c && data.latestPinned !== undefined) {
          c.pinnedMessage = data.latestPinned;
          if (this.activeChat?.id.toLowerCase() === chatId.toLowerCase()) {
            this.activeChat.pinnedMessage = data.latestPinned;
          }
        }
      } catch (e: any) {
        if (e?.response?.status === 403) {
          showToast('Закреплять сообщения могут только редактор или админ', 'error');
        } else {
          showToast('Не удалось обновить закрепление', 'error');
        }
      }
    },

    async editMessage(messageId: string, content: string, targetChatId?: string) {
      const chatId = targetChatId || this.activeChat?.id;
      if (!chatId) return;
      await api.put(`/chat/${chatId}/messages/${messageId}`, { content });
    },

    async sendActivity(chatId: string, activity: 'typing' | 'recording' | 'idle') {
      try {
        await this.connection?.invoke('SendActivity', chatId, activity);
      } catch { /* ignore */ }
    },

    async togglePinChat(chatId: string) {
      const { data } = await api.post(`/chat/${chatId}/pin`);
      const c = this.chats.find(x => x.id === chatId);
      if (c) c.isPinned = data.isPinned;
    },

    async createGroupChat(name: string, members: { userId: string; role: number }[], avatar?: File) {
      const formData = new FormData();
      formData.append('name', name);
      formData.append('membersJson', JSON.stringify(members));
      if (avatar) formData.append('avatar', avatar);
      const { data } = await api.post('/chat/group', formData, {
        headers: { 'Content-Type': 'multipart/form-data' }
      });
      await this.loadChats();
      await this.connection?.invoke('JoinChat', data.id);
      const created = this.chats.find(c => c.id === data.id);
      if (created) await this.openChat(created);
      return data;
    },

    async getGroupDetails(chatId: string) {
      const { data } = await api.get(`/chat/${chatId}/group`);
      return data;
    },

    async updateGroup(chatId: string, name?: string, avatar?: File) {
      const formData = new FormData();
      if (name !== undefined) formData.append('name', name);
      if (avatar) formData.append('avatar', avatar);
      await api.put(`/chat/${chatId}/group`, formData, {
        headers: { 'Content-Type': 'multipart/form-data' }
      });
      await this.loadChats();
    },

    async addGroupMember(chatId: string, userId: string, role: number) {
      await api.post(`/chat/${chatId}/group/members`, { userId, role });
      await this.loadChats();
    },

    async updateGroupMemberRole(chatId: string, userId: string, role: number) {
      await api.put(`/chat/${chatId}/group/members/${userId}`, { role });
      await this.loadChats();
    },

    async removeGroupMember(chatId: string, userId: string) {
      await api.delete(`/chat/${chatId}/group/members/${userId}`);
      await this.loadChats();
    },
  }
});