<script setup lang="ts">
import { ref, onMounted, nextTick, computed } from 'vue'
import { useRoute } from 'vue-router'
import api from '../services/api'
import { useAuthStore } from '../stores/auth'
import {
  getServerOrigin,
  setServerOrigin,
  getSosSmsPhone,
  setSosSmsPhone,
  isNativeApp,
  getPlatformName,
  DONATE_URL
} from '../config/env'
import { buildOfflineSosSms, getBestPosition } from '../services/native'
import { isTelegramMiniApp, linkCurrentAccountToTelegram } from '../services/telegram'
import { friendlyApiError } from '../utils/errors'
import { useToast } from 'vue-toastification'
import {
  Settings,
  MapPin,
  Handshake,
  Home,
  KeyRound,
  Link2,
  Send,
  AlertTriangle,
  Server,
  Smartphone,
  Heart,
  Check,
  Mail,
  MessageCircle,
  Search,
  CreditCard,
  MessageSquare
} from 'lucide-vue-next'

const toast = useToast()
const authStore = useAuthStore()
const route = useRoute()
const donateCard = ref<HTMLElement | null>(null)
const isVisibleOnMap = ref(false)
const visibilitySaved = ref(false)
const visibilitySaving = ref(false)
const companySaving = ref(false)
const tgLinking = ref(false)
const notificationsSaving = ref(false)
const isLookingForCompany = ref(false)
const companyNote = ref('')
const companySaved = ref(false)
const tgEnabled = ref(false)
const tgBotUsername = ref('')
const tgLinked = ref(false)
const tgUsername = ref('')
const tgNotifications = ref(true)
const tgStatusMsg = ref('')
const tgErrorMsg = ref('')
const inTelegram = isTelegramMiniApp()
const sosPhone = ref(getSosSmsPhone())
const serverUrl = ref(getServerOrigin())
const savedMsg = ref('')

// Home privacy zone
const privacyEnabled = ref(false)
const privacyRadius = ref(1000)
const privacyLat = ref<number | null>(null)
const privacyLng = ref<number | null>(null)
const privacySaving = ref(false)
const privacyCoordsLoading = ref(false)
const privacyMsg = ref('')
const privacyError = ref('')

// Change password
const currentPassword = ref('')
const newPassword = ref('')
const confirmNewPassword = ref('')
const passwordSaving = ref(false)
const passwordMsg = ref('')
const passwordError = ref('')

const changePassword = async () => {
  passwordMsg.value = ''
  passwordError.value = ''
  if (newPassword.value.length < 6) {
    passwordError.value = 'Новый пароль должен содержать минимум 6 символов.'
    return
  }
  if (newPassword.value !== confirmNewPassword.value) {
    passwordError.value = 'Новые пароли не совпадают.'
    return
  }
  passwordSaving.value = true
  try {
    await api.put('/auth/change-password', {
      currentPassword: currentPassword.value,
      newPassword: newPassword.value
    })
    currentPassword.value = ''
    newPassword.value = ''
    confirmNewPassword.value = ''
    passwordMsg.value = 'Пароль обновлён'
    setTimeout(() => { passwordMsg.value = '' }, 3000)
  } catch (err: any) {
    console.error('Change password failed', err)
    passwordError.value = friendlyApiError(err, 'Не удалось сменить пароль')
  } finally {
    passwordSaving.value = false
  }
}

// Linked login methods
const linkedProviders = ref<any[]>([])
const linkedHasPassword = ref(true)
const linkedEmail = ref('')
const serverAuthProviders = ref<Record<string, boolean>>({})
const authLinkBusy = ref('')
const authLinkMsg = ref('')
const authLinkError = ref('')

const authMethodCatalog = [
  { id: 'email', label: 'Email и пароль', icon: Mail },
  { id: 'telegram', label: 'Telegram', icon: Send },
  { id: 'vk', label: 'VK ID', icon: MessageCircle },
  { id: 'yandex', label: 'Яндекс ID', icon: Search },
  { id: 'sber', label: 'Сбер ID', icon: CreditCard },
  { id: 'max', label: 'MAX', icon: MessageSquare },
]

const linkedProviderMap = computed(() => {
  const map = new Map<string, any>()
  for (const item of linkedProviders.value) {
    const id = String(item?.provider || '').toLowerCase()
    if (id && !map.has(id)) map.set(id, item)
  }
  return map
})

const hasLinkedMethod = (id: string) => {
  if (id === 'email') return linkedHasPassword.value
  return linkedProviderMap.value.has(id)
}

const isMethodAvailableOnServer = (id: string) => {
  if (id === 'email') return true
  if (id === 'telegram') return tgEnabled.value || !!serverAuthProviders.value?.telegram
  return !!serverAuthProviders.value?.[id]
}

const linkedMethodSubtitle = (id: string) => {
  if (id === 'email') {
    return linkedHasPassword.value
      ? (linkedEmail.value || 'Пароль установлен')
      : 'Пароль не задан'
  }
  const item = linkedProviderMap.value.get(id)
  if (!item) return ''
  const username = item.providerUsername ? `@${String(item.providerUsername).replace(/^@/, '')}` : ''
  return [username, item.providerEmail || ''].filter(Boolean).join(' · ')
}

const totalLoginMethods = computed(() => {
  return (linkedHasPassword.value ? 1 : 0) + linkedProviderMap.value.size
})

const isLastLoginMethodWithoutPassword = (id: string) => {
  if (id === 'email' || !hasLinkedMethod(id)) return false
  return !linkedHasPassword.value && totalLoginMethods.value <= 1
}

const loadLinkedProviders = async () => {
  try {
    const res = await api.get('/auth/linked-providers')
    linkedHasPassword.value = !!res.data?.hasPassword
    linkedEmail.value = res.data?.email || ''
    linkedProviders.value = Array.isArray(res.data?.providers) ? res.data.providers : []
  } catch {
    // ignore if unauthorized/offline
  }
}

const loadServerAuthProviders = async () => {
  try {
    const res = await api.get('/auth/providers')
    serverAuthProviders.value = res.data || {}
  } catch {
    serverAuthProviders.value = {}
  }
}

const linkExternalProvider = async (id: string) => {
  authLinkMsg.value = ''
  authLinkError.value = ''
  if (id === 'email' || hasLinkedMethod(id)) return

  if (id === 'telegram') {
    if (inTelegram) {
      authLinkBusy.value = 'telegram'
      try {
        const username = await linkCurrentAccountToTelegram()
        tgLinked.value = true
        tgUsername.value = username
        tgNotifications.value = true
        await loadLinkedProviders()
        authLinkMsg.value = `Telegram привязан${username ? ` (@${username})` : ''}`
        setTimeout(() => { authLinkMsg.value = '' }, 3000)
      } catch (err: any) {
        console.error('Telegram link failed', err)
        authLinkError.value = friendlyApiError(err, 'Не удалось привязать Telegram')
      } finally {
        authLinkBusy.value = ''
      }
      return
    }

    if (tgBotUsername) {
      window.open(`https://t.me/${tgBotUsername}`, '_blank', 'noopener')
    } else {
      authLinkError.value = 'Откройте приложение в Telegram Mini App или настройте бота.'
    }
    return
  }

  authLinkBusy.value = id
  try {
    const res = await api.post(`/auth/oauth/${id}/link-start`, {})
    const authUrl = res.data?.authUrl || res.data?.AuthUrl
    if (!authUrl) throw new Error('Провайдер не вернул ссылку авторизации')
    window.location.href = authUrl
  } catch (err: any) {
    console.error('OAuth link failed', err)
    authLinkError.value = friendlyApiError(err, 'Не удалось начать привязку сервиса')
  } finally {
    authLinkBusy.value = ''
  }
}

const unlinkLinkedProvider = async (id: string) => {
  authLinkMsg.value = ''
  authLinkError.value = ''
  if (id === 'email') return
  if (isLastLoginMethodWithoutPassword(id)) {
    authLinkError.value = 'Нельзя отвязать последний способ входа. Сначала установите пароль.'
    return
  }

  authLinkBusy.value = id
  try {
    await api.delete(`/auth/linked-providers/${id}`)
    authLinkMsg.value = 'Способ входа отвязан'
    await Promise.all([loadLinkedProviders(), loadServerAuthProviders()])
    if (id === 'telegram') {
      tgLinked.value = false
      tgUsername.value = ''
    }
    setTimeout(() => { authLinkMsg.value = '' }, 3000)
  } catch (err: any) {
    console.error('Unlink provider failed', err)
    authLinkError.value = friendlyApiError(err, 'Не удалось отвязать способ входа')
  } finally {
    authLinkBusy.value = ''
  }
}

const loadPrivacyZone = async () => {
  try {
    const res = await api.get('/profile/privacy-zone')
    const radius = Number(res.data?.radiusMeters ?? res.data?.RadiusMeters ?? 0)
    const lat = res.data?.latitude ?? res.data?.Latitude
    const lng = res.data?.longitude ?? res.data?.Longitude
    privacyRadius.value = radius > 0 ? radius : 1000
    privacyLat.value = lat != null ? Number(lat) : null
    privacyLng.value = lng != null ? Number(lng) : null
    privacyEnabled.value = radius > 0
  } catch {
    // privacy zone not available yet — keep defaults
  }
}

const useCurrentGpsForPrivacy = async () => {
  privacyMsg.value = ''
  privacyError.value = ''
  privacyCoordsLoading.value = true
  try {
    const pos = await getBestPosition(8000)
    privacyLat.value = pos.latitude
    privacyLng.value = pos.longitude
    privacyEnabled.value = true
    if (![500, 1000, 2000].includes(Number(privacyRadius.value))) {
      privacyRadius.value = 1000
    }
    privacyMsg.value = 'Координаты GPS получены — сохраните зону'
    setTimeout(() => { privacyMsg.value = '' }, 3000)
  } catch {
    privacyError.value = 'Не удалось получить GPS-местоположение. Разрешите доступ к геолокации.'
  } finally {
    privacyCoordsLoading.value = false
  }
}

const savePrivacyZone = async () => {
  privacyMsg.value = ''
  privacyError.value = ''
  if (privacyEnabled.value && (privacyLat.value == null || privacyLng.value == null)) {
    privacyError.value = 'Нажмите «Использовать текущее GPS-местоположение» или выключите зону.'
    return
  }
  privacySaving.value = true
  try {
    const res = await api.put('/profile/privacy-zone', {
      latitude: privacyEnabled.value ? privacyLat.value : null,
      longitude: privacyEnabled.value ? privacyLng.value : null,
      radiusMeters: privacyEnabled.value ? Number(privacyRadius.value) : 0
    })
    const radius = Number(res.data?.radiusMeters ?? res.data?.RadiusMeters ?? 0)
    const lat = res.data?.latitude ?? res.data?.Latitude
    const lng = res.data?.longitude ?? res.data?.Longitude
    privacyRadius.value = radius > 0 ? radius : privacyRadius.value
    privacyLat.value = lat != null ? Number(lat) : null
    privacyLng.value = lng != null ? Number(lng) : null
    privacyEnabled.value = radius > 0
    privacyMsg.value = radius > 0 ? 'Домашняя зона сохранена' : 'Домашняя зона отключена'
    setTimeout(() => { privacyMsg.value = '' }, 3000)
  } catch (err: any) {
    console.error('Privacy zone save failed', err)
    privacyError.value = friendlyApiError(err, 'Не удалось сохранить домашнюю зону')
  } finally {
    privacySaving.value = false
  }
}

const nativeMode = isNativeApp()
const platform = getPlatformName()
const platformLabel = computed(() => {
  if (!nativeMode) return 'Веб-версия'
  if (platform === 'android') return 'Мобильное приложение (Android)'
  if (platform === 'ios') return 'Мобильное приложение (iOS)'
  return 'Мобильное приложение'
})

const previewSms = () => {
  return buildOfflineSosSms(authStore.user?.userId || '11111111-1111-1111-1111-111111111111', 55.75580, 37.61730, 'STUCK')
}

onMounted(async () => {
  if (route.query.donate) {
    await nextTick()
    donateCard.value?.scrollIntoView({ behavior: 'smooth', block: 'center' })
  }

  void loadPrivacyZone()
  void loadLinkedProviders()
  void loadServerAuthProviders()

  try {
    const cfg = await api.get('/auth/telegram/config')
    tgEnabled.value = !!cfg.data?.enabled
    tgBotUsername.value = cfg.data?.botUsername || ''
  } catch {
    // ignore
  }

  if (authStore.user?.username) {
    try {
      const res = await api.get(`/profile/${authStore.user.username}`)
      if (typeof res.data?.isVisibleOnMap === 'boolean') {
        isVisibleOnMap.value = res.data.isVisibleOnMap
      }
      if (typeof res.data?.isLookingForCompany === 'boolean') {
        isLookingForCompany.value = res.data.isLookingForCompany
      }
      if (typeof res.data?.lookingForCompanyNote === 'string') {
        companyNote.value = res.data.lookingForCompanyNote
      }
      if (typeof res.data?.hasTelegramLinked === 'boolean') {
        tgLinked.value = res.data.hasTelegramLinked
      }
      if (typeof res.data?.telegramUsername === 'string') {
        tgUsername.value = res.data.telegramUsername
      }
      if (typeof res.data?.telegramNotificationsEnabled === 'boolean') {
        tgNotifications.value = res.data.telegramNotificationsEnabled
      }
    } catch {
      // ignore
    }
  }
})

const saveTelegramNotifications = async () => {
  if (notificationsSaving.value) return
  tgStatusMsg.value = ''
  tgErrorMsg.value = ''
  notificationsSaving.value = true
  try {
    await api.put('/telegram/notifications', { enabled: tgNotifications.value })
    tgStatusMsg.value = 'Настройки уведомлений сохранены'
    setTimeout(() => { tgStatusMsg.value = '' }, 2500)
  } catch (err: any) {
    console.error('Telegram notifications save failed', err)
    tgNotifications.value = !tgNotifications.value
    tgErrorMsg.value = friendlyApiError(err, 'Не удалось сохранить настройки Telegram')
  } finally {
    notificationsSaving.value = false
  }
}

const linkTelegram = async () => {
  if (tgLinking.value) return
  tgStatusMsg.value = ''
  tgErrorMsg.value = ''
  tgLinking.value = true
  try {
    const username = await linkCurrentAccountToTelegram()
    tgLinked.value = true
    tgUsername.value = username
    tgNotifications.value = true
    tgStatusMsg.value = `Telegram привязан${username ? ` (@${username})` : ''}`
    await loadLinkedProviders()
  } catch (err: any) {
    console.error('Telegram link failed', err)
    tgErrorMsg.value = friendlyApiError(err, 'Не удалось привязать Telegram')
  } finally {
    tgLinking.value = false
  }
}

const toggleMapVisibility = async () => {
  if (visibilitySaving.value) return
  visibilitySaved.value = false
  visibilitySaving.value = true
  try {
    await api.put('/profile/visibility', { isVisible: isVisibleOnMap.value })
    visibilitySaved.value = true
    setTimeout(() => { visibilitySaved.value = false }, 2000)
  } catch (err) {
    console.error('Visibility save failed', err)
    isVisibleOnMap.value = !isVisibleOnMap.value
  } finally {
    visibilitySaving.value = false
  }
}

const saveLookingForCompany = async () => {
  if (companySaving.value) return
  companySaved.value = false
  companySaving.value = true
  try {
    const res = await api.put('/profile/looking-for-company', {
      isLookingForCompany: isLookingForCompany.value,
      note: isLookingForCompany.value ? companyNote.value.trim() : null
    })
    isLookingForCompany.value = !!res.data?.isLookingForCompany
    if (isLookingForCompany.value) isVisibleOnMap.value = true
    companySaved.value = true
    setTimeout(() => { companySaved.value = false }, 2500)
  } catch (err) {
    console.error('Looking-for-company save failed', err)
    toast.error(friendlyApiError(err, 'Не удалось сохранить статус'))
  } finally {
    companySaving.value = false
  }
}

const saveConnectionSettings = () => {
  setSosSmsPhone(sosPhone.value)
  setServerOrigin(serverUrl.value)
  savedMsg.value = 'Настройки сохранены'
  setTimeout(() => { savedMsg.value = '' }, 2500)
}
</script>

<template>
  <div class="settings-page">
    <div class="settings-card glass-panel">
      <h2><Settings :size="22" :stroke-width="1.85" /> Настройки</h2>
      <p class="subtitle">Платформа: <strong>{{ platformLabel }}</strong></p>
    </div>

    <div class="settings-card glass-panel">
      <h3><MapPin :size="18" :stroke-width="1.85" /> Приватность и геолокация</h3>
      <label class="toggle-row">
        <span>Показывать меня на карте райдеров</span>
        <input type="checkbox" v-model="isVisibleOnMap" :disabled="visibilitySaving" @change="toggleMapVisibility" />
      </label>
      <p v-if="visibilitySaving" class="hint">Сохранение...</p>
      <p v-if="visibilitySaved" class="ok-text"><Check :size="14" :stroke-width="1.85" /> Сохранено</p>
    </div>

    <div class="settings-card glass-panel">
      <h3><Handshake :size="18" :stroke-width="1.85" /> Ищу компанию на покатушку</h3>
      <label class="toggle-row">
        <span>Показывать на карте, что ищу компанию (4 часа)</span>
        <input type="checkbox" v-model="isLookingForCompany" />
      </label>
      <input
        v-model="companyNote"
        maxlength="160"
        class="input-glass"
        style="margin-top: 10px;"
        placeholder="Короткая заметка: где катаешь и какой темп..."
      />
      <div class="actions">
        <button class="btn-primary" :disabled="companySaving" @click="saveLookingForCompany">
          {{ companySaving ? 'Сохранение...' : 'Обновить статус' }}
        </button>
        <span v-if="companySaved" class="ok-text"><Check :size="14" :stroke-width="1.85" /> Статус обновлён</span>
      </div>
    </div>

    <div class="settings-card glass-panel">
      <h3><Home :size="18" :stroke-width="1.85" /> Приватная домашняя зона</h3>
      <p class="hint">
        Защищает гараж от угона: на карте точные координаты дома смещаются на границу радиуса,
        а начало и конец GPX-треков рядом с домом автоматически обрезаются.
      </p>
      <label class="toggle-row" style="margin-top: 10px;">
        <span>Включить домашнюю зону</span>
        <input type="checkbox" v-model="privacyEnabled" />
      </label>
      <template v-if="privacyEnabled">
        <label class="field-label" style="margin-top: 12px;">Радиус зоны</label>
        <select v-model.number="privacyRadius" class="input-glass privacy-select">
          <option :value="500">500 м</option>
          <option :value="1000">1 км</option>
          <option :value="2000">2 км</option>
        </select>
        <p class="hint">
          {{ privacyLat != null && privacyLng != null
            ? `Точка дома: ${privacyLat.toFixed(5)}, ${privacyLng.toFixed(5)}`
            : 'Координаты дома ещё не заданы' }}
        </p>
        <div class="actions">
          <button class="btn-primary" :disabled="privacyCoordsLoading" @click="useCurrentGpsForPrivacy">
            <MapPin :size="15" :stroke-width="1.85" />
            {{ privacyCoordsLoading ? 'Определяем...' : 'Использовать текущее GPS-местоположение' }}
          </button>
        </div>
      </template>
      <div class="actions">
        <button class="btn-primary" :disabled="privacySaving" @click="savePrivacyZone">
          {{ privacySaving ? 'Сохранение...' : 'Сохранить домашнюю зону' }}
        </button>
        <span v-if="privacyMsg" class="ok-text"><Check :size="14" :stroke-width="1.85" /> {{ privacyMsg }}</span>
        <span v-if="privacyError" class="err-text"><AlertTriangle :size="14" :stroke-width="1.85" /> {{ privacyError }}</span>
      </div>
    </div>

    <div class="settings-card glass-panel">
      <h3><KeyRound :size="18" :stroke-width="1.85" /> Сменить пароль</h3>
      <label class="field-label" for="current-password">Текущий пароль</label>
      <input
        id="current-password"
        v-model="currentPassword"
        type="password"
        class="input-glass password-input"
        autocomplete="current-password"
        placeholder="Введите текущий пароль"
      />
      <label class="field-label" for="new-password" style="margin-top: 10px;">Новый пароль</label>
      <input
        id="new-password"
        v-model="newPassword"
        type="password"
        class="input-glass password-input"
        minlength="6"
        autocomplete="new-password"
        placeholder="Минимум 6 символов"
      />
      <label class="field-label" for="confirm-new-password" style="margin-top: 10px;">Повторите новый пароль</label>
      <input
        id="confirm-new-password"
        v-model="confirmNewPassword"
        type="password"
        class="input-glass password-input"
        minlength="6"
        autocomplete="new-password"
        placeholder="Ещё раз новый пароль"
      />
      <div class="actions">
        <button class="btn-primary" :disabled="passwordSaving || !currentPassword || newPassword.length < 6" @click="changePassword">
          {{ passwordSaving ? 'Сохраняем...' : 'Сменить пароль' }}
        </button>
        <span v-if="passwordMsg" class="ok-text"><Check :size="14" :stroke-width="1.85" /> {{ passwordMsg }}</span>
        <span v-if="passwordError" class="err-text"><AlertTriangle :size="14" :stroke-width="1.85" /> {{ passwordError }}</span>
      </div>
    </div>

    <div class="settings-card glass-panel">
      <h3><Link2 :size="18" :stroke-width="1.85" /> Способы входа и привязка аккаунтов</h3>
      <p class="hint">
        Привяжите несколько сервисов к одному профилю — так проще входить и не потерять гараж, друзей и треки.
      </p>
      <div class="linked-providers-list">
        <div
          v-for="method in authMethodCatalog"
          :key="method.id"
          class="linked-provider-row"
          :data-provider="method.id"
        >
          <div class="linked-provider-info">
            <span class="linked-provider-icon">
              <component :is="method.icon" :size="18" :stroke-width="1.85" />
            </span>
            <div class="linked-provider-text">
              <strong>{{ method.label }}</strong>
              <span v-if="linkedMethodSubtitle(method.id)" class="linked-provider-subtitle">
                {{ linkedMethodSubtitle(method.id) }}
              </span>
            </div>
          </div>

          <div class="linked-provider-actions">
            <template v-if="method.id === 'email'">
              <span class="provider-badge" :class="{ connected: linkedHasPassword }">
                {{ linkedHasPassword ? 'Привязано' : 'Не задан' }}
              </span>
            </template>
            <template v-else-if="hasLinkedMethod(method.id)">
              <span class="provider-badge connected">Привязано</span>
              <button
                type="button"
                class="btn-provider-unlink"
                :disabled="authLinkBusy === method.id || isLastLoginMethodWithoutPassword(method.id)"
                :title="isLastLoginMethodWithoutPassword(method.id) ? 'Нельзя отвязать последний способ входа' : ''"
                @click="unlinkLinkedProvider(method.id)"
              >
                {{ authLinkBusy === method.id ? '...' : 'Отвязать' }}
              </button>
            </template>
            <template v-else-if="isMethodAvailableOnServer(method.id)">
              <button
                type="button"
                class="btn-provider-link"
                :disabled="authLinkBusy === method.id"
                @click="linkExternalProvider(method.id)"
              >
                {{ authLinkBusy === method.id ? '...' : 'Привязать' }}
              </button>
            </template>
            <template v-else>
              <span class="provider-badge muted">Недоступно</span>
            </template>
          </div>
        </div>
      </div>
      <p class="hint linked-protect-hint">
        Если у аккаунта нет пароля, последний способ входа отвязать нельзя — сначала установите пароль.
      </p>
      <div v-if="authLinkMsg || authLinkError" class="actions">
        <span v-if="authLinkMsg" class="ok-text"><Check :size="14" :stroke-width="1.85" /> {{ authLinkMsg }}</span>
        <span v-if="authLinkError" class="err-text"><AlertTriangle :size="14" :stroke-width="1.85" /> {{ authLinkError }}</span>
      </div>
    </div>

    <div class="settings-card glass-panel">
      <h3><Send :size="18" :stroke-width="1.85" /> Telegram Mini App и уведомления бота</h3>
      <p class="hint">
        Статус бота:
        <strong>{{ tgEnabled ? (tgBotUsername ? `@${tgBotUsername}` : 'Подключён') : 'Бот пока не подключён' }}</strong>
      </p>
      <p class="hint">
        Привязка профиля:
        <strong>{{ tgLinked ? `Привязан${tgUsername ? ` (@${tgUsername})` : ''}` : 'Не привязан' }}</strong>
      </p>
      <label v-if="tgLinked" class="toggle-row" style="margin-top: 10px;">
        <span>Уведомления в Telegram (Ищу компанию, SOS, рейды)</span>
        <input type="checkbox" v-model="tgNotifications" :disabled="notificationsSaving" @change="saveTelegramNotifications" />
      </label>
      <div class="actions">
        <button v-if="inTelegram && !tgLinked" class="btn-primary" :disabled="tgLinking" @click="linkTelegram">
          {{ tgLinking ? 'Привязка...' : 'Привязать Telegram' }}
        </button>
        <a
          v-if="tgBotUsername"
          :href="`https://t.me/${tgBotUsername}`"
          target="_blank"
          rel="noopener"
          class="btn-link"
        >
          Открыть бота →
        </a>
        <span v-if="tgStatusMsg" class="ok-text"><Check :size="14" :stroke-width="1.85" /> {{ tgStatusMsg }}</span>
        <span v-if="tgErrorMsg" class="err-text"><AlertTriangle :size="14" :stroke-width="1.85" /> {{ tgErrorMsg }}</span>
      </div>
    </div>

    <div class="settings-card glass-panel">
      <h3><AlertTriangle :size="18" :stroke-width="1.85" /> Экстренная связь (Офлайн SOS SMS)</h3>
      <label class="field-label">Номер SMS-шлюза SOS</label>
      <input v-model="sosPhone" class="input-glass" placeholder="+79000000000" />
      <p class="hint">Формат офлайн-SMS:</p>
      <code class="sms-code">{{ previewSms() }}</code>
    </div>

    <div class="settings-card glass-panel">
      <h3><Server :size="18" :stroke-width="1.85" /> Подключение к серверу API (Capacitor / Mobile)</h3>
      <label class="field-label">Адрес сервера (оставьте пустым на вебе)</label>
      <input v-model="serverUrl" class="input-glass" placeholder="http://192.168.1.197:8080" />
      <p class="hint">На мобильных устройствах запросы /api, /hubs и /s3 идут на этот адрес.</p>
      <div class="actions">
        <button class="btn-primary" @click="saveConnectionSettings">Сохранить настройки</button>
        <span v-if="savedMsg" class="ok-text"><Check :size="14" :stroke-width="1.85" /> {{ savedMsg }}</span>
      </div>
    </div>

    <div class="settings-card glass-panel">
      <h3><Smartphone :size="18" :stroke-width="1.85" /> Приложение и документы</h3>
      <p class="hint">
        Офлайн-SMS SOS, карта, Live Tracking и бортжурнал — в мобильном приложении для Android
        или в Telegram Mini App. Всё 100% бесплатно, без подписок и рекламы.
      </p>
      <div class="actions">
        <router-link to="/download" class="btn-primary doc-link">
          <Smartphone :size="15" :stroke-width="1.85" /> Скачать приложение
        </router-link>
        <router-link to="/privacy" class="btn-link">Политика конфиденциальности</router-link>
      </div>
    </div>

    <div ref="donateCard" class="settings-card glass-panel donate-card">
      <h3><Heart :size="18" :stroke-width="1.85" /> Поддержать проект</h3>
      <p class="hint donate-text">
        PROHVAT.APP — на 100% бесплатный сервис: без подписок, платных тарифов и paywall.
        Все возможности открыты каждому райдеру. Если проект помогает находить компанию на покатушки,
        вы можете добровольно поддержать его развитие — это не даёт дополнительных функций и ни к чему не обязывает.
      </p>
      <div class="actions">
        <a
          v-if="DONATE_URL"
          :href="DONATE_URL"
          target="_blank"
          rel="noopener noreferrer"
          class="btn-primary donate-btn"
        >
          <Heart :size="15" :stroke-width="1.85" /> Поддержать разработку
        </a>
        <span v-else class="donate-stub">
          Реквизиты для добровольной поддержки скоро появятся здесь
        </span>
      </div>
    </div>
  </div>
</template>

<style scoped>
.settings-page {
  display: flex;
  flex-direction: column;
  gap: 16px;
}

.settings-card {
  padding: 20px;
}

.settings-card h2,
.settings-card h3 {
  display: flex;
  align-items: center;
  gap: 8px;
  margin: 0 0 12px 0;
}

.ok-text,
.err-text,
.linked-provider-icon {
  display: inline-flex;
  align-items: center;
}

.ok-text, .err-text { gap: 5px; }
.linked-provider-icon { justify-content: center; line-height: 0; }

.settings-card .btn-primary,
.settings-card .btn-link {
  display: inline-flex;
  align-items: center;
  gap: 7px;
}

.subtitle,
.hint {
  color: var(--text-muted);
  font-size: 0.88rem;
  margin-top: 8px;
}

.toggle-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  min-height: 44px;
  padding: 4px 0;
  cursor: pointer;
}

.toggle-row input[type="checkbox"] {
  -webkit-appearance: none;
  appearance: none;
  width: 50px;
  height: 44px;
  margin: 0;
  flex-shrink: 0;
  border: none;
  border-radius: 999px;
  cursor: pointer;
  background-image:
    radial-gradient(circle, #ffffff 0 8px, transparent 8.5px),
    linear-gradient(#2b3342, #2b3342);
  background-size: 18px 18px, calc(100% - 4px) 24px;
  background-position: 4px center, center;
  background-repeat: no-repeat;
  transition: background-position 0.2s ease;
}

.toggle-row input[type="checkbox"]:checked {
  background-image:
    radial-gradient(circle, #ffffff 0 8px, transparent 8.5px),
    linear-gradient(var(--accent-primary), var(--accent-primary));
  background-position: calc(100% - 4px) center, center;
}

.toggle-row input[type="checkbox"]:disabled {
  opacity: 0.55;
  cursor: wait;
}

.field-label {
  display: block;
  font-size: 0.85rem;
  color: var(--text-muted);
  margin-bottom: 6px;
}

.sms-code {
  display: block;
  margin-top: 6px;
  padding: 10px 12px;
  border-radius: 8px;
  background: rgba(0, 0, 0, 0.45);
  color: #7ee787;
  font-size: 0.78rem;
  word-break: break-all;
}

.password-input {
  width: 100%;
  box-sizing: border-box;
}

.linked-providers-list {
  display: flex;
  flex-direction: column;
  gap: 10px;
  margin-top: 14px;
}

.linked-provider-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  padding: 12px;
  border-radius: 10px;
  background: rgba(255, 255, 255, 0.03);
  border: 1px solid rgba(255, 255, 255, 0.08);
  box-sizing: border-box;
  min-width: 0;
}

.linked-provider-info {
  display: flex;
  align-items: center;
  gap: 10px;
  min-width: 0;
  flex: 1;
}

.linked-provider-icon {
  width: 30px;
  height: 30px;
  flex: 0 0 30px;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  border-radius: 8px;
  background: rgba(255, 255, 255, 0.06);
  font-size: 1rem;
}

.linked-provider-text {
  display: flex;
  flex-direction: column;
  min-width: 0;
  gap: 2px;
}

.linked-provider-text strong {
  font-size: 0.92rem;
}

.linked-provider-subtitle {
  color: var(--text-muted);
  font-size: 0.78rem;
  overflow-wrap: anywhere;
}

.linked-provider-actions {
  display: flex;
  align-items: center;
  justify-content: flex-end;
  gap: 8px;
  flex-wrap: wrap;
  flex-shrink: 0;
}

.provider-badge {
  display: inline-flex;
  align-items: center;
  padding: 5px 10px;
  border-radius: 999px;
  font-size: 0.78rem;
  font-weight: 700;
  color: var(--text-muted);
  background: rgba(255, 255, 255, 0.06);
  border: 1px solid rgba(255, 255, 255, 0.1);
  white-space: nowrap;
}

.provider-badge.connected {
  color: #86efac;
  background: rgba(18, 183, 106, 0.14);
  border-color: rgba(18, 183, 106, 0.35);
}

.provider-badge.muted {
  opacity: 0.65;
}

.btn-provider-link,
.btn-provider-unlink {
  padding: 7px 12px;
  min-height: 40px;
  border-radius: 8px;
  font-size: 0.82rem;
  font-weight: 700;
  cursor: pointer;
  white-space: nowrap;
  border: 1px solid transparent;
}

.btn-provider-link {
  background: var(--accent-primary);
  color: #0b0e13;
}

.btn-provider-unlink {
  background: rgba(217, 45, 32, 0.14);
  border-color: rgba(240, 68, 56, 0.35);
  color: #fda29b;
}

.btn-provider-link:disabled,
.btn-provider-unlink:disabled {
  opacity: 0.45;
  cursor: not-allowed;
}

.linked-protect-hint {
  font-size: 0.8rem;
}

.actions {
  display: flex;
  align-items: center;
  gap: 12px;
  margin-top: 14px;
  flex-wrap: wrap;
}

.ok-text {
  color: #30d158;
  font-size: 0.88rem;
  font-weight: 600;
}

.err-text {
  color: #fda29b;
  font-size: 0.85rem;
}

.btn-link {
  display: inline-flex;
  align-items: center;
  padding: 10px 14px;
  border-radius: 8px;
  background: rgba(36, 161, 222, 0.2);
  border: 1px solid #24a1de;
  color: #54c7ff;
  text-decoration: none;
  font-weight: 700;
  font-size: 0.85rem;
}

.donate-card {
  border-color: rgba(255, 90, 31, 0.28);
}

.doc-link {
  display: inline-flex;
  align-items: center;
  text-decoration: none;
  padding: 10px 16px;
  border-radius: 8px;
}

.privacy-select {
  width: 100%;
  box-sizing: border-box;
  margin-top: 4px;
}

@media (max-width: 768px) {
  .settings-page {
    gap: 12px;
  }

  .settings-card {
    padding: 16px;
  }

  .settings-card .btn-primary,
  .donate-btn {
    width: 100%;
    justify-content: center;
    min-height: 44px;
  }

  .input-glass,
  .btn-link,
  .doc-link,
  .btn-provider-link,
  .btn-provider-unlink {
    min-height: 44px;
  }

  .input-glass {
    box-sizing: border-box;
  }

  .actions {
    gap: 8px;
  }

  .privacy-select {
    width: 100%;
    min-width: 0;
  }

  .linked-provider-row {
    flex-wrap: wrap;
    align-items: flex-start;
  }

  .linked-provider-actions {
    width: 100%;
    justify-content: flex-start;
  }

  .linked-provider-actions .btn-provider-link,
  .linked-provider-actions .btn-provider-unlink {
    min-width: 0;
  }
}
</style>
