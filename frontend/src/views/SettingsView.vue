<script setup lang="ts">
import { ref, onMounted, nextTick } from 'vue'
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
import { buildOfflineSosSms } from '../services/native'
import { isTelegramMiniApp, linkCurrentAccountToTelegram } from '../services/telegram'

const authStore = useAuthStore()
const route = useRoute()
const donateCard = ref<HTMLElement | null>(null)
const isVisibleOnMap = ref(false)
const visibilitySaved = ref(false)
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

const nativeMode = isNativeApp()
const platform = getPlatformName()

const previewSms = () => {
  return buildOfflineSosSms(authStore.user?.userId || '11111111-1111-1111-1111-111111111111', 55.75580, 37.61730, 'STUCK')
}

onMounted(async () => {
  if (route.query.donate) {
    await nextTick()
    donateCard.value?.scrollIntoView({ behavior: 'smooth', block: 'center' })
  }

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
  tgStatusMsg.value = ''
  tgErrorMsg.value = ''
  try {
    await api.put('/telegram/notifications', { enabled: tgNotifications.value })
    tgStatusMsg.value = 'Настройки уведомлений сохранены'
    setTimeout(() => { tgStatusMsg.value = '' }, 2500)
  } catch {
    tgErrorMsg.value = 'Не удалось сохранить настройки Telegram'
  }
}

const linkTelegram = async () => {
  tgStatusMsg.value = ''
  tgErrorMsg.value = ''
  try {
    const username = await linkCurrentAccountToTelegram()
    tgLinked.value = true
    tgUsername.value = username
    tgNotifications.value = true
    tgStatusMsg.value = `Telegram привязан (@${username})`
  } catch (err: any) {
    tgErrorMsg.value = err.response?.data?.Error || err.message || 'Ошибка привязки Telegram'
  }
}

const toggleMapVisibility = async () => {
  visibilitySaved.value = false
  try {
    await api.put('/profile/visibility', { isVisible: isVisibleOnMap.value })
    visibilitySaved.value = true
    setTimeout(() => { visibilitySaved.value = false }, 2000)
  } catch {
    isVisibleOnMap.value = !isVisibleOnMap.value
  }
}

const saveLookingForCompany = async () => {
  companySaved.value = false
  try {
    const res = await api.put('/profile/looking-for-company', {
      isLookingForCompany: isLookingForCompany.value,
      note: isLookingForCompany.value ? companyNote.value.trim() : null
    })
    isLookingForCompany.value = !!res.data?.isLookingForCompany
    if (isLookingForCompany.value) isVisibleOnMap.value = true
    companySaved.value = true
    setTimeout(() => { companySaved.value = false }, 2500)
  } catch {
    // ignore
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
      <h2>⚙️ Настройки</h2>
      <p class="subtitle">Платформа: <strong>{{ nativeMode ? `Mobile (${platform})` : 'Web' }}</strong></p>
    </div>

    <div class="settings-card glass-panel">
      <h3>📍 Приватность и геолокация</h3>
      <label class="toggle-row">
        <span>Показывать меня на карте райдеров</span>
        <input type="checkbox" v-model="isVisibleOnMap" @change="toggleMapVisibility" />
      </label>
      <p v-if="visibilitySaved" class="ok-text">✓ Сохранено</p>
    </div>

    <div class="settings-card glass-panel">
      <h3>🤝 Ищу компанию на покатушку</h3>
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
        <button class="btn-primary" @click="saveLookingForCompany">Обновить статус</button>
        <span v-if="companySaved" class="ok-text">✓ Статус обновлён</span>
      </div>
    </div>

    <div class="settings-card glass-panel">
      <h3>✈️ Telegram Mini App и уведомления бота</h3>
      <p class="hint">
        Статус бота:
        <strong>{{ tgEnabled ? (tgBotUsername ? `@${tgBotUsername}` : 'Подключён') : 'Ожидает токен @BotFather' }}</strong>
      </p>
      <p class="hint">
        Привязка профиля:
        <strong>{{ tgLinked ? `Привязан${tgUsername ? ` (@${tgUsername})` : ''}` : 'Не привязан' }}</strong>
      </p>
      <label v-if="tgLinked" class="toggle-row" style="margin-top: 10px;">
        <span>Уведомления в Telegram (Ищу компанию, SOS, рейды)</span>
        <input type="checkbox" v-model="tgNotifications" @change="saveTelegramNotifications" />
      </label>
      <div class="actions">
        <button v-if="inTelegram && !tgLinked" class="btn-primary" @click="linkTelegram">
          Привязать Telegram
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
        <span v-if="tgStatusMsg" class="ok-text">✓ {{ tgStatusMsg }}</span>
        <span v-if="tgErrorMsg" class="err-text">⚠️ {{ tgErrorMsg }}</span>
      </div>
    </div>

    <div class="settings-card glass-panel">
      <h3>🚨 Экстренная связь (Офлайн SOS SMS)</h3>
      <label class="field-label">Номер SMS-шлюза SOS</label>
      <input v-model="sosPhone" class="input-glass" placeholder="+79000000000" />
      <p class="hint">Формат офлайн-SMS:</p>
      <code class="sms-code">{{ previewSms() }}</code>
    </div>

    <div class="settings-card glass-panel">
      <h3>📡 Подключение к серверу API (Capacitor / Mobile)</h3>
      <label class="field-label">Адрес сервера (оставьте пустым на вебе)</label>
      <input v-model="serverUrl" class="input-glass" placeholder="http://192.168.1.197:8080" />
      <p class="hint">На мобильных устройствах запросы /api, /hubs и /s3 идут на этот адрес.</p>
      <div class="actions">
        <button class="btn-primary" @click="saveConnectionSettings">Сохранить настройки</button>
        <span v-if="savedMsg" class="ok-text">✓ {{ savedMsg }}</span>
      </div>
    </div>

    <div ref="donateCard" class="settings-card glass-panel donate-card">
      <h3>❤️ Поддержать проект</h3>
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
          ❤️ Поддержать разработку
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
  margin: 0 0 12px 0;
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
  cursor: pointer;
}

.toggle-row input[type="checkbox"] {
  width: 20px;
  height: 20px;
  accent-color: var(--accent-primary);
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

.donate-text {
  line-height: 1.55;
}

.donate-btn {
  display: inline-flex;
  align-items: center;
  text-decoration: none;
  padding: 10px 16px;
  border-radius: 8px;
  background: var(--accent-primary);
  color: #0b0e13;
  font-weight: 800;
}

.donate-stub {
  display: inline-block;
  padding: 9px 14px;
  border-radius: 8px;
  border: 1px dashed rgba(255, 255, 255, 0.22);
  color: var(--text-muted);
  font-size: 0.85rem;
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
  }

  .actions {
    gap: 8px;
  }
}
</style>
