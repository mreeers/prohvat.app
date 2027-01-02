<script setup lang="ts">
import { onMounted, onUnmounted, ref, computed, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useToast } from 'vue-toastification'
import api from '../services/api'
import { useAuthStore } from '../stores/auth'
import { useAppStore, type SosSignalItem } from '../stores/app'
import { useLiveRideStore, type LiveRiderPosition } from '../stores/liveRide'
import { signalRService } from '../services/signalr'
import { resolveMediaUrl } from '../config/env'
import { getBestPosition } from '../services/native'
import { escapeHtml, sanitizeUrl } from '../utils/html'
import { friendlyApiError } from '../utils/errors'
import RideDetailModal from './RideDetailModal.vue'
import {
  MapPin,
  ChevronDown,
  ChevronUp,
  ChevronRight,
  Sun,
  Snowflake,
  Plus,
  Minus,
  Layers,
  LocateFixed,
  Handshake,
  Zap,
  CalendarDays,
  Bike,
  Trash2,
  AlertTriangle,
  ShieldAlert,
  Navigation,
  Users,
  Gauge,
  Route,
  Save,
  Square,
  X,
  Check
} from 'lucide-vue-next'

const props = defineProps<{
  season: 'enduro' | 'snowmobile'
}>()

const mapContainer = ref<HTMLElement | null>(null)
let map: any = null
let ymaps: any = null
const authStore = useAuthStore()
const appStore = useAppStore()
const liveRideStore = useLiveRideStore()
const route = useRoute()
const router = useRouter()
const toast = useToast()

// Fallback center (Moscow) — replaced by saved city, GPS or /api/location/cities
let currentLat = 55.7558
let currentLng = 37.6173

const STORAGE_MAP_LOCATION = 'prohvat_map_location_v1'

type MapCity = { id?: string; name: string; centerLat: number; centerLng: number }

const rides = ref<any[]>([])
const spots = ref<any[]>([])
const activeRiders = ref<any[]>([])
const selectedRide = ref<any | null>(null)
const gpsBusy = ref(false)

// City picker
const selectedCity = ref<MapCity | null>(null)
const showCityPicker = ref(false)
const citySearch = ref('')
const cityResults = ref<any[]>([])
const citiesLoading = ref(false)
let citySearchTimer: ReturnType<typeof setTimeout> | null = null

// Map controls (тёмные плавающие кнопки)
type MapLayerId = 'yandex#map' | 'yandex#satellite' | 'yandex#hybrid'
const mapLayer = ref<MapLayerId>('yandex#hybrid')
const showLayerMenu = ref(false)
const layerOptions: { id: MapLayerId; label: string }[] = [
  { id: 'yandex#map', label: 'Схема' },
  { id: 'yandex#satellite', label: 'Спутник' },
  { id: 'yandex#hybrid', label: 'Гибрид' }
]
const zoomIn = () => {
  if (!map) return
  map.setZoom(map.getZoom() + 1, { duration: 150 })
}
const zoomOut = () => {
  if (!map) return
  map.setZoom(Math.max(1, map.getZoom() - 1), { duration: 150 })
}
const toggleLayerMenu = () => {
  showLayerMenu.value = !showLayerMenu.value
}
const setMapLayer = (layer: MapLayerId) => {
  mapLayer.value = layer
  showLayerMenu.value = false
  if (map) map.setType(layer)
}
const locateMe = () => {
  showLayerMenu.value = false
  void centerOnMyGps()
}

// Map filters
const rideDateFilter = ref<'all' | 'today' | 'weekend'>('all')
const rideComplexityFilter = ref<'all' | 1 | 2 | 3>('all')
const onlyLookingCompany = ref(false)

const isSameLocalDay = (a: Date, b: Date) =>
  a.getFullYear() === b.getFullYear() && a.getMonth() === b.getMonth() && a.getDate() === b.getDate()

const filteredRides = computed(() => {
  const now = new Date()
  return rides.value.filter((ride: any) => {
    const date = new Date(ride.eventDate)
    if (Number.isNaN(date.getTime())) return true
    if (rideDateFilter.value === 'today' && !isSameLocalDay(date, now)) return false
    if (rideDateFilter.value === 'weekend' && date.getDay() !== 0 && date.getDay() !== 6) return false
    if (rideComplexityFilter.value !== 'all' && Number(ride.complexity) !== rideComplexityFilter.value) return false
    return true
  })
})

const visibleActiveRiders = computed(() =>
  onlyLookingCompany.value
    ? activeRiders.value.filter((r: any) => !!r.isLookingForCompany)
    : activeRiders.value
)

const readStoredMapLocation = (): { lat: number; lng: number; city?: MapCity | null } | null => {
  try {
    const raw = localStorage.getItem(STORAGE_MAP_LOCATION)
    if (!raw) return null
    const parsed = JSON.parse(raw)
    const lat = Number(parsed?.lat)
    const lng = Number(parsed?.lng)
    if (!Number.isFinite(lat) || !Number.isFinite(lng)) return null
    const c = parsed?.city
    const city = c && Number.isFinite(Number(c.centerLat)) && Number.isFinite(Number(c.centerLng))
      ? { id: c.id, name: String(c.name || 'Город'), centerLat: Number(c.centerLat), centerLng: Number(c.centerLng) }
      : null
    return { lat, lng, city }
  } catch {
    return null
  }
}

const saveMapLocation = (lat: number, lng: number, city: MapCity | null = null) => {
  try {
    localStorage.setItem(STORAGE_MAP_LOCATION, JSON.stringify({ lat, lng, city }))
  } catch {
    // ignore storage failures
  }
}

const loadCities = async (search = '') => {
  citiesLoading.value = true
  try {
    const res = await api.get('/location/cities', {
      params: search.trim() ? { search: search.trim() } : {}
    })
    cityResults.value = res.data || []
  } catch {
    cityResults.value = []
  } finally {
    citiesLoading.value = false
  }
}

const openCityPicker = () => {
  showCityPicker.value = !showCityPicker.value
  showCompanyPopover.value = false
  showCreateForm.value = false
  showQuickRide.value = false
  if (showCityPicker.value) {
    citySearch.value = ''
    void loadCities('')
  }
}

watch(citySearch, (value) => {
  if (!showCityPicker.value) return
  if (citySearchTimer) clearTimeout(citySearchTimer)
  citySearchTimer = setTimeout(() => {
    void loadCities(value)
  }, 250)
})

const selectCity = async (city: any) => {
  const centerLat = Number(city?.centerLat)
  const centerLng = Number(city?.centerLng)
  if (!Number.isFinite(centerLat) || !Number.isFinite(centerLng)) return
  const normalized: MapCity = {
    id: city.id,
    name: city.name || 'Город',
    centerLat,
    centerLng
  }
  selectedCity.value = normalized
  currentLat = centerLat
  currentLng = centerLng
  saveMapLocation(currentLat, currentLng, normalized)
  showCityPicker.value = false
  if (map) {
    map.setCenter([currentLat, currentLng], 10, { duration: 250 })
    await fetchEvents(map.getBounds())
  }
}

const centerOnMyGpsAndClosePicker = async () => {
  showCityPicker.value = false
  await centerOnMyGps()
}

// «Ищу компанию» state
const isLookingForCompany = ref(false)
const companyNote = ref('')
const showCompanyPopover = ref(false)
const savingCompany = ref(false)
const nearbyCompanyMatches = ref<any[]>([])
const showCompanyBanner = ref(false)
const joiningUserId = ref<string | null>(null)

const lookingCount = computed(() =>
  activeRiders.value.filter(r => r.isLookingForCompany).length
)

// Tactical Bottom Sheet State
const sheetExpanded = ref(false)
const activeTab = ref<'rides' | 'spots' | 'riders' | 'sos'>('rides')
let touchStartY = 0

// Create Spot Form State
const showCreateForm = ref(false)
const createLat = ref(0)
const createLng = ref(0)
const newTitle = ref('')
const newDesc = ref('')
const newComplexity = ref(1)
const newSeason = ref(1) // 1=Summer, 2=Winter, 3=AllSeason
const createError = ref('')

// Quick Ride («Быстрый выезд») State
const showQuickRide = ref(false)
const quickLat = ref(currentLat)
const quickLng = ref(currentLng)
const quickStart = ref('1h')
const quickComplexity = ref(2)
const quickTitle = ref('')
const quickError = ref('')
const quickSubmitting = ref(false)
const quickCategories = ref<any[]>([])
const quickStartOptions = [
  { id: '30m', label: 'Через 30 мин' },
  { id: '1h', label: 'Через 1 час' },
  { id: '2h', label: 'Через 2 часа' },
  { id: 'today19', label: 'Сегодня 19:00' }
]
const quickComplexityOptions = [
  { value: 1, label: 'Лёгкая' },
  { value: 2, label: 'Средняя' },
  { value: 3, label: 'Сложная' }
]

const complexityColors: Record<number, string> = {
  1: '#12b76a',
  2: '#73b839',
  3: '#f79009',
  4: '#f04438',
  5: '#b42318'
}

const complexityLabels: Record<number, string> = {
  1: 'Лёгкая',
  2: 'Средняя',
  3: 'Сложная',
  4: 'Очень сложная',
  5: 'Экстремальная'
}

// Мягкое приглашение войти для гостя
const guestPromptMessage = ref('')
const requireAuth = (message: string) => {
  guestPromptMessage.value = message
}
const goToLogin = () => {
  guestPromptMessage.value = ''
  router.push({ path: '/auth/login', query: { redirect: route.fullPath || '/' } })
}

const setSeason = (season: 'enduro' | 'snowmobile') => {
  appStore.currentSeason = season
}

const toggleSheet = () => {
  sheetExpanded.value = !sheetExpanded.value
}

const onSheetTouchStart = (e: TouchEvent) => {
  touchStartY = e.touches[0]?.clientY ?? 0
}

const onSheetTouchEnd = (e: TouchEvent) => {
  const endY = e.changedTouches[0]?.clientY ?? 0
  const delta = touchStartY - endY
  if (delta > 30) sheetExpanded.value = true
  if (delta < -30) sheetExpanded.value = false
}

const focusOnMap = (lat: number, lng: number, zoom = 14) => {
  if (!map) return
  map.setCenter([lat, lng], zoom, { duration: 250 })
  sheetExpanded.value = false
}

const openRideItem = (ride: any) => {
  if (map && ride.startLat && ride.startLng) {
    map.setCenter([ride.startLat, ride.startLng], 13, { duration: 250 })
  }
  selectedRide.value = ride
}

let lastOpenedQueryRideId: string | null = null
const openRideFromQuery = async () => {
  const raw = route.query.rideId
  const rideId = typeof raw === 'string' ? raw : (Array.isArray(raw) ? String(raw[0] || '') : '')
  if (!rideId) {
    lastOpenedQueryRideId = null
    return
  }
  if (lastOpenedQueryRideId === rideId && selectedRide.value) return

  const existing = rides.value.find((r: any) => String(r.id) === rideId)
  if (existing) {
    lastOpenedQueryRideId = rideId
    openRideItem(existing)
    return
  }

  try {
    const res = await api.get(`/rides/${rideId}`)
    if (!res.data) return
    lastOpenedQueryRideId = rideId
    selectedRide.value = res.data
    const lat = res.data.startLat
    const lng = res.data.startLng
    if (map && lat && lng) map.setCenter([lat, lng], 13, { duration: 250 })
  } catch {
    lastOpenedQueryRideId = rideId
    toast.error('Покатушка не найдена или была удалена')
  }
}

const centerOnMyGps = async () => {
  gpsBusy.value = true
  try {
    const pos = await getBestPosition(8000)
    currentLat = pos.latitude
    currentLng = pos.longitude
    const gpsCity: MapCity = { name: 'Моё местоположение', centerLat: currentLat, centerLng: currentLng }
    selectedCity.value = gpsCity
    saveMapLocation(currentLat, currentLng, gpsCity)
    if (map) {
      map.setCenter([currentLat, currentLng], 14, { duration: 250 })
      await fetchEvents(map.getBounds())
    }
    if (authStore.isAuthenticated()) {
      await api.put('/profile/location', {
        latitude: currentLat,
        longitude: currentLng
      })
    }
  } catch {
    // ignore if location unavailable
  } finally {
    gpsBusy.value = false
  }
}

const openCreateSpot = () => {
  if (!authStore.isAuthenticated()) {
    requireAuth('Войдите, чтобы добавить спот на карту и делиться любимыми местами.')
    return
  }
  if (map) {
    const center = map.getCenter()
    createLat.value = center[0]
    createLng.value = center[1]
  } else {
    createLat.value = currentLat
    createLng.value = currentLng
  }
  newSeason.value = props.season === 'snowmobile' ? 2 : 1
  createError.value = ''
  showCompanyPopover.value = false
  showQuickRide.value = false
  showCreateForm.value = true
}

const ensureQuickCategories = async () => {
  if (quickCategories.value.length > 0) return
  try {
    const res = await api.get('/vehicles/categories')
    const list = Array.isArray(res.data) ? res.data : []
    quickCategories.value = list.map((c: any) => ({
      id: c.id ?? c.Id,
      name: c.name ?? c.Name ?? ''
    }))
  } catch {
    quickCategories.value = []
  }
}

const openQuickRide = () => {
  if (!authStore.isAuthenticated()) {
    requireAuth('Войдите, чтобы создать быстрый выезд — райдеры рядом получат уведомление.')
    return
  }
  showCreateForm.value = false
  showCompanyPopover.value = false
  showCityPicker.value = false
  quickError.value = ''
  quickTitle.value = ''
  quickComplexity.value = 2
  quickStart.value = '1h'
  if (map) {
    const center = map.getCenter()
    quickLat.value = center[0]
    quickLng.value = center[1]
  } else {
    quickLat.value = currentLat
    quickLng.value = currentLng
  }
  showQuickRide.value = true
  void ensureQuickCategories()
}

const closeQuickRide = () => {
  showQuickRide.value = false
  quickError.value = ''
}

const useQuickGps = async () => {
  try {
    const pos = await getBestPosition(5000)
    quickLat.value = pos.latitude
    quickLng.value = pos.longitude
    if (map) map.setCenter([pos.latitude, pos.longitude], 14, { duration: 250 })
    toast.info('Точка сбора установлена по GPS')
  } catch {
    toast.error('Не удалось определить местоположение')
  }
}

const getQuickEventDate = () => {
  const now = new Date()
  if (quickStart.value === '30m') return new Date(now.getTime() + 30 * 60 * 1000)
  if (quickStart.value === '1h') return new Date(now.getTime() + 60 * 60 * 1000)
  if (quickStart.value === '2h') return new Date(now.getTime() + 2 * 60 * 60 * 1000)
  const today19 = new Date(now)
  today19.setHours(19, 0, 0, 0)
  if (today19.getTime() <= now.getTime()) today19.setDate(today19.getDate() + 1)
  return today19
}

const toggleCompanyPopover = () => {
  if (!authStore.isAuthenticated()) {
    requireAuth('Войдите, чтобы отметить на карте, что ищете компанию.')
    return
  }
  showCompanyPopover.value = !showCompanyPopover.value
  showCreateForm.value = false
  showQuickRide.value = false
  showCityPicker.value = false
}

const submitQuickRide = async () => {
  quickError.value = ''
  if (!authStore.isAuthenticated()) {
    requireAuth('Войдите, чтобы создать быстрый выезд.')
    return
  }
  if (!Number.isFinite(quickLat.value) || !Number.isFinite(quickLng.value)) {
    quickError.value = 'Укажите точку сбора: кликните по карте или используйте GPS'
    return
  }

  quickSubmitting.value = true
  try {
    await ensureQuickCategories()
    const cats = quickCategories.value
    let targetCategoryId: string | undefined
    if (props.season === 'snowmobile') {
      targetCategoryId = cats.find((c: any) => /снегоход/i.test(c.name))?.id
        ?? cats.find((c: any) => /сноуборд|лыж/i.test(c.name))?.id
        ?? cats[0]?.id
        ?? '22222222-2222-2222-2222-222222222222'
    } else {
      targetCategoryId = cats.find((c: any) => /эндуро/i.test(c.name))?.id
        ?? cats.find((c: any) => /велосипед|ролик/i.test(c.name))?.id
        ?? cats[0]?.id
        ?? '11111111-1111-1111-1111-111111111111'
    }

    const customText = quickTitle.value.trim()
    const title = customText || 'Быстрый выезд'
    const description = customText
      ? `Быстрый выезд с карты: ${customText}`
      : 'Собираюсь на выезд — присоединяйтесь!'
    const payload = {
      title,
      description,
      targetCategoryId,
      eventDate: getQuickEventDate().toISOString(),
      complexity: quickComplexity.value,
      season: props.season === 'snowmobile' ? 2 : 1,
      latitude: quickLat.value,
      longitude: quickLng.value,
      cityId: selectedCity.value?.id ?? null,
      maxMembers: 10,
      gpxTrackPath: null
    }

    const res = await api.post('/rides', payload)
    const rideId = res.data?.id || res.data?.Id
    showQuickRide.value = false
    quickTitle.value = ''
    toast.success('Быстрый выезд создан — райдеры рядом получат уведомление!')

    if (map) await fetchEvents(map.getBounds())
    else updateMapMarkers()

    if (rideId) {
      try {
        const detailRes = await api.get(`/rides/${rideId}`)
        selectedRide.value = detailRes.data
      } catch {
        selectedRide.value = {
          id: rideId,
          title,
          description,
          complexity: quickComplexity.value,
          eventDate: payload.eventDate,
          startLat: payload.latitude,
          startLng: payload.longitude,
          organizerId: authStore.user?.userId
        }
      }
    }
  } catch (err: any) {
    console.error('Failed to create quick ride', err)
    quickError.value = friendlyApiError(err, 'Не удалось создать быстрый выезд')
  } finally {
    quickSubmitting.value = false
  }
}

const toggleCompanyMode = async (enable: boolean) => {
  if (!authStore.isAuthenticated()) {
    requireAuth('Войдите, чтобы отметить на карте, что ищете компанию.')
    return
  }

  savingCompany.value = true
  try {
    let lat: number | undefined
    let lng: number | undefined

    if (enable) {
      try {
        const pos = await getBestPosition(5000)
        lat = pos.latitude
        lng = pos.longitude
        currentLat = lat
        currentLng = lng
      } catch {
        if (map) {
          const c = map.getCenter()
          lat = c[0]
          lng = c[1]
        }
      }
    }

    const res = await api.put('/profile/looking-for-company', {
      isLookingForCompany: enable,
      note: enable ? companyNote.value.trim() : null,
      latitude: lat,
      longitude: lng,
      radiusKm: 25
    })

    isLookingForCompany.value = !!res.data?.isLookingForCompany
    companyNote.value = res.data?.note || ''
    nearbyCompanyMatches.value = res.data?.nearbyRiders || []
    showCompanyPopover.value = false

    if (isLookingForCompany.value) {
      if (nearbyCompanyMatches.value.length > 0) {
        showCompanyBanner.value = true
        toast.success(`Рядом ещё ${nearbyCompanyMatches.value.length} райдер(ов) ищут компанию!`)
      } else {
        showCompanyBanner.value = false
        toast.success('Вы видны на карте в режиме «Ищу компанию»!')
      }
    } else {
      showCompanyBanner.value = false
      toast.info('Статус «Ищу компанию» выключен')
    }

    await fetchActiveRiders()
  } catch (err: any) {
    console.error('Failed to update company status', err)
    toast.error(friendlyApiError(err, 'Не удалось обновить статус'))
  } finally {
    savingCompany.value = false
  }
}

const showNearbyCompanyInSheet = () => {
  showCompanyBanner.value = false
  activeTab.value = 'riders'
  sheetExpanded.value = true
}

const joinCompanyWithRider = async (rider: any) => {
  if (!authStore.isAuthenticated()) {
    requireAuth(`Войдите, чтобы написать @${rider.username} и договориться о покатушке.`)
    return
  }

  joiningUserId.value = rider.userId
  try {
    await api.post(`/profile/${rider.userId}/join-company`, {})
    toast.success(`Отправили сообщение @${rider.username}! Открываем чат...`)
    await router.push('/messages')
  } catch (err: any) {
    console.error('Failed to join company with rider', err)
    toast.error(friendlyApiError(err, 'Не удалось отправить запрос'))
  } finally {
    joiningUserId.value = null
  }
}

const fetchEvents = async (bounds: number[][]) => {
  try {
    const minLat = bounds[0][0]
    const minLng = bounds[0][1]
    const maxLat = bounds[1][0]
    const maxLng = bounds[1][1]

    const seasonFilter = props.season === 'snowmobile' ? 2 : 1
    const [ridesRes, spotsRes] = await Promise.all([
      api.get(`/rides/bounds?minLat=${minLat}&minLng=${minLng}&maxLat=${maxLat}&maxLng=${maxLng}&season=${seasonFilter}`),
      api.get(`/spots/bounds?minLat=${minLat}&minLng=${minLng}&maxLat=${maxLat}&maxLng=${maxLng}&season=${seasonFilter}`)
    ])

    rides.value = ridesRes.data || []
    spots.value = spotsRes.data || []
    updateMapMarkers()
    await openRideFromQuery()
  } catch (err) {
    console.error('Failed to fetch events', err)
  }
}

const closeSelectedRide = () => {
  selectedRide.value = null
  if (route.query.rideId) {
    const q = { ...route.query }
    delete q.rideId
    router.replace({ query: q })
  }
}

const onRideRemoved = async (rideId: string) => {
  closeSelectedRide()
  rides.value = rides.value.filter((r: any) => String(r.id) !== String(rideId))
  if (map) await fetchEvents(map.getBounds())
  else updateMapMarkers()
}

const onRideLeft = async (rideId: string) => {
  if (map) await fetchEvents(map.getBounds())
  else updateMapMarkers()
  toast.info('Вы покинули заезд')
  void rideId
}

const removingSpotId = ref<string | null>(null)

const canDeleteSpot = (spot: any) => {
  return authStore.isAuthenticated() && !!authStore.user?.userId && spot.creatorId === authStore.user.userId
}

const deleteSpot = async (spot: any) => {
  if (!canDeleteSpot(spot)) return
  if (!window.confirm(`Удалить спот «${spot.title}»? Это действие нельзя отменить.`)) return
  removingSpotId.value = spot.id
  try {
    await api.delete(`/spots/${spot.id}`)
    spots.value = spots.value.filter((s: any) => s.id !== spot.id)
    updateMapMarkers()
    toast.success('Спот удалён')
  } catch (err: any) {
    console.error('Failed to delete spot', err)
    toast.error(friendlyApiError(err, 'Не удалось удалить спот'))
  } finally {
    removingSpotId.value = null
  }
}

const fetchActiveRiders = async () => {
  try {
    const res = await api.get('/profile/active-riders')
    activeRiders.value = res.data || []
    updateMapMarkers()
  } catch (err) {
    console.error('Failed to fetch active riders', err)
  }
}

const fetchActiveSos = async () => {
  try {
    const res = await api.get('/sos/active')
    appStore.activeSosSignals = res.data || []
    updateMapMarkers()
  } catch (err) {
    console.error('Failed to fetch active SOS signals', err)
  }
}

const creatingSpot = ref(false)
const createSpot = async () => {
  if (creatingSpot.value) return
  createError.value = ''
  if (!newTitle.value.trim()) {
    createError.value = 'Введите название спота'
    return
  }

  creatingSpot.value = true
  try {
    await api.post('/spots', {
      title: newTitle.value,
      description: newDesc.value,
      complexity: newComplexity.value,
      season: newSeason.value,
      latitude: createLat.value,
      longitude: createLng.value
    })

    showCreateForm.value = false
    newTitle.value = ''
    newDesc.value = ''
    newComplexity.value = 1
    if (map) fetchEvents(map.getBounds())
  } catch (err: any) {
    console.error('Failed to create spot', err)
    createError.value = friendlyApiError(err, 'Не удалось добавить спот')
  } finally {
    creatingSpot.value = false
  }
}

const makeAvatarFallback = (username?: string) => {
  const letter = escapeHtml((username || 'Р').charAt(0).toUpperCase())
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="64" height="64"><rect width="64" height="64" fill="#ff5a1f"/><text x="50%" y="54%" dominant-baseline="middle" text-anchor="middle" fill="#ffffff" font-family="Arial, sans-serif" font-size="28" font-weight="700">${letter}</text></svg>`
  return `data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`
}

const closeTransientPanels = () => {
  showCityPicker.value = false
  showCompanyPopover.value = false
  showQuickRide.value = false
  showCreateForm.value = false
  showLayerMenu.value = false
}

const handleMapKeydown = (event: KeyboardEvent) => {
  if (event.key === 'Escape') {
    guestPromptMessage.value = ''
    closeTransientPanels()
  }
}

const handleDocumentClick = (event: MouseEvent) => {
  const target = event.target as HTMLElement | null
  if (!target) return
  if (target.closest('.city-picker-panel, .city-pill-btn, .company-popover, .tac-company-btn, .quick-ride-panel, .tac-quick-btn, .create-form, .tac-action-btn, .close-form-btn, .skill-selector, .form-actions, .map-controls, .sheet-actions-row')) {
    return
  }
  closeTransientPanels()
}

const updateMapMarkers = () => {
  if (!map || !ymaps) return
  map.geoObjects.removeAll()

  // Rides (respect active date/complexity filters)
  filteredRides.value.forEach(ride => {
    const color = complexityColors[ride.complexity] || '#ff5a1f'
    const safeRideId = escapeHtml(ride.id)
    const safeTitle = escapeHtml(ride.title)
    const safeDesc = escapeHtml(ride.description)
    const placemark = new ymaps.Placemark([ride.startLat, ride.startLng], {
      balloonContentHeader: `<b>${safeTitle}</b>`,
      balloonContentBody: `
        <p>${safeDesc}</p>
        <p><b>Дата:</b> ${escapeHtml(new Date(ride.eventDate).toLocaleString('ru-RU'))}</p>
        <button id="btn-join-${safeRideId}" style="margin-top:8px;padding:6px 12px;background:#ff5a1f;color:#fff;border:none;border-radius:6px;font-weight:bold;cursor:pointer;">Подробнее</button>
      `
    }, {
      iconLayout: 'default#imageWithContent',
      iconImageHref: '',
      iconContentLayout: ymaps.templateLayoutFactory.createClass(
        `<div style="background-color:${color};width:30px;height:30px;border-radius:9px;display:flex;align-items:center;justify-content:center;border:2px solid #090c11;box-shadow:0 2px 10px rgba(0,0,0,0.6);"><svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="white" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M5 17h14M6 17l2-7h8l2 7"/><circle cx="7" cy="17" r="1.5"/><circle cx="17" cy="17" r="1.5"/></svg></div>`
      ),
      iconOffset: [-14, -14]
    })

    placemark.events.add('click', () => {
      setTimeout(() => {
        const btn = document.getElementById(`btn-join-${ride.id}`)
        if (btn) btn.onclick = () => { selectedRide.value = ride }
      }, 100)
    })

    map.geoObjects.add(placemark)
  })

  // Spots
  spots.value.forEach(spot => {
    const safeSpotTitle = escapeHtml(spot.title)
    const safeSpotDesc = escapeHtml(spot.description)
    const placemark = new ymaps.Placemark([spot.latitude, spot.longitude], {
      balloonContentHeader: `<b>Спот: ${safeSpotTitle}</b>`,
      balloonContentBody: `${safeSpotDesc}`
    }, {
      iconLayout: 'default#imageWithContent',
      iconImageHref: '',
      iconContentLayout: ymaps.templateLayoutFactory.createClass(
        `<div style="background-color:#f79009;width:22px;height:22px;border-radius:5px;border:2px solid #0b0e13;transform:rotate(45deg);box-shadow:0 2px 8px rgba(0,0,0,0.55);"></div>`
      ),
      iconOffset: [-11, -11]
    })
    map.geoObjects.add(placemark)
  })

  // Active Riders (highlighting those looking for company)
  visibleActiveRiders.value.forEach(rider => {
    const isLooking = !!rider.isLookingForCompany
    const isMe = rider.userId === authStore.user?.userId
    const isStreet = rider.vehicleCategoryName === 'Дорожный мотоцикл'
    const ringColor = isLooking ? '#12b76a' : (isStreet ? '#00c8ff' : '#ff5a1f')
    const fallbackAvatar = makeAvatarFallback(rider.username)
    const avatar = rider.avatarUrl
      ? sanitizeUrl(resolveMediaUrl(rider.avatarUrl), fallbackAvatar)
      : fallbackAvatar
    const safeUsername = escapeHtml(rider.username)
    const safeRiderId = escapeHtml(rider.userId)
    const vehicleText = rider.vehicleName ? `<br>Техника: ${escapeHtml(rider.vehicleName)}` : ''
    const noteHtml = isLooking && rider.lookingForCompanyNote
      ? `<div style="margin-top:4px;color:#067647;font-weight:600;">«${escapeHtml(rider.lookingForCompanyNote)}»</div>`
      : ''
    const joinBtnHtml = isLooking && !isMe
      ? `<button id="btn-join-company-${safeRiderId}" style="margin-top:8px;padding:7px 12px;background:#10b981;color:#052e1f;border:none;border-radius:7px;font-weight:700;cursor:pointer;">Присоединиться</button>`
      : ''

    const iconHtml = isLooking
      ? `<div class="company-rider-pin">
           <div class="company-rider-ring" style="background-image:url('${avatar}');"></div>
           <div class="company-rider-chip">Ищу компанию</div>
         </div>`
      : `<div style="width:36px;height:36px;border-radius:50%;border:3px solid ${ringColor};box-shadow:0 2px 10px rgba(0,0,0,0.65);background-image:url('${avatar}');background-size:cover;background-position:center;background-color:#1c222e;"></div>`

    const placemark = new ymaps.Placemark([rider.latitude, rider.longitude], {
      balloonContentHeader: isLooking
        ? `<b style="color:#067647;">@${safeUsername} — Ищу компанию</b>`
        : `<b>@${safeUsername}</b>`,
      balloonContentBody: `<p style="margin:0;">${isLooking ? 'Катается и рад компании!' : 'Сейчас катается!'}${vehicleText}</p>${noteHtml}${joinBtnHtml}`
    }, {
      iconLayout: 'default#imageWithContent',
      iconImageHref: '',
      iconContentLayout: ymaps.templateLayoutFactory.createClass(iconHtml),
      iconOffset: isLooking ? [-22, -22] : [-18, -18],
      zIndex: isLooking ? 7500 : 5000
    })

    if (isLooking && !isMe) {
      placemark.events.add('click', () => {
        setTimeout(() => {
          const btn = document.getElementById(`btn-join-company-${rider.userId}`)
          if (btn) btn.onclick = () => { void joinCompanyWithRider(rider) }
        }, 120)
      })
    }

    map.geoObjects.add(placemark)
  })

  // Active Live Convoy Trail Polyline
  if (liveRideStore.myTrail.length >= 2) {
    const trailPolyline = new ymaps.Polyline(liveRideStore.myTrail, {
      hintContent: `Пройдено: ${liveRideStore.myDistanceKm.toFixed(1)} км`
    }, {
      strokeColor: '#12b76a',
      strokeWidth: 4,
      strokeOpacity: 0.92
    })
    map.geoObjects.add(trailPolyline)
  }

  // Active Live Convoy Riders
  liveRideStore.liveRidersList.forEach((rider: LiveRiderPosition) => {
    const isMe = rider.userId === authStore.user?.userId
    const ringColor = isMe ? '#ff5a1f' : '#12b76a'
    const speedNum = Math.round(rider.speedKmh || 0)
    const speedChip = speedNum > 0 ? `${speedNum} км/ч` : 'LIVE'
    const fallbackAvatar = makeAvatarFallback(rider.username)
    const avatar = rider.avatarUrl
      ? sanitizeUrl(resolveMediaUrl(rider.avatarUrl), fallbackAvatar)
      : fallbackAvatar
    const safeUsername = escapeHtml(rider.username)
    const safeVehicleName = escapeHtml(rider.vehicleName)
    const timeStr = escapeHtml(new Date(rider.updatedAt).toLocaleTimeString('ru-RU', { hour: '2-digit', minute: '2-digit', second: '2-digit' }))

    const placemark = new ymaps.Placemark([rider.latitude, rider.longitude], {
      balloonContentHeader: `<b>@${safeUsername} (LIVE)</b>`,
      balloonContentBody: `
        <div style="font-size:13px;line-height:1.45;">
          ${rider.vehicleName ? `<div><b>Техника:</b> ${safeVehicleName}</div>` : ''}
          <div><b>Скорость:</b> ${speedNum} км/ч</div>
          <div><b>Обновлено:</b> ${timeStr}</div>
        </div>
      `
    }, {
      iconLayout: 'default#imageWithContent',
      iconImageHref: '',
      iconContentLayout: ymaps.templateLayoutFactory.createClass(
        `<div class="live-rider-pin">
           <div class="live-rider-ring" style="border-color:${ringColor};background-image:url('${avatar}');"></div>
           <div class="live-rider-speed" style="background:${ringColor};">${speedChip}</div>
         </div>`
      ),
      iconOffset: [-20, -20],
      zIndex: 9000
    })
    map.geoObjects.add(placemark)
  })

  // Active SOS Distress Beacons
  appStore.activeSosSignals.forEach((sos: SosSignalItem) => {
    const sentTime = escapeHtml(new Date(sos.createdAt).toLocaleTimeString('ru-RU', { hour: '2-digit', minute: '2-digit' }))
    const sourceBadge = escapeHtml(sos.source === 'SMS' ? 'Офлайн SMS' : 'Приложение')
    const safeSosUsername = escapeHtml(sos.username)
    const safeProblemLabel = escapeHtml(sos.problemLabel)
    const safeSosMessage = escapeHtml(sos.message)
    const safeLat = Number(sos.latitude)
    const safeLng = Number(sos.longitude)
    const routeUrl = `https://yandex.ru/maps/?rtext=~${encodeURIComponent(String(safeLat))},${encodeURIComponent(String(safeLng))}&rtt=auto`

    const placemark = new ymaps.Placemark([safeLat, safeLng], {
      balloonContentHeader: `<b style="color:#d92d20;">SOS: @${safeSosUsername}</b>`,
      balloonContentBody: `
        <div style="font-size:13px;line-height:1.45;">
          <div><b>Причина:</b> ${safeProblemLabel}</div>
          <div><b>Сообщение:</b> ${safeSosMessage}</div>
          <div><b>Источник:</b> ${sourceBadge}</div>
          <div><b>Время:</b> ${sentTime}</div>
          <div><b>Координаты:</b> ${safeLat.toFixed(5)}, ${safeLng.toFixed(5)}</div>
          <a href="${routeUrl}" target="_blank" rel="noopener" style="display:inline-block;margin-top:8px;padding:6px 10px;background:#d92d20;color:#fff;border-radius:6px;text-decoration:none;font-weight:bold;">Построить маршрут →</a>
        </div>
      `
    }, {
      iconLayout: 'default#imageWithContent',
      iconImageHref: '',
      iconContentLayout: ymaps.templateLayoutFactory.createClass(
        `<div class="sos-map-beacon">SOS</div>`
      ),
      iconOffset: [-20, -20],
      zIndex: 9999
    })
    map.geoObjects.add(placemark)
  })
}

const panToQueryCoords = () => {
  if (!map) return
  const qLat = Number(route.query.lat)
  const qLng = Number(route.query.lng)
  if (Number.isFinite(qLat) && Number.isFinite(qLng) && route.query.lat !== undefined && route.query.lng !== undefined) {
    const qZoom = Number(route.query.zoom) || 15
    map.setCenter([qLat, qLng], qZoom)
  }
}

const resolveInitialCenter = async () => {
  let profileData: any = null
  if (authStore.isAuthenticated() && authStore.user?.username) {
    try {
      const res = await api.get(`/profile/${authStore.user.username}`)
      profileData = res.data
      if (profileData) {
        isLookingForCompany.value = !!profileData.isLookingForCompany
        companyNote.value = profileData.lookingForCompanyNote || ''
      }
    } catch {
      // keep going with defaults
    }
  }

  const stored = readStoredMapLocation()
  if (stored) {
    currentLat = stored.lat
    currentLng = stored.lng
    selectedCity.value = stored.city || null
    return { centerLat: currentLat, centerLng: currentLng, initialZoom: stored.city ? 10 : 12 }
  }

  // First visit: try GPS before falling back to city list
  try {
    const pos = await getBestPosition(4500)
    currentLat = pos.latitude
    currentLng = pos.longitude
    saveMapLocation(currentLat, currentLng, null)
    return { centerLat: currentLat, centerLng: currentLng, initialZoom: 12 }
  } catch {
    // GPS unavailable — fall back to profile city or city list
  }

  if (profileData?.cityLat && profileData?.cityLng) {
    const city: MapCity = {
      name: profileData.cityName || 'Мой город',
      centerLat: Number(profileData.cityLat),
      centerLng: Number(profileData.cityLng)
    }
    if (Number.isFinite(city.centerLat) && Number.isFinite(city.centerLng)) {
      selectedCity.value = city
      currentLat = city.centerLat
      currentLng = city.centerLng
      saveMapLocation(currentLat, currentLng, city)
      return { centerLat: currentLat, centerLng: currentLng, initialZoom: 10 }
    }
  }

  try {
    const res = await api.get('/location/cities')
    const cities = res.data || []
    if (cities.length > 0) {
      const first = cities[0]
      const city: MapCity = {
        id: first.id,
        name: first.name || 'Город',
        centerLat: Number(first.centerLat),
        centerLng: Number(first.centerLng)
      }
      if (Number.isFinite(city.centerLat) && Number.isFinite(city.centerLng)) {
        selectedCity.value = city
        currentLat = city.centerLat
        currentLng = city.centerLng
        saveMapLocation(currentLat, currentLng, city)
        return { centerLat: currentLat, centerLng: currentLng, initialZoom: 10 }
      }
    }
  } catch {
    // keep Moscow fallback
  }

  return { centerLat: currentLat, centerLng: currentLng, initialZoom: 10 }
}

const initMap = async () => {
  let centerLat = currentLat
  let centerLng = currentLng
  let initialZoom = 10

  const qLat = Number(route.query.lat)
  const qLng = Number(route.query.lng)
  if (Number.isFinite(qLat) && Number.isFinite(qLng) && route.query.lat !== undefined && route.query.lng !== undefined) {
    centerLat = qLat
    centerLng = qLng
    initialZoom = Number(route.query.zoom) || 15
    if (authStore.isAuthenticated() && authStore.user?.username) {
      try {
        const res = await api.get(`/profile/${authStore.user.username}`)
        if (res.data) {
          isLookingForCompany.value = !!res.data.isLookingForCompany
          companyNote.value = res.data.lookingForCompanyNote || ''
        }
      } catch {
        // ignore
      }
    }
  } else {
    const resolved = await resolveInitialCenter()
    centerLat = resolved.centerLat
    centerLng = resolved.centerLng
    initialZoom = resolved.initialZoom
  }

  ymaps = (window as any).ymaps
  ymaps.ready(() => {
    if (!mapContainer.value) return
    map = new ymaps.Map(mapContainer.value, {
      center: [centerLat, centerLng],
      zoom: initialZoom,
      controls: []
    })

    map.setType(mapLayer.value)

    map.events.add('boundschange', (e: any) => {
      fetchEvents(e.get('newBounds'))
    })

    map.events.add('click', (e: any) => {
      closeTransientPanels()
      if (!authStore.isAuthenticated()) {
        requireAuth('Войдите, чтобы добавить спот или выбрать точку сбора на карте.')
        return
      }
      const coords = e.get('coords')
      if (showQuickRide.value) {
        quickLat.value = coords[0]
        quickLng.value = coords[1]
        return
      }
      createLat.value = coords[0]
      createLng.value = coords[1]
      newSeason.value = props.season === 'snowmobile' ? 2 : 1
      showCreateForm.value = true
    })

    fetchEvents(map.getBounds())
    fetchActiveRiders()
    fetchActiveSos()
  })
}

let activeRidersInterval: any = null
let locationInterval: any = null

const onSosChanged = () => {
  updateMapMarkers()
}

const formatRideDate = (value: string) => {
  return new Date(value).toLocaleString('ru-RU', {
    day: '2-digit',
    month: 'short',
    hour: '2-digit',
    minute: '2-digit'
  })
}

onMounted(() => {
  if (!(window as any).ymaps) {
    const script = document.createElement('script')
    script.src = 'https://api-maps.yandex.ru/2.1/?lang=ru_RU'
    script.onload = initMap
    document.head.appendChild(script)
  } else {
    initMap()
  }

  signalRService.on('ReceiveSosAlert', onSosChanged)
  signalRService.on('SosResolved', onSosChanged)
  window.addEventListener('keydown', handleMapKeydown)
  document.addEventListener('click', handleDocumentClick, true)

  if (navigator.geolocation && authStore.isAuthenticated()) {
    navigator.geolocation.getCurrentPosition(async (position) => {
      currentLat = position.coords.latitude
      currentLng = position.coords.longitude
      if (map && route.query.lat === undefined && !selectedCity.value) map.setCenter([currentLat, currentLng])

      try {
        await api.put('/profile/location', {
          latitude: currentLat,
          longitude: currentLng
        })
      } catch {
        // ignore
      }
    })

    locationInterval = setInterval(() => {
      navigator.geolocation.getCurrentPosition(async (position) => {
        try {
          await api.put('/profile/location', {
            latitude: position.coords.latitude,
            longitude: position.coords.longitude
          })
        } catch {
          // ignore
        }
      })
    }, 180000)
  }

  activeRidersInterval = setInterval(() => {
    fetchActiveRiders()
  }, 30000)
})

watch(() => props.season, () => {
  if (map) {
    fetchEvents(map.getBounds())
  } else {
    updateMapMarkers()
  }
})

watch(() => appStore.activeSosSignals.length, () => {
  updateMapMarkers()
})

watch(() => liveRideStore.liveRiders, () => {
  updateMapMarkers()
}, { deep: true })

watch(() => liveRideStore.myTrail.length, () => {
  updateMapMarkers()
})

const saveAndStopLive = async () => {
  const saved = await liveRideStore.stopLiveRide(true)
  if (saved) {
    alert('GPX-трек успешно сохранён в карточку покатушки!')
  }
}

const stopLiveOnly = async () => {
  await liveRideStore.stopLiveRide(false)
}

watch(() => [route.query.lat, route.query.lng, route.query.zoom], () => {
  panToQueryCoords()
})

watch(() => route.query.rideId, () => {
  void openRideFromQuery()
})

onUnmounted(() => {
  if (activeRidersInterval) clearInterval(activeRidersInterval)
  if (locationInterval) clearInterval(locationInterval)
  signalRService.off('ReceiveSosAlert', onSosChanged)
  signalRService.off('SosResolved', onSosChanged)
  window.removeEventListener('keydown', handleMapKeydown)
  document.removeEventListener('click', handleDocumentClick, true)
  if (map) {
    map.destroy()
  }
})
</script>

<template>
  <div class="map-wrapper">
    <div ref="mapContainer" class="map-container"></div>

    <!-- Compact top capsule: city + season -->
    <div class="map-top-capsule">
      <button
        v-if="!liveRideStore.activeRideId"
        type="button"
        class="city-pill-btn"
        :class="{ active: showCityPicker }"
        :title="selectedCity ? selectedCity.name : 'Выбрать город'"
        @click="openCityPicker"
      >
        <MapPin :size="17" :stroke-width="1.85" />
        <span class="city-pill-name">{{ selectedCity?.name || 'Выбрать город' }}</span>
        <ChevronDown :size="15" :stroke-width="1.85" class="city-chevron" :class="{ open: showCityPicker }" />
      </button>
      <div class="season-segmented">
        <button
          class="seg-btn"
          :class="{ active: props.season === 'enduro' }"
          title="Лето: Эндуро / Мото / Вело / Ролики"
          @click="setSeason('enduro')"
        >
          <Sun :size="16" :stroke-width="1.85" />
          <span>Лето</span>
        </button>
        <button
          class="seg-btn"
          :class="{ active: props.season === 'snowmobile' }"
          title="Зима: Снегоходы / Дрифт / Борд / Лыжи"
          @click="setSeason('snowmobile')"
        >
          <Snowflake :size="16" :stroke-width="1.85" />
          <span>Зима</span>
        </button>
      </div>
    </div>

    <!-- City Picker -->
    <div v-if="showCityPicker" class="city-picker-panel">
      <div class="city-picker-head">
        <input
          v-model="citySearch"
          class="input-field city-search-input"
          placeholder="Поиск города..."
          maxlength="60"
        />
        <button type="button" class="close-form-btn" aria-label="Закрыть выбор города" @click="showCityPicker = false">
          <X :size="18" :stroke-width="1.85" />
        </button>
      </div>
      <button type="button" class="city-option-btn city-gps-option" @click="centerOnMyGpsAndClosePicker">
        <LocateFixed :size="17" :stroke-width="1.85" /> Моё местоположение
      </button>
      <div v-if="citiesLoading" class="city-loading">Загрузка городов...</div>
      <div v-else class="city-results">
        <button
          v-for="city in cityResults"
          :key="city.id"
          type="button"
          class="city-option-btn"
          :class="{ selected: selectedCity?.id === city.id }"
          @click="selectCity(city)"
        >
          <span>{{ city.name }}</span>
          <small v-if="city.regionName && city.regionName !== city.name">{{ city.regionName }}</small>
        </button>
        <div v-if="cityResults.length === 0" class="city-empty">Город не найден</div>
      </div>
    </div>

    <!-- Dark floating map controls -->
    <div class="map-controls" @click.stop>
      <button type="button" class="map-control-btn" aria-label="Приблизить" @click="zoomIn">
        <Plus :size="19" :stroke-width="1.85" />
      </button>
      <button type="button" class="map-control-btn" aria-label="Отдалить" @click="zoomOut">
        <Minus :size="19" :stroke-width="1.85" />
      </button>
      <div class="map-layer-wrap">
        <button
          type="button"
          class="map-control-btn"
          :class="{ active: showLayerMenu }"
          aria-label="Слой карты"
          @click="toggleLayerMenu"
        >
          <Layers :size="18" :stroke-width="1.85" />
        </button>
        <div v-if="showLayerMenu" class="layer-menu">
          <button
            v-for="layer in layerOptions"
            :key="layer.id"
            type="button"
            class="layer-option"
            :class="{ active: mapLayer === layer.id }"
            @click="setMapLayer(layer.id)"
          >
            <span>{{ layer.label }}</span>
            <Check v-if="mapLayer === layer.id" :size="15" :stroke-width="1.85" />
          </button>
        </div>
      </div>
      <button
        type="button"
        class="map-control-btn"
        :disabled="gpsBusy"
        aria-label="Моё местоположение"
        @click="locateMe"
      >
        <LocateFixed :size="18" :stroke-width="1.85" />
      </button>
    </div>

    <!-- Looking for Company Popover -->
    <div v-if="showCompanyPopover" class="company-popover">
      <div class="form-header">
        <h3><Handshake :size="18" :stroke-width="1.85" /> Ищу компанию</h3>
        <button class="close-form-btn" aria-label="Закрыть" @click="showCompanyPopover = false">
          <X :size="18" :stroke-width="1.85" />
        </button>
      </div>
      <p class="company-hint">
        Покажем на карте, что ты катаешься и не против компании. Сразу подсветим райдеров рядом с таким же статусом!
      </p>
      <input
        v-model="companyNote"
        maxlength="160"
        class="input-field"
        placeholder="Например: Лесной хард, темп средний, у карьера..."
      />
      <div class="form-actions">
        <button
          v-if="isLookingForCompany"
          class="btn-secondary"
          :disabled="savingCompany"
          @click="toggleCompanyMode(false)"
        >
          Выключить
        </button>
        <button
          class="btn-company-submit"
          :disabled="savingCompany"
          @click="toggleCompanyMode(true)"
        >
          {{ savingCompany ? 'Сохраняем...' : (isLookingForCompany ? 'Обновить метку' : 'Включить на 4 часа') }}
        </button>
      </div>
    </div>

    <!-- Nearby Looking For Company Matches Banner -->
    <div v-if="showCompanyBanner && nearbyCompanyMatches.length > 0 && !liveRideStore.activeRideId" class="company-match-banner">
      <span class="company-banner-text">
        <Handshake :size="17" :stroke-width="1.85" /> Рядом ещё <strong>{{ nearbyCompanyMatches.length }}</strong> райдер(ов) тоже ищут компанию!
      </span>
      <div class="company-banner-actions">
        <button class="banner-show-btn" @click="showNearbyCompanyInSheet">Показать</button>
        <button class="banner-close-btn" aria-label="Скрыть" @click="showCompanyBanner = false">
          <X :size="16" :stroke-width="1.85" />
        </button>
      </div>
    </div>

    <!-- Live Convoy Telemetry HUD -->
    <div v-if="liveRideStore.activeRideId" class="live-hud-bar">
      <div class="live-hud-left">
        <span class="live-hud-dot"></span>
        <div class="live-hud-info">
          <span class="live-hud-title">{{ liveRideStore.activeRideTitle }}</span>
          <span class="live-hud-stats">
            <span class="hud-stat"><Gauge :size="13" :stroke-width="1.85" /> {{ Math.round(liveRideStore.mySpeedKmh) }} км/ч</span>
            <span class="hud-stat"><Route :size="13" :stroke-width="1.85" /> {{ liveRideStore.myDistanceKm.toFixed(1) }} км</span>
            <span class="hud-stat"><Users :size="13" :stroke-width="1.85" /> {{ liveRideStore.liveCount }}</span>
            <span v-if="liveRideStore.gpsError" class="hud-err">· {{ liveRideStore.gpsError }}</span>
          </span>
        </div>
      </div>
      <div class="live-hud-actions">
        <button class="hud-btn sos" @click="appStore.showSosModal = true">SOS</button>
        <button
          v-if="liveRideStore.isOrganizer && liveRideStore.myTrail.length >= 2"
          class="hud-btn save"
          :disabled="liveRideStore.savingTrack"
          @click="saveAndStopLive"
        >
          <Save :size="14" :stroke-width="1.85" /> GPX
        </button>
        <button class="hud-btn stop" aria-label="Остановить Live" @click="stopLiveOnly">
          <Square :size="14" :stroke-width="1.85" />
        </button>
      </div>
    </div>

    <!-- Quick Ride («Быстрый выезд») Modal Panel -->
    <div v-if="showQuickRide" class="quick-ride-panel" data-testid="quick-ride-modal">
      <div class="form-header">
        <h3><Zap :size="18" :stroke-width="1.85" /> Быстрый выезд</h3>
        <button class="close-form-btn" type="button" aria-label="Закрыть" @click="closeQuickRide">
          <X :size="18" :stroke-width="1.85" />
        </button>
      </div>

      <div class="quick-step-block">
        <div class="quick-step-title">1. Точка сбора</div>
        <div class="quick-point-row">
          <span class="quick-point-coords">{{ quickLat.toFixed(5) }}, {{ quickLng.toFixed(5) }}</span>
          <button type="button" class="quick-gps-btn" @click="useQuickGps">
            <LocateFixed :size="15" :stroke-width="1.85" /> GPS
          </button>
        </div>
        <div class="quick-hint">По умолчанию — центр карты. Кликните по карте, чтобы перенести точку сбора.</div>
      </div>

      <div class="quick-step-block">
        <div class="quick-step-title">2. Когда старт</div>
        <div class="quick-chips">
          <button
            v-for="opt in quickStartOptions"
            :key="opt.id"
            type="button"
            class="quick-chip"
            :class="{ active: quickStart === opt.id }"
            @click="quickStart = opt.id"
          >
            {{ opt.label }}
          </button>
        </div>
      </div>

      <div class="quick-step-block">
        <div class="quick-step-title">3. Формат выезда</div>
        <div class="quick-chips">
          <button
            v-for="opt in quickComplexityOptions"
            :key="opt.value"
            type="button"
            class="quick-chip"
            :class="{ active: quickComplexity === opt.value }"
            @click="quickComplexity = opt.value"
          >
            {{ opt.label }}
          </button>
        </div>
        <input
          v-model="quickTitle"
          class="input-field quick-title-input"
          maxlength="80"
          placeholder="Название или комментарий (необязательно)"
          @keyup.enter="submitQuickRide"
        />
      </div>

      <div v-if="quickError" class="form-error"><AlertTriangle :size="15" :stroke-width="1.85" /> {{ quickError }}</div>

      <div class="form-actions">
        <button type="button" class="btn-secondary" :disabled="quickSubmitting" @click="closeQuickRide">Отмена</button>
        <button type="button" class="btn-primary quick-submit-btn" :disabled="quickSubmitting" @click="submitQuickRide">
          <Zap :size="16" :stroke-width="1.85" />
          {{ quickSubmitting ? 'Создаём...' : 'Создать выезд' }}
        </button>
      </div>

      <router-link to="/rides/new" class="quick-full-link" @click="showQuickRide = false">
        Создать полную покатушку
        <ChevronRight :size="16" :stroke-width="1.85" />
      </router-link>
    </div>

    <!-- Create Spot Modal Panel -->
    <div v-if="showCreateForm" class="create-form">
      <div class="form-header">
        <h3><MapPin :size="18" :stroke-width="1.85" /> Новый спот</h3>
        <button class="close-form-btn" aria-label="Закрыть" @click="showCreateForm = false">
          <X :size="18" :stroke-width="1.85" />
        </button>
      </div>

      <input v-model="newTitle" placeholder="Название спота..." class="input-field" />
      <textarea v-model="newDesc" placeholder="Описание, покрытие, заезд..." class="input-field textarea"></textarea>

      <div class="form-group">
        <label class="field-label">Сложность</label>
        <div class="skill-selector">
          <button
            v-for="(label, val) in complexityLabels"
            :key="val"
            class="skill-btn"
            :class="{ active: newComplexity === Number(val) }"
            @click="newComplexity = Number(val)"
          >{{ label }}</button>
        </div>
      </div>

      <div class="form-group">
        <label class="field-label">Сезонность</label>
        <select v-model="newSeason" class="input-field">
          <option :value="1">Лето (Эндуро / Мото / Вело / Ролики)</option>
          <option :value="2">Зима (Снегоходы / Дрифт / Борд / Лыжи)</option>
          <option :value="3">Всесезон</option>
        </select>
      </div>

      <div v-if="createError" class="form-error"><AlertTriangle :size="15" :stroke-width="1.85" /> {{ createError }}</div>

      <div class="form-actions">
        <button @click="showCreateForm = false" class="btn-secondary" :disabled="creatingSpot">Отмена</button>
        <button @click="createSpot" class="btn-primary save-spot-btn" :disabled="creatingSpot">
          {{ creatingSpot ? 'Сохранение...' : 'Сохранить' }}
        </button>
      </div>
    </div>

    <!-- Tactical Bottom Sheet (Strava / Yandex.Maps style) -->
    <section
      class="map-bottom-sheet"
      :class="{ expanded: sheetExpanded }"
      @touchstart.passive="onSheetTouchStart"
      @touchend.passive="onSheetTouchEnd"
    >
      <div class="sheet-peek" @click="toggleSheet">
        <div class="sheet-handle"></div>
        <div class="sheet-actions-row" @click.stop>
          <button
            type="button"
            class="sheet-action-btn company"
            :class="{ active: isLookingForCompany }"
            title="Ищу компанию"
            @click="toggleCompanyPopover"
          >
            <Handshake :size="16" :stroke-width="1.85" />
            <span>Ищу компанию</span>
          </button>
          <button
            type="button"
            class="sheet-action-btn"
            title="Быстрый выезд"
            @click="openQuickRide"
          >
            <Zap :size="16" :stroke-width="1.85" />
            <span>+ Выезд</span>
          </button>
          <button
            type="button"
            class="sheet-action-btn"
            title="Добавить спот"
            @click="openCreateSpot"
          >
            <MapPin :size="16" :stroke-width="1.85" />
            <span>+ Спот</span>
          </button>
          <button
            class="sheet-chevron"
            type="button"
            :aria-label="sheetExpanded ? 'Свернуть' : 'Развернуть'"
            @click.stop="toggleSheet"
          >
            <ChevronDown v-if="sheetExpanded" :size="18" :stroke-width="1.85" />
            <ChevronUp v-else :size="18" :stroke-width="1.85" />
          </button>
        </div>
      </div>

      <div v-if="sheetExpanded" class="sheet-body">
        <div class="sheet-tabs">
          <button :class="{ active: activeTab === 'rides' }" @click="activeTab = 'rides'">
            <span>Покатушки</span><span class="tab-count">{{ filteredRides.length }}</span>
          </button>
          <button :class="{ active: activeTab === 'spots' }" @click="activeTab = 'spots'">
            <span>Споты</span><span class="tab-count">{{ spots.length }}</span>
          </button>
          <button :class="{ active: activeTab === 'riders' }" @click="activeTab = 'riders'">
            <span>Райдеры</span><span class="tab-count">{{ visibleActiveRiders.length }}</span>
          </button>
          <button :class="['sos-tab', { active: activeTab === 'sos' }]" @click="activeTab = 'sos'">
            <span>SOS</span><span class="tab-count">{{ appStore.activeSosSignals.length }}</span>
          </button>
        </div>

        <div class="sheet-list">
          <!-- Rides -->
          <template v-if="activeTab === 'rides'">
            <div class="sheet-filters">
              <div class="filter-row">
                <button
                  type="button"
                  class="filter-chip"
                  :class="{ active: rideDateFilter === 'all' }"
                  @click="rideDateFilter = 'all'"
                >
                  Все даты
                </button>
                <button
                  type="button"
                  class="filter-chip"
                  :class="{ active: rideDateFilter === 'today' }"
                  @click="rideDateFilter = 'today'"
                >
                  Сегодня
                </button>
                <button
                  type="button"
                  class="filter-chip"
                  :class="{ active: rideDateFilter === 'weekend' }"
                  @click="rideDateFilter = 'weekend'"
                >
                  На выходных
                </button>
              </div>
              <div class="filter-row">
                <button
                  type="button"
                  class="filter-chip"
                  :class="{ active: rideComplexityFilter === 'all' }"
                  @click="rideComplexityFilter = 'all'"
                >
                  Все
                </button>
                <button
                  type="button"
                  class="filter-chip"
                  :class="{ active: rideComplexityFilter === 1 }"
                  @click="rideComplexityFilter = 1"
                >
                  Лёгкая
                </button>
                <button
                  type="button"
                  class="filter-chip"
                  :class="{ active: rideComplexityFilter === 2 }"
                  @click="rideComplexityFilter = 2"
                >
                  Средняя
                </button>
                <button
                  type="button"
                  class="filter-chip"
                  :class="{ active: rideComplexityFilter === 3 }"
                  @click="rideComplexityFilter = 3"
                >
                  Сложная
                </button>
              </div>
            </div>
            <div v-if="filteredRides.length === 0" class="empty-state">
              <p v-if="rides.length > 0">Нет покатушек с выбранными фильтрами.</p>
              <p v-else>В этой области пока нет покатушек для выбранного сезона.</p>
              <button
                v-if="rides.length > 0"
                type="button"
                class="empty-cta"
                @click="rideDateFilter = 'all'; rideComplexityFilter = 'all'"
              >
                Сбросить фильтры
              </button>
              <template v-else>
                <button
                  v-if="authStore.isAuthenticated()"
                  type="button"
                  class="empty-cta quick-cta"
                  @click="openQuickRide"
                >
                  <Zap :size="15" :stroke-width="1.85" /> Быстрый выезд
                </button>
                <router-link v-else to="/auth/login" class="empty-cta">
                  Войти и создать
                </router-link>
              </template>
            </div>
            <div
              v-for="ride in filteredRides"
              :key="ride.id"
              class="tac-item-card"
              :style="{ borderLeftColor: complexityColors[ride.complexity] || 'var(--accent-primary)' }"
              @click="openRideItem(ride)"
            >
              <div class="item-top">
                <span class="item-title">{{ ride.title }}</span>
                <span class="item-badge">{{ complexityLabels[ride.complexity] || 'Рейд' }}</span>
              </div>
              <div class="item-meta"><CalendarDays :size="14" :stroke-width="1.85" /> {{ formatRideDate(ride.eventDate) }}</div>
              <div v-if="ride.description" class="item-desc">{{ ride.description }}</div>
            </div>
          </template>

          <!-- Spots -->
          <template v-else-if="activeTab === 'spots'">
            <div v-if="spots.length === 0" class="empty-state">
              <p>В этой области пока нет отмеченных спотов.</p>
              <button v-if="authStore.isAuthenticated()" class="empty-cta" @click="openCreateSpot">
                + Добавить спот
              </button>
            </div>
            <div
              v-for="spot in spots"
              :key="spot.id"
              class="tac-item-card spot-card"
              @click="focusOnMap(spot.latitude, spot.longitude, 15)"
            >
              <div class="item-top">
                <span class="item-title"><MapPin :size="15" :stroke-width="1.85" /> {{ spot.title }}</span>
                <span class="item-badge">{{ complexityLabels[spot.complexity] || 'Спот' }}</span>
              </div>
              <div v-if="spot.description" class="item-desc">{{ spot.description }}</div>
              <div v-if="canDeleteSpot(spot)" class="spot-card-actions">
                <button
                  class="mini-btn danger"
                  :disabled="removingSpotId === spot.id"
                  @click.stop="deleteSpot(spot)"
                >
                  <Trash2 :size="14" :stroke-width="1.85" />
                  {{ removingSpotId === spot.id ? 'Удаляем...' : 'Удалить спот' }}
                </button>
              </div>
            </div>
          </template>

          <!-- Riders -->
          <template v-else-if="activeTab === 'riders'">
            <div class="sheet-filters riders-filters">
              <button
                type="button"
                class="filter-chip company-filter"
                :class="{ active: onlyLookingCompany }"
                @click="onlyLookingCompany = !onlyLookingCompany"
              >
                <Handshake :size="15" :stroke-width="1.85" /> Только ищут компанию ({{ lookingCount }})
              </button>
            </div>
            <div
              v-if="visibleActiveRiders.length === 0 && (onlyLookingCompany || liveRideStore.liveRidersList.length === 0)"
              class="empty-state"
            >
              <p v-if="onlyLookingCompany">Сейчас никто не ищет компанию. Попробуйте позже или включите статус «Ищу компанию».</p>
              <p v-else>Сейчас на карте нет активных райдеров.</p>
            </div>
            <template v-if="!onlyLookingCompany">
              <div
                v-for="lr in liveRideStore.liveRidersList"
                :key="`live-${lr.userId}`"
                class="tac-item-card live-rider-card"
                @click="focusOnMap(lr.latitude, lr.longitude, 15)"
              >
                <div class="item-top">
                  <span class="item-title"><span class="live-dot"></span> @{{ lr.username }}</span>
                  <span class="item-badge live-badge">{{ Math.round(lr.speedKmh || 0) }} км/ч · LIVE</span>
                </div>
                <div class="item-meta">
                  <Bike v-if="lr.vehicleName" :size="14" :stroke-width="1.85" />
                  {{ lr.vehicleName || 'В колонне активного рейда' }}
                </div>
              </div>
            </template>
            <div
              v-for="rider in visibleActiveRiders"
              :key="rider.userId"
              class="tac-item-card"
              :class="rider.isLookingForCompany ? 'company-rider-card' : 'rider-card'"
              @click="focusOnMap(rider.latitude, rider.longitude, 14)"
            >
              <div class="item-top">
                <span class="item-title">
                  <Handshake v-if="rider.isLookingForCompany" :size="15" :stroke-width="1.85" />
                  @{{ rider.username }}
                </span>
                <span class="item-badge" :class="rider.isLookingForCompany ? 'company-badge' : 'online'">
                  {{ rider.isLookingForCompany ? 'Ищу компанию' : 'В сети' }}
                </span>
              </div>
              <div class="item-meta">
                <Bike :size="14" :stroke-width="1.85" />
                {{ rider.vehicleName || 'Техника не указана' }}
              </div>
              <div v-if="rider.lookingForCompanyNote" class="item-desc">«{{ rider.lookingForCompanyNote }}»</div>
              <div
                v-if="rider.isLookingForCompany && rider.userId !== authStore.user?.userId"
                class="sos-card-actions"
              >
                <button class="mini-btn" @click.stop="focusOnMap(rider.latitude, rider.longitude, 14)">
                  На карте
                </button>
                <button
                  class="mini-btn join-company"
                  :disabled="joiningUserId === rider.userId"
                  @click.stop="joinCompanyWithRider(rider)"
                >
                  <Handshake v-if="joiningUserId !== rider.userId" :size="14" :stroke-width="1.85" />
                  {{ joiningUserId === rider.userId ? 'Отправка...' : 'Присоединиться' }}
                </button>
              </div>
            </div>
          </template>

          <!-- SOS -->
          <template v-else-if="activeTab === 'sos'">
            <div v-if="appStore.activeSosSignals.length === 0" class="empty-state">
              <p>Активных сигналов бедствия нет. Всё спокойно.</p>
              <button class="empty-cta sos-cta" @click="appStore.showSosModal = true">
                <ShieldAlert :size="15" :stroke-width="1.85" /> Открыть SOS
              </button>
            </div>
            <div
              v-for="sos in appStore.activeSosSignals"
              :key="sos.id"
              class="tac-item-card sos-item-card"
            >
              <div class="item-top">
                <span class="item-title"><ShieldAlert :size="15" :stroke-width="1.85" /> @{{ sos.username }}</span>
                <span class="item-badge sos-badge">{{ sos.problemLabel }}</span>
              </div>
              <div class="item-desc">{{ sos.message }}</div>
              <div class="sos-card-actions">
                <button class="mini-btn" @click="focusOnMap(sos.latitude, sos.longitude, 15)">
                  На карте
                </button>
                <a
                  :href="`https://yandex.ru/maps/?rtext=~${sos.latitude},${sos.longitude}&rtt=auto`"
                  target="_blank"
                  rel="noopener"
                  class="mini-btn route"
                >
                  <Navigation :size="14" :stroke-width="1.85" /> Маршрут
                </a>
              </div>
            </div>
          </template>
        </div>
      </div>
    </section>

    <!-- Ride Details Modal -->
    <RideDetailModal
      v-if="selectedRide"
      :ride="selectedRide"
      @close="closeSelectedRide"
      @removed="onRideRemoved"
      @left="onRideLeft"
    />

    <!-- Мягкое приглашение войти для гостя -->
    <teleport to="body">
      <div v-if="guestPromptMessage" class="guest-prompt-backdrop" @click.self="guestPromptMessage = ''">
        <div class="guest-prompt-card" role="dialog" aria-modal="true" aria-label="Вход на сайт">
          <button class="guest-prompt-close" type="button" aria-label="Закрыть" @click="guestPromptMessage = ''">
            <X :size="18" :stroke-width="1.85" />
          </button>
          <div class="guest-prompt-icon"><Bike :size="30" :stroke-width="1.85" /></div>
          <h3>Войдите, чтобы продолжить</h3>
          <p>{{ guestPromptMessage }}</p>
          <div class="guest-prompt-actions">
            <button type="button" class="btn-secondary" @click="guestPromptMessage = ''">Позже</button>
            <button type="button" class="btn-primary" @click="goToLogin">Войти</button>
          </div>
        </div>
      </div>
    </teleport>
  </div>
</template>

<style scoped>
.map-wrapper {
  position: relative;
  width: 100%;
  height: 100%;
  overflow: hidden;
}

.map-container {
  width: 100%;
  height: 100%;
  filter: saturate(1.1) contrast(1.05);
}

:deep(.ymaps-2-1-79-copyrights-pane) {
  display: none !important;
}

/* Top Tactical Bar */
.tactical-map-bar {
  position: absolute;
  top: 10px;
  left: 10px;
  right: 10px;
  z-index: 950;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  padding: 6px;
  background: #12161f;
  border: 1px solid rgba(255, 255, 255, 0.14);
  border-radius: 12px;
  box-shadow: 0 8px 24px rgba(0, 0, 0, 0.5);
}

.season-segmented {
  display: flex;
  background: #0b0e13;
  border: 1px solid rgba(255, 255, 255, 0.08);
  border-radius: 8px;
  padding: 3px;
  gap: 3px;
}

.seg-btn {
  border: none;
  background: transparent;
  color: var(--text-muted);
  font-weight: 700;
  font-size: 0.8rem;
  padding: 7px 11px;
  border-radius: 6px;
  cursor: pointer;
  white-space: nowrap;
}

.seg-btn.active {
  background: var(--accent-primary);
  color: #fff;
}

.bar-actions {
  display: flex;
  align-items: center;
  gap: 6px;
}

.tac-icon-btn {
  min-width: 38px;
  height: 36px;
  border-radius: 8px;
  border: 1px solid rgba(255, 255, 255, 0.14);
  background: #1c222e;
  color: #fff;
  font-size: 1rem;
  cursor: pointer;
}

.tac-action-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  height: 36px;
  padding: 0 11px;
  border-radius: 8px;
  border: 1px solid rgba(255, 255, 255, 0.14);
  background: #1c222e;
  color: #fff;
  font-size: 0.8rem;
  font-weight: 700;
  text-decoration: none;
  cursor: pointer;
  white-space: nowrap;
}

.tac-action-btn.primary {
  background: var(--accent-primary);
  border-color: var(--accent-primary);
}

/* Quick Ride Panel */
.quick-ride-panel {
  position: absolute;
  top: 66px;
  left: 10px;
  right: 10px;
  max-width: 380px;
  margin-left: auto;
  z-index: 1250;
  max-height: calc(100% - 140px);
  overflow-y: auto;
  padding: 16px;
  display: flex;
  flex-direction: column;
  gap: 12px;
  background: #141820;
  border: 1px solid rgba(255, 186, 73, 0.45);
  border-radius: 14px;
  box-shadow: 0 12px 34px rgba(0, 0, 0, 0.65);
  box-sizing: border-box;
}

.quick-ride-panel h3 {
  margin: 0;
  color: #fff;
  font-size: 1.05rem;
}

.quick-step-block {
  display: flex;
  flex-direction: column;
  gap: 7px;
  min-width: 0;
}

.quick-step-title {
  font-size: 0.82rem;
  font-weight: 800;
  color: #ffba49;
  text-transform: uppercase;
  letter-spacing: 0.02em;
}

.quick-point-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  flex-wrap: wrap;
}

.quick-point-coords {
  font-family: monospace;
  font-size: 0.82rem;
  color: #d0d5dd;
  overflow-wrap: anywhere;
}

.quick-gps-btn {
  border: 1px solid rgba(255, 255, 255, 0.16);
  background: #1c222e;
  color: #fff;
  border-radius: 8px;
  padding: 6px 10px;
  font-size: 0.78rem;
  font-weight: 700;
  cursor: pointer;
  white-space: nowrap;
}

.quick-hint {
  color: var(--text-muted);
  font-size: 0.76rem;
  line-height: 1.35;
}

.quick-chips {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
}

.quick-chip {
  border: 1px solid rgba(255, 255, 255, 0.14);
  background: #1c222e;
  color: #d0d5dd;
  border-radius: 999px;
  padding: 7px 10px;
  font-size: 0.78rem;
  font-weight: 700;
  cursor: pointer;
  max-width: 100%;
}

.quick-chip.active {
  background: var(--accent-primary);
  border-color: var(--accent-primary);
  color: #fff;
}

.quick-title-input {
  width: 100%;
  box-sizing: border-box;
  min-width: 0;
}

.quick-submit-btn {
  min-height: 38px;
}

.tac-action-btn.quick {
  border-color: rgba(255, 186, 73, 0.55);
  color: #ffd166;
}

.quick-btn-text {
  margin-left: 4px;
}

/* Create Spot Panel */
.create-form {
  position: absolute;
  top: 66px;
  left: 10px;
  right: 10px;
  max-width: 380px;
  margin-left: auto;
  z-index: 1200;
  max-height: calc(100% - 140px);
  overflow-y: auto;
  padding: 16px;
  display: flex;
  flex-direction: column;
  gap: 10px;
  background: #141820;
  border: 1px solid rgba(255, 255, 255, 0.16);
  border-radius: 14px;
  box-shadow: 0 12px 34px rgba(0, 0, 0, 0.65);
}

.form-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
}
.form-header h3 { margin: 0; color: #fff; font-size: 1.05rem; }
.close-form-btn {
  background: #1c222e;
  border: 1px solid rgba(255, 255, 255, 0.12);
  color: #fff;
  width: 30px;
  height: 30px;
  border-radius: 8px;
  cursor: pointer;
}

.input-field {
  width: 100%;
  padding: 10px 12px;
  border-radius: 8px;
  border: 1px solid rgba(255, 255, 255, 0.14);
  background: #1c222e;
  color: white;
  outline: none;
  font-size: 0.9rem;
}
.input-field:focus { border-color: var(--accent-primary); }
.textarea { min-height: 70px; resize: vertical; }

.form-group { display: flex; flex-direction: column; gap: 6px; }
.field-label { font-size: 0.78rem; color: var(--text-muted); font-weight: 700; }

.skill-selector { display: flex; flex-wrap: wrap; gap: 6px; }
.skill-btn {
  padding: 6px 10px;
  border: 1px solid rgba(255, 255, 255, 0.14);
  border-radius: 8px;
  background: #1c222e;
  color: var(--text-muted);
  cursor: pointer;
  font-size: 0.78rem;
  font-weight: 700;
}
.skill-btn.active {
  background: var(--accent-primary);
  color: #fff;
  border-color: var(--accent-primary);
}

.form-error {
  color: #fda29b;
  font-size: 0.85rem;
  padding: 8px 12px;
  background: rgba(217, 45, 32, 0.15);
  border-radius: 8px;
  border: 1px solid rgba(240, 68, 56, 0.35);
}

.form-actions { display: flex; justify-content: flex-end; gap: 8px; }
.btn-secondary {
  background: #1c222e;
  border: 1px solid rgba(255, 255, 255, 0.16);
  color: white;
  padding: 8px 14px;
  border-radius: 8px;
  cursor: pointer;
  font-weight: 600;
}
.save-spot-btn {
  padding: 8px 16px;
}

/* Tactical Bottom Sheet */
.map-bottom-sheet {
  position: absolute;
  left: 10px;
  right: 10px;
  bottom: 10px;
  z-index: 950;
  background: #12161f;
  border: 1px solid rgba(255, 255, 255, 0.16);
  border-radius: 16px;
  box-shadow: 0 -8px 28px rgba(0, 0, 0, 0.55);
  overflow: hidden;
  max-width: 560px;
  margin: 0 auto;
}

.sheet-peek {
  padding: 8px 12px 10px 12px;
  cursor: pointer;
  user-select: none;
}

.sheet-handle {
  width: 38px;
  height: 4px;
  border-radius: 999px;
  background: rgba(255, 255, 255, 0.28);
  margin: 0 auto 8px auto;
}

.sheet-summary-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
}

.summary-chips {
  display: flex;
  align-items: center;
  gap: 6px;
  flex: 1;
  overflow-x: auto;
}

.summary-chip {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  padding: 7px 10px;
  border-radius: 8px;
  border: 1px solid rgba(255, 255, 255, 0.12);
  background: #1c222e;
  color: #fff;
  font-size: 0.82rem;
  cursor: pointer;
  white-space: nowrap;
}

.summary-chip.active {
  border-color: var(--accent-primary);
  background: rgba(255, 90, 31, 0.14);
}

.summary-chip.sos-chip.alert {
  border-color: #f04438;
  background: rgba(217, 45, 32, 0.25);
  color: #fda29b;
}

.sheet-chevron {
  width: 34px;
  height: 34px;
  border-radius: 8px;
  border: 1px solid rgba(255, 255, 255, 0.12);
  background: #1c222e;
  color: #fff;
  font-size: 0.78rem;
  cursor: pointer;
  flex-shrink: 0;
}

.sheet-body {
  border-top: 1px solid rgba(255, 255, 255, 0.1);
  display: flex;
  flex-direction: column;
  max-height: 44vh;
}

.sheet-tabs {
  display: grid;
  grid-template-columns: repeat(4, 1fr);
  gap: 4px;
  padding: 8px 10px;
  background: #0e1219;
  border-bottom: 1px solid rgba(255, 255, 255, 0.08);
}

.sheet-tabs button {
  padding: 7px 4px;
  border: 1px solid transparent;
  border-radius: 7px;
  background: transparent;
  color: var(--text-muted);
  font-size: 0.73rem;
  font-weight: 700;
  cursor: pointer;
  white-space: nowrap;
}

.sheet-tabs button.active {
  background: #1c222e;
  color: #fff;
  border-color: var(--accent-primary);
}

.sheet-tabs button.sos-tab.active {
  border-color: #f04438;
  color: #fda29b;
}

.sheet-list {
  padding: 10px;
  overflow-y: auto;
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.tac-item-card {
  padding: 11px 12px;
  border-radius: 10px;
  background: #1a202c;
  border: 1px solid rgba(255, 255, 255, 0.1);
  border-left: 4px solid var(--accent-primary);
  cursor: pointer;
}

.tac-item-card.spot-card {
  border-left-color: #f79009;
}

.tac-item-card.rider-card {
  border-left-color: #00c8ff;
}

.tac-item-card.sos-item-card {
  border-left-color: #f04438;
  cursor: default;
}

.item-top {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  margin-bottom: 4px;
}

.item-title {
  font-weight: 700;
  font-size: 0.92rem;
  color: #fff;
}

.item-badge {
  font-size: 0.7rem;
  font-weight: 800;
  padding: 2px 7px;
  border-radius: 6px;
  background: #0b0e13;
  color: var(--text-muted);
  border: 1px solid rgba(255, 255, 255, 0.12);
  white-space: nowrap;
}

.item-badge.online {
  color: #32d583;
  border-color: rgba(50, 213, 131, 0.35);
}

.item-badge.sos-badge {
  color: #fda29b;
  border-color: rgba(240, 68, 56, 0.5);
}

.item-meta {
  font-size: 0.78rem;
  color: var(--text-muted);
  margin-bottom: 2px;
}

.item-desc {
  font-size: 0.82rem;
  color: #d0d5dd;
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
}

.sos-card-actions {
  display: flex;
  gap: 8px;
  margin-top: 8px;
}

/* City selector */
.city-pill-btn {
  position: absolute;
  top: 62px;
  left: 10px;
  z-index: 945;
  display: inline-flex;
  align-items: center;
  gap: 5px;
  max-width: calc(100% - 90px);
  height: 34px;
  padding: 0 12px;
  border-radius: 10px;
  border: 1px solid rgba(255, 255, 255, 0.14);
  background: #12161f;
  color: #fff;
  font-size: 0.82rem;
  font-weight: 700;
  cursor: pointer;
  box-shadow: 0 6px 18px rgba(0, 0, 0, 0.45);
}

.city-pill-btn.active,
.city-pill-btn:hover {
  border-color: var(--accent-primary);
}

.city-pill-name {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.city-picker-panel {
  position: absolute;
  top: 102px;
  left: 10px;
  right: 10px;
  max-width: 360px;
  z-index: 1300;
  display: flex;
  flex-direction: column;
  gap: 8px;
  padding: 10px;
  border-radius: 14px;
  background: #141820;
  border: 1px solid rgba(255, 255, 255, 0.14);
  box-shadow: 0 16px 40px rgba(0, 0, 0, 0.65);
  box-sizing: border-box;
}

.city-picker-head {
  display: flex;
  align-items: center;
  gap: 6px;
}

.city-search-input {
  flex: 1;
  min-width: 0;
  box-sizing: border-box;
}

.city-results {
  display: flex;
  flex-direction: column;
  gap: 4px;
  max-height: 240px;
  overflow-y: auto;
}

.city-option-btn {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  width: 100%;
  padding: 9px 10px;
  border-radius: 8px;
  border: 1px solid transparent;
  background: #1c222e;
  color: #fff;
  font-size: 0.84rem;
  font-weight: 600;
  text-align: left;
  cursor: pointer;
  box-sizing: border-box;
}

.city-option-btn small {
  color: var(--text-muted);
  font-size: 0.72rem;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.city-option-btn.selected,
.city-option-btn:hover {
  border-color: var(--accent-primary);
}

.city-gps-option {
  justify-content: center;
  color: var(--accent-primary);
}

.city-loading,
.city-empty {
  padding: 12px;
  text-align: center;
  color: var(--text-muted);
  font-size: 0.82rem;
}

/* Map filters */
.sheet-filters {
  display: flex;
  flex-direction: column;
  gap: 6px;
  margin-bottom: 4px;
}

.riders-filters {
  flex-direction: row;
  flex-wrap: wrap;
}

.filter-row {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
  max-width: 100%;
}

.filter-chip {
  padding: 6px 10px;
  border-radius: 999px;
  border: 1px solid rgba(255, 255, 255, 0.14);
  background: #141820;
  color: var(--text-muted);
  font-size: 0.74rem;
  font-weight: 700;
  cursor: pointer;
  white-space: nowrap;
}

.filter-chip.active {
  background: rgba(255, 90, 31, 0.16);
  border-color: var(--accent-primary);
  color: #fff;
}

.filter-chip.company-filter.active {
  background: rgba(18, 183, 106, 0.18);
  border-color: #12b76a;
  color: #6ce9a6;
}

.mini-btn {
  padding: 6px 10px;
  border-radius: 7px;
  border: 1px solid rgba(255, 255, 255, 0.14);
  background: #0b0e13;
  color: #fff;
  font-size: 0.78rem;
  font-weight: 700;
  text-decoration: none;
  cursor: pointer;
}

.mini-btn.route {
  background: #d92d20;
  border-color: #d92d20;
}

.mini-btn.danger {
  background: rgba(217, 45, 32, 0.18);
  border-color: rgba(217, 45, 32, 0.6);
  color: #ffb4ab;
}

.mini-btn.danger:disabled {
  opacity: 0.6;
  cursor: not-allowed;
}

.spot-card-actions {
  display: flex;
  gap: 8px;
  margin-top: 8px;
}

.empty-state {
  text-align: center;
  padding: 16px 12px;
  color: var(--text-muted);
  font-size: 0.85rem;
}

.empty-cta {
  display: inline-block;
  margin-top: 10px;
  padding: 8px 14px;
  border-radius: 8px;
  background: var(--accent-primary);
  color: #fff;
  border: none;
  font-weight: 700;
  font-size: 0.82rem;
  text-decoration: none;
  cursor: pointer;
}

.empty-cta.sos-cta {
  background: #d92d20;
}

:deep(.sos-map-beacon) {
  width: 40px;
  height: 40px;
  border-radius: 50%;
  background: radial-gradient(circle, #f04438 0%, #912018 100%);
  border: 3px solid #ffffff;
  color: #ffffff;
  font-weight: 900;
  font-size: 11px;
  display: flex;
  align-items: center;
  justify-content: center;
  box-shadow: 0 0 0 0 rgba(240, 68, 56, 0.85);
  animation: beaconPulse 1.2s infinite;
}

@keyframes beaconPulse {
  0% { box-shadow: 0 0 0 0 rgba(240, 68, 56, 0.85); }
  70% { box-shadow: 0 0 0 18px rgba(240, 68, 56, 0); }
  100% { box-shadow: 0 0 0 0 rgba(240, 68, 56, 0); }
}

/* Live Convoy Telemetry HUD */
.live-hud-bar {
  position: absolute;
  top: 66px;
  left: 10px;
  right: 10px;
  z-index: 940;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  padding: 8px 10px;
  background: #0d1f18;
  border: 1px solid rgba(18, 183, 106, 0.55);
  border-radius: 12px;
  box-shadow: 0 8px 20px rgba(0, 0, 0, 0.5);
}

.live-hud-left {
  display: flex;
  align-items: center;
  gap: 8px;
  min-width: 0;
  flex: 1;
}

.live-hud-dot {
  width: 10px;
  height: 10px;
  border-radius: 50%;
  background: #12b76a;
  box-shadow: 0 0 10px #12b76a;
  flex-shrink: 0;
}

.live-hud-info {
  display: flex;
  flex-direction: column;
  min-width: 0;
}

.live-hud-title {
  font-size: 0.78rem;
  font-weight: 800;
  color: #6ce9a6;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.live-hud-stats {
  font-size: 0.75rem;
  color: #e4e7ec;
  font-weight: 600;
}

.hud-err {
  color: #fda29b;
}

.live-hud-actions {
  display: flex;
  align-items: center;
  gap: 5px;
  flex-shrink: 0;
}

.hud-btn {
  border: none;
  border-radius: 7px;
  padding: 6px 9px;
  font-size: 0.75rem;
  font-weight: 800;
  cursor: pointer;
}

.hud-btn.sos {
  background: #d92d20;
  color: #fff;
}

.hud-btn.save {
  background: #12b76a;
  color: #062115;
}

.hud-btn.stop {
  background: #1c222e;
  color: #fff;
  border: 1px solid rgba(255, 255, 255, 0.16);
}

.tac-item-card.live-rider-card {
  border-left-color: #12b76a;
}

.item-badge.live-badge {
  color: #6ce9a6;
  border-color: rgba(18, 183, 106, 0.45);
}

:deep(.live-rider-pin) {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 2px;
}

:deep(.live-rider-ring) {
  width: 38px;
  height: 38px;
  border-radius: 50%;
  border: 3px solid #12b76a;
  background-size: cover;
  background-position: center;
  background-color: #141820;
  box-shadow: 0 0 0 4px rgba(18, 183, 106, 0.28);
}

:deep(.live-rider-speed) {
  padding: 1px 6px;
  border-radius: 999px;
  color: #0b0e13;
  font-size: 10px;
  font-weight: 900;
  white-space: nowrap;
  box-shadow: 0 2px 6px rgba(0, 0, 0, 0.55);
}

/* Looking for Company Controls & Markers */
.tac-company-btn {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  height: 36px;
  padding: 0 10px;
  border-radius: 8px;
  border: 1px solid rgba(18, 183, 106, 0.45);
  background: rgba(18, 183, 106, 0.14);
  color: #6ce9a6;
  font-size: 0.78rem;
  font-weight: 800;
  cursor: pointer;
  white-space: nowrap;
}

.tac-company-btn.active {
  background: #12b76a;
  color: #062115;
  border-color: #12b76a;
  box-shadow: 0 0 14px rgba(18, 183, 106, 0.55);
}

.company-popover {
  position: absolute;
  top: 64px;
  left: 10px;
  right: 10px;
  max-width: 380px;
  margin-left: auto;
  z-index: 1200;
  padding: 14px;
  display: flex;
  flex-direction: column;
  gap: 10px;
  background: #141820;
  border: 1px solid rgba(18, 183, 106, 0.5);
  border-radius: 14px;
  box-shadow: 0 12px 30px rgba(0, 0, 0, 0.65);
}

.company-hint {
  font-size: 0.8rem;
  color: var(--text-muted);
  margin: 0;
}

.btn-company-submit {
  background: #12b76a;
  color: #062115;
  border: none;
  border-radius: 8px;
  padding: 9px 14px;
  font-weight: 800;
  font-size: 0.84rem;
  cursor: pointer;
}

.company-match-banner {
  position: absolute;
  top: 66px;
  left: 10px;
  right: 10px;
  z-index: 940;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  padding: 10px 12px;
  border-radius: 12px;
  background: #0d2419;
  border: 1px solid #12b76a;
  color: #ecfdf3;
  font-size: 0.82rem;
  box-shadow: 0 8px 22px rgba(0, 0, 0, 0.5);
}

.company-banner-actions {
  display: flex;
  align-items: center;
  gap: 6px;
}

.banner-show-btn {
  background: #12b76a;
  color: #062115;
  border: none;
  border-radius: 7px;
  padding: 6px 10px;
  font-weight: 800;
  font-size: 0.78rem;
  cursor: pointer;
}

.banner-close-btn {
  background: rgba(255, 255, 255, 0.14);
  color: #fff;
  border: none;
  border-radius: 7px;
  width: 28px;
  height: 28px;
  cursor: pointer;
}

.summary-chip.company-alert {
  border-color: #12b76a;
  background: rgba(18, 183, 106, 0.18);
  color: #6ce9a6;
}

.tac-item-card.company-rider-card {
  border-left-color: #12b76a;
  background: #14221d;
}

.item-badge.company-badge {
  color: #062115;
  background: #12b76a;
  border-color: #12b76a;
}

.mini-btn.join-company {
  background: #12b76a;
  color: #062115;
  border-color: #12b76a;
}

:deep(.company-rider-pin) {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 3px;
}

:deep(.company-rider-ring) {
  width: 42px;
  height: 42px;
  border-radius: 50%;
  border: 3px solid #12b76a;
  background-size: cover;
  background-position: center;
  background-color: #141820;
  box-shadow: 0 0 0 5px rgba(18, 183, 106, 0.35);
}

:deep(.company-rider-chip) {
  padding: 2px 7px;
  border-radius: 999px;
  background: #12b76a;
  color: #062115;
  font-size: 10px;
  font-weight: 900;
  white-space: nowrap;
  box-shadow: 0 2px 8px rgba(0, 0, 0, 0.6);
}

.guest-prompt-backdrop {
  position: fixed;
  inset: 0;
  z-index: 1800;
  background: rgba(5, 7, 10, 0.78);
  backdrop-filter: blur(4px);
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 16px;
  box-sizing: border-box;
}
.guest-prompt-card {
  position: relative;
  width: 100%;
  max-width: 380px;
  max-height: 85vh;
  overflow-y: auto;
  padding: 24px 20px 20px;
  border-radius: 16px;
  background: #141820;
  border: 1px solid rgba(255, 255, 255, 0.14);
  box-shadow: 0 18px 50px rgba(0, 0, 0, 0.65);
  color: #fff;
  text-align: center;
}
.guest-prompt-close {
  position: absolute;
  top: 8px;
  right: 8px;
  width: 44px;
  height: 44px;
  border: none;
  border-radius: 50%;
  background: rgba(255, 255, 255, 0.08);
  color: #fff;
  font-size: 1rem;
  cursor: pointer;
}
.guest-prompt-icon { font-size: 2.2rem; margin-bottom: 8px; }
.guest-prompt-card h3 { margin: 0 0 8px; font-size: 1.15rem; }
.guest-prompt-card p { margin: 0 0 18px; color: var(--text-muted); font-size: 0.9rem; line-height: 1.5; }
.guest-prompt-actions { display: flex; gap: 10px; justify-content: center; }
.guest-prompt-actions button { flex: 1; min-height: 44px; font-weight: 700; }
.guest-prompt-actions .btn-secondary { background: #1c222e; border: 1px solid rgba(255, 255, 255, 0.16); color: #fff; border-radius: 9px; }
.guest-prompt-actions .btn-primary { background: var(--accent-primary); border: none; color: #fff; border-radius: 9px; }

@media (max-width: 480px) {
  .tactical-map-bar {
    flex-wrap: wrap;
    row-gap: 5px;
  }
  .bar-actions {
    flex: 1 1 100%;
    justify-content: space-between;
  }
  .city-pill-btn { top: 112px; }
  .company-match-banner { top: 112px; }
  .city-picker-panel,
  .company-popover,
  .quick-ride-panel,
  .create-form {
    top: 152px;
    max-height: calc(100% - 190px);
  }
}

@media (max-width: 768px) {
  .company-btn-text {
    display: none;
  }

  .tactical-map-bar {
    left: 8px;
    right: 8px;
    padding: 5px;
    gap: 4px;
    box-sizing: border-box;
    max-width: calc(100% - 16px);
  }

  .season-segmented {
    padding: 2px;
    gap: 2px;
    flex-shrink: 1;
    min-width: 0;
  }

  .seg-btn {
    min-height: 40px;
    padding: 6px 8px;
    font-size: 0.74rem;
  }

  .bar-actions {
    gap: 4px;
    flex-shrink: 0;
  }

  .tac-icon-btn {
    min-width: 44px;
    width: 44px;
    height: 44px;
    font-size: 0.95rem;
    padding: 0;
  }

  .tac-company-btn {
    height: 44px;
    min-width: 44px;
    padding: 0 8px;
    font-size: 0.85rem;
  }

  .tac-action-btn {
    height: 44px;
    padding: 0 8px;
    font-size: 0.75rem;
  }

  .tac-quick-btn {
    min-width: 44px;
    padding: 0 8px;
  }

  .quick-btn-text {
    display: none;
  }

  .close-form-btn {
    width: 44px;
    height: 44px;
    flex-shrink: 0;
  }

  .quick-gps-btn,
  .quick-chip,
  .skill-btn,
  .banner-show-btn {
    min-height: 40px;
  }

  .banner-close-btn {
    width: 44px;
    height: 44px;
  }

  .input-field {
    min-height: 44px;
    box-sizing: border-box;
  }

  .summary-chip {
    min-height: 40px;
  }

  .sheet-chevron {
    width: 44px;
    height: 44px;
  }

  .sheet-tabs button {
    min-height: 44px;
  }

  .mini-btn {
    min-height: 40px;
  }

  .form-actions button,
  .btn-company-submit {
    min-height: 44px;
  }

  .quick-ride-panel {
    top: 62px;
    left: 8px;
    right: 8px;
    max-width: none;
    max-height: calc(100% - 90px);
    padding: 14px;
    box-sizing: border-box;
  }

  .quick-ride-panel .form-actions {
    flex-wrap: wrap;
  }

  .quick-ride-panel .form-actions button {
    flex: 1 1 140px;
    min-width: 0;
  }

  .map-bottom-sheet {
    left: 8px;
    right: 8px;
    bottom: 8px;
    border-radius: 14px;
  }

  .create-form {
    top: 62px;
    left: 8px;
    right: 8px;
    max-width: none;
  }
}

@media (max-width: 480px) {
  .quick-ride-panel,
  .create-form {
    top: 152px;
    max-height: calc(100% - 190px);
  }
  .company-popover,
  .city-picker-panel {
    top: 152px;
    max-height: calc(100% - 190px);
    overflow-y: auto;
  }
}

/* ===== UI v2: clean map hero ===== */
.map-top-capsule {
  position: absolute;
  top: 10px;
  left: 10px;
  right: 10px;
  z-index: 960;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  pointer-events: none;
}

.map-top-capsule > * {
  pointer-events: auto;
}

.map-top-capsule .city-pill-btn {
  position: static;
  top: auto;
  left: auto;
  z-index: auto;
  display: inline-flex;
  align-items: center;
  gap: 7px;
  height: 40px;
  max-width: min(58vw, 300px);
  padding: 0 11px 0 12px;
  border-radius: 12px;
  border: 1px solid rgba(255, 255, 255, 0.12);
  background: rgba(17, 21, 29, 0.96);
  color: var(--text-primary);
  font-size: 0.82rem;
  font-weight: 600;
  box-shadow: 0 8px 22px rgba(0, 0, 0, 0.4);
}

.map-top-capsule .city-pill-btn > svg:first-child {
  color: var(--accent-primary);
  flex-shrink: 0;
}

.map-top-capsule .city-pill-btn:hover,
.map-top-capsule .city-pill-btn.active {
  border-color: rgba(255, 255, 255, 0.22);
}

.city-chevron {
  color: var(--text-muted);
  flex-shrink: 0;
  transition: transform 0.18s ease;
}

.city-chevron.open {
  transform: rotate(180deg);
}

.map-top-capsule .season-segmented {
  margin-left: auto;
  display: flex;
  align-items: center;
  gap: 2px;
  padding: 3px;
  border-radius: 12px;
  border: 1px solid rgba(255, 255, 255, 0.12);
  background: rgba(17, 21, 29, 0.96);
  box-shadow: 0 8px 22px rgba(0, 0, 0, 0.4);
  flex-shrink: 0;
}

.map-top-capsule .seg-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 5px;
  height: 34px;
  padding: 0 10px;
  border-radius: 9px;
  border: none;
  background: transparent;
  color: var(--text-muted);
  font-size: 0.76rem;
  font-weight: 600;
}

.map-top-capsule .seg-btn.active {
  background: var(--accent-primary);
  color: #fff;
}

/* Dark floating map controls */
.map-controls {
  position: absolute;
  top: 66px;
  right: 12px;
  z-index: 955;
  display: flex;
  flex-direction: column;
  align-items: flex-end;
  gap: 8px;
}

.map-control-btn {
  width: 40px;
  height: 40px;
  padding: 0;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  border-radius: 11px;
  border: 1px solid rgba(255, 255, 255, 0.12);
  background: rgba(17, 21, 29, 0.96);
  color: var(--text-secondary);
  box-shadow: 0 8px 20px rgba(0, 0, 0, 0.4);
  cursor: pointer;
  transition: color 0.15s ease, background 0.15s ease, border-color 0.15s ease;
}

.map-control-btn:hover:not(:disabled) {
  background: var(--bg-surface-elevated);
  color: #fff;
  border-color: rgba(255, 255, 255, 0.22);
}

.map-control-btn.active {
  color: var(--accent-primary);
  border-color: rgba(255, 90, 31, 0.45);
}

.map-control-btn:disabled {
  opacity: 0.55;
  cursor: wait;
}

.map-layer-wrap { position: relative; }

.layer-menu {
  position: absolute;
  top: 0;
  right: 48px;
  min-width: 132px;
  padding: 6px;
  display: flex;
  flex-direction: column;
  gap: 2px;
  border-radius: 12px;
  border: var(--border-strong);
  background: var(--bg-card);
  box-shadow: 0 12px 30px rgba(0, 0, 0, 0.55);
  z-index: 1300;
}

.layer-option {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
  width: 100%;
  min-height: 38px;
  padding: 0 10px;
  border: none;
  border-radius: 8px;
  background: transparent;
  color: var(--text-secondary);
  font-size: 0.82rem;
  font-weight: 600;
  white-space: nowrap;
  cursor: pointer;
}

.layer-option:hover { background: rgba(255, 255, 255, 0.05); color: #fff; }
.layer-option.active { background: rgba(255, 90, 31, 0.12); color: #fff; }
.layer-option.active svg { color: var(--accent-primary); }

/* Bottom sheet v2 */
.map-bottom-sheet {
  background: #10141c;
  border: var(--border-glass);
  border-radius: 16px;
  box-shadow: 0 -12px 30px rgba(0, 0, 0, 0.45);
}

.sheet-peek { padding: 8px 10px 10px; }
.sheet-handle { margin: 0 auto 8px auto; background: rgba(255, 255, 255, 0.2); }

.sheet-actions-row {
  display: flex;
  align-items: center;
  gap: 6px;
  overflow-x: auto;
  scrollbar-width: none;
}

.sheet-actions-row::-webkit-scrollbar { display: none; }

.sheet-action-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 5px;
  height: 38px;
  padding: 0 10px;
  border-radius: 10px;
  border: var(--border-glass);
  background: var(--bg-surface-elevated);
  color: var(--text-secondary);
  font-size: 0.76rem;
  font-weight: 600;
  white-space: nowrap;
  cursor: pointer;
  flex-shrink: 0;
  transition: color 0.15s ease, border-color 0.15s ease, background 0.15s ease;
}

.sheet-action-btn svg { color: var(--text-muted); flex-shrink: 0; }
.sheet-action-btn:hover { color: #fff; border-color: rgba(255, 255, 255, 0.18); }

.sheet-action-btn.company {
  border-color: rgba(16, 185, 129, 0.32);
  background: rgba(16, 185, 129, 0.1);
  color: #6ee7b7;
}

.sheet-action-btn.company svg { color: #6ee7b7; }

.sheet-action-btn.company.active {
  background: #10b981;
  border-color: #10b981;
  color: #052e1f;
  box-shadow: 0 0 14px rgba(16, 185, 129, 0.25);
}

.sheet-action-btn.company.active svg { color: #052e1f; }

.sheet-chevron {
  width: 38px;
  height: 38px;
  padding: 0;
  margin-left: auto;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  flex-shrink: 0;
  border-radius: 10px;
  border: var(--border-glass);
  background: var(--bg-surface-elevated);
  color: var(--text-secondary);
  cursor: pointer;
}

.sheet-body {
  border-top: var(--border-glass);
  max-height: min(48vh, 430px);
}

.sheet-tabs {
  display: flex;
  gap: 4px;
  padding: 8px 8px 6px;
  background: #0c1016;
  border-bottom: var(--border-glass);
}

.sheet-tabs button {
  flex: 1 1 0;
  min-width: 0;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 5px;
  min-height: 38px;
  padding: 8px 4px;
  border: 1px solid transparent;
  border-radius: 9px;
  background: transparent;
  color: var(--text-muted);
  font-size: 0.74rem;
  font-weight: 600;
  white-space: nowrap;
  cursor: pointer;
}

.tab-count {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-width: 18px;
  height: 18px;
  padding: 0 5px;
  border-radius: 999px;
  background: rgba(255, 255, 255, 0.07);
  color: var(--text-secondary);
  font-size: 0.66rem;
  font-weight: 600;
}

.sheet-tabs button.active {
  background: var(--bg-surface-elevated);
  color: #fff;
  border-color: rgba(255, 255, 255, 0.1);
}

.sheet-tabs button.active .tab-count {
  background: rgba(255, 90, 31, 0.18);
  color: #fff;
}

.sheet-tabs button.sos-tab.active {
  border-color: rgba(239, 68, 68, 0.45);
  color: #fca5a5;
}

.sheet-tabs button.sos-tab.active .tab-count {
  background: rgba(239, 68, 68, 0.2);
  color: #fca5a5;
}

.sheet-list {
  padding: 10px 10px calc(20px + env(safe-area-inset-bottom));
}

.item-title { display: inline-flex; align-items: center; gap: 6px; min-width: 0; }
.item-meta { display: flex; align-items: center; gap: 6px; }
.item-title svg, .item-meta svg { flex-shrink: 0; color: var(--text-muted); }
.item-title svg { color: var(--accent-primary); }

.mini-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 5px;
}

.empty-cta {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 5px;
}

.form-header h3 {
  display: flex;
  align-items: center;
  gap: 7px;
}

.form-header .close-form-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: 38px;
  height: 38px;
  padding: 0;
}

.form-error {
  display: flex;
  align-items: center;
  gap: 6px;
}

.quick-ride-panel .btn-primary,
.quick-submit-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
}

.quick-full-link {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 4px;
  min-height: 40px;
  margin-top: 2px;
  padding-top: 8px;
  border-top: var(--border-glass);
  color: var(--text-secondary);
  font-size: 0.8rem;
  font-weight: 600;
  text-decoration: none;
}

.quick-full-link:hover { color: var(--accent-primary); }

.quick-gps-btn {
  display: inline-flex;
  align-items: center;
  gap: 5px;
}

.live-hud-stats {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 8px;
}

.hud-stat {
  display: inline-flex;
  align-items: center;
  gap: 4px;
}

.hud-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 5px;
  padding: 6px 8px;
}

.live-dot {
  display: inline-block;
  width: 8px;
  height: 8px;
  border-radius: 50%;
  background: #10b981;
  box-shadow: 0 0 8px #10b981;
}

.company-banner-text {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  min-width: 0;
  flex: 1;
}

.company-banner-text svg { flex-shrink: 0; color: #6ee7b7; }

.banner-close-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
}

.guest-prompt-icon {
  display: flex;
  justify-content: center;
  color: var(--accent-primary);
  line-height: 1;
  margin-bottom: 10px;
}

.guest-prompt-close {
  display: inline-flex;
  align-items: center;
  justify-content: center;
}

.city-gps-option {
  display: flex;
  align-items: center;
  gap: 8px;
}

.live-hud-bar { top: 64px; }

.city-picker-panel,
.company-popover,
.quick-ride-panel,
.create-form {
  top: 64px;
  max-height: calc(100% - 150px);
}

.city-picker-panel {
  overflow-y: auto;
}

@media (max-width: 768px) {
  .map-top-capsule {
    top: 8px;
    left: 8px;
    right: 8px;
  }

  .map-top-capsule .city-pill-btn {
    height: 40px;
    padding: 0 10px;
    font-size: 0.78rem;
    max-width: calc(100% - 146px);
  }

  .map-top-capsule .seg-btn {
    height: 34px;
    padding: 0 8px;
    font-size: 0.72rem;
  }

  .map-controls {
    top: 58px;
    right: 10px;
  }

  .map-control-btn {
    width: 42px;
    height: 42px;
  }

  .layer-menu { right: 50px; }
  .layer-option { min-height: 44px; }

  .sheet-action-btn { height: 44px; padding: 0 8px; font-size: 0.72rem; }
  .sheet-chevron { width: 44px; height: 44px; }
  .sheet-tabs button { min-height: 44px; padding: 8px 3px; font-size: 0.71rem; }
  .sheet-body { max-height: min(48vh, 410px); }
  .map-bottom-sheet { left: 8px; right: 8px; bottom: 8px; }

  .city-picker-panel,
  .company-popover,
  .quick-ride-panel,
  .create-form {
    top: 60px;
    left: 8px;
    right: 8px;
    max-width: none;
    max-height: calc(100% - 78px);
  }

  .live-hud-bar { top: 58px; }
}
</style>
