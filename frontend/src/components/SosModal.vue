<script setup lang="ts">
import { ref, computed, watch, onUnmounted } from 'vue'
import api from '../services/api'
import { friendlyApiError } from '../utils/errors'
import { useAuthStore } from '../stores/auth'
import { useLiveRideStore } from '../stores/liveRide'
import { getSosSmsPhone, setSosSmsPhone } from '../config/env'
import {
  buildOfflineSosSms,
  getBestPosition,
  isNetworkOnline,
  openSmsComposer
} from '../services/native'
import type { SosSignalItem } from '../stores/app'

const props = defineProps<{
  modelValue: boolean
  activeMySos: SosSignalItem | null
}>()

const emit = defineEmits<{
  (e: 'update:modelValue', value: boolean): void
  (e: 'sosCreated', signal: SosSignalItem): void
  (e: 'sosResolved', id: string): void
}>()

const authStore = useAuthStore()
const liveRideStore = useLiveRideStore()

const problemOptions = [
  { code: 'INJURY', icon: '🚑', label: 'Травма' },
  { code: 'STUCK', icon: '🌊', label: 'Застрял / Утопил' },
  { code: 'BREAKDOWN', icon: '🔧', label: 'Поломка' },
  { code: 'FUEL', icon: '⛽', label: 'Нет топлива' },
  { code: 'LOST', icon: '🧭', label: 'Потерялся' },
  { code: 'OTHER', icon: '⚠️', label: 'Другое' }
]

const selectedCode = ref('STUCK')
const details = ref('')
const lat = ref<number | null>(null)
const lng = ref<number | null>(null)
const fromCache = ref(false)
const gpsLoading = ref(false)
const gpsError = ref('')
const sending = ref(false)
const resolving = ref(false)
const sendError = ref('')
const showOfflineHighlight = ref(false)
const copied = ref(false)
const systemPhone = ref(getSosSmsPhone())

const smsText = computed(() => {
  const userId = authStore.user?.userId || ''
  const cLat = lat.value ?? 0
  const cLng = lng.value ?? 0
  return buildOfflineSosSms(userId, cLat, cLng, selectedCode.value)
})

const hasCoords = computed(() => lat.value !== null && lng.value !== null)

const refreshGps = async () => {
  gpsLoading.value = true
  gpsError.value = ''
  try {
    const pos = await getBestPosition(8000)
    lat.value = pos.latitude
    lng.value = pos.longitude
    fromCache.value = pos.fromCache
  } catch {
    gpsError.value = 'Не удалось получить координаты GPS. Включите геолокацию.'
  } finally {
    gpsLoading.value = false
  }
}

const syncSosConfig = async () => {
  try {
    const online = await isNetworkOnline()
    if (!online) return
    const res = await api.get('/sos/config')
    if (res.data?.systemPhoneNumber) {
      systemPhone.value = res.data.systemPhoneNumber
      setSosSmsPhone(res.data.systemPhoneNumber)
    }
  } catch {
    // keep cached phone
  }
}

const handleKeydown = (event: KeyboardEvent) => {
  if (event.key === 'Escape' && props.modelValue) {
    close()
  }
}

watch(
  () => props.modelValue,
  (isOpen) => {
    if (isOpen) {
      sendError.value = ''
      showOfflineHighlight.value = false
      copied.value = false
      systemPhone.value = getSosSmsPhone()
      document.body.style.overflow = 'hidden'
      refreshGps()
      syncSosConfig()
    } else {
      document.body.style.overflow = ''
    }
  }
)

onUnmounted(() => {
  window.removeEventListener('keydown', handleKeydown)
  if (props.modelValue) document.body.style.overflow = ''
})

window.addEventListener('keydown', handleKeydown)

const close = () => {
  emit('update:modelValue', false)
}

const sendOnlineSos = async () => {
  if (!authStore.isAuthenticated()) {
    sendError.value = 'Для онлайн-SOS нужно войти в аккаунт.'
    return
  }

  sendError.value = ''
  if (!hasCoords.value) {
    await refreshGps()
  }
  if (!hasCoords.value) {
    sendError.value = 'Нет координат GPS для отправки сигнала.'
    return
  }

  const online = await isNetworkOnline()
  if (!online) {
    sendError.value = 'Нет подключения к интернету. Используйте офлайн-SMS ниже.'
    showOfflineHighlight.value = true
    return
  }

  sending.value = true
  try {
    const label = problemOptions.find(p => p.code === selectedCode.value)?.label || 'Нужна помощь'
    const message = details.value.trim() || label
    const res = await api.post('/sos', {
      latitude: lat.value,
      longitude: lng.value,
      problemCode: selectedCode.value,
      message,
      rideId: liveRideStore.activeRideId || undefined
    })
    emit('sosCreated', res.data)
    details.value = ''
  } catch (err: any) {
    console.error('Failed to send SOS', err)
    sendError.value = friendlyApiError(err, 'Не удалось отправить сигнал через интернет. Используйте офлайн-SMS ниже.')
    showOfflineHighlight.value = true
  } finally {
    sending.value = false
  }
}

const resolveActiveSos = async () => {
  if (!props.activeMySos) return
  resolving.value = true
  sendError.value = ''
  try {
    await api.put(`/sos/${props.activeMySos.id}/resolve`)
    emit('sosResolved', props.activeMySos.id)
    close()
  } catch {
    sendError.value = 'Не удалось отменить сигнал SOS.'
  } finally {
    resolving.value = false
  }
}

const copySmsText = async () => {
  try {
    await navigator.clipboard.writeText(smsText.value)
    copied.value = true
    setTimeout(() => { copied.value = false }, 2000)
  } catch {
    // ignore clipboard errors
  }
}

const launchSms = () => {
  openSmsComposer(systemPhone.value, smsText.value)
}

const formatCoords = (a: number, b: number) => `${a.toFixed(5)}, ${b.toFixed(5)}`
</script>

<template>
  <teleport to="body">
    <div v-if="modelValue" class="sos-backdrop" @click.self="close">
      <div class="sos-modal glass-panel">
        <div class="sos-header">
          <div class="sos-title">
            <span class="sos-dot"></span>
            <h2>ЭКСТРЕННЫЙ SOS</h2>
          </div>
          <button class="close-btn" @click="close" aria-label="Закрыть">✕</button>
        </div>

        <!-- Active SOS View -->
        <div v-if="activeMySos" class="active-sos-box">
          <div class="active-pulse-badge">🚨 СИГНАЛ БЕДСТВИЯ АКТИВЕН</div>
          <p class="active-problem">{{ activeMySos.problemLabel }} — {{ activeMySos.message }}</p>
          <p class="active-coords">📍 {{ formatCoords(activeMySos.latitude, activeMySos.longitude) }}</p>
          <p class="active-time">
            Отправлен: {{ new Date(activeMySos.createdAt).toLocaleTimeString('ru-RU', { hour: '2-digit', minute: '2-digit' }) }}
            <span v-if="activeMySos.source === 'SMS'"> · через SMS</span>
          </p>

          <div v-if="sendError" class="sos-error">{{ sendError }}</div>

          <button class="btn-resolve" :disabled="resolving" @click="resolveActiveSos">
            {{ resolving ? 'Отменяем...' : '✅ Помощь пришла / Отменить SOS' }}
          </button>
        </div>

        <!-- New SOS Dispatch View -->
        <div v-else class="sos-body">
          <div v-if="liveRideStore.activeRideId" class="live-ride-alert-tag">
            📡 Активный рейд: «{{ liveRideStore.activeRideTitle }}» — оповестит всю колонну + райдеров в 15 км
          </div>
          <div class="gps-bar">
            <div class="gps-info">
              <span v-if="gpsLoading">📡 Определяем координаты...</span>
              <span v-else-if="hasCoords">
                📍 {{ formatCoords(lat!, lng!) }}
                <small v-if="fromCache" class="cache-tag">(из кэша)</small>
              </span>
              <span v-else class="gps-err-text">{{ gpsError || 'Координаты не получены' }}</span>
            </div>
            <button class="refresh-gps-btn" :disabled="gpsLoading" @click="refreshGps">
              🔄 GPS
            </button>
          </div>

          <div class="problem-grid">
            <button
              v-for="item in problemOptions"
              :key="item.code"
              class="problem-card"
              :class="{ active: selectedCode === item.code }"
              @click="selectedCode = item.code"
            >
              <span class="problem-icon">{{ item.icon }}</span>
              <span class="problem-label">{{ item.label }}</span>
            </button>
          </div>

          <input
            v-model="details"
            class="sos-input"
            type="text"
            maxlength="200"
            placeholder="Ориентир, что сломалось, нужен ли трос/аптечка..."
          />

          <div v-if="sendError" class="sos-error">{{ sendError }}</div>

          <button class="btn-send-sos" :disabled="sending" @click="sendOnlineSos">
            {{ sending ? 'ОТПРАВЛЯЕМ...' : '🚨 ОТПРАВИТЬ SOS (РАДИУС 15 КМ)' }}
          </button>

          <!-- Offline SMS Section -->
          <div class="offline-box" :class="{ highlight: showOfflineHighlight }">
            <div class="offline-header">
              <span>📡 Офлайн-режим (SMS без интернета)</span>
              <span class="offline-phone">{{ systemPhone }}</span>
            </div>
            <code class="sms-preview">{{ smsText }}</code>
            <div class="offline-actions">
              <button class="btn-offline-copy" @click="copySmsText">
                {{ copied ? '✓ Скопировано' : '📋 Копировать' }}
              </button>
              <button class="btn-offline-send" :disabled="!hasCoords" @click="launchSms">
                ✉️ Открыть SMS
              </button>
            </div>
          </div>
        </div>

        <p class="sos-disclaimer">
          PROHVAT оповещает райдеров рядом и не заменяет экстренную службу 112.
        </p>
      </div>
    </div>
  </teleport>
</template>

<style scoped>
.sos-backdrop {
  position: fixed;
  inset: 0;
  z-index: 3000;
  background: rgba(5, 7, 10, 0.86);
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 16px;
}

.sos-modal {
  width: 100%;
  max-width: 440px;
  max-height: 90vh;
  overflow-y: auto;
  padding: 20px;
  border: 1px solid rgba(240, 68, 56, 0.55);
  box-shadow: 0 12px 40px rgba(0, 0, 0, 0.65);
  background: #141820;
}

.sos-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-bottom: 16px;
}

.sos-title {
  display: flex;
  align-items: center;
  gap: 10px;
}

.sos-title h2 {
  margin: 0;
  font-size: 1.25rem;
  color: #ff5555;
  letter-spacing: 0.04em;
}

.sos-dot {
  width: 12px;
  height: 12px;
  border-radius: 50%;
  background: #ff3b30;
  box-shadow: 0 0 12px #ff3b30;
  animation: blink 1.1s infinite;
}

.close-btn {
  background: rgba(255, 255, 255, 0.08);
  border: none;
  color: #fff;
  width: 44px;
  height: 44px;
  border-radius: 50%;
  cursor: pointer;
  font-size: 1rem;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  flex-shrink: 0;
}

.live-ride-alert-tag {
  background: rgba(18, 183, 106, 0.16);
  border: 1px solid rgba(18, 183, 106, 0.45);
  color: #6ce9a6;
  border-radius: 10px;
  padding: 9px 12px;
  font-size: 0.8rem;
  font-weight: 700;
  margin-bottom: 12px;
}

.gps-bar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
  background: rgba(255, 255, 255, 0.05);
  border: 1px solid rgba(255, 255, 255, 0.08);
  border-radius: 10px;
  padding: 10px 12px;
  margin-bottom: 14px;
  font-size: 0.85rem;
}

.cache-tag {
  color: #ffbb33;
  margin-left: 4px;
}

.gps-err-text {
  color: #ff8080;
}

.refresh-gps-btn {
  background: rgba(255, 255, 255, 0.1);
  border: 1px solid rgba(255, 255, 255, 0.15);
  color: #fff;
  padding: 6px 10px;
  min-height: 44px;
  border-radius: 8px;
  cursor: pointer;
  font-size: 0.8rem;
  white-space: nowrap;
}

.problem-grid {
  display: grid;
  grid-template-columns: repeat(2, 1fr);
  gap: 10px;
  margin-bottom: 14px;
}

.problem-card {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 12px 10px;
  border-radius: 12px;
  border: 1px solid rgba(255, 255, 255, 0.12);
  background: rgba(255, 255, 255, 0.04);
  color: #fff;
  cursor: pointer;
  font-size: 0.9rem;
  font-weight: 600;
  transition: all 0.15s ease;
  text-align: left;
}

.problem-card.active {
  background: rgba(255, 59, 48, 0.25);
  border-color: #ff453a;
  box-shadow: 0 0 14px rgba(255, 59, 48, 0.3);
}

.problem-icon {
  font-size: 1.25rem;
}

.sos-input {
  width: 100%;
  padding: 12px 14px;
  border-radius: 10px;
  border: 1px solid rgba(255, 255, 255, 0.14);
  background: rgba(0, 0, 0, 0.35);
  color: #fff;
  font-size: 0.9rem;
  margin-bottom: 12px;
}

.sos-input:focus {
  outline: none;
  border-color: #ff453a;
}

.sos-error {
  background: rgba(255, 59, 48, 0.15);
  border: 1px solid rgba(255, 59, 48, 0.35);
  color: #ff8c86;
  padding: 10px 12px;
  border-radius: 8px;
  font-size: 0.85rem;
  margin-bottom: 12px;
}

.btn-send-sos {
  width: 100%;
  padding: 15px;
  border: none;
  border-radius: 12px;
  background: linear-gradient(135deg, #ff2d20, #d61a1a);
  color: #fff;
  font-size: 1rem;
  font-weight: 800;
  letter-spacing: 0.03em;
  cursor: pointer;
  box-shadow: 0 6px 24px rgba(255, 45, 32, 0.45);
  margin-bottom: 16px;
}

.btn-send-sos:disabled {
  opacity: 0.65;
  cursor: wait;
}

.offline-box {
  border-radius: 12px;
  padding: 12px;
  background: rgba(255, 255, 255, 0.04);
  border: 1px solid rgba(255, 255, 255, 0.1);
}

.offline-box.highlight {
  border-color: #ff9f0a;
  background: rgba(255, 159, 10, 0.12);
}

.offline-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 8px;
  font-size: 0.8rem;
  color: var(--text-muted);
  margin-bottom: 8px;
  flex-wrap: wrap;
}

.offline-phone {
  color: #ff9f0a;
  font-weight: 700;
}

.sms-preview {
  display: block;
  width: 100%;
  padding: 8px 10px;
  border-radius: 8px;
  background: rgba(0, 0, 0, 0.45);
  color: #7ee787;
  font-size: 0.78rem;
  word-break: break-all;
  margin-bottom: 10px;
}

.offline-actions {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 8px;
}

.btn-offline-copy,
.btn-offline-send {
  padding: 10px;
  min-height: 44px;
  border-radius: 8px;
  border: 1px solid rgba(255, 255, 255, 0.15);
  font-weight: 600;
  font-size: 0.85rem;
  cursor: pointer;
}

.btn-offline-copy {
  background: rgba(255, 255, 255, 0.08);
  color: #fff;
}

.btn-offline-send {
  background: #ff9f0a;
  color: #111;
  border-color: #ff9f0a;
}

.btn-offline-send:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.active-sos-box {
  text-align: center;
  padding: 10px 0;
}

.active-pulse-badge {
  display: inline-block;
  padding: 8px 14px;
  border-radius: 999px;
  background: rgba(255, 59, 48, 0.2);
  border: 1px solid #ff453a;
  color: #ff6961;
  font-weight: 800;
  font-size: 0.85rem;
  margin-bottom: 14px;
}

.active-problem {
  font-size: 1.05rem;
  font-weight: 700;
  margin-bottom: 8px;
}

.active-coords,
.active-time {
  font-size: 0.88rem;
  color: var(--text-muted);
  margin-bottom: 6px;
}

.btn-resolve {
  width: 100%;
  margin-top: 16px;
  padding: 14px;
  border: none;
  border-radius: 12px;
  background: #30d158;
  color: #0b190f;
  font-weight: 800;
  font-size: 0.98rem;
  cursor: pointer;
}

.sos-disclaimer {
  margin: 14px 0 0;
  padding-top: 12px;
  border-top: 1px solid rgba(255, 255, 255, 0.08);
  color: var(--text-muted);
  font-size: 0.75rem;
  text-align: center;
  line-height: 1.4;
}

@keyframes blink {
  0%, 100% { opacity: 1; transform: scale(1); }
  50% { opacity: 0.4; transform: scale(0.85); }
}
</style>
