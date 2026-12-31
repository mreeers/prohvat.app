<script setup lang="ts">
import { ref, onMounted, onUnmounted, computed, watch } from 'vue'
import { useAuthStore } from './stores/auth'
import { useAppStore, type SosSignalItem } from './stores/app'
import { useRouter, useRoute } from 'vue-router'
import api from './services/api'
import { signalRService } from './services/signalr'
import { configureNativeShell, notifyUrgentSos } from './services/native'
import SosModal from './components/SosModal.vue'

const authStore = useAuthStore()
const appStore = useAppStore()
const router = useRouter()
const route = useRoute()

const isMapRoute = computed(() => {
  return ['home', 'map-users', 'map-spots'].includes(route.name as string)
})

const showNotifications = ref(false)
const showMobileMenu = ref(false)
const notifications = ref<any[]>([])
const unreadCount = computed(() => notifications.value.filter(n => !n.isRead).length)

const activeMySos = computed<SosSignalItem | null>(() => {
  const uid = authStore.user?.userId
  if (!uid) return null
  return appStore.activeSosSignals.find(s => s.userId === uid && s.isActive) || null
})

const handleLogout = () => {
  authStore.logout()
  showMobileMenu.value = false
  router.push('/auth/login')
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

const onSosCreated = (signal: SosSignalItem) => {
  appStore.upsertSosSignal(signal)
}

const onSosResolved = (id: string) => {
  appStore.removeSosSignal(id)
}

onMounted(() => {
  configureNativeShell()
  fetchActiveSos()

  if (authStore.isAuthenticated()) {
    fetchNotifications()
    signalRService.startConnection()
  }

  signalRService.on('ReceiveNotification', handleReceiveNotification)
  signalRService.on('ReceiveSosAlert', handleReceiveSosAlert)
  signalRService.on('ReceiveUrgentSos', handleReceiveUrgentSos)
  signalRService.on('SosResolved', handleSosResolved)
})

onUnmounted(() => {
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
  <div class="app-container">
    <!-- Top Fixed Header -->
    <header class="top-header glass-panel">
      <div class="header-content">
        <div class="logo" @click="router.push('/')" style="cursor: pointer;">
          <span class="prohvat">PROHVAT</span><span class="dot">.</span>APP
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
                <div v-if="notifications.length === 0" style="color:#aaa; font-size:0.9em;">Нет новых уведомлений</div>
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
      <!-- Left Sidebar (Desktop VK Style) -->
      <aside class="sidebar" v-if="authStore.isAuthenticated()">
        <nav class="sidebar-nav">
          <router-link :to="`/profile/${authStore.user?.username}`" class="sidebar-link">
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
          <router-link to="/videos" class="sidebar-link">
            <span class="icon">🎥</span> Видео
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

    <!-- Mobile Bottom Navigation Bar -->
    <nav class="mobile-bottom-nav" v-if="authStore.isAuthenticated()">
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
      <button class="mobile-nav-item" :class="{ active: showMobileMenu }" @click="showMobileMenu = !showMobileMenu">
        <span class="m-icon">☰</span>
        <span>Меню</span>
      </button>
    </nav>

    <!-- Mobile Drawer Menu -->
    <div v-if="showMobileMenu" class="mobile-menu-overlay" @click.self="showMobileMenu = false">
      <div class="mobile-menu-sheet glass-panel">
        <div class="mobile-menu-grid">
          <router-link :to="`/profile/${authStore.user?.username}`" class="sheet-link" @click="showMobileMenu = false">
            👤 Моя страница
          </router-link>
          <router-link to="/friends" class="sheet-link" @click="showMobileMenu = false">
            👥 Друзья
          </router-link>
          <router-link to="/map/spots" class="sheet-link" @click="showMobileMenu = false">
            📍 Споты
          </router-link>
          <router-link to="/videos" class="sheet-link" @click="showMobileMenu = false">
            🎥 Видео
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
  border-radius: 0;
  border-top: none;
  border-left: none;
  border-right: none;
  border-bottom: var(--border-glass);
  background: rgba(15, 17, 21, 0.88);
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

.logo {
  font-family: var(--font-heading);
  font-weight: 800;
  font-size: 1.5rem;
  letter-spacing: -1px;
}

.prohvat { color: var(--text-primary); }
.dot { color: var(--accent-primary); }

.header-right {
  display: flex;
  gap: 12px;
  align-items: center;
}

.login-header-btn {
  padding: 8px 16px;
  text-decoration: none;
}

.header-sos-btn {
  background: rgba(255, 45, 32, 0.85);
  color: #fff;
  border: 1px solid #ff5549;
  border-radius: 999px;
  padding: 6px 14px;
  font-size: 0.82rem;
  font-weight: 800;
  cursor: pointer;
  box-shadow: 0 0 12px rgba(255, 45, 32, 0.45);
  transition: transform 0.15s ease;
}
.header-sos-btn:hover {
  transform: scale(1.05);
}
.header-sos-btn.active {
  animation: pulseSos 1.2s infinite;
}

/* Urgent SOS Banner */
.urgent-sos-banner {
  position: fixed;
  top: calc(56px + env(safe-area-inset-top));
  left: 0;
  right: 0;
  z-index: 1500;
  background: linear-gradient(90deg, rgba(200, 20, 20, 0.96), rgba(255, 59, 48, 0.96));
  color: #fff;
  border-bottom: 1px solid rgba(255, 255, 255, 0.25);
  box-shadow: 0 6px 24px rgba(255, 0, 0, 0.4);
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
  color: #b71c1c;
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
  transition: all 0.3s ease;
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
  padding: 8px 12px;
  color: var(--text-primary);
  text-decoration: none;
  font-size: 0.95rem;
  border-radius: 6px;
  transition: all 0.2s ease;
}

.sidebar-link:hover {
  background: rgba(255, 255, 255, 0.05);
}

.sidebar-link.router-link-active {
  background: rgba(255, 255, 255, 0.1);
  font-weight: 600;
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
  background: none;
  border: none;
  cursor: pointer;
  font-size: 1.2rem;
  color: white;
  padding: 6px 10px;
  border-radius: 8px;
  position: relative;
  transition: background 0.2s;
}
.icon-btn:hover { background: rgba(255,255,255,0.1); }

.profile-nav-link {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 4px 12px;
  background: rgba(255,255,255,0.08);
  border-radius: 20px;
  border: 1px solid rgba(255,255,255,0.15);
  text-decoration: none !important;
  color: white !important;
  font-size: 0.875rem;
  font-weight: 600;
  transition: all 0.2s;
}
.profile-nav-link:hover {
  background: rgba(255,255,255,0.15) !important;
  border-color: var(--accent-primary);
  color: white !important;
}

.avatar-mini {
  width: 28px;
  height: 28px;
  border-radius: 50%;
  background: linear-gradient(135deg, var(--accent-primary), var(--accent-secondary));
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 0.8rem;
  font-weight: 700;
  color: white;
  flex-shrink: 0;
}

.logout-btn {
  background: transparent;
  border: 1px solid rgba(255,255,255,0.2);
  color: rgba(255,255,255,0.7);
  padding: 6px 14px;
  border-radius: 8px;
  cursor: pointer;
  font-size: 0.85rem;
  transition: all 0.2s;
}
.logout-btn:hover {
  background: rgba(255,77,0,0.2);
  border-color: var(--accent-primary);
  color: white;
}

.notif-wrapper { position: relative; }

.badge {
  position: absolute;
  top: -2px;
  right: -2px;
  background: var(--accent-primary);
  color: white;
  border-radius: 50%;
  padding: 2px 6px;
  font-size: 0.7rem;
  font-weight: bold;
}

.notifications-dropdown {
  position: absolute;
  top: 45px;
  right: -10px;
  width: 300px;
  max-height: 400px;
  overflow-y: auto;
  z-index: 2000;
  padding: 16px;
}

.notif-item {
  padding: 10px;
  border-radius: 8px;
  margin-bottom: 8px;
  cursor: pointer;
  background: rgba(0,0,0,0.3);
  font-size: 0.9em;
  color: white;
  transition: background 0.2s;
}

.notif-item:hover {
  background: rgba(255,255,255,0.1);
}

.notif-item.unread {
  border-left: 3px solid var(--accent-primary);
  background: rgba(255,77,0, 0.1);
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

  .logo {
    font-size: 1.25rem;
  }

  .page-layout {
    margin: calc(68px + env(safe-area-inset-top)) auto 0 auto;
    padding: 0 12px;
  }

  .content {
    padding-bottom: calc(86px + env(safe-area-inset-bottom));
  }

  .mobile-bottom-nav {
    display: flex;
    align-items: center;
    justify-content: space-around;
    position: fixed;
    left: 0;
    right: 0;
    bottom: 0;
    height: calc(64px + env(safe-area-inset-bottom));
    padding-bottom: env(safe-area-inset-bottom);
    background: rgba(15, 17, 21, 0.94);
    backdrop-filter: blur(18px);
    border-top: 1px solid rgba(255, 255, 255, 0.1);
    z-index: 1400;
  }

  .mobile-nav-item {
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    gap: 2px;
    color: var(--text-muted);
    text-decoration: none;
    background: none;
    border: none;
    font-size: 0.7rem;
    font-weight: 600;
    min-width: 56px;
    cursor: pointer;
  }

  .mobile-nav-item.active {
    color: var(--accent-primary);
  }

  .m-icon {
    font-size: 1.25rem;
    line-height: 1;
  }

  .mobile-sos-fab {
    width: 60px;
    height: 60px;
    border-radius: 50%;
    margin-top: -22px;
    background: linear-gradient(135deg, #ff3b30, #c61a1a);
    color: #fff;
    border: 3px solid #0f1115;
    font-weight: 900;
    font-size: 0.95rem;
    letter-spacing: 0.04em;
    box-shadow: 0 4px 20px rgba(255, 45, 32, 0.65);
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
    background: rgba(0, 0, 0, 0.55);
    z-index: 1600;
    padding-bottom: calc(64px + env(safe-area-inset-bottom));
  }

  .mobile-menu-sheet {
    width: 100%;
    border-radius: 20px 20px 0 0;
    padding: 16px;
    background: rgba(18, 20, 26, 0.97);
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
    padding: 12px 14px;
    border-radius: 12px;
    background: rgba(255, 255, 255, 0.06);
    color: #fff;
    text-decoration: none;
    border: 1px solid rgba(255, 255, 255, 0.08);
    font-size: 0.9rem;
    font-weight: 600;
    cursor: pointer;
  }

  .logout-sheet {
    color: #ff8c86;
  }

  .notifications-dropdown {
    right: -40px;
    width: min(300px, calc(100vw - 24px));
  }
}

@keyframes pulseSos {
  0% { box-shadow: 0 0 0 0 rgba(255, 59, 48, 0.75); }
  70% { box-shadow: 0 0 0 12px rgba(255, 59, 48, 0); }
  100% { box-shadow: 0 0 0 0 rgba(255, 59, 48, 0); }
}
</style>
