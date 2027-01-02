<script setup lang="ts">
import { ref, onMounted, computed } from 'vue'
import api from '../services/api'
import { useAuthStore } from '../stores/auth'
import { resolveMediaUrl } from '../config/env'
import { friendlyApiError } from '../utils/errors'
import { useToast } from 'vue-toastification'
import { Users, Map as MapIcon, AlertTriangle, Handshake, Check } from 'lucide-vue-next'

const authStore = useAuthStore()
const toast = useToast()
const activeTab = ref<'all' | 'requests'>('all')

const friends = ref<any[]>([])
const loading = ref(false)
const loadError = ref('')
const busyId = ref<string | null>(null)

const filteredFriends = computed(() => {
  if (activeTab.value === 'requests') {
    return friends.value.filter((f) => f.status === 0)
  }
  return friends.value
})

const fetchFriends = async () => {
  if (!authStore.isAuthenticated()) return
  loading.value = true
  loadError.value = ''
  try {
    const res = await api.get(`/profile/${authStore.user?.userId}/friends`)
    friends.value = Array.isArray(res.data) ? res.data : []
  } catch (err) {
    console.error('Failed to load friends', err)
    loadError.value = friendlyApiError(err, 'Не удалось загрузить список друзей')
  } finally {
    loading.value = false
  }
}

const acceptRequest = async (friend: any) => {
  if (busyId.value) return
  busyId.value = friend.id
  try {
    await api.post(`/profile/friends/${friend.id}`, {})
    friend.status = 1
    toast.success(`Теперь вы друзья с @${friend.username}`)
  } catch (err) {
    console.error('Failed to accept friend request', err)
    toast.error(friendlyApiError(err, 'Не удалось принять заявку'))
  } finally {
    busyId.value = null
  }
}

const declineRequest = async (friend: any) => {
  if (busyId.value) return
  if (!window.confirm(`Отклонить заявку от @${friend.username}?`)) return
  busyId.value = friend.id
  try {
    await api.delete(`/profile/friends/${friend.id}`)
    friends.value = friends.value.filter((f) => f.id !== friend.id)
    toast.success('Заявка отклонена')
  } catch (err) {
    console.error('Failed to decline friend request', err)
    toast.error(friendlyApiError(err, 'Не удалось отклонить заявку'))
  } finally {
    busyId.value = null
  }
}

onMounted(fetchFriends)
</script>

<template>
  <div class="friends-page">
    <div class="friends-header glass-panel">
      <div>
        <h2><Users :size="22" :stroke-width="1.85" /> Друзья и заявки</h2>
        <p class="friends-subtitle">Райдеры, с которыми ты уже катаешься</p>
      </div>
      <router-link to="/" class="btn-primary friends-map-btn">
        <MapIcon :size="16" :stroke-width="1.85" /> На карту
      </router-link>
    </div>

    <div class="friends-card glass-panel">
      <div class="tabs">
        <button :class="{ active: activeTab === 'all' }" @click="activeTab = 'all'">
          Все ({{ friends.length }})
        </button>
        <button :class="{ active: activeTab === 'requests' }" @click="activeTab = 'requests'">
          Заявки ({{ friends.filter((f) => f.status === 0).length }})
        </button>
      </div>

      <div v-if="loading" class="loading-state">Загрузка списка...</div>

      <div v-else-if="loadError" class="empty-state">
        <div class="empty-icon"><AlertTriangle :size="36" :stroke-width="1.6" /></div>
        <h3>Не удалось загрузить друзей</h3>
        <p>{{ loadError }}</p>
        <div class="empty-actions">
          <button type="button" class="btn-primary" @click="fetchFriends">Повторить</button>
        </div>
      </div>

      <div v-else-if="filteredFriends.length === 0" class="empty-state">
        <div class="empty-icon"><Handshake :size="36" :stroke-width="1.6" /></div>
        <h3>{{ activeTab === 'requests' ? 'Входящих заявок нет' : 'Пока нет друзей' }}</h3>
        <p>
          Самое простое — открыть карту и найти компанию на покатушку рядом с тобой.
        </p>
        <div class="empty-actions">
          <router-link to="/" class="btn-primary">
            <MapIcon :size="16" :stroke-width="1.85" /> Открыть карту и найти компанию
          </router-link>
          <router-link v-if="authStore.user?.username" :to="`/profile/${authStore.user.username}`" class="btn-secondary">
            Профиль
          </router-link>
        </div>
      </div>

      <div v-else class="friends-list">
        <div v-for="friend in filteredFriends" :key="friend.id || friend.userId" class="friend-card">
          <router-link :to="`/profile/${friend.username}`" class="friend-info">
            <img v-if="friend.avatarUrl" :src="resolveMediaUrl(friend.avatarUrl)" class="avatar-mini" :alt="friend.username" @error="friend.avatarUrl = ''" />
            <div v-else class="avatar-mini">{{ (friend.username || 'Р').charAt(0).toUpperCase() }}</div>
            <div class="friend-text">
              <span class="friend-name">{{ friend.name || friend.username }}</span>
              <span class="friend-username">@{{ friend.username }}</span>
            </div>
          </router-link>
          <div v-if="friend.status === 0 && !friend.isRequester" class="request-actions">
            <button type="button" class="btn-accept" :disabled="busyId === friend.id" @click="acceptRequest(friend)">
              {{ busyId === friend.id ? '…' : 'Принять' }}
            </button>
            <button type="button" class="btn-decline" :disabled="busyId === friend.id" @click="declineRequest(friend)">
              Отклонить
            </button>
          </div>
          <span class="status-badge" v-else-if="friend.status === 0">
            Исходящая заявка
          </span>
          <span class="status-badge accepted">
            <Check :size="13" :stroke-width="1.85" /> В друзьях
          </span>
        </div>
      </div>
    </div>
  </div>
</template>

<style scoped>
.friends-page {
  max-width: 820px;
  margin: 0 auto;
  padding: 16px 12px 24px;
  display: flex;
  flex-direction: column;
  gap: 14px;
}

.friends-header {
  padding: 18px 20px;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
}

.friends-header h2 {
  display: flex;
  align-items: center;
  gap: 9px;
  margin: 0 0 4px;
  font-size: 1.35rem;
}

.friends-map-btn,
.friends-page .btn-primary,
.friends-page .status-badge.accepted {
  display: inline-flex;
  align-items: center;
  gap: 6px;
}

.friends-header .empty-icon,
.empty-state .empty-icon {
  display: flex;
  align-items: center;
  justify-content: center;
}

.friends-subtitle {
  margin: 0;
  color: var(--text-muted);
  font-size: 0.85rem;
}

.friends-map-btn {
  text-decoration: none;
  font-size: 0.85rem;
  padding: 9px 14px;
  white-space: nowrap;
}

.friends-card {
  padding: 16px;
}

.tabs {
  display: flex;
  gap: 8px;
  border-bottom: 1px solid rgba(255, 255, 255, 0.1);
  margin-bottom: 16px;
  overflow-x: auto;
}

.tabs button {
  background: none;
  border: none;
  color: var(--text-muted);
  padding: 10px 12px;
  cursor: pointer;
  font-weight: 700;
  border-bottom: 2px solid transparent;
  white-space: nowrap;
  font-family: var(--font-body);
}

.tabs button.active {
  color: var(--text-primary);
  border-bottom-color: var(--accent-primary);
}

.friends-list {
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.friend-card {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 10px;
  padding: 12px;
  background: var(--bg-surface-elevated, #1c222e);
  border: 1px solid rgba(255, 255, 255, 0.08);
  border-radius: 10px;
}

.friend-info {
  display: flex;
  align-items: center;
  gap: 12px;
  text-decoration: none;
  color: #fff;
  min-width: 0;
}

.avatar-mini {
  width: 40px;
  height: 40px;
  flex-shrink: 0;
  border-radius: 50%;
  object-fit: cover;
  background: var(--accent-primary);
  display: flex;
  align-items: center;
  justify-content: center;
  font-weight: 800;
  color: #fff;
}

.friend-text {
  display: flex;
  flex-direction: column;
  min-width: 0;
}

.friend-name {
  font-weight: 700;
  font-size: 0.95rem;
}

.friend-username {
  font-size: 0.8rem;
  color: var(--text-muted);
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.status-badge {
  font-size: 0.75rem;
  background: rgba(255, 255, 255, 0.08);
  padding: 4px 8px;
  border-radius: 6px;
  color: var(--text-muted);
  white-space: nowrap;
}

.loading-state {
  text-align: center;
  padding: 30px 10px;
  color: var(--text-muted);
}

.empty-state {
  text-align: center;
  padding: 32px 12px;
  color: var(--text-muted);
}

.empty-icon {
  font-size: 2.5rem;
  margin-bottom: 10px;
}

.empty-state h3 {
  color: var(--text-primary);
  margin: 0 0 8px;
  font-size: 1.1rem;
}

.empty-state p {
  margin: 0 auto 18px;
  max-width: 420px;
  font-size: 0.9rem;
}

.empty-actions {
  display: flex;
  flex-wrap: wrap;
  justify-content: center;
  gap: 10px;
}

.btn-primary,
.btn-secondary {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  text-decoration: none;
  border-radius: 10px;
  padding: 11px 16px;
  font-weight: 700;
  font-size: 0.88rem;
  cursor: pointer;
}

.btn-primary {
  background: var(--accent-primary);
  color: #fff;
  border: none;
}

.btn-secondary {
  background: var(--bg-surface-elevated, #1c222e);
  color: var(--text-primary);
  border: 1px solid rgba(255, 255, 255, 0.14);
}

@media (max-width: 480px) {
  .friends-header {
    padding: 14px;
  }
  .friends-page {
    padding: 10px 10px 20px;
  }
  .tabs button,
  .friends-map-btn,
  .btn-primary,
  .btn-secondary,
  .btn-accept,
  .btn-decline {
    min-height: 44px;
  }
  .friend-card { flex-wrap: wrap; }
  .request-actions { width: 100%; display: flex; gap: 8px; }
  .request-actions button { flex: 1; }
}

.request-actions {
  display: flex;
  gap: 8px;
  flex-shrink: 0;
}
.btn-accept, .btn-decline {
  min-height: 40px;
  padding: 8px 12px;
  border-radius: 8px;
  font-weight: 700;
  font-size: 0.82rem;
  cursor: pointer;
}
.btn-accept {
  background: #12b76a;
  border: none;
  color: #062115;
}
.btn-decline {
  background: transparent;
  border: 1px solid rgba(255, 255, 255, 0.2);
  color: #fda29b;
}
.status-badge.accepted {
  color: #6ce9a6;
  border: 1px solid rgba(18, 183, 106, 0.35);
  background: rgba(18, 183, 106, 0.1);
}
button:disabled { opacity: 0.55; cursor: wait; }
</style>
