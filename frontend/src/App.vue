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
      `🚨 SOS от @${signal.username}`,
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

        <div class="header-right">
          <template v-if="!authStore.isAuthenticated()">
            <router-link to="/auth/login" class="btn-primary login-header-btn">Войти</router-link>
          </template>
          <template v-else>
            <!-- Desktop SOS Quick Trigger -->
            <button
              @click="openSosModal"
              class="header-sos-btn"
              :class="{ active: !!activeMySos }"
              title="Экстренный вызов SOS"
            >
              🚨 SOS
            </button>

            <!-- Notifications Bell -->
            <div class="notif-wrapper">
              <button @click="showNotifications = !showNotifications" class="icon-btn">
                🔔
                <span v-if="unreadCount > 0" class="badge">{{ unreadCount }}</span>
              </button>
              <div v-if="showNotifications" class="notifications-dropdown glass-panel">
                <h4 style="margin: 0 0 10px 0; border-bottom: 1px solid rgba(255,255,255,0.1); padding-bottom: 5px;">Уведомления</h4>
                <div v-if="notifications.length === 0" style="color:#98a2b3; font-size:0.9em;">Нет новых уведомлений</div>
                <div v-for="n in notifications" :key="n.id" class="notif-item" :class="{ unread: !n.isRead }" @click="readNotification(n)">
                  {{ n.message }}
                </div>
              </div>
            </div>

            <!-- Profile Link in Header -->
            <router-link
              v-if="authStore.user?.username"
              :to="`/profile/${authStore.user.username}`"
              class="profile-nav-link"
            >
              <div class="avatar-mini">{{ authStore.user.username.charAt(0).toUpperCase() }}</div>
              <span class="profile-username">{{ authStore.user.username }}</span>
            </router-link>

            <button @click="handleLogout" class="btn-secondary logout-btn">Выйти</button>
          </template>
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
      <span class="offline-banner-text">📡 Нет сети — доступен офлайн-SMS SOS</span>
      <button type="button" class="offline-sos-btn" @click="openSosModal">SOS</button>
    </div>

    <!-- Urgent SOS Banner -->
    <div v-if="appStore.urgentSosBanner" class="urgent-sos-banner">
      <div class="urgent-sos-content">
        <span class="urgent-sos-text">
          🚨 <strong>SOS от @{{ appStore.urgentSosBanner.username }}</strong>
          ({{ appStore.urgentSosBanner.problemLabel }}): {{ appStore.urgentSosBanner.message }}
        </span>
        <div class="urgent-sos-actions">
          <button class="urgent-map-btn" @click="openSosOnMap(appStore.urgentSosBanner)">На карту →</button>
          <button class="urgent-dismiss-btn" @click="appStore.urgentSosBanner = null">✕</button>
        </div>
      </div>
    </div>

    <!-- Main Page Layout -->
    <div :class="['page-layout', { 'full-width': isMapRoute }]">
      <!-- Left Sidebar (Desktop) -->
      <aside class="sidebar" v-if="authStore.isAuthenticated()">
        <nav class="sidebar-nav">
          <router-link v-if="authStore.user?.username" :to="`/profile/${authStore.user.username}`" class="sidebar-link">
            <span class="icon">👤</span> Моя страница
          </router-link>
          <router-link to="/feed" class="sidebar-link">
            <span class="icon">📰</span> Новости
          </router-link>
          <router-link to="/friends" class="sidebar-link">
            <span class="icon">👥</span> Мои друзья
          </router-link>
          <router-link to="/map/users" class="sidebar-link" :class="{ 'router-link-active': route.path === '/' }">
            <span class="icon">🗺️</span> Карта райдеров
          </router-link>
          <router-link to="/map/spots" class="sidebar-link">
            <span class="icon">📍</span> Споты
          </router-link>
          <router-link to="/garage" class="sidebar-link">
            <span class="icon">🏍️</span> Гараж
          </router-link>
          <router-link to="/messages" class="sidebar-link">
            <span class="icon">💬</span> Сообщения
          </router-link>
          <div class="sidebar-divider"></div>
          <router-link to="/settings" class="sidebar-link">
            <span class="icon">⚙️</span> Настройки
          </router-link>
        </nav>
      </aside>

      <!-- Center Content Area -->
      <main class="content">
        <router-view />
      </main>
    </div>

    <!-- Mobile Bottom Navigation Bar (always visible on <=768px, including guests) -->
    <nav class="mobile-bottom-nav">
      <router-link to="/" class="mobile-nav-item" :class="{ active: isMapRoute }">
        <span class="m-icon">🗺️</span>
        <span>Карта</span>
      </router-link>
      <router-link to="/feed" class="mobile-nav-item" :class="{ active: route.path === '/feed' }">
        <span class="m-icon">📰</span>
        <span>Лента</span>
      </router-link>
      <button class="mobile-sos-fab" :class="{ active: !!activeMySos }" @click="openSosModal">
        <span>SOS</span>
      </button>
      <router-link to="/garage" class="mobile-nav-item" :class="{ active: route.path.startsWith('/garage') }">
        <span class="m-icon">🏍️</span>
        <span>Гараж</span>
      </router-link>
      <button
        v-if="authStore.isAuthenticated()"
        class="mobile-nav-item"
        :class="{ active: showMobileMenu }"
        @click="showMobileMenu = !showMobileMenu"
      >
        <span class="m-icon">☰</span>
        <span>Меню</span>
      </button>
      <router-link
        v-else
        to="/auth/login"
        class="mobile-nav-item"
        :class="{ active: route.path.startsWith('/auth') }"
      >
        <span class="m-icon">👤</span>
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
            👤 Моя страница
          </router-link>
          <router-link to="/friends" class="sheet-link" @click="showMobileMenu = false">
            👥 Друзья
          </router-link>
          <router-link to="/map/spots" class="sheet-link" @click="showMobileMenu = false">
            📍 Споты
          </router-link>
          <router-link to="/messages" class="sheet-link" @click="showMobileMenu = false">
            💬 Сообщения
          </router-link>
          <router-link to="/rides/new" class="sheet-link" @click="showMobileMenu = false">
            ➕ Создать рейд
          </router-link>
          <router-link to="/settings" class="sheet-link" @click="showMobileMenu = false">
            ⚙️ Настройки
          </router-link>
          <router-link to="/download" class="sheet-link" @click="showMobileMenu = false">
            📲 Скачать приложение
          </router-link>
          <button type="button" class="sheet-link donate-sheet" @click="handleDonateClick">
            ❤️ Поддержать проект
          </button>
          <button class="sheet-link logout-sheet" @click="handleLogout">
            🚪 Выйти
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
  background: #0b0e13;
  border-bottom: 1px solid rgba(255, 255, 255, 0.1);
}

.header-content {
  max-width: 1200px;
  margin: 0 auto;
  height: 56px;
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 0 16px;
}

.brand-group {
  display: flex;
  align-items: center;
  gap: 10px;
  cursor: pointer;
}

.logo {
  display: flex;
  align-items: center;
  gap: 8px;
  font-family: var(--font-heading);
  font-weight: 800;
  font-size: 1.45rem;
  letter-spacing: -0.04em;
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
  font-size: 0.65rem;
  font-weight: 800;
  letter-spacing: 0.08em;
  padding: 3px 8px;
  border-radius: 6px;
  background: var(--bg-surface-elevated);
  border: 1px solid var(--accent-primary);
  color: var(--accent-primary);
}

.tg-pill {
  font-size: 0.62rem;
  font-weight: 800;
  padding: 3px 6px;
  border-radius: 6px;
  background: rgba(36, 161, 222, 0.2);
  border: 1px solid #24a1de;
  color: #54c7ff;
}

.header-right {
  display: flex;
  gap: 10px;
  align-items: center;
}

.login-header-btn {
  padding: 8px 16px;
  font-size: 0.88rem;
  text-decoration: none;
  border-radius: 8px;
}

.header-sos-btn {
  background: #d92d20;
  color: #fff;
  border: 1px solid #f04438;
  border-radius: 8px;
  padding: 6px 14px;
  font-size: 0.82rem;
  font-weight: 800;
  cursor: pointer;
  letter-spacing: 0.03em;
  transition: transform 0.15s ease;
}
.header-sos-btn:hover {
  transform: scale(1.04);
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
  background: #ff5a1f;
  color: #0b0e13;
  border-bottom: 1px solid rgba(0, 0, 0, 0.25);
  box-shadow: 0 4px 16px rgba(0, 0, 0, 0.35);
}

.offline-banner-text {
  flex: 1;
  min-width: 0;
  font-size: 0.82rem;
  font-weight: 800;
  line-height: 1.2;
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
  background: rgba(255, 255, 255, 0.2);
  color: #fff;
  border: none;
  border-radius: 8px;
  width: 30px;
  height: 30px;
  cursor: pointer;
}

/* Page Layout */
.page-layout {
  display: flex;
  max-width: 1200px;
  margin: calc(72px + env(safe-area-inset-top)) auto 0 auto;
  padding: 0 16px;
  width: 100%;
  gap: 24px;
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

/* Sidebar */
.sidebar {
  width: 220px;
  flex-shrink: 0;
}
.page-layout.full-width .sidebar {
  padding: 16px 0 0 16px;
}

.sidebar-nav {
  display: flex;
  flex-direction: column;
  gap: 4px;
  position: sticky;
  top: 72px;
}

.sidebar-link {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 9px 12px;
  color: var(--text-primary);
  text-decoration: none;
  font-size: 0.95rem;
  border-radius: 8px;
  transition: background 0.15s ease;
}

.sidebar-link:hover {
  background: var(--bg-surface-elevated);
}

.sidebar-link.router-link-active {
  background: var(--bg-surface-elevated);
  font-weight: 700;
  border-left: 3px solid var(--accent-primary);
}

.sidebar-divider {
  height: 1px;
  background: rgba(255, 255, 255, 0.1);
  margin: 8px 0;
}

.icon {
  font-size: 1.1rem;
  width: 20px;
  text-align: center;
}

/* Content Area */
.content {
  flex: 1;
  min-width: 0;
  padding-bottom: 40px;
}

/* Shared Header UI Elements */
.icon-btn {
  background: var(--bg-surface-elevated);
  border: 1px solid rgba(255, 255, 255, 0.1);
  cursor: pointer;
  font-size: 1.1rem;
  color: white;
  padding: 6px 10px;
  border-radius: 8px;
  position: relative;
}

.profile-nav-link {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 4px 10px;
  background: var(--bg-surface-elevated);
  border-radius: 20px;
  border: 1px solid rgba(255, 255, 255, 0.12);
  text-decoration: none !important;
  color: white !important;
  font-size: 0.875rem;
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
  font-size: 0.8rem;
  font-weight: 800;
  color: #fff;
  flex-shrink: 0;
}

.logout-btn {
  background: transparent;
  border: 1px solid rgba(255, 255, 255, 0.18);
  color: var(--text-muted);
  padding: 6px 14px;
  border-radius: 8px;
  cursor: pointer;
  font-size: 0.85rem;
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
  font-size: 0.68rem;
  font-weight: 800;
}

.notifications-dropdown {
  position: absolute;
  top: 46px;
  right: 0;
  width: 300px;
  max-height: 400px;
  overflow-y: auto;
  z-index: 2000;
  padding: 16px;
  background: #141820;
}

.notif-item {
  padding: 10px;
  border-radius: 8px;
  margin-bottom: 8px;
  cursor: pointer;
  background: var(--bg-surface-elevated);
  font-size: 0.88em;
  color: white;
}

.notif-item.unread {
  border-left: 3px solid var(--accent-primary);
}

/* Mobile Bottom Nav & Drawer (hidden on desktop) */
.mobile-bottom-nav,
.mobile-menu-overlay {
  display: none;
}

@media (max-width: 768px) {
  .sidebar,
  .header-sos-btn,
  .profile-username,
  .logout-btn {
    display: none;
  }

  .top-header {
    height: calc(52px + env(safe-area-inset-top));
  }

  .header-content {
    height: 52px;
    padding: 0 12px;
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
    background: #0f131a;
    border-top: 1px solid rgba(255, 255, 255, 0.12);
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
    font-size: 0.72rem;
    font-weight: 700;
    min-width: 58px;
    padding: 6px 4px;
    cursor: pointer;
  }

  .mobile-nav-item.active {
    color: var(--accent-primary);
  }

  .m-icon {
    font-size: 1.28rem;
    line-height: 1;
  }

  .mobile-sos-fab {
    width: 62px;
    height: 62px;
    border-radius: 50%;
    margin-top: -22px;
    background: linear-gradient(145deg, #f04438, #b42318);
    color: #fff;
    border: 4px solid #0b0e13;
    font-weight: 900;
    font-size: 0.96rem;
    letter-spacing: 0.05em;
    box-shadow: 0 6px 18px rgba(217, 45, 32, 0.6);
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
    background: rgba(5, 7, 10, 0.72);
    z-index: 1600;
    padding-bottom: calc(66px + env(safe-area-inset-bottom));
  }

  .mobile-menu-sheet {
    width: 100%;
    border-radius: 18px 18px 0 0;
    padding: 10px 14px 16px 14px;
    background: #141820;
    border-top: 1px solid rgba(255, 255, 255, 0.16);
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
    gap: 8px;
    padding: 13px 14px;
    border-radius: 10px;
    background: var(--bg-surface-elevated);
    color: #fff;
    text-decoration: none;
    border: 1px solid rgba(255, 255, 255, 0.1);
    font-size: 0.9rem;
    font-weight: 700;
    cursor: pointer;
  }

.logout-sheet {
  color: #ff6b6b;
}

.donate-sheet {
  color: var(--accent-primary);
  font-weight: 700;
}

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
