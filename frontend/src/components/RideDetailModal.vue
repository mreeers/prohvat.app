<script setup lang="ts">
import { ref, onMounted, onUnmounted, computed, watch, nextTick } from 'vue'
import { useRouter, useRoute } from 'vue-router'
import api from '../services/api'
import { useAuthStore } from '../stores/auth'
import { useLiveRideStore } from '../stores/liveRide'
import { escapeHtml } from '../utils/html'
import CommentSection from './CommentSection.vue'
import { useToast } from 'vue-toastification'
import { resolveMediaUrl } from '../config/env'
import { friendlyApiError } from '../utils/errors'
import { complexityLabel, complexityToNumber } from '../utils/format'
import {
  X,
  Share2,
  Pencil,
  Trash2,
  Flag,
  AlertTriangle,
  Map as MapIcon,
  Users,
  MessageCircle,
  MapPin,
  Route,
  Satellite,
  Upload,
  Save,
  Droplets,
  Wind,
  CalendarDays,
  Gauge,
  UserRound,
  Bike,
  CheckCircle2,
  Radio,
  Eye,
  Rocket,
  Square,
  Settings,
  Crown,
  CloudSun,
  Cloud,
  CloudRain,
  Snowflake,
  CloudLightning,
  CloudFog,
  Sun
} from 'lucide-vue-next'

const props = defineProps<{
  ride: any
}>()

const emit = defineEmits(['close', 'joined', 'removed', 'left'])
const authStore = useAuthStore()
const liveRideStore = useLiveRideStore()
const router = useRouter()
const route = useRoute()
const toast = useToast()

const liveCountForRide = ref(0)

const activeTab = ref<'info' | 'members' | 'comments' | 'reviews'>('info')
const fullRide = ref<any>(null)
const loadingRide = ref(true)
const isMember = ref(false)

// Edit / delete / leave / share state
const editing = ref(false)
const savingEdit = ref(false)
const editError = ref('')
const editTitle = ref('')
const editDescription = ref('')
const editEventDate = ref('')
const editComplexity = ref(1)
const editMaxMembers = ref(10)
const deletingRide = ref(false)
const leavingRide = ref(false)
const sharing = ref(false)
const joining = ref(false)
const submittingReview = ref(false)
const liveBusy = ref(false)

// Weather at meeting point
const rideWeather = ref<null | {
  temp: number
  precipProb: number | null
  precipMm: number | null
  wind: number
  code: number
  time: string
}>(null)

const weatherIconComponent = (code: number) => {
  if (code === 0) return Sun
  if (code === 1 || code === 2) return CloudSun
  if (code === 3) return Cloud
  if (code === 45 || code === 48) return CloudFog
  if ((code >= 51 && code <= 57) || (code >= 61 && code <= 67) || (code >= 80 && code <= 82)) return CloudRain
  if ((code >= 71 && code <= 77) || (code >= 85 && code <= 86)) return Snowflake
  if (code >= 95) return CloudLightning
  return CloudSun
}

const fetchRideWeather = async () => {
  const ride = fullRide.value || props.ride
  const lat = Number(ride?.startLat)
  const lng = Number(ride?.startLng)
  const eventDate = new Date(ride?.eventDate)
  if (!Number.isFinite(lat) || !Number.isFinite(lng) || Number.isNaN(eventDate.getTime())) {
    rideWeather.value = null
    return
  }

  // Open-Meteo отдаёт прогноз только на ближайшие дни; для старых/далёких дат не шлём запрос
  const now = Date.now()
  const minTime = now - 5 * 24 * 60 * 60 * 1000
  const maxTime = now + 14 * 24 * 60 * 60 * 1000
  if (eventDate.getTime() < minTime || eventDate.getTime() > maxTime) {
    rideWeather.value = null
    return
  }

  const targetDate = eventDate.toISOString().slice(0, 10)
  const targetHour = `${targetDate}T${String(eventDate.getUTCHours()).padStart(2, '0')}:00`
  try {
    const res = await fetch(
      `https://api.open-meteo.com/v1/forecast?latitude=${lat}&longitude=${lng}` +
      `&hourly=temperature_2m,precipitation,precipitation_probability,weather_code,wind_speed_10m` +
      `&start_date=${targetDate}&end_date=${targetDate}&timezone=UTC`
    )
    if (!res.ok) throw new Error(`weather ${res.status}`)
    const data = await res.json()
    const times: string[] = data?.hourly?.time || []
    if (times.length === 0) throw new Error('no hourly data')

    let idx = times.findIndex(t => t === targetHour || t.startsWith(targetHour))
    if (idx < 0) {
      const targetMs = Date.parse(`${targetHour}:00Z`)
      let best = 0
      let bestDiff = Number.POSITIVE_INFINITY
      times.forEach((t, i) => {
        const parsed = Date.parse(t.endsWith('Z') ? t : `${t}Z`)
        if (!Number.isFinite(parsed)) return
        const diff = Math.abs(parsed - targetMs)
        if (diff < bestDiff) {
          bestDiff = diff
          best = i
        }
      })
      idx = best
    }

    const temp = Number(data.hourly.temperature_2m?.[idx])
    if (!Number.isFinite(temp)) throw new Error('no temperature')

    const precipProbRaw = data.hourly.precipitation_probability?.[idx]
    const precipMmRaw = data.hourly.precipitation?.[idx]
    const windRaw = Number(data.hourly.wind_speed_10m?.[idx])
    const codeRaw = Number(data.hourly.weather_code?.[idx])

    rideWeather.value = {
      temp,
      precipProb: precipProbRaw == null ? null : Number(precipProbRaw),
      precipMm: precipMmRaw == null ? null : Number(precipMmRaw),
      wind: Number.isFinite(windRaw) ? windRaw : 0,
      code: Number.isFinite(codeRaw) ? codeRaw : 0,
      time: times[idx]
    }
  } catch {
    rideWeather.value = null
  }
}

// Check-in at meeting point
const savingCheckIn = ref(false)
const checkInOptions = [
  { value: 'OnSite', label: 'Я на месте' },
  { value: 'Late10', label: 'Опаздываю на 10 мин' },
  { value: 'Late30', label: 'Опаздываю на 30 мин' }
]

const checkInLabel = (status: string) => {
  switch (status) {
    case 'OnSite': return 'На месте'
    case 'Late10': return 'Опаздывает на 10 мин'
    case 'Late30': return 'Опаздывает на 30 мин'
    default: return ''
  }
}

const canCheckIn = computed(() => authStore.isAuthenticated() && (isOrganizer.value || isMember.value))

const myCheckInStatus = computed(() => {
  const uid = authStore.user?.userId
  if (!uid) return 'None'
  const member = (fullRide.value?.members || []).find((m: any) => String(m.userId) === String(uid))
  return member?.checkInStatus || 'None'
})

// Content report
const showReport = ref(false)
const reportReason = ref('Спам')
const reportDetails = ref('')
const reportSubmitting = ref(false)
const reportError = ref('')
const reportReasons = ['Спам', 'Оскорбления или травля', 'Недостоверная информация', 'Опасный контент', 'Другое']

const openReport = () => {
  reportReason.value = reportReasons[0]
  reportDetails.value = ''
  reportError.value = ''
  showReport.value = !showReport.value
}

const submitRideReport = async () => {
  reportSubmitting.value = true
  reportError.value = ''
  try {
    await api.post('/social/reports', {
      targetType: 'Ride',
      targetId: currentRideId.value,
      reason: reportReason.value,
      details: reportDetails.value.trim() || null
    })
    showReport.value = false
    toast.success('Жалоба отправлена модераторам')
  } catch (err: any) {
    console.error('Failed to submit ride report', err)
    reportError.value = friendlyApiError(err, 'Не удалось отправить жалобу')
  } finally {
    reportSubmitting.value = false
  }
}

const currentRideId = computed(() => props.ride?.id || props.ride?.targetId || fullRide.value?.id || '')

const toLocalDateTimeInput = (value: any) => {
  const d = new Date(value)
  if (Number.isNaN(d.getTime())) return ''
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`
}

const startEdit = () => {
  const ride = fullRide.value || props.ride || {}
  editTitle.value = ride.title || ''
  editDescription.value = ride.description || ''
  editEventDate.value = toLocalDateTimeInput(ride.eventDate)
  editComplexity.value = complexityToNumber(ride.complexity)
  editMaxMembers.value = Number(ride.maxMembers) || 10
  editError.value = ''
  editing.value = true
}

const cancelEdit = () => {
  editing.value = false
  editError.value = ''
}

const saveEdit = async () => {
  if (!editTitle.value.trim()) {
    editError.value = 'Название покатушки не может быть пустым.'
    return
  }
  if (Number(editMaxMembers.value) < 1) {
    editError.value = 'Лимит участников должен быть не меньше 1.'
    return
  }
  savingEdit.value = true
  editError.value = ''
  try {
    const parsedDate = editEventDate.value ? new Date(editEventDate.value) : new Date()
    await api.put(`/rides/${currentRideId.value}`, {
      title: editTitle.value.trim(),
      description: editDescription.value.trim(),
      eventDate: parsedDate.toISOString(),
      complexity: Number(editComplexity.value),
      maxMembers: Number(editMaxMembers.value)
    })
    editing.value = false
    toast.success('Покатушка обновлена!')
    await fetchRideData()
  } catch (err: any) {
    console.error('Failed to update ride', err)
    editError.value = friendlyApiError(err, 'Не удалось обновить покатушку.')
  } finally {
    savingEdit.value = false
  }
}

const deleteRide = async () => {
  if (!window.confirm('Удалить покатушку? Участники, комментарии и обсуждение будут удалены. Это действие нельзя отменить.')) return
  deletingRide.value = true
  try {
    await api.delete(`/rides/${currentRideId.value}`)
    toast.success('Покатушка удалена')
    emit('removed', currentRideId.value)
  } catch (err: any) {
    console.error('Failed to delete ride', err)
    toast.error(friendlyApiError(err, 'Не удалось удалить покатушку.'))
  } finally {
    deletingRide.value = false
  }
}

const leaveRide = async () => {
  if (!window.confirm('Покинуть заезд? Вы больше не будете в списке участников.')) return
  leavingRide.value = true
  try {
    await api.post(`/rides/${currentRideId.value}/leave`, {})
    isMember.value = false
    toast.success('Вы покинули заезд')
    emit('left', currentRideId.value)
  } catch (err: any) {
    console.error('Failed to leave ride', err)
    toast.error(friendlyApiError(err, 'Не удалось покинуть заезд.'))
  } finally {
    leavingRide.value = false
  }
}

const checkInRide = async (status: string) => {
  if (!canCheckIn.value) return
  savingCheckIn.value = true
  try {
    await api.post(`/rides/${currentRideId.value}/checkin`, { status })
    toast.success(status === 'None' ? 'Чек-ин сброшен' : 'Статус на точке сбора обновлён')
    await fetchRideData()
  } catch (err: any) {
    console.error('Failed to check in', err)
    toast.error(friendlyApiError(err, 'Не удалось обновить чек-ин.'))
  } finally {
    savingCheckIn.value = false
  }
}

const shareRide = async () => {
  sharing.value = true
  try {
    const ride = fullRide.value || props.ride || {}
    const url = `${window.location.origin}/?rideId=${currentRideId.value}`
    const dateText = ride.eventDate ? formatDate(ride.eventDate) : ''
    const text = `${ride.title || 'Покатушка'}${dateText ? ` — ${dateText}` : ''}${ride.cityName ? ` (${ride.cityName})` : ''}\n${ride.description || ''}\nНайди компанию на покатушку в PROHVAT.APP: ${url}`
    if (typeof navigator !== 'undefined' && typeof navigator.share === 'function') {
      await navigator.share({ title: ride.title || 'PROHVAT.APP', text, url })
      toast.success('Приглашение отправлено')
    } else if (navigator.clipboard?.writeText) {
      await navigator.clipboard.writeText(text)
      toast.success('Текст-приглашение скопирован в буфер обмена')
    } else {
      throw new Error('clipboard unavailable')
    }
  } catch (err: any) {
    if (err?.name !== 'AbortError') {
      toast.error('Не удалось поделиться ссылкой')
    }
  } finally {
    sharing.value = false
  }
}

const reviews = ref<any[]>([])
const newReviewText = ref('')
const newReviewRating = ref(5)

const newStatus = ref(1)
const newReport = ref('')
const savingStatus = ref(false)

// GPX upload state
const gpxInputRef = ref<HTMLInputElement | null>(null)
const uploadingGpx = ref(false)

// Map state
const mapContainer = ref<HTMLElement | null>(null)
let modalMap: any = null
let gpxPolyline: any = null

const isOrganizer = computed(() => {
  if (!authStore.user || !props.ride) return false
  const orgId = fullRide.value?.organizerId || props.ride.organizerId || props.ride.authorId
  return authStore.user.userId === orgId
})

const fetchRideData = async () => {
  loadingRide.value = true
  try {
    const rideId = props.ride.id || props.ride.targetId
    const res = await api.get(`/rides/${rideId}`)
    fullRide.value = res.data
    isMember.value = res.data.isJoined || false
    newStatus.value = res.data.status || 1
    newReport.value = res.data.report || ''
    void fetchRideWeather()

    // Fetch reviews: отсутствие отзывов (404) — это нормальное пустое состояние
    try {
      const revRes = await api.get(`/social/reviews/${rideId}`)
      reviews.value = Array.isArray(revRes.data) ? revRes.data : []
    } catch (err: any) {
      if (err?.response?.status !== 404) {
        console.error('Failed to load reviews', err)
      }
      reviews.value = []
    }

    // Fetch live convoy count (members & organizer only)
    if (authStore.isAuthenticated() && (isMember.value || isOrganizer.value)) {
      try {
        const liveRes = await api.get(`/rides/${rideId}/live`)
        liveCountForRide.value = Array.isArray(liveRes.data) ? liveRes.data.length : 0
      } catch {
        liveCountForRide.value = 0
      }
    } else {
      liveCountForRide.value = 0
    }

    // Init or update map
    await nextTick()
    initOrUpdateMap()
  } catch (err) {
    console.error('Failed to load ride details', err)
    toast.error('Не удалось загрузить подробности покатушки')
  } finally {
    loadingRide.value = false
  }
}

const initOrUpdateMap = () => {
  const ymaps = (window as any).ymaps
  if (!ymaps) {
    if (!document.getElementById('ymaps-script')) {
      const script = document.createElement('script')
      script.id = 'ymaps-script'
      script.src = 'https://api-maps.yandex.ru/2.1/?apikey=7b6b1509-5a50-482a-a9e9-b5f795db2b29&lang=ru_RU'
      script.onload = () => ymaps?.ready(renderMap)
      document.head.appendChild(script)
    }
    return
  }
  ymaps.ready(renderMap)
}

const renderMap = () => {
  const ymaps = (window as any).ymaps
  if (!mapContainer.value || !ymaps) return

  const ride = fullRide.value || props.ride
  const startLat = ride.startLat || (ride.startPoint ? ride.startPoint.y : 56.8389)
  const startLng = ride.startLng || (ride.startPoint ? ride.startPoint.x : 60.6057)

  if (!modalMap) {
    modalMap = new ymaps.Map(mapContainer.value, {
      center: [startLat, startLng],
      zoom: 12,
      type: 'yandex#hybrid',
      controls: []
    })
  } else {
    modalMap.setCenter([startLat, startLng])
    modalMap.geoObjects.removeAll()
  }

  // Draw start marker
  const startMarker = new ymaps.Placemark([startLat, startLng], {
    balloonContentHeader: `<b>Старт: ${escapeHtml(ride.title)}</b>`,
    balloonContentBody: `Сбор участников здесь`
  }, {
    preset: 'islands#darkOrangeDotIcon'
  })
  modalMap.geoObjects.add(startMarker)

  // Check if we have track points
  let points: number[][] = []
  if (ride.trackPoints && ride.trackPoints.length > 0) {
    points = ride.trackPoints.map((pt: any) => [pt.lat, pt.lng])
  } else if (ride.gpxTrackPath && ride.gpxTrackPath.trim().startsWith('<')) {
    // Parse on client
    try {
      const parser = new DOMParser()
      const doc = parser.parseFromString(ride.gpxTrackPath, 'text/xml')
      const trkpts = doc.querySelectorAll('trkpt, wpt')
      trkpts.forEach(pt => {
        const lat = parseFloat(pt.getAttribute('lat') || '0')
        const lon = parseFloat(pt.getAttribute('lon') || '0')
        if (lat && lon) points.push([lat, lon])
      })
    } catch (e) {
      console.error('Error parsing GPX in modal', e)
    }
  }

  if (points.length > 0) {
    gpxPolyline = new ymaps.Polyline(points, {
      balloonContent: `Маршрут: ~${ride.totalDistanceKm || ''} км`
    }, {
      strokeColor: '#ff5a1f',
      strokeWidth: 5,
      strokeOpacity: 0.95
    })
    modalMap.geoObjects.add(gpxPolyline)

    // Finish marker
    const finishCoord = points[points.length - 1]
    const finishMarker = new ymaps.Placemark(finishCoord, {
      balloonContentHeader: '<b>Финиш маршрута</b>'
    }, {
      preset: 'islands#redFlagIcon'
    })
    modalMap.geoObjects.add(finishMarker)

    // Fit map view to track
    modalMap.setBounds(gpxPolyline.geometry.getBounds(), {
      checkZoomRange: true,
      zoomMargin: 30
    })
  }
}

const handleGpxUpload = async (e: Event) => {
  const input = e.target as HTMLInputElement
  if (!input.files || !input.files[0]) return
  const file = input.files[0]

  uploadingGpx.value = true
  try {
    const formData = new FormData()
    formData.append('file', file)

    const rideId = props.ride.id || props.ride.targetId
    const res = await api.post(`/rides/${rideId}/gpx`, formData, {
      headers: { 'Content-Type': 'multipart/form-data' }
    })

    toast.success(`GPX-трек успешно загружен! Длина: ${res.data.totalDistanceKm} км`)
    await fetchRideData()
  } catch (err) {
    console.error('Failed to upload GPX', err)
    toast.error('Не удалось загрузить GPX файл')
  } finally {
    uploadingGpx.value = false
    if (gpxInputRef.value) gpxInputRef.value.value = ''
  }
}

const joinRide = async () => {
  if (!authStore.isAuthenticated()) {
    toast.warning('Войдите, чтобы присоединиться к покатушке.')
    return
  }
  if (joining.value) return
  const rideId = props.ride.id || props.ride.targetId
  joining.value = true
  try {
    await api.post(`/rides/${rideId}/join`, {})
    isMember.value = true
    toast.success('Вы успешно присоединились к заезду!')
    emit('joined', rideId)
    await fetchRideData()
  } catch (e: any) {
    console.error('Failed to join ride', e)
    toast.error(friendlyApiError(e, 'Не удалось присоединиться к покатушке.'))
  } finally {
    joining.value = false
  }
}

const updateStatus = async () => {
  const rideId = props.ride.id || props.ride.targetId
  savingStatus.value = true
  try {
    await api.put(`/rides/${rideId}/status`, {
      status: newStatus.value,
      report: newReport.value
    })
    toast.success('Статус заезда успешно обновлен!')
    await fetchRideData()
  } catch (e: any) {
    toast.error('Ошибка при обновлении статуса')
  } finally {
    savingStatus.value = false
  }
}

const submitReview = async () => {
  if (!newReviewText.value.trim() || submittingReview.value) return
  const rideId = props.ride.id || props.ride.targetId
  submittingReview.value = true
  try {
    await api.post('/social/reviews', {
      targetId: rideId,
      text: newReviewText.value.trim(),
      rating: newReviewRating.value
    })
    newReviewText.value = ''
    toast.success('Отзыв опубликован!')
    await fetchRideData()
  } catch (e: any) {
    console.error('Failed to submit review', e)
    toast.error(friendlyApiError(e, 'Не удалось отправить отзыв'))
  } finally {
    submittingReview.value = false
  }
}

const isThisRideLive = computed(() => {
  const rideId = props.ride.id || props.ride.targetId
  return liveRideStore.activeRideId === rideId
})

const startOrWatchLive = async (broadcast: boolean) => {
  if (liveBusy.value) return
  liveBusy.value = true
  try {
    const ride = fullRide.value || props.ride
    const rideId = ride.id || ride.targetId
    await liveRideStore.startLiveRide(rideId, ride.title || 'Рейд', isOrganizer.value, broadcast)
    const startLat = ride.startLat || ride.startPoint?.y
    const startLng = ride.startLng || ride.startPoint?.x
    emit('close')
    await router.push({
      path: '/',
      query: startLat && startLng ? { lat: String(startLat), lng: String(startLng), zoom: '14' } : undefined
    })
  } catch (err: any) {
    console.error('Failed to start live tracking', err)
    toast.error(friendlyApiError(err, 'Не удалось запустить Live-трекинг'))
  } finally {
    liveBusy.value = false
  }
}

const loginRedirect = computed(() => ({
  path: '/auth/login',
  query: { redirect: route.fullPath || `/?rideId=${currentRideId.value}` }
}))

const handleModalKeydown = (event: KeyboardEvent) => {
  if (event.key === 'Escape') emit('close')
}

const openLiveMap = async () => {
  emit('close')
  await router.push('/')
}

const stopLiveNow = async () => {
  await liveRideStore.stopLiveRide(false)
  liveCountForRide.value = 0
  toast.info('Live Tracking остановлен')
}

const formatDate = (dateStr: string) => {
  if (!dateStr) return ''
  return new Date(dateStr).toLocaleString('ru-RU', {
    day: 'numeric',
    month: 'long',
    hour: '2-digit',
    minute: '2-digit',
    weekday: 'short'
  })
}

onMounted(() => {
  fetchRideData()
  window.addEventListener('keydown', handleModalKeydown)
  document.body.style.overflow = 'hidden'
})

onUnmounted(() => {
  window.removeEventListener('keydown', handleModalKeydown)
  document.body.style.overflow = ''
  if (modalMap) {
    modalMap.destroy()
    modalMap = null
  }
})

watch(activeTab, async (val) => {
  if (val === 'info') {
    await nextTick()
    if (modalMap) {
      modalMap.container.fitToViewport()
    } else {
      initOrUpdateMap()
    }
  }
})
</script>

<template>
  <div class="modal-backdrop" @click.self="emit('close')">
    <div class="modal-content glass-panel">
      <!-- Modal Header -->
      <div class="modal-header">
        <div class="header-left">
          <span class="ride-category-pill">{{ (fullRide || ride).categoryName || 'Покатушка' }}</span>
          <h2>{{ (fullRide || ride).title }}</h2>
        </div>
        <div class="header-right">
          <button class="btn-action-share header-share-btn" :disabled="sharing" @click="shareRide">
            <Share2 :size="18" :stroke-width="1.85" />
            <span>{{ sharing ? 'Готовим ссылку...' : 'Поделиться' }}</span>
          </button>
          <button class="close-btn" aria-label="Закрыть покатушку" @click="emit('close')">
            <X :size="22" :stroke-width="1.85" />
          </button>
        </div>
      </div>

      <!-- CRUD & moderation actions -->
      <div v-if="isOrganizer || isMember || authStore.isAuthenticated()" class="modal-actions-row">
        <template v-if="isOrganizer">
          <button class="btn-action-edit" :disabled="editing" @click="startEdit">
            <Pencil :size="16" :stroke-width="1.85" />
            Редактировать
          </button>
          <button class="btn-action-danger" :disabled="deletingRide" @click="deleteRide">
            <Trash2 :size="16" :stroke-width="1.85" />
            {{ deletingRide ? 'Удаляем...' : 'Удалить' }}
          </button>
        </template>
        <template v-else-if="isMember">
          <button class="btn-action-danger" :disabled="leavingRide" @click="leaveRide">
            {{ leavingRide ? 'Покидаем...' : 'Покинуть заезд' }}
          </button>
        </template>
        <button
          v-if="authStore.isAuthenticated() && !isOrganizer"
          class="btn-action-report"
          @click="openReport"
        >
          <Flag :size="16" :stroke-width="1.85" />
          Пожаловаться
        </button>
      </div>

      <!-- Report Panel -->
      <div v-if="showReport" class="report-panel glass-panel">
        <label class="edit-field">
          <span>Причина жалобы</span>
          <select v-model="reportReason" class="input-select" :disabled="reportSubmitting">
            <option v-for="reason in reportReasons" :key="reason" :value="reason">{{ reason }}</option>
          </select>
        </label>
        <label class="edit-field">
          <span>Подробности (необязательно)</span>
          <textarea
            v-model="reportDetails"
            maxlength="500"
            class="input-textarea"
            :disabled="reportSubmitting"
            placeholder="Опишите нарушение правил..."
          ></textarea>
        </label>
        <p v-if="reportError" class="edit-error"><AlertTriangle :size="15" :stroke-width="1.85" /> {{ reportError }}</p>
        <div class="edit-actions">
          <button class="btn-cancel-edit" :disabled="reportSubmitting" @click="showReport = false">Отмена</button>
          <button class="btn-save-edit" :disabled="reportSubmitting" @click="submitRideReport">
            {{ reportSubmitting ? 'Отправка...' : 'Отправить жалобу' }}
          </button>
        </div>
      </div>

      <!-- Navigation Tabs -->
      <div class="modal-tabs">
        <button :class="{ active: activeTab === 'info' }" @click="activeTab = 'info'">
          <MapIcon :size="16" :stroke-width="1.85" />
          Маршрут и Инфо
        </button>
        <button :class="{ active: activeTab === 'members' }" @click="activeTab = 'members'">
          <Users :size="16" :stroke-width="1.85" />
          Участники ({{ (fullRide?.members?.length || ride.membersCount || 1) }})
        </button>
        <button :class="{ active: activeTab === 'comments' }" @click="activeTab = 'comments'">
          <MessageCircle :size="16" :stroke-width="1.85" />
          Комментарии
        </button>
        <button :class="{ active: activeTab === 'reviews' }" @click="activeTab = 'reviews'">
          <Star :size="16" :stroke-width="1.85" />
          Отзывы ({{ reviews.length }})
        </button>
      </div>

      <div class="modal-body">
        <!-- TAB 1: Route & Info -->
        <div v-show="activeTab === 'info'" class="tab-pane">
          <!-- Interactive Map with GPX Track -->
          <div class="map-wrapper">
            <div ref="mapContainer" class="ride-map-container"></div>
            <div v-if="fullRide?.totalDistanceKm" class="distance-tag">
              <Route :size="15" :stroke-width="1.85" />
              Длина трека: <strong>{{ fullRide.totalDistanceKm }} км</strong>
            </div>
          </div>

          <!-- Organizer GPX Track Upload Box -->
          <div v-if="isOrganizer" class="organizer-gpx-box glass-panel">
            <div class="gpx-box-info">
              <strong><Satellite :size="16" :stroke-width="1.85" /> GPX-трек маршрута</strong>
              <span v-if="fullRide?.totalDistanceKm" class="gpx-status">
                Загружен трек на {{ fullRide.totalDistanceKm }} км
              </span>
              <span v-else class="gpx-status empty">
                Маршрут не прикреплен. Загрузите .gpx файл трека.
              </span>
            </div>
            <div>
              <input
                ref="gpxInputRef"
                type="file"
                accept=".gpx"
                class="hidden-file"
                @change="handleGpxUpload"
              />
              <button
                type="button"
                class="btn-upload-gpx"
                :disabled="uploadingGpx"
                @click="gpxInputRef?.click()"
              >
                <Upload :size="15" :stroke-width="1.85" />
                {{ uploadingGpx ? 'Загрузка...' : 'Загрузить .gpx' }}
              </button>
            </div>
          </div>

          <!-- Edit Form (Organizer) -->
          <div v-if="editing" class="edit-panel glass-panel">
            <h4><Pencil :size="16" :stroke-width="1.85" /> Редактирование покатушки</h4>
            <label class="edit-field">
              <span>Название</span>
              <input v-model="editTitle" class="input-textarea edit-input" maxlength="120" :disabled="savingEdit" placeholder="Название покатушки" />
            </label>
            <label class="edit-field">
              <span>Описание</span>
              <textarea v-model="editDescription" class="input-textarea" :disabled="savingEdit" placeholder="План заезда, сбор, требования к технике..."></textarea>
            </label>
            <div class="edit-grid">
              <label class="edit-field">
                <span>Дата и время сбора</span>
                <input v-model="editEventDate" type="datetime-local" class="input-select" :disabled="savingEdit" />
              </label>
              <label class="edit-field">
                <span>Сложность</span>
                <select v-model.number="editComplexity" class="input-select" :disabled="savingEdit">
                  <option :value="1">Лёгкая</option>
                  <option :value="2">Средняя</option>
                  <option :value="3">Сложная</option>
                </select>
              </label>
              <label class="edit-field">
                <span>Лимит участников</span>
                <input v-model.number="editMaxMembers" type="number" min="1" max="100" class="input-select" :disabled="savingEdit" />
              </label>
            </div>
            <p v-if="editError" class="edit-error"><AlertTriangle :size="15" :stroke-width="1.85" /> {{ editError }}</p>
            <div class="edit-actions">
              <button class="btn-cancel-edit" :disabled="savingEdit" @click="cancelEdit">Отмена</button>
              <button class="btn-save-edit" :disabled="savingEdit" @click="saveEdit">
                <Save :size="15" :stroke-width="1.85" />
                {{ savingEdit ? 'Сохранение...' : 'Сохранить' }}
              </button>
            </div>
          </div>

          <!-- Weather at meeting point -->
          <div v-if="rideWeather" class="weather-widget glass-panel">
            <div class="weather-main">
              <span class="weather-icon">
                <component :is="weatherIconComponent(rideWeather.code)" :size="28" :stroke-width="1.85" />
              </span>
              <div class="weather-temp-block">
                <strong class="weather-temp">{{ Math.round(rideWeather.temp) }}°C</strong>
                <span class="weather-caption">Погода на время старта</span>
              </div>
            </div>
            <div class="weather-metrics">
              <span class="weather-metric">
                <Droplets :size="15" :stroke-width="1.85" />
                {{ rideWeather.precipProb != null ? `${Math.round(rideWeather.precipProb)}%` : '—' }}<template v-if="rideWeather.precipMm != null && rideWeather.precipMm > 0"> · {{ rideWeather.precipMm.toFixed(1) }} мм</template>
              </span>
              <span class="weather-metric">
                <Wind :size="15" :stroke-width="1.85" />
                {{ rideWeather.wind.toFixed(1) }} м/с
              </span>
            </div>
          </div>

          <!-- Details Grid -->
          <div v-show="!editing" class="details-grid">
            <div class="detail-card glass-panel">
              <span class="detail-label">Дата и время сбора</span>
              <span class="detail-val"><CalendarDays :size="17" :stroke-width="1.85" /> {{ formatDate((fullRide || ride).eventDate) }}</span>
            </div>
            <div class="detail-card glass-panel">
              <span class="detail-label">Сложность прохвата</span>
              <span class="detail-val complexity-text">
                <Gauge :size="17" :stroke-width="1.85" /> {{ complexityLabel((fullRide || ride).complexity) }}
              </span>
            </div>
            <div class="detail-card glass-panel">
              <span class="detail-label">Организатор</span>
              <router-link
                v-if="(fullRide || ride).organizerUsername"
                :to="`/profile/${(fullRide || ride).organizerUsername}`"
                class="detail-val org-link"
              >
                <UserRound :size="17" :stroke-width="1.85" /> {{ (fullRide || ride).organizerName || `@${(fullRide || ride).organizerUsername}` }}
              </router-link>
              <span v-else class="detail-val"><UserRound :size="17" :stroke-width="1.85" /> Организатор</span>
            </div>
            <div class="detail-card glass-panel">
              <span class="detail-label">Город / Локация</span>
              <span class="detail-val"><MapPin :size="17" :stroke-width="1.85" /> {{ (fullRide || ride).cityName || 'По координатам' }}</span>
            </div>
          </div>

          <!-- Description -->
          <div class="description-block glass-panel">
            <h4>План заезда и требования:</h4>
            <p>{{ (fullRide || ride).description || 'Описание отсутствует.' }}</p>
          </div>

          <!-- Join CTA -->
          <div class="join-action-box" v-if="!isOrganizer">
            <template v-if="!authStore.isAuthenticated()">
              <router-link :to="loginRedirect" class="btn-join-primary guest-join-link">
                <Bike :size="18" :stroke-width="1.85" /> Войти, чтобы присоединиться
              </router-link>
            </template>
            <template v-else-if="!isMember">
              <button
                class="btn-join-primary"
                :disabled="joining"
                @click="joinRide"
              >
                <Bike :size="18" :stroke-width="1.85" />
                {{ joining ? 'Присоединяем...' : 'Присоединиться к покатушке' }}
              </button>
            </template>
            <div v-else class="joined-badge">
              <CheckCircle2 :size="18" :stroke-width="1.85" /> Вы в списке участников этого заезда!
            </div>
          </div>

          <!-- Check-in at meeting point -->
          <div v-if="canCheckIn" class="checkin-panel glass-panel">
            <div class="checkin-head">
              <h4><MapPin :size="16" :stroke-width="1.85" /> Чек-ин на точке сбора</h4>
              <span v-if="myCheckInStatus !== 'None'" class="checkin-current">{{ checkInLabel(myCheckInStatus) }}</span>
            </div>
            <p class="checkin-hint">Отметьтесь, когда приедете на старт — остальные участники увидят ваш статус в списке.</p>
            <div class="checkin-actions">
              <button
                v-for="opt in checkInOptions"
                :key="opt.value"
                type="button"
                class="checkin-btn"
                :class="{ active: myCheckInStatus === opt.value, late: opt.value !== 'OnSite' }"
                :disabled="savingCheckIn"
                @click="checkInRide(opt.value)"
              >
                {{ opt.label }}
              </button>
              <button
                v-if="myCheckInStatus !== 'None'"
                type="button"
                class="checkin-btn clear"
                :disabled="savingCheckIn"
                @click="checkInRide('None')"
              >
                Сбросить
              </button>
            </div>
          </div>

          <!-- Live Tracking Convoy Panel -->
          <div class="live-convoy-panel glass-panel">
            <div class="live-convoy-info">
              <span class="live-dot-badge" :class="{ active: liveCountForRide > 0 || isThisRideLive }">
                <Radio :size="15" :stroke-width="1.85" />
                {{ (liveCountForRide > 0 || isThisRideLive) ? `LIVE: ${Math.max(liveCountForRide, liveRideStore.liveCount)} в пути` : 'Live Tracking колонны' }}
              </span>
              <span class="live-convoy-hint">
                Живые GPS-координаты участников рейда, скорость, трек и автообновление позиции для SOS.
              </span>
            </div>
            <div class="live-convoy-actions">
              <template v-if="isThisRideLive">
                <button class="btn-live-primary" @click="openLiveMap">
                  <MapIcon :size="15" :stroke-width="1.85" /> Открыть карту
                </button>
                <button class="btn-live-stop" @click="stopLiveNow">
                  <Square :size="14" :stroke-width="1.85" /> Стоп
                </button>
              </template>
              <template v-else>
                <button v-if="authStore.isAuthenticated()" class="btn-live-primary" :disabled="liveBusy" @click="startOrWatchLive(true)">
                  <Rocket :size="15" :stroke-width="1.85" />
                  {{ liveBusy ? 'Запуск...' : 'Выехать в Live' }}
                </button>
                <button class="btn-live-watch" :disabled="liveBusy" @click="startOrWatchLive(false)">
                  <Eye :size="15" :stroke-width="1.85" /> Наблюдать
                </button>
              </template>
            </div>
          </div>

          <!-- Organizer Status Control -->
          <div v-if="isOrganizer" class="organizer-controls glass-panel">
            <h4><Settings :size="16" :stroke-width="1.85" /> Управление статусом заезда</h4>
            <div class="status-row">
              <select v-model="newStatus" class="input-select">
                <option :value="1">Запланирована</option>
                <option :value="4">В пути (Live)</option>
                <option :value="2">Завершена успешно</option>
                <option :value="3">Отменена</option>
              </select>
              <button class="btn-save-status" :disabled="savingStatus" @click="updateStatus">
                {{ savingStatus ? 'Сохранение...' : 'Обновить статус' }}
              </button>
            </div>
            <div v-if="newStatus === 2 || newStatus === 3" class="report-textarea-wrap">
              <textarea
                v-model="newReport"
                placeholder="Итоговый отчет о заезде или причина отмены..."
                class="input-textarea"
              ></textarea>
            </div>
          </div>
        </div>

        <!-- TAB 2: Members -->
        <div v-show="activeTab === 'members'" class="tab-pane">
          <div v-if="!fullRide?.members || fullRide.members.length === 0" class="empty-list">
            <p>Пока нет подтвержденных участников.</p>
          </div>
          <div v-else class="members-grid">
            <div
              v-for="member in fullRide.members"
              :key="member.userId"
              class="member-card glass-panel"
            >
              <img
                v-if="member.avatarUrl"
                :src="resolveMediaUrl(member.avatarUrl)"
                class="member-avatar"
                :alt="member.name || member.username || 'Участник'"
                @error="member.avatarUrl = ''"
              />
              <div v-else class="avatar-placeholder">
                {{ (member.name || member.username || 'R').charAt(0).toUpperCase() }}
              </div>
              <div class="member-info">
                <router-link :to="`/profile/${member.username}`" class="member-name">
                  {{ member.name || member.username }}
                </router-link>
                <span class="member-role">
                  <template v-if="member.userId === (fullRide.organizerId || ride.organizerId)">
                    <Crown :size="13" :stroke-width="1.85" /> Организатор
                  </template>
                  <template v-else>Райдер</template>
                </span>
                <span
                  v-if="member.checkInStatus && member.checkInStatus !== 'None'"
                  class="member-checkin-badge"
                  :class="`checkin-${member.checkInStatus}`"
                >
                  {{ checkInLabel(member.checkInStatus) }}
                </span>
              </div>
            </div>
          </div>
        </div>

        <!-- TAB 3: Comments -->
        <div v-show="activeTab === 'comments'" class="tab-pane">
          <CommentSection :targetType="3" :targetId="props.ride.id || props.ride.targetId" />
        </div>

        <!-- TAB 4: Reviews -->
        <div v-show="activeTab === 'reviews'" class="tab-pane">
          <div v-if="authStore.isAuthenticated()" class="add-review-box glass-panel">
            <h4>Оставить отзыв о покатушке</h4>
            <div class="rating-select">
              <span>Оценка:</span>
              <select v-model.number="newReviewRating" class="input-select-sm">
                  <option :value="5">5 звёзд</option>
                  <option :value="4">4 звезды</option>
                  <option :value="3">3 звезды</option>
                  <option :value="2">2 звезды</option>
                  <option :value="1">1 звезда</option>
              </select>
            </div>
            <textarea
              v-model="newReviewText"
              placeholder="Как прошел заезд? Сложность трассы, организация..."
              class="input-textarea"
            ></textarea>
            <button class="btn-primary-sm" :disabled="submittingReview || !newReviewText.trim()" @click="submitReview">
              {{ submittingReview ? 'Отправка...' : 'Отправить отзыв' }}
            </button>
          </div>

          <div class="reviews-list">
            <div v-if="reviews.length === 0" class="empty-list">
              Отзывов пока нет. Будьте первым!
            </div>
            <div v-for="rev in reviews" :key="rev.id" class="review-card glass-panel">
              <div class="review-header">
                <strong>{{ rev.authorName || 'Райдер' }}</strong>
                <span class="rev-stars"><Star :size="14" :stroke-width="1.85" /> {{ rev.rating }}/5</span>
              </div>
              <p class="rev-text">{{ rev.text }}</p>
            </div>
          </div>
        </div>
      </div>
    </div>
  </div>
</template>

<style scoped>
.live-convoy-panel {
  display: flex;
  flex-direction: column;
  gap: 10px;
  padding: 14px;
  margin: 14px 0;
  border: 1px solid rgba(18, 183, 106, 0.35);
  background: rgba(18, 183, 106, 0.08);
}

.live-convoy-info {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.live-dot-badge {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  font-size: 0.85rem;
  font-weight: 700;
  color: #6ce9a6;
}

.live-convoy-hint {
  font-size: 0.8rem;
  color: var(--text-muted);
}

.live-convoy-actions {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
}

.btn-live-primary {
  background: #12b76a;
  color: #062115;
  border: none;
  border-radius: 9px;
  padding: 9px 14px;
  font-weight: 800;
  font-size: 0.85rem;
  cursor: pointer;
}

.btn-live-watch {
  background: #1c222e;
  color: #fff;
  border: 1px solid rgba(255, 255, 255, 0.16);
  border-radius: 9px;
  padding: 9px 14px;
  font-weight: 700;
  font-size: 0.85rem;
  cursor: pointer;
}

.btn-live-stop {
  background: #d92d20;
  color: #fff;
  border: none;
  border-radius: 9px;
  padding: 9px 14px;
  font-weight: 800;
  font-size: 0.85rem;
  cursor: pointer;
}

.modal-backdrop {
  position: fixed;
  top: 0;
  left: 0;
  width: 100vw;
  height: 100vh;
  background: rgba(0, 0, 0, 0.75);
  z-index: 1500;
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 20px;
  box-sizing: border-box;
}

@media (max-width: 768px) {
  .modal-backdrop {
    padding: 0;
    align-items: flex-end;
  }

  .modal-content {
    max-width: 100%;
    max-height: calc(100dvh - 40px);
    height: auto;
    border-radius: 22px 22px 0 0;
    border-bottom: none;
    padding-bottom: env(safe-area-inset-bottom);
  }

  .modal-tabs {
    overflow-x: auto;
    scrollbar-width: none;
    white-space: nowrap;
  }

  .modal-tabs::-webkit-scrollbar { display: none; }

  .modal-tabs button {
    flex: 0 0 auto;
    min-height: 44px;
    padding: 10px 12px;
    font-size: 0.82rem;
  }

  .close-btn {
    min-width: 44px;
    min-height: 44px;
  }

  .btn-action-share,
  .btn-action-edit,
  .btn-action-danger,
  .btn-action-report,
  .btn-join-primary,
  .btn-live-primary,
  .btn-live-watch,
  .btn-live-stop,
  .btn-save-status,
  .checkin-btn {
    min-height: 44px;
  }

  .modal-actions-row {
    padding: 10px 14px;
    gap: 6px;
  }

  .btn-action-share,
  .btn-action-edit,
  .btn-action-danger {
    padding: 7px 10px;
    font-size: 0.78rem;
  }

  .modal-header {
    padding: 14px 16px;
  }

  .modal-tabs {
    padding: 0 8px;
  }

  .modal-body {
    padding: 16px;
  }

  .edit-grid {
    grid-template-columns: 1fr;
  }
}

.modal-content {
  width: 100%;
  max-width: 820px;
  max-height: 90vh;
  background: #161622;
  border: 1px solid rgba(255, 255, 255, 0.1);
  border-radius: 20px;
  display: flex;
  flex-direction: column;
  overflow: hidden;
  box-shadow: 0 20px 50px rgba(0, 0, 0, 0.6);
  color: #fff;
}

.modal-header {
  padding: 18px 22px;
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 14px;
  border-bottom: 1px solid rgba(255, 255, 255, 0.08);
}

.header-right {
  display: flex;
  align-items: center;
  gap: 8px;
  flex-shrink: 0;
}

.header-left {
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.ride-category-pill {
  font-size: 0.75rem;
  background: color-mix(in srgb, var(--accent-primary) 18%, transparent);
  color: var(--accent-primary);
  padding: 3px 10px;
  border-radius: 20px;
  width: fit-content;
  font-weight: 600;
}

.header-left h2 {
  margin: 0;
  font-size: 1.4rem;
  color: #fff;
}

.close-btn {
  background: rgba(255, 255, 255, 0.04);
  border: 1px solid rgba(255, 255, 255, 0.1);
  color: #aaa;
  cursor: pointer;
  transition: all 0.2s;
  min-width: 44px;
  min-height: 44px;
  border-radius: 10px;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  flex-shrink: 0;
}

.close-btn:hover { color: #fff; background: rgba(255, 255, 255, 0.1); }

.modal-tabs {
  display: flex;
  background: rgba(0, 0, 0, 0.25);
  border-bottom: 1px solid rgba(255, 255, 255, 0.08);
  padding: 0 16px;
  gap: 6px;
  overflow-x: auto;
  scrollbar-width: none;
  white-space: nowrap;
  flex-shrink: 0;
}

.modal-tabs::-webkit-scrollbar { display: none; }

.modal-tabs button {
  display: inline-flex;
  align-items: center;
  gap: 7px;
  background: transparent;
  border: none;
  color: #999;
  padding: 12px 18px;
  font-size: 0.9rem;
  cursor: pointer;
  border-bottom: 2px solid transparent;
  transition: all 0.2s;
  flex: 0 0 auto;
  min-height: 44px;
}

.modal-tabs button:hover {
  color: #ddd;
}

.modal-tabs button.active {
  color: var(--accent-primary);
  border-bottom-color: var(--accent-primary);
  font-weight: 600;
}

.modal-body {
  padding: 22px 24px;
  overflow-y: auto;
  flex: 1;
  min-height: 0;
  overscroll-behavior: contain;
}

.report-textarea-wrap { margin-top: 8px; }

.guest-join-link {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  text-decoration: none;
  width: 100%;
  box-sizing: border-box;
}

.btn-join-primary:disabled,
.btn-primary-sm:disabled,
.btn-live-primary:disabled,
.btn-live-watch:disabled {
  opacity: 0.55;
  cursor: not-allowed;
}

.modal-actions-row {
  display: flex;
  flex-wrap: wrap;
  justify-content: flex-end;
  gap: 8px;
  padding: 12px 24px;
  border-bottom: 1px solid rgba(255, 255, 255, 0.08);
}

.btn-action-share,
.btn-action-edit,
.btn-action-danger,
.btn-action-report {
  display: inline-flex;
  align-items: center;
  gap: 7px;
  border-radius: 10px;
  padding: 9px 14px;
  min-height: 40px;
  font-weight: 700;
  font-size: 0.82rem;
  cursor: pointer;
  border: 1px solid rgba(255, 255, 255, 0.14);
  background: #1c222e;
  color: #fff;
}

.header-share-btn {
  background: rgba(255, 255, 255, 0.05);
  border-color: rgba(255, 255, 255, 0.11);
  color: #dce3ea;
}

.header-share-btn:hover:not(:disabled) {
  background: rgba(255, 255, 255, 0.1);
  color: #fff;
}

.btn-action-edit {
  border-color: color-mix(in srgb, var(--accent-primary) 45%, transparent);
  color: var(--accent-primary);
}

.btn-action-danger,
.btn-action-report {
  gap: 7px;
}

.btn-action-danger {
  background: rgba(217, 45, 32, 0.14);
  border-color: rgba(217, 45, 32, 0.5);
  color: #fda29b;
}

.btn-action-share:disabled,
.btn-action-edit:disabled,
.btn-action-danger:disabled {
  opacity: 0.6;
  cursor: not-allowed;
}

.edit-panel {
  display: flex;
  flex-direction: column;
  gap: 12px;
  padding: 16px;
}

.edit-panel h4 {
  margin: 0;
  color: var(--accent-primary);
}

.edit-field {
  display: flex;
  flex-direction: column;
  gap: 6px;
  font-size: 0.82rem;
  color: var(--text-muted);
}

.edit-input {
  min-height: 44px;
}

.edit-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(160px, 1fr));
  gap: 12px;
}

.edit-error {
  margin: 0;
  color: #fda29b;
  font-size: 0.85rem;
}

.edit-actions {
  display: flex;
  justify-content: flex-end;
  gap: 10px;
  flex-wrap: wrap;
}

.btn-cancel-edit,
.btn-save-edit {
  border-radius: 9px;
  padding: 9px 16px;
  font-weight: 700;
  cursor: pointer;
}

.btn-cancel-edit {
  background: #1c222e;
  color: #fff;
  border: 1px solid rgba(255, 255, 255, 0.14);
}

.btn-save-edit {
  background: var(--accent-primary);
  color: #0b0e13;
  border: none;
}

.tab-pane {
  display: flex;
  flex-direction: column;
  gap: 18px;
  min-height: 420px;
}

.map-wrapper {
  position: relative;
  width: 100%;
  height: 280px;
  border-radius: 14px;
  overflow: hidden;
  border: 1px solid rgba(255, 255, 255, 0.1);
}

.ride-map-container {
  position: relative;
  width: 100%;
  height: 100%;
  filter: brightness(0.82) contrast(1.04) saturate(0.82);
}

.ride-map-container::after {
  content: '';
  position: absolute;
  inset: 0;
  pointer-events: none;
  z-index: 40;
  box-shadow: inset 0 0 0 1px rgba(255, 255, 255, 0.12);
  background: linear-gradient(to bottom, rgba(0,0,0,.22), transparent 24%, transparent 76%, rgba(0,0,0,.3));
}

.distance-tag {
  position: absolute;
  bottom: 12px;
  right: 12px;
  display: inline-flex;
  align-items: center;
  gap: 7px;
  background: rgba(0, 0, 0, 0.85);
  backdrop-filter: blur(6px);
  padding: 6px 14px;
  border-radius: 20px;
  font-size: 0.85rem;
  color: var(--accent-primary);
  border: 1px solid color-mix(in srgb, var(--accent-primary) 40%, transparent);
  z-index: 100;
}

.organizer-gpx-box {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 14px 18px;
  border-radius: 12px;
  background: color-mix(in srgb, var(--accent-primary) 9%, transparent);
  border: 1px solid color-mix(in srgb, var(--accent-primary) 25%, transparent);
}

.gpx-box-info {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.gpx-status {
  font-size: 0.82rem;
  color: #4caf50;
}

.gpx-status.empty {
  color: #bbb;
}

.hidden-file {
  display: none;
}

.btn-upload-gpx {
  display: inline-flex;
  align-items: center;
  gap: 7px;
  padding: 9px 14px;
  background: var(--accent-primary);
  border: none;
  border-radius: 9px;
  color: #11151d;
  font-weight: 700;
  cursor: pointer;
  font-size: 0.85rem;
}

.btn-upload-gpx:hover {
  filter: brightness(1.08);
}

.details-grid {
  display: grid;
  grid-template-columns: repeat(2, 1fr);
  gap: 12px;
}

.detail-card {
  padding: 12px 14px;
  border-radius: 10px;
  background: rgba(255, 255, 255, 0.03);
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.detail-label {
  font-size: 0.78rem;
  color: #888;
}

.detail-val {
  display: inline-flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 7px;
  font-size: 0.95rem;
  font-weight: 600;
  color: #fff;
}

.org-link {
  color: var(--accent-primary);
  text-decoration: none;
}

.org-link:hover {
  text-decoration: underline;
}

.description-block {
  padding: 16px;
  border-radius: 12px;
  background: rgba(255, 255, 255, 0.03);
}

.description-block h4 {
  margin: 0 0 8px;
  font-size: 0.95rem;
  color: #bbb;
}

.description-block p {
  margin: 0;
  font-size: 0.92rem;
  line-height: 1.5;
  color: #eee;
}

.join-action-box {
  display: flex;
  justify-content: center;
  margin: 6px 0;
}

.btn-join-primary,
.btn-live-primary,
.btn-live-watch,
.btn-live-stop {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 7px;
}

.btn-join-primary {
  width: 100%;
  padding: 14px;
  background: var(--accent-primary);
  border: none;
  border-radius: 12px;
  color: #11151d;
  font-size: 1.1rem;
  font-weight: 700;
  cursor: pointer;
  box-shadow: 0 4px 16px color-mix(in srgb, var(--accent-primary) 35%, transparent);
  transition: all 0.2s;
}

.btn-join-primary:hover {
  transform: translateY(-2px);
  box-shadow: 0 6px 20px color-mix(in srgb, var(--accent-primary) 45%, transparent);
}

.joined-badge {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  width: 100%;
  text-align: center;
  padding: 12px;
  background: rgba(76, 175, 80, 0.15);
  border: 1px solid rgba(76, 175, 80, 0.35);
  color: #4caf50;
  border-radius: 12px;
  font-weight: 600;
}

.organizer-controls {
  padding: 16px;
  border-radius: 12px;
  background: rgba(255, 255, 255, 0.03);
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.organizer-controls h4 {
  margin: 0;
  font-size: 0.95rem;
  color: #ddd;
}

.status-row {
  display: flex;
  gap: 12px;
}

.input-select {
  flex: 1;
  padding: 10px;
  background: rgba(0, 0, 0, 0.4);
  border: 1px solid rgba(255, 255, 255, 0.15);
  border-radius: 8px;
  color: #fff;
}

.input-textarea {
  width: 100%;
  min-height: 80px;
  padding: 10px;
  background: rgba(0, 0, 0, 0.4);
  border: 1px solid rgba(255, 255, 255, 0.15);
  border-radius: 8px;
  color: #fff;
  font-size: 0.88rem;
  resize: vertical;
}

.btn-save-status {
  padding: 8px 18px;
  background: rgba(255, 255, 255, 0.1);
  border: 1px solid rgba(255, 255, 255, 0.2);
  border-radius: 8px;
  color: #fff;
  cursor: pointer;
}

.members-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(220px, 1fr));
  gap: 12px;
}

.member-card {
  padding: 12px;
  border-radius: 12px;
  background: rgba(255, 255, 255, 0.03);
  display: flex;
  align-items: center;
  gap: 12px;
}

.member-avatar {
  width: 44px;
  height: 44px;
  border-radius: 50%;
  object-fit: cover;
}

.avatar-placeholder {
  width: 44px;
  height: 44px;
  border-radius: 50%;
  background: color-mix(in srgb, var(--accent-primary) 20%, transparent);
  color: var(--accent-primary);
  font-weight: 700;
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 1.1rem;
}

.member-info {
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.member-name {
  color: #fff;
  font-weight: 600;
  text-decoration: none;
  font-size: 0.92rem;
}

.member-name:hover {
  color: var(--accent-primary);
}

.member-role {
  font-size: 0.78rem;
  color: #888;
}

.add-review-box {
  padding: 16px;
  border-radius: 12px;
  background: rgba(255, 255, 255, 0.03);
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.rating-select {
  display: flex;
  align-items: center;
  gap: 10px;
  font-size: 0.9rem;
}

.input-select-sm {
  padding: 6px 10px;
  background: rgba(0, 0, 0, 0.4);
  border: 1px solid rgba(255, 255, 255, 0.15);
  border-radius: 6px;
  color: #fff;
}

.btn-primary-sm {
  align-self: flex-start;
  padding: 9px 18px;
  background: var(--accent-primary);
  border: none;
  border-radius: 9px;
  color: #11151d;
  font-weight: 700;
  cursor: pointer;
}

.reviews-list {
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.review-card {
  padding: 14px;
  border-radius: 10px;
  background: rgba(255, 255, 255, 0.03);
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.review-header {
  display: flex;
  justify-content: space-between;
  font-size: 0.9rem;
}

.rev-stars {
  color: #ffc107;
}

.rev-text {
  margin: 0;
  font-size: 0.88rem;
  color: #ccc;
}

.empty-list {
  text-align: center;
  padding: 30px 0;
  color: #777;
  font-size: 0.95rem;
}
.weather-widget {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
  padding: 12px 14px;
  border-radius: 12px;
  border: 1px solid rgba(0, 200, 255, 0.25);
  background: rgba(0, 200, 255, 0.06);
}

.weather-main {
  display: flex;
  align-items: center;
  gap: 10px;
}

.weather-icon {
  line-height: 0;
  display: inline-flex;
}

.weather-temp-block {
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.weather-temp {
  font-size: 1.15rem;
  font-weight: 800;
  color: #fff;
}

.weather-caption {
  font-size: 0.75rem;
  color: var(--text-muted);
}

.weather-metrics {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}

.weather-metric {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  padding: 5px 9px;
  border-radius: 8px;
  background: #1c222e;
  border: 1px solid rgba(255, 255, 255, 0.1);
  font-size: 0.78rem;
  font-weight: 600;
  color: #d0d5dd;
}

.checkin-panel {
  display: flex;
  flex-direction: column;
  gap: 10px;
  padding: 14px;
  border-radius: 12px;
  border: 1px solid rgba(18, 183, 106, 0.3);
  background: rgba(18, 183, 106, 0.06);
}

.checkin-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
  flex-wrap: wrap;
}

.checkin-head h4 {
  margin: 0;
  font-size: 0.95rem;
  color: #6ce9a6;
}

.checkin-current {
  padding: 4px 9px;
  border-radius: 999px;
  background: rgba(18, 183, 106, 0.18);
  border: 1px solid rgba(18, 183, 106, 0.4);
  color: #6ce9a6;
  font-size: 0.75rem;
  font-weight: 700;
}

.checkin-hint {
  margin: 0;
  font-size: 0.8rem;
  color: var(--text-muted);
}

.checkin-actions {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}

.checkin-btn {
  padding: 8px 11px;
  border-radius: 9px;
  border: 1px solid rgba(255, 255, 255, 0.14);
  background: #1c222e;
  color: #fff;
  font-size: 0.78rem;
  font-weight: 700;
  cursor: pointer;
}

.checkin-btn.late {
  border-color: rgba(247, 144, 9, 0.4);
  color: #fec84b;
}

.checkin-btn.active {
  background: rgba(18, 183, 106, 0.2);
  border-color: #12b76a;
  color: #6ce9a6;
}

.checkin-btn.late.active {
  background: rgba(247, 144, 9, 0.16);
  border-color: #f79009;
  color: #fec84b;
}

.checkin-btn.clear {
  color: #fda29b;
  border-color: rgba(240, 68, 56, 0.4);
}

.checkin-btn:disabled {
  opacity: 0.6;
  cursor: not-allowed;
}

.btn-action-report {
  border-radius: 9px;
  padding: 8px 14px;
  font-weight: 700;
  font-size: 0.82rem;
  cursor: pointer;
  border: 1px solid rgba(247, 144, 9, 0.45);
  background: rgba(247, 144, 9, 0.12);
  color: #fec84b;
}

.report-panel {
  display: flex;
  flex-direction: column;
  gap: 10px;
  padding: 14px 24px;
  border-bottom: 1px solid rgba(255, 255, 255, 0.08);
  background: #10141c;
}

@media (max-width: 768px) {
  .report-panel {
    padding: 12px 16px;
  }
}

.member-checkin-badge {
  display: inline-block;
  margin-top: 4px;
  padding: 2px 8px;
  border-radius: 999px;
  font-size: 0.72rem;
  font-weight: 700;
  background: rgba(18, 183, 106, 0.16);
  border: 1px solid rgba(18, 183, 106, 0.4);
  color: #6ce9a6;
}

.member-checkin-badge.checkin-Late10,
.member-checkin-badge.checkin-Late30 {
  background: rgba(247, 144, 9, 0.14);
  border-color: rgba(247, 144, 9, 0.4);
  color: #fec84b;
}

@media (max-width: 768px) {
  .weather-widget {
    align-items: flex-start;
  }

  .checkin-actions {
    flex-direction: column;
  }

  .checkin-btn {
    width: 100%;
  }
}

@media (max-width: 480px) {
  .details-grid {
    grid-template-columns: 1fr;
  }

  .tab-pane {
    min-height: 360px;
  }
}
</style>
