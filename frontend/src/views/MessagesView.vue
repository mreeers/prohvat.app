<template>
  <div class="messages-container" :class="{ 'chat-open': !!selectedConversation }">
    <div class="sidebar">
      <div v-if="invitesLoading" class="list-state">
        <span class="small-spinner"></span> Загрузка приглашений...
      </div>
      <div v-else-if="invites.length > 0" class="invites-section">
        <h3>Приглашения</h3>
        <div v-for="inv in invites" :key="inv.inviteId" class="invite-item">
          <div class="invite-info">
            <strong>{{ inv.inviterName }}</strong> зовет на <em>{{ inv.rideTitle }}</em>
          </div>
          <div class="invite-actions">
            <button
              @click="respondToInvite(inv.inviteId, true)"
              class="btn-sm btn-success"
              :disabled="inviteBusy === inv.inviteId"
            >Принять</button>
            <button
              @click="respondToInvite(inv.inviteId, false)"
              class="btn-sm btn-danger"
              :disabled="inviteBusy === inv.inviteId"
            >Отклонить</button>
          </div>
        </div>
      </div>

      <h3>Чаты</h3>
      <div v-if="loadingConversations" class="list-state">
        <span class="small-spinner"></span> Загрузка чатов...
      </div>
      <div v-else-if="conversationsError" class="list-state error">
        <p>{{ conversationsError }}</p>
        <button type="button" class="btn-retry" @click="fetchConversations">Повторить</button>
      </div>
      <div v-else-if="conversations.length === 0" class="list-state">
        Чатов пока нет. Найдите райдера на карте или в ленте и напишите ему.
      </div>
      <template v-else>
        <div
          v-for="conv in conversations"
          :key="conv.id"
          class="conversation-item"
          :class="{ active: selectedConversationId === conv.id }"
          @click="selectConversation(conv.id)"
        >
          <div class="conv-avatar">
            <span>{{ getConvName(conv).charAt(0).toUpperCase() }}</span>
          </div>
          <div class="conv-info">
            <div class="conv-name">{{ getConvName(conv) }}</div>
            <div class="conv-last-msg" v-if="conv.lastMessage">
              {{ conv.lastMessage.text }}
            </div>
          </div>
        </div>
      </template>
    </div>

    <div class="main-chat" v-if="selectedConversation">
      <div class="chat-header">
        <button class="mobile-back-btn" @click="closeConversation">← Чаты</button>
        <h4>{{ getConvName(selectedConversation) }}</h4>
      </div>
      <div class="chat-messages" ref="messagesContainer">
        <div v-if="loadingMessages" class="list-state">
          <span class="small-spinner"></span> Загрузка сообщений...
        </div>
        <div v-else-if="messagesError" class="list-state error">
          <p>{{ messagesError }}</p>
          <button v-if="selectedConversationId" type="button" class="btn-retry" @click="selectConversation(selectedConversationId)">Повторить</button>
        </div>
        <div v-else-if="currentMessages.length === 0" class="list-state">
          Сообщений пока нет. Напишите первым — райдер увидит сообщение здесь.
        </div>
        <template v-else>
          <div
            v-for="msg in currentMessages"
            :key="msg.id"
            class="message-wrapper"
            :class="{ 'mine': msg.senderId === authStore.user?.userId }"
          >
            <div class="message-bubble">
              <div class="sender-name" v-if="msg.senderId !== authStore.user?.userId">{{ msg.userName }}</div>
              <div class="message-text">{{ msg.text }}</div>
              <div class="message-time">{{ formatMessageTime(msg.createdAt) }}</div>
            </div>
          </div>
        </template>
      </div>
      <div class="chat-input">
        <input
          type="text"
          v-model="newMessage"
          @keyup.enter="sendMessage"
          placeholder="Написать сообщение..."
          :disabled="sending"
        />
        <button @click="sendMessage" :disabled="sending || !newMessage.trim()">
          {{ sending ? 'Отправка...' : 'Отправить' }}
        </button>
      </div>
    </div>
    <div class="main-chat no-chat" v-else>
      <p>Выберите чат, чтобы начать общение</p>
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref, onMounted, onUnmounted, nextTick, computed } from 'vue';
import { useAuthStore } from '../stores/auth';
import { useToast } from "vue-toastification";
import { signalRService } from '../services/signalr';
import api from '../services/api';
import { friendlyApiError } from '../utils/errors';

const authStore = useAuthStore();
const toast = useToast();

interface Conversation {
  id: string;
  type: number;
  title?: string;
  lastMessage?: any;
  participants: any[];
}

interface Message {
  id: string;
  conversationId: string;
  senderId: string;
  userName: string;
  text: string;
  createdAt: string;
}

interface Invite {
  inviteId: string;
  rideId: string;
  rideTitle: string;
  inviterId: string;
  inviterName: string;
}

const conversations = ref<Conversation[]>([]);
const invites = ref<Invite[]>([]);
const selectedConversationId = ref<string | null>(null);
const currentMessages = ref<Message[]>([]);
const newMessage = ref('');
const messagesContainer = ref<HTMLElement | null>(null);

const loadingConversations = ref(true);
const conversationsError = ref('');
const invitesLoading = ref(true);
const loadingMessages = ref(false);
const messagesError = ref('');
const sending = ref(false);
const inviteBusy = ref<string | null>(null);

const selectedConversation = computed(() => {
  return conversations.value.find(c => c.id === selectedConversationId.value);
});

const getConvName = (conv: Conversation) => {
  if (conv.type === 2) return conv.title || 'Чат покатушки';
  const other = (conv.participants || []).find(p => p.userId !== authStore.user?.userId);
  return other ? other.userName : 'Диалог';
};

const formatMessageTime = (dateStr: string) => {
  const date = new Date(dateStr);
  if (Number.isNaN(date.getTime())) return '';
  return date.toLocaleTimeString('ru-RU', { hour: '2-digit', minute: '2-digit' });
};

const fetchConversations = async () => {
  loadingConversations.value = true;
  conversationsError.value = '';
  try {
    const res = await api.get('/conversations');
    conversations.value = Array.isArray(res.data) ? res.data : [];
  } catch (err) {
    console.error('Failed to load conversations', err);
    conversationsError.value = friendlyApiError(err, 'Не удалось загрузить чаты');
  } finally {
    loadingConversations.value = false;
  }
};

const fetchInvites = async () => {
  invitesLoading.value = true;
  try {
    const res = await api.get('/rideinvites/my');
    invites.value = Array.isArray(res.data) ? res.data : [];
  } catch (err) {
    console.error('Failed to load invites', err);
  } finally {
    invitesLoading.value = false;
  }
};

const respondToInvite = async (inviteId: string, accept: boolean) => {
  if (inviteBusy.value) return;
  inviteBusy.value = inviteId;
  try {
    await api.post(`/rideinvites/${inviteId}/respond`, { accept });
    invites.value = invites.value.filter(i => i.inviteId !== inviteId);
    toast.success(accept ? 'Вы приняли приглашение' : 'Приглашение отклонено');
    if (accept) {
      await fetchConversations();
    }
  } catch (err) {
    console.error('Failed to respond to invite', err);
    toast.error(friendlyApiError(err, 'Не удалось ответить на приглашение'));
  } finally {
    inviteBusy.value = null;
  }
};

const selectConversation = async (id: string) => {
  if (selectedConversationId.value) {
    await signalRService.leaveConversation(selectedConversationId.value);
  }

  selectedConversationId.value = id;
  currentMessages.value = [];
  messagesError.value = '';
  loadingMessages.value = true;
  try {
    const res = await api.get(`/conversations/${id}/messages`);
    currentMessages.value = Array.isArray(res.data) ? res.data : [];
    scrollToBottom();
  } catch (err) {
    console.error('Failed to load messages', err);
    messagesError.value = friendlyApiError(err, 'Не удалось загрузить сообщения');
  } finally {
    loadingMessages.value = false;
  }

  try {
    await signalRService.joinConversation(id);
  } catch (err) {
    console.error('Failed to join conversation', err);
  }
};

const closeConversation = async () => {
  if (selectedConversationId.value) {
    await signalRService.leaveConversation(selectedConversationId.value);
  }
  selectedConversationId.value = null;
  currentMessages.value = [];
  messagesError.value = '';
};

const sendMessage = async () => {
  const text = newMessage.value.trim();
  if (!text || !selectedConversationId.value || sending.value) return;

  sending.value = true;
  try {
    await api.post(`/conversations/${selectedConversationId.value}/messages`, { text });
    newMessage.value = '';
  } catch (err: any) {
    console.error('Failed to send message', err);
    const status = err?.response?.status;
    toast.error(status === 403
      ? 'Сообщение не доставлено: возможно, пользователь вас заблокировал.'
      : friendlyApiError(err, 'Не удалось отправить сообщение. Попробуйте ещё раз.'));
  } finally {
    sending.value = false;
  }
};

const handleReceiveMessage = (msg: Message) => {
  if (msg.conversationId === selectedConversationId.value) {
    currentMessages.value.push(msg);
    scrollToBottom();
  } else {
    fetchConversations();
  }
};

const scrollToBottom = () => {
  nextTick(() => {
    if (messagesContainer.value) {
      messagesContainer.value.scrollTop = messagesContainer.value.scrollHeight;
    }
  });
};

onMounted(async () => {
  await Promise.all([fetchConversations(), fetchInvites()]);
  signalRService.onReceiveMessage(handleReceiveMessage);
});

onUnmounted(() => {
  if (selectedConversationId.value) {
    signalRService.leaveConversation(selectedConversationId.value);
  }
  signalRService.offReceiveMessage(handleReceiveMessage);
});
</script>

<style scoped>
.messages-container {
  display: flex;
  height: calc(100dvh - 72px);
  min-height: 360px;
  background: var(--bg-dark);
  color: #f1f5f9;
}

.sidebar {
  width: 300px;
  flex-shrink: 0;
  background: #141820;
  border-right: 1px solid rgba(255, 255, 255, 0.1);
  padding: 20px;
  display: flex;
  flex-direction: column;
  overflow-y: auto;
  box-sizing: border-box;
}

.invites-section {
  margin-bottom: 20px;
  padding-bottom: 20px;
  border-bottom: 1px solid rgba(255, 255, 255, 0.1);
}

.invite-item {
  background: rgba(255, 77, 0, 0.1);
  border: 1px solid var(--accent-primary, #ff5a1f);
  border-radius: 8px;
  padding: 10px;
  margin-top: 10px;
}

.invite-info {
  font-size: 0.9rem;
  margin-bottom: 8px;
}

.invite-actions {
  display: flex;
  gap: 10px;
}

.invite-actions button {
  flex: 1;
  min-height: 40px;
}

.sidebar h3 {
  padding: 16px 12px;
  margin: 0;
  border-bottom: 1px solid rgba(255, 255, 255, 0.1);
}

.conversation-item {
  display: flex;
  align-items: center;
  padding: 14px 12px;
  cursor: pointer;
  border-bottom: 1px solid rgba(255, 255, 255, 0.1);
  transition: background 0.2s;
  min-width: 0;
}

.conversation-item:hover {
  background: rgba(255, 255, 255, 0.05);
}

.conversation-item.active {
  background: rgba(255, 90, 0, 0.12);
  border-left: 3px solid var(--accent-primary, #ff5a1f);
}

.conv-avatar {
  width: 40px;
  height: 40px;
  flex-shrink: 0;
  border-radius: 50%;
  background: var(--accent-primary, #ff5a1f);
  display: flex;
  align-items: center;
  justify-content: center;
  margin-right: 12px;
  font-weight: bold;
  color: #fff;
}

.conv-info {
  flex: 1;
  min-width: 0;
  overflow: hidden;
}

.conv-name {
  font-weight: 600;
  margin-bottom: 4px;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.conv-last-msg {
  font-size: 0.85em;
  color: #94a3b8;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.main-chat {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
}

.main-chat.no-chat {
  align-items: center;
  justify-content: center;
  color: #888;
  padding: 20px;
  text-align: center;
}

.chat-header {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 18px 20px;
  border-bottom: 1px solid rgba(255, 255, 255, 0.1);
  background: #141820;
}

.chat-header h4 {
  margin: 0;
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.mobile-back-btn {
  display: none;
}

.chat-messages {
  flex: 1;
  padding: 20px;
  overflow-y: auto;
  display: flex;
  flex-direction: column;
  gap: 15px;
}

.message-wrapper {
  display: flex;
  justify-content: flex-start;
}

.message-wrapper.mine {
  justify-content: flex-end;
}

.message-bubble {
  max-width: 75%;
  padding: 10px 15px;
  border-radius: 12px;
  background: #1c222e;
  position: relative;
}

.message-wrapper.mine .message-bubble {
  background: var(--accent-primary, #ff5a1f);
  color: #fff;
}

.sender-name {
  font-size: 0.8em;
  color: var(--accent-primary, #ff5a1f);
  margin-bottom: 5px;
  font-weight: 600;
}

.message-wrapper.mine .sender-name {
  display: none;
}

.message-text {
  word-break: break-word;
  overflow-wrap: anywhere;
}

.message-time {
  font-size: 0.7em;
  color: rgba(255, 255, 255, 0.6);
  text-align: right;
  margin-top: 5px;
}

.chat-input {
  padding: 16px 20px;
  border-top: 1px solid rgba(255, 255, 255, 0.1);
  display: flex;
  gap: 10px;
  background: #141820;
}

.chat-input input {
  flex: 1;
  min-width: 0;
  min-height: 44px;
  padding: 12px 15px;
  border-radius: 8px;
  border: 1px solid rgba(255, 255, 255, 0.14);
  background: rgba(255, 255, 255, 0.05);
  color: #f1f5f9;
  outline: none;
}

.chat-input input:focus {
  border-color: var(--accent-primary, #ff5a1f);
}

.chat-input button {
  min-height: 44px;
  padding: 12px 22px;
  border-radius: 8px;
  background: var(--accent-primary, #ff5a1f);
  color: #fff;
  border: none;
  font-weight: 600;
  cursor: pointer;
  white-space: nowrap;
  flex-shrink: 0;
  transition: background 0.2s;
}

.chat-input button:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.chat-input button:hover:not(:disabled) {
  background: #e65000;
}

.list-state {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 8px;
  padding: 18px 12px;
  color: #94a3b8;
  font-size: 0.9rem;
  text-align: center;
  line-height: 1.45;
}

.list-state.error { color: #fda29b; }

.small-spinner {
  width: 20px;
  height: 20px;
  border: 2px solid rgba(255, 255, 255, 0.15);
  border-top-color: var(--accent-primary, #ff5a1f);
  border-radius: 50%;
  animation: spin 0.8s linear infinite;
}

@keyframes spin { to { transform: rotate(360deg); } }

.btn-retry {
  min-height: 40px;
  padding: 8px 16px;
  border-radius: 8px;
  border: 1px solid rgba(255, 255, 255, 0.18);
  background: #1c222e;
  color: #fff;
  font-weight: 600;
  cursor: pointer;
}

@media (max-width: 768px) {
  .messages-container {
    height: calc(100dvh - 64px - 66px - env(safe-area-inset-bottom));
    max-width: 100vw;
    overflow-x: hidden;
  }

  :global(.app-container.is-offline) .messages-container {
    height: calc(100dvh - 96px - 66px - env(safe-area-inset-bottom));
  }

  .sidebar {
    width: 100%;
    min-width: 0;
    border-right: none;
    padding: 12px;
  }

  .messages-container.chat-open .sidebar {
    display: none;
  }

  .messages-container:not(.chat-open) .main-chat {
    display: none;
  }

  .main-chat {
    width: 100%;
    min-width: 0;
  }

  .mobile-back-btn {
    display: inline-flex;
    align-items: center;
    gap: 4px;
    background: #1c222e;
    color: #fff;
    border: 1px solid rgba(255, 255, 255, 0.14);
    border-radius: 8px;
    min-height: 44px;
    padding: 8px 12px;
    font-size: 0.85rem;
    font-weight: 700;
    cursor: pointer;
    flex-shrink: 0;
  }

  .chat-header {
    padding: 12px;
    gap: 10px;
  }

  .chat-messages {
    padding: 12px;
  }

  .message-bubble {
    max-width: 85%;
  }

  .chat-input {
    padding: 10px 12px;
    gap: 8px;
  }

  .chat-input input {
    padding: 10px 12px;
  }

  .chat-input button {
    padding: 10px 14px;
  }
}
</style>
