<script setup lang="ts">
import { ref, onMounted, onUnmounted, computed } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import api from '../services/api'
import { useAuthStore } from '../stores/auth'
import { useToast } from "vue-toastification"
import { compressImageFile } from '../utils/image'
import { resolveMediaUrl } from '../config/env'
import { friendlyApiError } from '../utils/errors'
import { complexityLabel, complexityColor, formatDateTimeRu } from '../utils/format'
import {
  Check,
  Camera,
  MapPin,
  Pencil,
  MessageSquare,
  UserPlus,
  UserMinus,
  Clock,
  CalendarDays,
  Flag,
  Ban,
  X,
  AlertTriangle,
  Save,
  Bike,
  Wrench,
  Users,
  Trophy,
  Medal,
  Lock,
  Tag,
  Search
} from 'lucide-vue-next'

const route = useRoute()
const router = useRouter()
const authStore = useAuthStore()
const toast = useToast()
const usernameParam = route.params.username as string

const profile = ref<any>(null)
const isOwner = ref(false)
const loading = ref(true)

const isEditing = ref(false)
const editUsername = ref('')
const editBio = ref('')
const editIsVisibleOnMap = ref(false)
const selectedAvatarFile = ref<File | null>(null)
const saveError = ref('')
const saveSuccess = ref(false)
const savingProfile = ref(false)
const showReportModal = ref(false)
const reportReason = ref('Спам')
const reportDetails = ref('')
const reportSubmitting = ref(false)
const reportError = ref('')
const reportReasons = ['Спам', 'Оскорбления или травля', 'Недостоверная информация', 'Опасный контент', 'Другое']

const openReportModal = () => {
  reportReason.value = reportReasons[0]
  reportDetails.value = ''
  reportError.value = ''
  showReportModal.value = true
}

const submitReport = async () => {
  if (!profile.value?.id) return
  reportSubmitting.value = true
  reportError.value = ''
  try {
    await api.post('/social/reports', {
      targetType: 'User',
      targetId: profile.value.id,
      reason: reportReason.value,
      details: reportDetails.value.trim() || null
    })
    showReportModal.value = false
    toast.success('Жалоба отправлена модераторам')
  } catch (err: any) {
    console.error('Failed to submit report', err)
    reportError.value = friendlyApiError(err, 'Не удалось отправить жалобу')
  } finally {
    reportSubmitting.value = false
  }
}

const cities = ref<any[]>([])
const searchCityTerm = ref('')
const selectedCityId = ref<string | null>(null)
const citySearchTimeout = ref<any>(null)

const activeTab = ref<'rides' | 'garage' | 'friends' | 'achievements'>('rides')
const friends = ref<any[]>([])
const achievements = ref<any[]>([])
const earnedAchievementsCount = computed(() => achievements.value.filter(a => a.isEarned).length)
const totalPoints = computed(() => achievements.value.filter(a => a.isEarned).reduce((sum, a) => sum + (a.points || 0), 0))

const searchCities = () => {
  clearTimeout(citySearchTimeout.value)
  if (searchCityTerm.value.length < 2) { cities.value = []; return }
  citySearchTimeout.value = setTimeout(async () => {
    const res = await api.get(`/location/cities?search=${searchCityTerm.value}`)
    cities.value = res.data
  }, 300)
}

const selectCity = (city: any) => {
  selectedCityId.value = city.id
  searchCityTerm.value = city.name
  cities.value = []
}

const clearCity = () => {
  selectedCityId.value = null
  searchCityTerm.value = ''
  cities.value = []
}

const fetchProfile = async () => {
  loading.value = true
  try {
    const res = await api.get(`/profile/${usernameParam}`)
    profile.value = res.data
    isOwner.value = authStore.isAuthenticated() && authStore.user?.username === usernameParam
    editUsername.value = profile.value.username
    editBio.value = profile.value.bio
    editIsVisibleOnMap.value = profile.value.isVisibleOnMap || false
    selectedCityId.value = profile.value.cityId
    searchCityTerm.value = profile.value.cityName || ''
    
    // Fetch friends
    try {
      const friendsRes = await api.get(`/profile/${profile.value.id}/friends`)
      friends.value = friendsRes.data
      
      // Check if current user is friend or pending
      if (authStore.isAuthenticated() && authStore.user) {
        const friendMatch = friends.value.find(f => f.id === authStore.user!.userId)
        if (friendMatch) {
          if (friendMatch.status === 1) isFriend.value = true;
          else if (friendMatch.status === 0) isPendingFriend.value = true;
        }
      }
    } catch (e) {
      console.error('Failed to fetch friends')
    }

    // Fetch achievements
    try {
      const achRes = await api.get(`/achievements/user/${usernameParam}`)
      achievements.value = achRes.data || []
    } catch (e) {
      console.error('Failed to fetch achievements')
    }
  } catch (e) {
    console.error('Profile not found')
  } finally {
    loading.value = false
  }
}

const saveProfile = async () => {
  if (savingProfile.value) return
  saveError.value = ''
  savingProfile.value = true
  try {
    const formData = new FormData()
    formData.append('username', editUsername.value)
    formData.append('bio', editBio.value)
    if (selectedCityId.value) {
      formData.append('cityId', selectedCityId.value)
    }
    if (selectedAvatarFile.value) {
      formData.append('avatarFile', selectedAvatarFile.value)
    }

    await api.put(`/profile`, formData, {
      headers: { 'Authorization': `Bearer ${authStore.token}`, 'Content-Type': 'multipart/form-data' }
    })
    
    await api.put(`/profile/visibility`, {
      isVisible: editIsVisibleOnMap.value
    }, {
      headers: { 'Authorization': `Bearer ${authStore.token}` }
    })

    saveSuccess.value = true
    isEditing.value = false
    selectedAvatarFile.value = null
    setTimeout(() => saveSuccess.value = false, 3000)

    // If username changed, redirect to new profile
    if (editUsername.value !== usernameParam) {
      router.push(`/profile/${editUsername.value}`)
    } else {
      fetchProfile()
    }
  } catch (e: any) {
    console.error('Failed to save profile', e)
    saveError.value = friendlyApiError(e, 'Не удалось сохранить профиль')
  } finally {
    savingProfile.value = false
  }
}

const handleAvatarChange = async (e: Event) => {
  const target = e.target as HTMLInputElement
  if (target.files && target.files.length > 0) {
    selectedAvatarFile.value = await compressImageFile(target.files[0])
  }
}

const formatDate = (dateStr: string) => formatDateTimeRu(dateStr)

const startDirectMessage = async () => {
  if (!profile.value) return;
  // Send empty message to create chat if it doesn't exist, or just navigate to messages and preselect
  // Since we don't have a direct "create conversation" endpoint, 
  // maybe we should just redirect to /messages and let them find the user, or add an endpoint for it.
  // For now, let's just go to messages. In a real app we'd open a dialog with them.
  router.push('/messages');
}

const showInviteModal = ref(false);
const myRides = ref<any[]>([]);
const myRidesLoading = ref(false);
const myRidesError = ref('');
const sendingInviteId = ref<string | null>(null);
const inviteLoading = ref(false);
const addingFriend = ref(false);
const removingFriend = ref(false);
const blockingUser = ref(false);

const inviteToRide = async () => {
  if (!profile.value || inviteLoading.value) return;
  inviteLoading.value = true;
  showInviteModal.value = true;
  myRidesLoading.value = true;
  myRidesError.value = '';
  try {
    const res = await api.get('/rides/my');
    myRides.value = Array.isArray(res.data) ? res.data : [];
  } catch (e) {
    console.error('Failed to load my rides for invite', e);
    myRidesError.value = friendlyApiError(e, 'Не удалось загрузить ваши покатушки');
  } finally {
    myRidesLoading.value = false;
    inviteLoading.value = false;
  }
}

const sendInvite = async (rideId: string) => {
  if (sendingInviteId.value) return;
  sendingInviteId.value = rideId;
  try {
    await api.post('/rideinvites', {
      rideId,
      inviteeId: profile.value.id
    });
    toast.success('Приглашение отправлено!');
    showInviteModal.value = false;
  } catch (e) {
    console.error('Failed to send invite', e);
    toast.error(friendlyApiError(e, 'Не удалось отправить приглашение'));
  } finally {
    sendingInviteId.value = null;
  }
}

const blockUser = async () => {
  if (!profile.value || blockingUser.value) return;
  if (!confirm('Вы уверены, что хотите заблокировать этого пользователя? Он больше не сможет писать вам.')) return;

  blockingUser.value = true;
  try {
    await api.post(`/profile/${profile.value.id}/block`);
    toast.success('Пользователь заблокирован.');
  } catch (e) {
    console.error('Failed to block user', e);
    toast.error(friendlyApiError(e, 'Не удалось заблокировать пользователя'));
  } finally {
    blockingUser.value = false;
  }
}

const isFriend = ref(false)
const isPendingFriend = ref(false)

const addFriend = async () => {
  if (!authStore.isAuthenticated()) {
    toast.warning("Войдите, чтобы добавлять друзей.")
    return
  }
  if (addingFriend.value) return
  addingFriend.value = true
  try {
    await api.post(`/profile/friends/${profile.value.id}`, {})
    toast.success("Заявка в друзья отправлена!")
    isPendingFriend.value = true
  } catch (err: any) {
    console.error('Failed to add friend', err)
    toast.error(friendlyApiError(err, "Не удалось отправить заявку в друзья"))
  } finally {
    addingFriend.value = false
  }
}

const removeFriend = async () => {
  if (removingFriend.value || !confirm('Отменить заявку / удалить из друзей?')) return;
  removingFriend.value = true
  try {
    await api.delete(`/profile/friends/${profile.value.id}`)
    toast.success("Удалено из друзей.")
    isFriend.value = false;
    isPendingFriend.value = false;
  } catch (err: any) {
    console.error('Failed to remove friend', err)
    toast.error(friendlyApiError(err, "Не удалось удалить из друзей"))
  } finally {
    removingFriend.value = false
  }
}

const handleProfileKeydown = (event: KeyboardEvent) => {
  if (event.key === 'Escape') {
    showInviteModal.value = false
    showReportModal.value = false
  }
}

const resolveAvatar = (url?: string | null) => resolveMediaUrl(url)

onMounted(() => {
  fetchProfile()
  window.addEventListener('keydown', handleProfileKeydown)
})

onUnmounted(() => {
  window.removeEventListener('keydown', handleProfileKeydown)
})
</script>

<template>
  <div v-if="loading" class="loading-screen">
    <div class="spinner"></div>
  </div>
  <div v-else-if="profile" class="profile-container">
    <!-- Success Toast -->
    <div v-if="saveSuccess" class="toast-success">
      <Check :size="16" :stroke-width="1.85" /> Профиль обновлён
    </div>

    <!-- Profile Header Card -->
    <div class="glass-panel profile-header">
      <div class="avatar-section">
        <div class="avatar-wrapper">
          <img v-if="profile.avatarUrl" :src="resolveAvatar(profile.avatarUrl)" alt="Аватар" class="avatar" @error="profile.avatarUrl = ''" />
          <div v-else class="avatar-placeholder">{{ profile.name?.charAt(0) || '?' }}</div>
          <label v-if="isEditing" class="avatar-edit-btn" title="Изменить фото">
            <Camera :size="18" :stroke-width="1.85" />
            <input type="file" @change="handleAvatarChange" accept="image/*" class="hidden-file-input" />
          </label>
        </div>
      </div>

      <div class="info-section">
        <template v-if="!isEditing">
          <div class="name-row">
            <h2 class="display-name">{{ profile.name }}</h2>
            <span class="username-badge">@{{ profile.username }}</span>
          </div>
          <p v-if="profile.cityName" class="city-tag">
            <span class="city-pin"><MapPin :size="15" :stroke-width="1.85" /></span> {{ profile.cityName }}
          </p>
          <p class="bio-text">{{ profile.bio || 'Нет информации о себе.' }}</p>
          
          <div class="stats-row">
            <div class="stat-pill">
              <span class="stat-num">{{ profile.organizedRidesCount }}</span>
              <span class="stat-lbl">покатушек</span>
            </div>
            <div class="stat-pill">
              <span class="stat-num">{{ profile.vehicles?.length || 0 }}</span>
              <span class="stat-lbl">мотов</span>
            </div>
          </div>

          <div class="profile-actions">
            <button v-if="isOwner" @click="isEditing = true" class="btn-edit">
              <Pencil :size="15" :stroke-width="1.85" /> Редактировать профиль
            </button>
            <template v-else-if="authStore.isAuthenticated()">
              <button @click="startDirectMessage" class="btn-primary">
                <MessageSquare :size="15" :stroke-width="1.85" /> Написать
              </button>
              <button v-if="!isFriend && !isPendingFriend" @click="addFriend" class="btn-secondary" :disabled="addingFriend || removingFriend">
                <UserPlus :size="15" :stroke-width="1.85" />
                {{ addingFriend ? 'Отправка...' : 'В друзья' }}
              </button>
              <button v-else-if="isPendingFriend" @click="removeFriend" class="btn-secondary" :disabled="removingFriend" style="color: #ff9800; border-color: #ff9800;">
                <Clock :size="15" :stroke-width="1.85" />
                {{ removingFriend ? 'Отмена...' : 'Заявка отправлена' }}
              </button>
              <button v-else @click="removeFriend" class="btn-secondary" :disabled="removingFriend" style="color: #f44336; border-color: #f44336;">
                <UserMinus :size="15" :stroke-width="1.85" />
                {{ removingFriend ? 'Удаление...' : 'Удалить из друзей' }}
              </button>
              <button @click="inviteToRide" class="btn-secondary" :disabled="inviteLoading">
                <CalendarDays :size="15" :stroke-width="1.85" />
                {{ inviteLoading ? 'Загрузка...' : 'Пригласить' }}
              </button>
              <button @click="openReportModal" class="btn-secondary report-btn">
                <Flag :size="15" :stroke-width="1.85" /> Пожаловаться
              </button>
              <button @click="blockUser" class="btn-danger block-user-btn" :disabled="blockingUser" title="Заблокировать пользователя" aria-label="Заблокировать пользователя">
                <Ban :size="15" :stroke-width="1.85" />
                {{ blockingUser ? 'Блокировка...' : 'Заблокировать' }}
              </button>
            </template>
            <router-link
              v-else
              :to="{ path: '/auth/login', query: { redirect: route.fullPath } }"
              class="btn-primary guest-login-btn"
            >
              Войти, чтобы написать райдеру
            </router-link>
          </div>
        </template>

        <template v-else>
          <!-- Edit Form -->
          <div class="edit-form">
            <div class="form-group">
              <label class="field-label">Имя пользователя (ник)</label>
              <div class="username-input-wrapper">
                <span class="username-prefix">@</span>
                <input v-model="editUsername" placeholder="например, rider" class="input-field" />
              </div>
            </div>
            
            <div class="form-group">
              <label class="field-label"><MapPin :size="14" :stroke-width="1.85" /> Ваш город</label>
              <div class="city-selector">
                <div class="city-input-row">
                  <input 
                    v-model="searchCityTerm" 
                    @input="searchCities" 
                    placeholder="Начните вводить название города..." 
                    class="input-field city-input"
                  />
                  <button v-if="selectedCityId" @click="clearCity" class="clear-city-btn" title="Убрать город">
                    <X :size="15" :stroke-width="1.85" />
                  </button>
                </div>
                <div v-if="cities.length > 0" class="city-dropdown">
                  <div v-for="city in cities" :key="city.id" @click="selectCity(city)" class="city-option">
                    <span class="city-name-opt">{{ city.name }}</span>
                    <span class="city-region-opt">{{ city.regionName }}</span>
                  </div>
                </div>
                <p v-if="selectedCityId" class="city-selected-hint">
                  <Check :size="14" :stroke-width="1.85" /> Выбрано: {{ searchCityTerm }}
                </p>
              </div>
            </div>

            <div class="form-group">
              <label class="field-label">О себе</label>
              <textarea v-model="editBio" placeholder="Расскажи о себе, своём стиле езды, любимых маршрутах..." class="input-field textarea"></textarea>
            </div>

            <div class="form-group">
              <label class="field-label" style="display: flex; align-items: center; gap: 8px; cursor: pointer;">
                <input type="checkbox" v-model="editIsVisibleOnMap" />
                <span>Показывать меня на карте (для других)</span>
              </label>
            </div>

            <div v-if="saveError" class="form-error">
              <AlertTriangle :size="15" :stroke-width="1.85" /> {{ saveError }}
            </div>

            <div class="edit-actions">
              <button @click="isEditing = false" class="btn-secondary" :disabled="savingProfile">Отмена</button>
              <button @click="saveProfile" class="btn-primary" :disabled="savingProfile">
                <Save :size="15" :stroke-width="1.85" />
                {{ savingProfile ? 'Сохранение...' : 'Сохранить' }}
              </button>
            </div>
          </div>
        </template>
      </div>
    </div>

    <!-- Invite Modal -->
    <div v-if="showInviteModal" class="modal-overlay" @click.self="showInviteModal = false">
      <div class="modal-content glass-panel">
        <div class="modal-header">
          <h3>Пригласить в покатушку</h3>
          <button class="close-btn" @click="showInviteModal = false" aria-label="Закрыть">
            <X :size="19" :stroke-width="1.85" />
          </button>
        </div>
        <div class="modal-body">
          <div v-if="myRidesLoading" class="empty-state modal-state">
            <span class="small-spinner"></span> Загрузка ваших покатушек...
          </div>
          <div v-else-if="myRidesError" class="empty-state modal-state error-text">
            {{ myRidesError }}
          </div>
          <div v-else-if="myRides.length === 0" class="empty-state modal-state">
            У вас нет активных покатушек, куда можно пригласить.
          </div>
          <div v-else class="rides-list">
            <div v-for="ride in myRides" :key="ride.id" class="ride-select-item">
              <span class="ride-title-small">{{ ride.title }}</span>
              <button
                @click="sendInvite(ride.id)"
                class="btn-sm btn-primary"
                :disabled="!!sendingInviteId"
              >
                {{ sendingInviteId === ride.id ? 'Отправка...' : 'Пригласить' }}
              </button>
            </div>
          </div>
        </div>
      </div>
    </div>

    <!-- Report Modal -->
    <div v-if="showReportModal" class="modal-overlay" @click.self="showReportModal = false">
      <div class="modal-content glass-panel report-modal">
        <div class="modal-header">
          <h3><Flag :size="18" :stroke-width="1.85" /> Пожаловаться на профиль</h3>
          <button class="close-btn" @click="showReportModal = false" aria-label="Закрыть">
            <X :size="19" :stroke-width="1.85" />
          </button>
        </div>
        <div class="modal-body report-form">
          <label class="field-label">Причина</label>
          <select v-model="reportReason" class="input-field">
            <option v-for="reason in reportReasons" :key="reason" :value="reason">{{ reason }}</option>
          </select>
          <label class="field-label">Подробности (необязательно)</label>
          <textarea
            v-model="reportDetails"
            maxlength="500"
            class="input-field textarea"
            placeholder="Опишите, что нарушает правила сообщества..."
          ></textarea>
          <div v-if="reportError" class="form-error">
            <AlertTriangle :size="15" :stroke-width="1.85" /> {{ reportError }}
          </div>
          <div class="edit-actions">
            <button class="btn-secondary" :disabled="reportSubmitting" @click="showReportModal = false">Отмена</button>
            <button class="btn-primary" :disabled="reportSubmitting" @click="submitReport">
              {{ reportSubmitting ? 'Отправка...' : 'Отправить жалобу' }}
            </button>
          </div>
        </div>
      </div>
    </div>

    <!-- Tab Bar -->
    <div class="tabs">
      <button class="tab" :class="{ active: activeTab === 'rides' }" @click="activeTab = 'rides'">
        <Bike :size="16" :stroke-width="1.85" /> Покатушки ({{ profile.organizedRidesCount }})
      </button>
      <button class="tab" :class="{ active: activeTab === 'garage' }" @click="activeTab = 'garage'">
        <Wrench :size="16" :stroke-width="1.85" /> Гараж ({{ profile.vehicles?.length || 0 }})
      </button>
      <button class="tab" :class="{ active: activeTab === 'friends' }" @click="activeTab = 'friends'">
        <Users :size="16" :stroke-width="1.85" /> Друзья ({{ friends.length }})
      </button>
      <button class="tab" :class="{ active: activeTab === 'achievements' }" @click="activeTab = 'achievements'">
        <Trophy :size="16" :stroke-width="1.85" /> Достижения ({{ earnedAchievementsCount }}/{{ achievements.length }})
      </button>
    </div>

    <!-- Rides Tab -->
    <div v-if="activeTab === 'rides'" class="tab-content">
      <div v-if="!profile.organizedRides || profile.organizedRides.length === 0" class="empty-state">
        <div class="empty-icon"><Flag :size="38" :stroke-width="1.6" /></div>
        <p>{{ isOwner ? 'Вы ещё не организовали покатушек. Нажмите на карту чтобы создать первую!' : 'Нет организованных покатушек.' }}</p>
        <router-link v-if="isOwner" to="/" class="btn-primary">Открыть карту</router-link>
      </div>
      <div v-else class="rides-grid">
        <div v-for="ride in profile.organizedRides" :key="ride.id" class="glass-panel ride-card">
          <div class="ride-card-header">
            <h4 class="ride-title">{{ ride.title }}</h4>
            <span class="complexity-badge" :style="{ background: complexityColor(ride.complexity) + '33', color: complexityColor(ride.complexity), borderColor: complexityColor(ride.complexity) }">
              {{ complexityLabel(ride.complexity) }}
            </span>
          </div>
          <p class="ride-description">{{ ride.description || 'Без описания' }}</p>
          <div class="ride-meta">
            <span><CalendarDays :size="14" :stroke-width="1.85" /> {{ formatDate(ride.eventDate) }}</span>
            <span><Users :size="14" :stroke-width="1.85" /> {{ ride.membersCount }}/{{ ride.maxMembers }}</span>
            <span v-if="ride.categoryName"><Tag :size="14" :stroke-width="1.85" /> {{ ride.categoryName }}</span>
          </div>
        </div>
      </div>
    </div>

    <!-- Garage Tab -->
    <div v-if="activeTab === 'garage'" class="tab-content">
      <div v-if="!profile.vehicles || profile.vehicles.length === 0" class="empty-state">
        <div class="empty-icon"><Bike :size="38" :stroke-width="1.6" /></div>
        <p>{{ isOwner ? 'В гараже пусто. Добавьте свой первый мотоцикл!' : 'Гараж пуст.' }}</p>
        <router-link v-if="isOwner" to="/garage/new" class="btn-primary">Добавить технику</router-link>
      </div>
      <div v-else class="garage-grid">
        <router-link :to="`/garage/${v.id}`" v-for="v in profile.vehicles" :key="v.id" class="glass-panel vehicle-card">
          <div class="vehicle-icon"><Bike :size="32" :stroke-width="1.6" /></div>
          <h4 class="vehicle-name">{{ v.brand }} {{ v.model }}</h4>
          <p class="vehicle-year">{{ v.year }}</p>
          <span class="vehicle-category">{{ v.categoryName }}</span>
        </router-link>
      </div>
    </div>

    <!-- Friends Tab -->
    <div v-if="activeTab === 'friends'" class="tab-content">
      <div v-if="friends.length === 0" class="empty-state">
        <div class="empty-icon"><Users :size="38" :stroke-width="1.6" /></div>
        <p>{{ isOwner ? 'Список друзей пока пуст. Найдите райдеров рядом и добавьте их в друзья.' : 'Список друзей пока пуст.' }}</p>
        <router-link v-if="isOwner" to="/friends" class="btn-primary">Найти друзей</router-link>
      </div>
      <div v-else class="friends-list">
        <div v-for="f in friends" :key="f.id" class="friend-item glass-panel">
          <div class="friend-info">
            <span class="avatar-mini">{{ f.username.charAt(0).toUpperCase() }}</span>
            <router-link :to="`/profile/${f.username}`" class="friend-name">@{{ f.username }}</router-link>
          </div>
          <div class="friend-status">
            <span v-if="f.status === 0" class="status-pending">Ожидает подтверждения</span>
            <span v-else-if="f.status === 1" class="status-accepted">
              <Check :size="14" :stroke-width="1.85" /> Друзья
            </span>
          </div>
        </div>
      </div>
    </div>

    <!-- Achievements Tab -->
    <div v-if="activeTab === 'achievements'" class="tab-content">
      <div class="achievements-summary glass-panel">
        <div class="ach-summary-text">
          <h3><Medal :size="19" :stroke-width="1.85" /> Достижения и боевые награды</h3>
          <p class="ach-subtitle">Разблокировано {{ earnedAchievementsCount }} из {{ achievements.length }} наград ({{ totalPoints }} XP)</p>
        </div>
        <div class="ach-progress-bar-wrap">
          <div
            class="ach-progress-fill"
            :style="{ width: `${achievements.length > 0 ? (earnedAchievementsCount / achievements.length) * 100 : 0}%` }"
          ></div>
        </div>
      </div>

      <div v-if="achievements.length === 0" class="empty-state">
        <div class="empty-icon"><Trophy :size="38" :stroke-width="1.6" /></div>
        <p>Награды еще загружаются...</p>
      </div>

      <div v-else class="achievements-grid">
        <div
          v-for="ach in achievements"
          :key="ach.id"
          class="glass-panel achievement-card"
          :class="{ 'earned': ach.isEarned, 'locked': !ach.isEarned }"
        >
          <div class="ach-badge-icon">
            <span class="icon-symbol"><Trophy :size="28" :stroke-width="1.85" /></span>
            <span v-if="ach.isEarned" class="ach-check"><Check :size="12" :stroke-width="2.2" /></span>
            <span v-else class="ach-lock"><Lock :size="11" :stroke-width="2" /></span>
          </div>

          <div class="ach-card-info">
            <div class="ach-title-row">
              <h4 class="ach-title">{{ ach.title }}</h4>
              <span class="ach-points">+{{ ach.points }} XP</span>
            </div>
            <p class="ach-desc">{{ ach.description }}</p>
            <div class="ach-footer">
              <span v-if="ach.isEarned" class="ach-status-earned">
                <Medal :size="14" :stroke-width="1.85" /> Разблокировано {{ ach.earnedAt ? formatDate(ach.earnedAt) : '' }}
              </span>
              <span v-else class="ach-status-locked">
                <Lock :size="14" :stroke-width="1.85" /> Заблокировано
              </span>
            </div>
          </div>
        </div>
      </div>
    </div>
  </div>
  <div v-else class="profile-container not-found">
    <div class="glass-panel" style="padding: 60px; text-align: center;">
      <div class="not-found-icon"><Search :size="56" :stroke-width="1.6" /></div>
      <h2>Профиль не найден</h2>
      <p style="color: rgba(255,255,255,0.6);">Пользователя @{{ usernameParam }} не существует</p>
    </div>
  </div>
</template>

<style scoped>
.loading-screen {
  display: flex; align-items: center; justify-content: center;
  min-height: 50vh;
  padding: 24px 0;
}
.spinner {
  width: 48px; height: 48px; border-radius: 50%;
  border: 4px solid rgba(255,255,255,0.1);
  border-top-color: var(--accent-primary);
  animation: spin 0.8s linear infinite;
}
@keyframes spin { to { transform: rotate(360deg); } }

.profile-container {
  padding: 16px 32px 32px;
  max-width: 900px;
  margin: 0 auto;
  color: white;
  position: relative;
}

.toast-success {
  position: fixed; top: 80px; left: 50%; transform: translateX(-50%);
  background: #4caf50; color: white; padding: 12px 24px; border-radius: 100px;
  font-weight: 600; z-index: 9999; box-shadow: 0 4px 20px rgba(76,175,80,0.4);
  animation: slideDown 0.3s ease;
}
@keyframes slideDown { from { opacity: 0; transform: translateX(-50%) translateY(-10px); } }

.profile-header {
  display: flex;
  gap: 32px;
  padding: 36px;
  align-items: flex-start;
  margin-bottom: 24px;
}

.avatar-section { flex-shrink: 0; }

.avatar-wrapper {
  position: relative;
  width: 120px; height: 120px;
}
.avatar, .avatar-placeholder {
  width: 120px; height: 120px; border-radius: 50%;
  object-fit: cover;
  border: 3px solid rgba(255,255,255,0.15);
  box-shadow: 0 0 30px rgba(255,77,0,0.3);
}
.avatar-placeholder {
  display: flex; align-items: center; justify-content: center;
  font-size: 3rem; font-weight: 700;
  background: linear-gradient(135deg, var(--accent-primary), var(--accent-secondary));
}
.avatar-edit-btn {
  position: absolute; bottom: 0; right: 0;
  background: rgba(0,0,0,0.7); border-radius: 50%;
  width: 40px; height: 40px; display: flex; align-items: center; justify-content: center;
  cursor: pointer; font-size: 1rem; transition: background 0.2s;
  border: 2px solid rgba(255,255,255,0.2);
}
.avatar-edit-btn:hover { background: rgba(255,77,0,0.5); }
.hidden-file-input { display: none; }

.info-section { flex: 1; min-width: 0; }

.name-row { display: flex; align-items: center; gap: 12px; flex-wrap: wrap; margin-bottom: 8px; }
.display-name { font-size: 1.8rem; font-weight: 800; margin: 0; }
.username-badge {
  background: rgba(255,77,0,0.15); color: var(--accent-primary);
  border: 1px solid rgba(255,77,0,0.3); padding: 3px 12px; border-radius: 20px;
  font-size: 0.85rem; font-weight: 600;
}

.city-tag { color: rgba(255,255,255,0.7); font-size: 0.9rem; margin: 4px 0 12px; }
.city-pin { margin-right: 4px; }

.bio-text { color: rgba(255,255,255,0.75); line-height: 1.6; margin: 0 0 20px; }

.stats-row { display: flex; gap: 16px; margin-bottom: 20px; }
.stat-pill {
  display: flex; flex-direction: column; align-items: center;
  background: rgba(255,255,255,0.05); border: 1px solid rgba(255,255,255,0.1);
  border-radius: 12px; padding: 10px 20px;
}
.stat-num { font-size: 1.5rem; font-weight: 800; color: var(--accent-primary); }
.stat-lbl { font-size: 0.75rem; color: rgba(255,255,255,0.5); }

.btn-edit {
  width: 100%;
  padding: 12px;
  background: rgba(255, 255, 255, 0.05);
  border: 1px solid var(--border-strong, rgba(255, 255, 255, 0.2));
  color: var(--text-primary, #fff);
  border-radius: 8px;
  cursor: pointer;
  font-weight: 600;
  transition: all 0.2s;
  margin-top: 15px;
}

.btn-edit:hover {
  background: rgba(255, 255, 255, 0.1);
  border-color: rgba(255, 255, 255, 0.2);
}

.profile-actions {
  display: flex;
  flex-direction: column;
  gap: 10px;
  margin-top: 20px;
}

.profile-actions .btn-primary,
.profile-actions .btn-secondary,
.profile-actions .btn-danger,
.profile-actions .btn-edit,
.profile-actions .guest-login-btn {
  width: 100%;
  text-align: center;
}

.profile-actions button {
  min-height: 44px;
}

.profile-actions button:disabled {
  opacity: 0.55;
  cursor: not-allowed;
}

.guest-login-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  text-decoration: none;
  box-sizing: border-box;
}

.btn-danger {
  padding: 12px 24px;
  min-height: 44px;
  background: rgba(244, 67, 54, 0.1);
  color: #f44336;
  border: 1px solid rgba(244, 67, 54, 0.3);
  border-radius: 8px;
  cursor: pointer;
  font-weight: 600;
  transition: all 0.2s;
}

.btn-danger:hover {
  background: rgba(244, 67, 54, 0.2);
}

/* Edit form styles */
.edit-form { display: flex; flex-direction: column; gap: 16px; }
.form-group { display: flex; flex-direction: column; gap: 6px; }
.field-label { font-size: 0.8rem; color: rgba(255,255,255,0.6); font-weight: 600; }
.input-field {
  padding: 10px 14px; border-radius: 8px; border: 1px solid rgba(255,255,255,0.15);
  background: rgba(0,0,0,0.3); color: white; font-size: 0.9rem;
  transition: border-color 0.2s; outline: none; width: 100%; box-sizing: border-box;
}
.input-field:focus { border-color: var(--accent-primary); }
.textarea { min-height: 80px; resize: vertical; }

.username-input-wrapper { display: flex; align-items: center; gap: 0; }
.username-prefix {
  background: rgba(0,0,0,0.3); border: 1px solid rgba(255,255,255,0.15);
  border-right: none; padding: 10px 10px; border-radius: 8px 0 0 8px;
  color: var(--accent-primary); font-weight: 700;
}
.username-input-wrapper .input-field { border-radius: 0 8px 8px 0; }

.city-selector { position: relative; }
.city-input-row { display: flex; gap: 8px; }
.city-input { flex: 1; }
.clear-city-btn {
  background: rgba(255,0,0,0.1); border: 1px solid rgba(255,0,0,0.2);
  color: rgba(255,255,255,0.6); border-radius: 8px; padding: 0 14px;
  cursor: pointer; transition: all 0.2s;
}
.clear-city-btn:hover { background: rgba(255,0,0,0.2); color: white; }
.city-selected-hint { font-size: 0.8rem; color: #4caf50; margin: 4px 0 0; }

.city-dropdown {
  position: absolute; top: calc(100% + 4px); left: 0; right: 0;
  background: #1a1a1a; border: 1px solid rgba(255,255,255,0.15);
  border-radius: 10px; max-height: 220px; overflow-y: auto; z-index: 100;
  box-shadow: 0 8px 30px rgba(0,0,0,0.5);
}
.city-option {
  padding: 10px 14px; cursor: pointer;
  display: flex; justify-content: space-between; align-items: center;
  transition: background 0.15s;
}
.city-option:hover { background: rgba(255,255,255,0.08); }
.city-name-opt { font-weight: 600; }
.city-region-opt { font-size: 0.8rem; color: rgba(255,255,255,0.4); }

.edit-actions { display: flex; gap: 10px; justify-content: flex-end; }

.form-error {
  color: #ff6b6b; font-size: 0.85rem; padding: 8px 12px;
  background: rgba(255,0,0,0.1); border-radius: 8px;
}

/* Tabs */
.tabs {
  display: flex; gap: 4px; margin-bottom: 20px;
  background: rgba(0,0,0,0.2); padding: 4px; border-radius: 12px;
}
.tab {
  flex: 1; padding: 10px 16px; border: none; background: transparent;
  color: rgba(255,255,255,0.5); cursor: pointer; border-radius: 8px;
  font-weight: 600; font-size: 0.9rem; transition: all 0.2s;
}
.tab.active { background: rgba(255,255,255,0.1); color: white; }
.tab:hover:not(.active) { color: rgba(255,255,255,0.8); }

.tab-content { min-height: 200px; }

/* Empty state */
.empty-state {
  text-align: center; padding: 60px 20px;
  color: rgba(255,255,255,0.5);
}
.empty-icon { font-size: 3rem; margin-bottom: 16px; }
.empty-state p { margin: 0 0 20px; }

/* Rides grid */
.rides-grid {
  display: flex; flex-direction: column; gap: 14px;
}
.ride-card {
  padding: 20px; transition: transform 0.2s, box-shadow 0.2s;
}
.ride-card:hover { transform: translateY(-2px); box-shadow: 0 8px 30px rgba(0,0,0,0.3); }
.ride-card-header {
  display: flex; justify-content: space-between; align-items: flex-start; margin-bottom: 8px;
}
.ride-title { margin: 0; font-size: 1.1rem; font-weight: 700; }
.complexity-badge {
  padding: 3px 10px; border-radius: 20px; font-size: 0.75rem;
  font-weight: 700; border: 1px solid; flex-shrink: 0; margin-left: 10px;
}
.ride-description { color: rgba(255,255,255,0.6); font-size: 0.9rem; margin: 0 0 12px; }
.ride-meta { display: flex; gap: 16px; flex-wrap: wrap; font-size: 0.8rem; color: rgba(255,255,255,0.5); }

/* Garage grid */
.garage-grid {
  display: grid; grid-template-columns: repeat(auto-fill, minmax(200px, 1fr)); gap: 16px;
}
.vehicle-card {
  padding: 24px; text-align: center; cursor: pointer;
  text-decoration: none; color: white;
  transition: transform 0.2s, box-shadow 0.2s;
}
.vehicle-card:hover { transform: translateY(-3px); box-shadow: 0 8px 30px rgba(255,77,0,0.2); }
.vehicle-icon { font-size: 2.5rem; margin-bottom: 10px; }
.vehicle-name { margin: 0 0 4px; font-size: 1rem; font-weight: 700; }
.vehicle-year { margin: 0 0 8px; color: rgba(255,255,255,0.5); font-size: 0.85rem; }
.vehicle-category {
  background: rgba(255,77,0,0.15); color: var(--accent-primary);
  border: 1px solid rgba(255,77,0,0.25); padding: 2px 10px;
  border-radius: 20px; font-size: 0.75rem; font-weight: 600;
}

.not-found { padding: 24px 0; }

.report-btn {
  border-color: rgba(247, 144, 9, 0.45);
  color: #fec84b;
}

.report-form {
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.report-modal .edit-actions {
  margin-top: 6px;
}

@media (max-width: 768px) {
  .profile-container {
    padding: 12px 12px 24px;
    overflow-x: hidden;
  }

  .profile-header {
    flex-direction: column;
    align-items: center;
    text-align: center;
    gap: 18px;
    padding: 20px 16px;
  }

  .avatar-wrapper,
  .avatar,
  .avatar-placeholder {
    width: 96px;
    height: 96px;
  }

  .name-row {
    justify-content: center;
  }

  .display-name {
    font-size: 1.4rem;
  }

  .stats-row {
    justify-content: center;
    flex-wrap: wrap;
    gap: 10px;
  }

  .stat-pill {
    padding: 8px 14px;
  }

  .profile-actions {
    width: 100%;
    margin-top: 12px;
  }

  .profile-actions > button,
  .profile-actions > .btn-primary,
  .profile-actions > .btn-secondary {
    width: 100%;
    margin-left: 0 !important;
  }

  .tabs {
    overflow-x: auto;
    -webkit-overflow-scrolling: touch;
    scrollbar-width: none;
    gap: 2px;
  }

  .tabs::-webkit-scrollbar {
    display: none;
  }

  .tab {
    flex: 0 0 auto;
    white-space: nowrap;
    min-height: 44px;
    padding: 9px 12px;
    font-size: 0.8rem;
  }

  .empty-state {
    padding: 36px 12px;
  }

  .garage-grid {
    grid-template-columns: 1fr;
    gap: 12px;
  }

  .ride-card,
  .vehicle-card {
    padding: 16px;
  }

  .ride-meta {
    gap: 10px;
  }

  .achievements-grid {
    grid-template-columns: 1fr !important;
  }

  .form-actions,
  .edit-actions {
    flex-wrap: wrap;
  }

  .edit-actions > button,
  .form-actions > button {
    flex: 1;
  }
}

/* Primary/Secondary buttons (same as global) */
.btn-primary {
  background: var(--accent-primary); color: white; border: none;
  padding: 10px 20px; border-radius: 8px; cursor: pointer; font-weight: 600;
  transition: all 0.2s; text-decoration: none; display: inline-block;
}
.btn-primary:hover { opacity: 0.85; }
.btn-secondary {
  background: transparent; border: 1px solid rgba(255,255,255,0.2);
  color: rgba(255,255,255,0.8); padding: 10px 20px; border-radius: 8px;
  cursor: pointer; font-weight: 600; transition: all 0.2s;
}
.btn-secondary:hover { background: rgba(255,255,255,0.08); }

/* Modal */
.modal-overlay {
  position: fixed; top: 0; left: 0; width: 100%; height: 100%;
  background: rgba(0,0,0,0.72); backdrop-filter: blur(5px);
  display: flex; justify-content: center; align-items: center;
  padding: 16px;
  box-sizing: border-box;
  overflow-y: auto;
  z-index: 1700;
}
.modal-content {
  width: 100%; max-width: 440px;
  max-height: 85vh;
  overflow-y: auto;
  padding: 20px; border-radius: 16px;
  box-sizing: border-box;
}
.modal-header {
  display: flex; justify-content: space-between; align-items: center;
  margin-bottom: 20px;
  gap: 10px;
}
.close-btn {
  background: transparent; border: none; color: white;
  font-size: 1.5rem; cursor: pointer;
  min-width: 44px; min-height: 44px;
  display: inline-flex; align-items: center; justify-content: center;
  border-radius: 8px;
}
.close-btn:hover { background: rgba(255, 255, 255, 0.08); }
.modal-state { padding: 26px 8px; }
.small-spinner {
  display: inline-block;
  width: 18px; height: 18px;
  margin-right: 6px;
  vertical-align: middle;
  border: 2px solid rgba(255, 255, 255, 0.15);
  border-top-color: var(--accent-primary);
  border-radius: 50%;
  animation: spin 0.8s linear infinite;
}
.error-text { color: #fda29b !important; }
.rides-list {
  display: flex; flex-direction: column; gap: 10px;
}
.ride-select-item {
  display: flex; justify-content: space-between; align-items: center;
  padding: 10px; background: rgba(255,255,255,0.05); border-radius: 8px;
}
.ride-title-small {
  font-weight: 600;
}
.btn-sm {
  padding: 6px 12px; font-size: 0.8rem; border-radius: 6px;
  min-height: 40px;
}
.btn-sm:disabled, .btn-primary:disabled, .btn-secondary:disabled { opacity: 0.55; cursor: not-allowed; }
.ride-select-item { gap: 10px; }
.ride-title-small { min-width: 0; overflow-wrap: anywhere; }
.friends-list {
  display: flex; flex-direction: column; gap: 10px;
}
.friend-item {
  display: flex; justify-content: space-between; align-items: center;
  padding: 15px; border-radius: 12px;
}
.friend-info {
  display: flex; align-items: center; gap: 10px;
}
.avatar-mini {
  width: 32px; height: 32px; background: rgba(255,255,255,0.1);
  border-radius: 50%; display: flex; align-items: center; justify-content: center;
  font-weight: 700; color: var(--accent-primary);
}
.friend-name {
  color: white; font-weight: 600; text-decoration: none; font-size: 1.1rem;
}
.friend-name:hover {
  text-decoration: underline; color: var(--accent-primary);
}
.status-pending { color: #ff9800; font-size: 0.9rem; }
.status-accepted { color: #4caf50; font-weight: bold; }

/* Achievements styles */
.achievements-summary {
  padding: 22px 26px;
  border-radius: 16px;
  background: rgba(26, 26, 36, 0.7);
  border: 1px solid rgba(255, 255, 255, 0.08);
  margin-bottom: 22px;
}
.ach-summary-text h3 {
  margin: 0;
  font-size: 1.3rem;
  color: #fff;
}
.ach-subtitle {
  margin: 6px 0 16px;
  color: #aaa;
  font-size: 0.95rem;
}
.ach-progress-bar-wrap {
  width: 100%;
  height: 8px;
  background: rgba(255, 255, 255, 0.08);
  border-radius: 20px;
  overflow: hidden;
}
.ach-progress-fill {
  height: 100%;
  background: var(--accent-primary);
  border-radius: 20px;
  transition: width 0.4s ease;
}

.achievements-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(380px, 1fr));
  gap: 16px;
}

.achievement-card {
  display: flex;
  gap: 18px;
  padding: 20px;
  border-radius: 16px;
  background: rgba(26, 26, 36, 0.6);
  border: 1px solid rgba(255, 255, 255, 0.08);
  transition: all 0.25s ease;
}

.achievement-card.earned {
  border-color: rgba(255, 193, 7, 0.35);
  background: linear-gradient(135deg, rgba(255, 193, 7, 0.08) 0%, rgba(26, 26, 36, 0.7) 100%);
  box-shadow: 0 4px 18px rgba(0, 0, 0, 0.25);
}

.achievement-card.earned:hover {
  transform: translateY(-4px);
  border-color: rgba(255, 193, 7, 0.6);
  box-shadow: 0 8px 24px rgba(255, 193, 7, 0.15);
}

.achievement-card.locked {
  opacity: 0.55;
  filter: grayscale(0.5);
}

.achievement-card.locked:hover {
  opacity: 0.75;
}

.ach-badge-icon {
  position: relative;
  width: 64px;
  height: 64px;
  border-radius: 18px;
  background: rgba(255, 255, 255, 0.06);
  border: 1px solid rgba(255, 255, 255, 0.12);
  display: flex;
  align-items: center;
  justify-content: center;
  flex-shrink: 0;
}

.achievement-card.earned .ach-badge-icon {
  background: radial-gradient(circle, rgba(255, 193, 7, 0.25) 0%, rgba(255, 107, 0, 0.1) 100%);
  border-color: rgba(255, 193, 7, 0.5);
}

.icon-symbol {
  font-size: 2.2rem;
}

.ach-check {
  position: absolute;
  bottom: -4px;
  right: -4px;
  background: #4caf50;
  color: white;
  width: 20px;
  height: 20px;
  border-radius: 50%;
  font-size: 0.75rem;
  font-weight: bold;
  display: flex;
  align-items: center;
  justify-content: center;
  border: 2px solid #1a1a24;
}

.ach-lock {
  position: absolute;
  bottom: -4px;
  right: -4px;
  background: #555;
  color: #ccc;
  width: 20px;
  height: 20px;
  border-radius: 50%;
  font-size: 0.65rem;
  display: flex;
  align-items: center;
  justify-content: center;
  border: 2px solid #1a1a24;
}

.ach-card-info {
  display: flex;
  flex-direction: column;
  gap: 6px;
  flex: 1;
}

.ach-title-row {
  display: flex;
  justify-content: space-between;
  align-items: center;
}

.ach-title {
  margin: 0;
  font-size: 1.1rem;
  color: #fff;
  font-weight: 700;
}

.ach-points {
  font-size: 0.82rem;
  color: #ffc107;
  font-weight: 700;
  background: rgba(255, 193, 7, 0.15);
  padding: 2px 8px;
  border-radius: 12px;
  border: 1px solid rgba(255, 193, 7, 0.3);
}

.ach-desc {
  margin: 0;
  font-size: 0.88rem;
  color: #aaa;
  line-height: 1.4;
}

.ach-footer {
  margin-top: 4px;
  font-size: 0.78rem;
}

.ach-status-earned,
.ach-status-locked { display: inline-flex; align-items: center; gap: 5px; }
.ach-badge-icon .icon-symbol { display: inline-flex; align-items: center; justify-content: center; line-height: 0; }
.ach-check svg, .ach-lock svg { display: block; }
.toast-success { display: inline-flex; align-items: center; gap: 7px; }
.city-pin { display: inline-flex; align-items: center; line-height: 0; vertical-align: middle; }
.tab, .profile-actions button, .profile-actions a, .btn-edit,
.btn-primary, .btn-secondary, .btn-danger {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 7px;
}
.modal-header h3, .field-label, .city-selected-hint, .form-error {
  display: inline-flex;
  align-items: center;
  gap: 6px;
}
.form-error { display: flex; align-items: flex-start; }
.ride-meta span { display: inline-flex; align-items: center; gap: 5px; }
.empty-icon, .vehicle-icon { display: flex; align-items: center; justify-content: center; color: var(--text-muted); line-height: 0; }
.not-found-icon { display: flex; justify-content: center; color: var(--text-muted); margin-bottom: 20px; }
.close-btn { display: inline-flex; align-items: center; justify-content: center; }

.ach-status-earned {
  color: #4caf50;
  font-weight: 500;
}

.ach-status-locked {
  color: #888;
}
</style>
