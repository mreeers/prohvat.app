<script setup lang="ts">
import { ref, onMounted, onUnmounted, computed, watch } from 'vue'
import { useAuthStore } from './stores/auth'
import { useAppStore, type SosSignalItem } from './stores/app'
import { useRouter, useRoute } from 'vue-router'
import api from './services/api'
import { signalRService } from './services/signalr'
import {
  addNetworkStatusListener,
  configureNativeShell,
  isNetworkOnline,
  notifyUrgentSos
} from './services/native'
import { initTelegramMiniApp, isTelegramMiniApp, tryTelegramAutoLogin } from './services/telegram'
import { DONATE_URL } from './config/env'
import SosModal from './components/SosModal.vue'
import {
  Map as MapIcon,
  Newspaper,
  Bike,
  MessageSquare,
  Users,
  Download,
  Bell,
  Settings,
  LogOut,
  LogIn,
  ShieldAlert,
  Menu,
  User,
  UserRound,
  MapPin,
  PlusCircle,
  Heart,
  WifiOff,
  X
} from 'lucide-vue-next'

const authStore = useAuthStore()
const appStore = useAppStore()
const router = useRouter()
const route = useRoute()

const isMapRoute = computed(() => {
  return ['home', 'map-users', 'map-spots'].includes(route.name as string)
})

const seasonClass = computed(() => `season-${appStore.currentSeason}`)
const seasonBadgeLabel = computed(() => appStore.currentSeason === 'enduro' ? 'ЭНДУРО' : 'ЗИМА')

const showNotifications = ref(false)
const showMobileMenu = ref(false)
const isTgApp = ref(false)
const isOffline = ref(false)
const notifications = ref<any[]>([])
let removeNativeNetworkListener: (() => void) | null = null
const unreadCount = computed(() => notifications.value.filter(n => !n.isRead).length)

const activeMySos = computed<SosSignalItem | null>(() => {
  const uid = authStore.user?.userId
  if (!uid) return null
  return appStore.activeSosSignals.find(s => s.userId === uid && s.isActive) || null
})

watch(
  () => appStore.currentSeason,
  (season) => {
    document.documentElement.classList.remove('season-enduro', 'season-snowmobile')
    document.documentElement.classList.add(`season-${season}`)
  },
  { immediate: true }
)

const handleLogout = () => {
  authStore.logout()
  showMobileMenu.value = false
  router.push('/auth/login')
}

const handleGlobalKeydown = (event: KeyboardEvent) => {
  if (event.key === 'Escape') {
    showMobileMenu.value = false
    showNotifications.value = false
  }
}

const handleDonateClick = () => {
  showMobileMenu.value = false
  if (DONATE_URL) {
    window.open(DONATE_URL, '_blank', 'noopener,noreferrer')
  } else {
    router.push({ path: '/settings', query: { donate: '1' } })
  }
}

const fetchNotifications = async () => {
  if (!authStore.isAuthenticated()) return
  try {
    const res = await api.get('/social/notifications')
    notifications.value = res.data
  } catch {
    console.error('Failed to load notifications')
  }
}

const fetchActiveSos = async () => {
  try {
    const res = await api.get('/sos/active')
    appStore.activeSosSignals = res.data || []
  } catch {
    // ignore offline error
  }
}

const handleReceiveNotification = (notification: any) => {
  notifications.value.unshift(notification)
}

const handleReceiveSosAlert = (signal: SosSignalItem) => {
  appStore.upsertSosSignal(signal)
}

const handleReceiveUrgentSos = (signal: SosSignalItem) => {
  appStore.upsertSosSignal(signal)
  if (signal.userId !== authStore.user?.userId) {
    appStore.urgentSosBanner = signal
    notifyUrgentSos(
      `SOS от @${signal.username}`,
      `${signal.problemLabel}: ${signal.message}`
    )
  }
}

const handleSosResolved = (payload: { sosId: string }) => {
  if (payload?.sosId) {
    appStore.removeSosSignal(payload.sosId)
  }
}

const openSosOnMap = (signal: SosSignalItem) => {
  appStore.urgentSosBanner = null
  router.push({
    path: '/',
    query: {
      sosId: signal.id,
      lat: String(signal.latitude),
      lng: String(signal.longitude),
      zoom: '15'
    }
  })
}

const readNotification = async (notif: any) => {
  try {
    if (!notif.isRead && notif.id) {
      await api.put(`/social/notifications/${notif.id}/read`, {})
      notif.isRead = true
    }
    showNotifications.value = false
    if (notif.link || notif.url) {
      router.push(notif.link || notif.url)
    }
  } catch (err) {
    console.error(err)
  }
}

const openSosModal = () => {
  showMobileMenu.value = false
  appStore.showSosModal = true
}

const syncOnlineState = () => {
  isOffline.value = typeof navigator !== 'undefined' ? !navigator.onLine : false
}

const handleWindowOnline = () => {
  isOffline.value = false
}

const handleWindowOffline = () => {
  isOffline.value = true
}

const onSosCreated = (signal: SosSignalItem) => {
  appStore.upsertSosSignal(signal)
}

const onSosResolved = (id: string) => {
  appStore.removeSosSignal(id)
}

onMounted(async () => {
  configureNativeShell()
  initTelegramMiniApp(router)
  isTgApp.value = isTelegramMiniApp()

  syncOnlineState()
  window.addEventListener('online', handleWindowOnline)
  window.addEventListener('offline', handleWindowOffline)
  window.addEventListener('keydown', handleGlobalKeydown)
  isNetworkOnline().then((online) => { isOffline.value = !online }).catch(() => {})
  removeNativeNetworkListener = await addNetworkStatusListener((connected) => {
    isOffline.value = !connected
  })

  fetchActiveSos()

  if (!authStore.isAuthenticated() && isTgApp.value) {
    const loggedIn = await tryTelegramAutoLogin()
    if (loggedIn) {
      fetchNotifications()
      signalRService.startConnection()
    }
  } else if (authStore.isAuthenticated()) {
    fetchNotifications()
    signalRService.startConnection()
  }

  signalRService.on('ReceiveNotification', handleReceiveNotification)
  signalRService.on('ReceiveSosAlert', handleReceiveSosAlert)
  signalRService.on('ReceiveUrgentSos', handleReceiveUrgentSos)
  signalRService.on('SosResolved', handleSosResolved)
})

onUnmounted(() => {
  window.removeEventListener('online', handleWindowOnline)
  window.removeEventListener('offline', handleWindowOffline)
  window.removeEventListener('keydown', handleGlobalKeydown)
  removeNativeNetworkListener?.()
  removeNativeNetworkListener = null
  signalRService.off('ReceiveNotification', handleReceiveNotification)
  signalRService.off('ReceiveSosAlert', handleReceiveSosAlert)
  signalRService.off('ReceiveUrgentSos', handleReceiveUrgentSos)
  signalRService.off('SosResolved', handleSosResolved)
})

watch(() => authStore.token, (newToken) => {
  if (newToken) {
    fetchNotifications()
    fetchActiveSos()
    signalRService.startConnection()
  } else {
    signalRService.stopConnection()
  }
})
</script>

<template>
  <div :class="['app-container', seasonClass, { 'is-offline': isOffline }]">
    <!-- Top Fixed Header (Matte Dark Carbon) -->
    <header class="top-header">
      <div class="header-content">
        <div class="brand-group" @click="router.push('/')">
          <div class="logo">
            <img src="/favicon.svg" alt="" class="logo-mark" aria-hidden="true" />
            <span><span class="prohvat">PROHVAT</span><span class="dot">.</span>APP</span>
          </div>
          <span class="season-pill">{{ seasonBadgeLabel }}</span>
          <span v-if="isTgApp" class="tg-pill">TG</span>
        </div>

        <nav class="desktop-nav" aria-label="Основная навигация">
          <router-link to="/" class="desktop-nav-link" :class="{ active: isMapRoute }">
            <MapIcon :size="18" :stroke-width="1.85" />
            <span>Карта</span>
          </router-link>
          <router-link to="/feed" class="desktop-nav-link" :class="{ active: route.path.startsWith('/feed') }">
            <Newspaper :size="18" :stroke-width="1.85" />
            <span>Лента</span>
          </router-link>
          <template v-if="authStore.isAuthenticated()">
            <router-link to="/garage" class="desktop-nav-link" :class="{ active: route.path.startsWith('/garage') }">
              <Bike :size="18" :stroke-width="1.85" />
              <span>Гараж</span>
            </router-link>
            <router-link to="/messages" class="desktop-nav-link" :class="{ active: route.path.startsWith('/messages') }">
              <MessageSquare :size="18" :stroke-width="1.85" />
              <span>Сообщения</span>
            </router-link>
            <router-link to="/friends" class="desktop-nav-link" :class="{ active: route.path.startsWith('/friends') }">
              <Users :size="18" :stroke-width="1.85" />
              <span>Друзья</span>
            </router-link>
          </template>
          <router-link to="/download" class="desktop-nav-link" :class="{ active: route.path.startsWith('/download') }">
            <Download :size="18" :stroke-width="1.85" />
            <span>Скачать</span>
          </router-link>
        </nav>

        <div class="header-right">
          <button
            @click="openSosModal"
            class="header-sos-btn"
            :class="{ active: !!activeMySos }"
            title="Экстренный вызов SOS"
          >
            <ShieldAlert :size="17" :stroke-width="1.85" />
            <span>SOS</span>
          </button>

          <template v-if="authStore.isAuthenticated()">
            <div class="notif-wrapper">
              <button class="icon-btn" aria-label="Уведомления" @click="showNotifications = !showNotifications">
                <Bell :size="18" :stroke-width="1.85" />
                <span v-if="unreadCount > 0" class="badge">{{ unreadCount }}</span>
              </button>
              <div v-if="showNotifications" class="notifications-dropdown glass-panel">
                <h4 class="notif-title">Уведомления</h4>
                <div v-if="notifications.length === 0" class="notif-empty">Нет новых уведомлений</div>
                <div v-for="n in notifications" :key="n.id" class="notif-item" :class="{ unread: !n.isRead }" @click="readNotification(n)">
                  {{ n.message }}
                </div>
              </div>
            </div>

            <router-link to="/settings" class="icon-btn header-settings-btn" title="Настройки" aria-label="Настройки">
              <Settings :size="18" :stroke-width="1.85" />
            </router-link>

            <router-link
              v-if="authStore.user?.username"
              :to="`/profile/${authStore.user.username}`"
              class="profile-nav-link"
              title="Мой профиль"
            >
              <div class="avatar-mini">{{ authStore.user.username.charAt(0).toUpperCase() }}</div>
              <span class="profile-username">{{ authStore.user.username }}</span>
            </router-link>

            <button @click="handleLogout" class="icon-btn logout-btn" title="Выйти" aria-label="Выйти">
              <LogOut :size="18" :stroke-width="1.85" />
            </button>
          </template>
          <router-link
            v-else-if="route.path !== '/auth/login'"
            to="/auth/login"
            class="btn-primary login-header-btn"
          >
            <LogIn :size="16" :stroke-width="1.85" />
            <span>Войти</span>
          </router-link>
        </div>
      </div>
    </header>

    <!-- Offline Banner -->
    <div
      v-if="isOffline"
      class="offline-banner"
      role="status"
      aria-live="polite"
      data-testid="offline-banner"
    >
      <span class="offline-banner-text"><WifiOff :size="16" :stroke-width="1.85" class="inline-icon" /> Нет сети — доступен офлайн-SMS SOS</span>
      <button type="button" class="offline-sos-btn" @click="openSosModal">SOS</button>
    </div>

    <!-- Urgent SOS Banner -->
    <div v-if="appStore.urgentSosBanner" class="urgent-sos-banner">
      <div class="urgent-sos-content">
        <span class="urgent-sos-text">
          <ShieldAlert :size="17" :stroke-width="1.85" class="inline-icon" /> <strong>SOS от @{{ appStore.urgentSosBanner.username }}</strong>
          ({{ appStore.urgentSosBanner.problemLabel }}): {{ appStore.urgentSosBanner.message }}
        </span>
        <div class="urgent-sos-actions">
          <button class="urgent-map-btn" @click="openSosOnMap(appStore.urgentSosBanner)">На карту →</button>
          <button class="urgent-dismiss-btn" aria-label="Скрыть" @click="appStore.urgentSosBanner = null"><X :size="16" :stroke-width="1.85" /></button>
        </div>
      </div>
    </div>

    <!-- Main Page Layout -->
    <div :class="['page-layout', { 'full-width': isMapRoute }]">
      <main class="content">
        <router-view />
      </main>
    </div>

    <!-- Mobile Bottom Navigation Bar (always visible on <=768px, including guests) -->
    <nav class="mobile-bottom-nav">
      <router-link to="/" class="mobile-nav-item" :class="{ active: isMapRoute }">
        <MapIcon :size="21" :stroke-width="1.85" class="m-icon" />
        <span>Карта</span>
      </router-link>
      <router-link to="/feed" class="mobile-nav-item" :class="{ active: route.path === '/feed' }">
        <Newspaper :size="21" :stroke-width="1.85" class="m-icon" />
        <span>Лента</span>
      </router-link>
      <button class="mobile-sos-fab" :class="{ active: !!activeMySos }" @click="openSosModal" aria-label="Экстренный SOS">
        <ShieldAlert :size="19" :stroke-width="1.85" />
        <span>SOS</span>
      </button>
      <router-link to="/garage" class="mobile-nav-item" :class="{ active: route.path.startsWith('/garage') }">
        <Bike :size="21" :stroke-width="1.85" class="m-icon" />
        <span>Гараж</span>
      </router-link>
      <button
        v-if="authStore.isAuthenticated()"
        class="mobile-nav-item"
        :class="{ active: showMobileMenu }"
        @click="showMobileMenu = !showMobileMenu"
      >
        <Menu :size="21" :stroke-width="1.85" class="m-icon" />
        <span>Меню</span>
      </button>
      <router-link
        v-else
        to="/auth/login"
        class="mobile-nav-item"
        :class="{ active: route.path.startsWith('/auth') }"
      >
        <UserRound :size="21" :stroke-width="1.85" class="m-icon" />
        <span>Войти</span>
      </router-link>
    </nav>

    <!-- Mobile Drawer Menu -->
    <div v-if="showMobileMenu && authStore.isAuthenticated()" class="mobile-menu-overlay" @click.self="showMobileMenu = false">
      <div class="mobile-menu-sheet glass-panel">
        <div class="sheet-handle-row">
          <span class="sheet-handle"></span>
        </div>
        <div class="mobile-menu-grid">
          <router-link v-if="authStore.user?.username" :to="`/profile/${authStore.user.username}`" class="sheet-link" @click="showMobileMenu = false">
            <User :size="18" :stroke-width="1.85" /><span>Моя страница</span>
          </router-link>
          <router-link to="/friends" class="sheet-link" @click="showMobileMenu = false">
            <Users :size="18" :stroke-width="1.85" /><span>Друзья</span>
          </router-link>
          <router-link to="/map/spots" class="sheet-link" @click="showMobileMenu = false">
            <MapPin :size="18" :stroke-width="1.85" /><span>Споты</span>
          </router-link>
          <router-link to="/messages" class="sheet-link" @click="showMobileMenu = false">
            <MessageSquare :size="18" :stroke-width="1.85" /><span>Сообщения</span>
          </router-link>
          <router-link to="/rides/new" class="sheet-link" @click="showMobileMenu = false">
            <PlusCircle :size="18" :stroke-width="1.85" /><span>Создать рейд</span>
          </router-link>
          <router-link to="/settings" class="sheet-link" @click="showMobileMenu = false">
            <Settings :size="18" :stroke-width="1.85" /><span>Настройки</span>
          </router-link>
          <router-link to="/download" class="sheet-link" @click="showMobileMenu = false">
            <Download :size="18" :stroke-width="1.85" /><span>Скачать приложение</span>
          </router-link>
          <button type="button" class="sheet-link donate-sheet" @click="handleDonateClick">
            <Heart :size="18" :stroke-width="1.85" /><span>Поддержать проект</span>
          </button>
          <button class="sheet-link logout-sheet" @click="handleLogout">
            <LogOut :size="18" :stroke-width="1.85" /><span>Выйти</span>
          </button>
        </div>
      </div>
    </div>

    <!-- Global Emergency SOS Modal -->
    <SosModal
      v-model="appStore.showSosModal"
      :active-my-sos="activeMySos"
      @sos-created="onSosCreated"
      @sos-resolved="onSosResolved"
    />
  </div>
</template>

<style scoped>
.app-container {
  display: flex;
  flex-direction: column;
  min-height: 100vh;
  background: var(--bg-dark);
}

/* Header */
.top-header {
  position: fixed;
  top: 0;
  left: 0;
  right: 0;
  height: calc(56px + env(safe-area-inset-top));
  padding-top: env(safe-area-inset-top);
  z-index: 1000;
  background: rgba(9, 12, 17, 0.97);
  border-bottom: var(--border-glass);
}

.header-content {
  max-width: 1320px;
  margin: 0 auto;
  height: 56px;
  display: grid;
  grid-template-columns: auto 1fr auto;
  gap: 16px;
  align-items: center;
  padding: 0 20px;
}

.brand-group {
  display: flex;
  align-items: center;
  gap: 10px;
  cursor: pointer;
  white-space: nowrap;
}

.logo {
  display: flex;
  align-items: center;
  gap: 8px;
  font-family: var(--font-heading);
  font-weight: 700;
  font-size: 1.35rem;
  letter-spacing: -0.03em;
  white-space: nowrap;
}

.logo-mark {
  width: 28px;
  height: 28px;
  display: block;
  flex-shrink: 0;
}

.prohvat { color: var(--text-primary); }
.dot { color: var(--accent-primary); }

.season-pill {
  font-size: 0.62rem;
  font-weight: 600;
  letter-spacing: 0.09em;
  padding: 3px 8px;
  border-radius: 999px;
  background: var(--bg-surface-elevated);
  border: 1px solid rgba(255, 255, 255, 0.12);
  color: var(--text-secondary);
}

.tg-pill {
  font-size: 0.62rem;
  font-weight: 600;
  padding: 3px 6px;
  border-radius: 6px;
  background: rgba(36, 161, 222, 0.2);
  border: 1px solid #24a1de;
  color: #7dd3fc;
}

.desktop-nav {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 4px;
  min-width: 0;
}

.desktop-nav-link {
  display: inline-flex;
  align-items: center;
  gap: 7px;
  padding: 8px 12px;
  border-radius: 9px;
  color: var(--text-muted);
  font-size: 0.86rem;
  font-weight: 600;
  text-decoration: none;
  white-space: nowrap;
  transition: color 0.15s ease, background 0.15s ease;
}

.desktop-nav-link svg { flex-shrink: 0; }

.desktop-nav-link:hover {
  color: var(--text-primary);
  background: rgba(255, 255, 255, 0.05);
}

.desktop-nav-link.active {
  color: var(--text-primary);
  background: var(--bg-surface-elevated);
}

.header-right {
  display: flex;
  gap: 8px;
  align-items: center;
  justify-content: flex-end;
}

.login-header-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  padding: 8px 14px;
  min-height: 36px;
  font-size: 0.85rem;
  font-weight: 600;
  text-decoration: none;
  border-radius: 9px;
  box-shadow: none;
  white-space: nowrap;
}

.login-header-btn:hover {
  transform: none;
  box-shadow: 0 0 0 1px var(--accent-primary);
  filter: brightness(1.06);
}

.header-sos-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  background: rgba(239, 68, 68, 0.12);
  color: #fca5a5;
  border: 1px solid rgba(239, 68, 68, 0.4);
  border-radius: 9px;
  padding: 7px 11px;
  min-height: 36px;
  font-size: 0.78rem;
  font-weight: 600;
  cursor: pointer;
  letter-spacing: 0.03em;
  transition: background 0.15s ease, border-color 0.15s ease;
}
.header-sos-btn:hover {
  background: rgba(239, 68, 68, 0.2);
  border-color: rgba(239, 68, 68, 0.6);
}
.header-sos-btn.active {
  animation: pulseSos 1.2s infinite;
}

/* Offline Banner */
.offline-banner {
  position: fixed;
  top: calc(56px + env(safe-area-inset-top));
  left: 0;
  right: 0;
  z-index: 1450;
  box-sizing: border-box;
  width: 100%;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  padding: 6px 14px;
  background: var(--accent-primary);
  color: #fff;
  border-bottom: 1px solid rgba(0, 0, 0, 0.25);
  box-shadow: 0 4px 16px rgba(0, 0, 0, 0.35);
}

.offline-banner-text {
  flex: 1;
  min-width: 0;
  display: inline-flex;
  align-items: center;
  gap: 6px;
  font-size: 0.82rem;
  font-weight: 600;
  line-height: 1.2;
}

.inline-icon {
  vertical-align: -3px;
  flex-shrink: 0;
}

.offline-sos-btn {
  flex-shrink: 0;
  background: #0b0e13;
  color: #fff;
  border: 1px solid #0b0e13;
  border-radius: 7px;
  padding: 5px 12px;
  font-size: 0.78rem;
  font-weight: 900;
  letter-spacing: 0.04em;
  cursor: pointer;
}

.app-container.is-offline .page-layout {
  margin-top: calc(106px + env(safe-area-inset-top));
}

.app-container.is-offline .page-layout.full-width {
  margin-top: calc(92px + env(safe-area-inset-top));
}

/* Urgent SOS Banner */
.urgent-sos-banner {
  position: fixed;
  top: calc(56px + env(safe-area-inset-top));
  left: 0;
  right: 0;
  z-index: 1500;
  background: linear-gradient(90deg, #b42318, #d92d20);
  color: #fff;
  border-bottom: 1px solid rgba(255, 255, 255, 0.25);
  box-shadow: 0 6px 24px rgba(217, 45, 32, 0.45);
}

.urgent-sos-content {
  max-width: 1200px;
  margin: 0 auto;
  padding: 10px 16px;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
}

.urgent-sos-text {
  font-size: 0.9rem;
}

.urgent-sos-actions {
  display: flex;
  align-items: center;
  gap: 8px;
}

.urgent-map-btn {
  background: #fff;
  color: #b42318;
  border: none;
  border-radius: 8px;
  padding: 6px 12px;
  font-weight: 800;
  font-size: 0.82rem;
  cursor: pointer;
}

.urgent-dismiss-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  background: rgba(255, 255, 255, 0.2);
  color: #fff;
  border: none;
  border-radius: 8px;
  width: 34px;
  height: 34px;
  cursor: pointer;
}

/* Page Layout */
.page-layout {
  display: flex;
  max-width: 1240px;
  margin: calc(72px + env(safe-area-inset-top)) auto 0 auto;
  padding: 0 20px;
  width: 100%;
  gap: 0;
}

.page-layout.full-width {
  max-width: 100%;
  margin-top: calc(56px + env(safe-area-inset-top));
  padding: 0;
  gap: 0;
}

.page-layout.full-width .content {
  padding-bottom: 0;
}

/* Content Area */
.content {
  flex: 1;
  min-width: 0;
  padding-bottom: 40px;
}

/* Shared Header UI Elements */
.icon-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: 38px;
  height: 38px;
  padding: 0;
  background: var(--bg-surface-elevated);
  border: var(--border-glass);
  cursor: pointer;
  color: var(--text-secondary);
  border-radius: 9px;
  position: relative;
  text-decoration: none;
  transition: color 0.15s ease, border-color 0.15s ease, background 0.15s ease;
}

.icon-btn:hover {
  color: var(--text-primary);
  border-color: rgba(255, 255, 255, 0.16);
  background: #1c2330;
}

.profile-nav-link {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 4px 10px 4px 4px;
  min-height: 38px;
  background: var(--bg-surface-elevated);
  border-radius: 999px;
  border: var(--border-glass);
  text-decoration: none !important;
  color: var(--text-primary) !important;
  font-size: 0.84rem;
  font-weight: 600;
}

.avatar-mini {
  width: 28px;
  height: 28px;
  border-radius: 50%;
  background: var(--accent-primary);
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 0.78rem;
  font-weight: 700;
  color: #fff;
  flex-shrink: 0;
}

.logout-btn {
  color: var(--text-muted);
}

.logout-btn:hover {
  color: #fca5a5;
  border-color: rgba(239, 68, 68, 0.35);
}

.notif-wrapper { position: relative; }

.badge {
  position: absolute;
  top: -4px;
  right: -4px;
  background: var(--accent-primary);
  color: white;
  border-radius: 50%;
  padding: 1px 6px;
  font-size: 0.66rem;
  font-weight: 700;
}

.notifications-dropdown {
  position: absolute;
  top: 46px;
  right: 0;
  width: 320px;
  max-height: 400px;
  overflow-y: auto;
  z-index: 2000;
  padding: 14px;
  background: var(--bg-card);
}

.notif-title {
  margin: 0 0 10px 0;
  padding-bottom: 8px;
  border-bottom: var(--border-glass);
  font-size: 0.92rem;
  font-weight: 600;
}

.notif-empty {
  color: var(--text-muted);
  font-size: 0.86rem;
}

.notif-item {
  padding: 10px;
  border-radius: 9px;
  margin-bottom: 8px;
  cursor: pointer;
  background: var(--bg-surface-elevated);
  font-size: 0.86rem;
  color: var(--text-secondary);
}

.notif-item:hover { color: var(--text-primary); }

.notif-item.unread {
  border-left: 3px solid var(--accent-primary);
}

/* Mobile Bottom Nav & Drawer (hidden on desktop) */
.mobile-bottom-nav,
.mobile-menu-overlay {
  display: none;
}

@media (min-width: 769px) and (max-width: 1120px) {
  .header-content {
    gap: 8px;
    padding: 0 12px;
  }

  .desktop-nav { gap: 2px; }

  .desktop-nav-link {
    padding: 8px 8px;
    font-size: 0.8rem;
  }

  .desktop-nav-link svg { display: none; }

  .profile-username { display: none; }

  .header-sos-btn span { display: none; }
  .header-sos-btn { padding: 8px 10px; }
}

@media (max-width: 768px) {
  .desktop-nav,
  .header-sos-btn,
  .login-header-btn,
  .header-settings-btn,
  .profile-username,
  .logout-btn {
    display: none;
  }

  .top-header {
    height: calc(52px + env(safe-area-inset-top));
  }

  .header-content {
    display: flex;
    justify-content: space-between;
    height: 52px;
    padding: 0 12px;
  }

  .logo { font-size: 1.15rem; }
  .logo-mark { width: 24px; height: 24px; }

  .header-right { gap: 6px; }

  .profile-nav-link {
    padding: 3px;
    min-height: 36px;
    background: transparent;
    border-color: transparent;
  }

  .urgent-sos-banner {
    top: calc(52px + env(safe-area-inset-top));
  }

  .offline-banner {
    top: calc(52px + env(safe-area-inset-top));
    padding: 5px 10px;
    gap: 6px;
  }

  .offline-banner-text {
    font-size: 0.72rem;
  }

  .offline-sos-btn {
    padding: 5px 10px;
    font-size: 0.74rem;
  }

  .app-container.is-offline .page-layout {
    margin-top: calc(96px + env(safe-area-inset-top));
  }

  .app-container.is-offline .page-layout.full-width {
    margin-top: calc(84px + env(safe-area-inset-top));
  }

  .logo {
    font-size: 1.2rem;
  }

  .login-header-btn {
    padding: 6px 12px;
    font-size: 0.82rem;
  }

  .page-layout {
    margin: calc(64px + env(safe-area-inset-top)) auto 0 auto;
    padding: 0 12px;
  }

  .urgent-dismiss-btn { width: 40px; height: 40px; }
  .urgent-map-btn { min-height: 40px; }

  .page-layout.full-width {
    margin-top: calc(52px + env(safe-area-inset-top));
    padding: 0;
  }

  .content {
    padding-bottom: calc(82px + env(safe-area-inset-bottom));
  }

  .content:has(.messages-container) {
    padding-bottom: 0;
  }

  .icon-btn {
    min-width: 44px;
    min-height: 44px;
    display: inline-flex;
    align-items: center;
    justify-content: center;
  }

  .login-header-btn,
  .sheet-link {
    min-height: 44px;
  }

  .notif-item {
    min-height: 44px;
    display: flex;
    align-items: center;
  }

  .mobile-bottom-nav {
    display: flex;
    align-items: center;
    justify-content: space-around;
    position: fixed;
    left: 0;
    right: 0;
    bottom: 0;
    height: calc(66px + env(safe-area-inset-bottom));
    padding-bottom: env(safe-area-inset-bottom);
    background: rgba(13, 17, 24, 0.98);
    border-top: var(--border-glass);
    z-index: 1400;
  }

  .mobile-nav-item {
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    gap: 3px;
    color: var(--text-muted);
    text-decoration: none;
    background: none;
    border: none;
    font-size: 0.68rem;
    font-weight: 600;
    min-width: 58px;
    padding: 6px 4px;
    cursor: pointer;
    transition: color 0.15s ease;
  }

  .mobile-nav-item.active {
    color: var(--accent-primary);
  }

  .m-icon {
    width: 21px;
    height: 21px;
  }

  .mobile-sos-fab {
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    gap: 1px;
    width: 58px;
    height: 58px;
    border-radius: 50%;
    margin-top: -20px;
    background: linear-gradient(145deg, #ef4444, #b91c1c);
    color: #fff;
    border: 4px solid #090c11;
    font-weight: 700;
    font-size: 0.64rem;
    letter-spacing: 0.04em;
    box-shadow: 0 6px 18px rgba(239, 68, 68, 0.45);
    cursor: pointer;
  }

  .mobile-sos-fab.active {
    animation: pulseSos 1.1s infinite;
  }

  .mobile-menu-overlay {
    display: flex;
    align-items: flex-end;
    position: fixed;
    inset: 0;
    background: rgba(5, 7, 10, 0.78);
    z-index: 1600;
    padding-bottom: calc(66px + env(safe-area-inset-bottom));
  }

  .mobile-menu-sheet {
    width: 100%;
    border-radius: 18px 18px 0 0;
    padding: 10px 14px 16px 14px;
    background: var(--bg-card);
    border-top: var(--border-strong);
  }

  .sheet-handle-row {
    display: flex;
    justify-content: center;
    padding-bottom: 12px;
  }

  .sheet-handle {
    width: 40px;
    height: 4px;
    border-radius: 999px;
    background: rgba(255, 255, 255, 0.25);
  }

  .mobile-menu-grid {
    display: grid;
    grid-template-columns: repeat(2, 1fr);
    gap: 10px;
  }

  .sheet-link {
    display: flex;
    align-items: center;
    gap: 10px;
    padding: 12px 14px;
    border-radius: 10px;
    background: var(--bg-surface-elevated);
    color: var(--text-primary);
    text-decoration: none;
    border: var(--border-glass);
    font-size: 0.86rem;
    font-weight: 600;
    cursor: pointer;
    text-align: left;
  }

  .sheet-link svg { flex-shrink: 0; color: var(--text-muted); }

  .logout-sheet {
    color: #f87171;
  }

  .logout-sheet svg { color: #f87171; }

  .donate-sheet {
    color: var(--accent-primary);
    font-weight: 600;
  }

  .donate-sheet svg { color: var(--accent-primary); }

  .notifications-dropdown {
    right: -36px;
    width: min(300px, calc(100vw - 24px));
  }
}

@keyframes pulseSos {
  0% { box-shadow: 0 0 0 0 rgba(240, 68, 56, 0.75); }
  70% { box-shadow: 0 0 0 12px rgba(240, 68, 56, 0); }
  100% { box-shadow: 0 0 0 0 rgba(240, 68, 56, 0); }
}
</style>
