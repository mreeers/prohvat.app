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
import RideDetailModal from './RideDetailModal.vue'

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

// Default to Moscow, will try geolocation
let currentLat = 55.7558
let currentLng = 37.6173

const rides = ref<any[]>([])
const spots = ref<any[]>([])
const activeRiders = ref<any[]>([])
const selectedRide = ref<any | null>(null)
const gpsBusy = ref(false)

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

const complexityColors: Record<number, string> = {
  1: '#12b76a',
  2: '#73b839',
  3: '#f79009',
  4: '#f04438',
  5: '#b42318'
}

const complexityLabels: Record<number, string> = {
  1: 'Лайт',
  2: 'Средний',
  3: 'Хард',
  4: 'Эксперт',
  5: 'Экстрим'
}

const setSeason = (season: 'enduro' | 'snowmobile') => {
  appStore.currentSeason = season
}

const openSheetTab = (tab: 'rides' | 'spots' | 'riders' | 'sos') => {
  if (sheetExpanded.value && activeTab.value === tab) {
    sheetExpanded.value = false
    return
  }
  activeTab.value = tab
  sheetExpanded.value = true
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
    if (map) {
      map.setCenter([currentLat, currentLng], 14, { duration: 250 })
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
  showCreateForm.value = true
}

const toggleCompanyMode = async (enable: boolean) => {
  if (!authStore.isAuthenticated()) {
    router.push('/auth/login')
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
    toast.error(err.response?.data?.Error || 'Не удалось обновить статус')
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
    router.push('/auth/login')
    return
  }

  joiningUserId.value = rider.userId
  try {
    await api.post(`/profile/${rider.userId}/join-company`, {})
    toast.success(`Отправили сообщение @${rider.username}! Открываем чат...`)
    await router.push('/messages')
  } catch (err: any) {
    toast.error(err.response?.data?.Error || 'Не удалось отправить запрос')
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
    toast.error(err.response?.data?.Error || err.response?.data?.error || 'Не удалось удалить спот')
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

const createSpot = async () => {
  createError.value = ''
  if (!newTitle.value.trim()) {
    createError.value = 'Введите название спота'
    return
  }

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
    createError.value = err.response?.data?.Error || 'Ошибка при добавлении спота'
  }
}

const updateMapMarkers = () => {
  if (!map || !ymaps) return
  map.geoObjects.removeAll()

  // Rides
  rides.value.forEach(ride => {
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
        `<div style="background-color:${color};width:28px;height:28px;border-radius:8px;display:flex;align-items:center;justify-content:center;color:white;font-size:14px;border:2px solid #0b0e13;box-shadow:0 2px 10px rgba(0,0,0,0.6);">🏍️</div>`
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
      balloonContentHeader: `<b>📍 Спот: ${safeSpotTitle}</b>`,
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
  activeRiders.value.forEach(rider => {
    const isLooking = !!rider.isLookingForCompany
    const isMe = rider.userId === authStore.user?.userId
    const isStreet = rider.vehicleCategoryName === 'Дорожный мотоцикл'
    const ringColor = isLooking ? '#12b76a' : (isStreet ? '#00c8ff' : '#ff5a1f')
    const fallbackAvatar = 'https://ui-avatars.com/api/?name=' + encodeURIComponent(rider.username || 'rider')
    const avatar = rider.avatarUrl
      ? sanitizeUrl(resolveMediaUrl(rider.avatarUrl), fallbackAvatar)
      : fallbackAvatar
    const safeUsername = escapeHtml(rider.username)
    const safeRiderId = escapeHtml(rider.userId)
    const vehicleText = rider.vehicleName ? `<br>🏍️ ${escapeHtml(rider.vehicleName)}` : ''
    const noteHtml = isLooking && rider.lookingForCompanyNote
      ? `<div style="margin-top:4px;color:#067647;font-weight:600;">«${escapeHtml(rider.lookingForCompanyNote)}»</div>`
      : ''
    const joinBtnHtml = isLooking && !isMe
      ? `<button id="btn-join-company-${safeRiderId}" style="margin-top:8px;padding:7px 12px;background:#12b76a;color:#062115;border:none;border-radius:7px;font-weight:800;cursor:pointer;">🤝 Присоединиться</button>`
      : ''

    const iconHtml = isLooking
      ? `<div class="company-rider-pin">
           <div class="company-rider-ring" style="background-image:url('${avatar}');"></div>
           <div class="company-rider-chip">🤝 Ищу компанию</div>
         </div>`
      : `<div style="width:36px;height:36px;border-radius:50%;border:3px solid ${ringColor};box-shadow:0 2px 10px rgba(0,0,0,0.65);background-image:url('${avatar}');background-size:cover;background-position:center;background-color:#1c222e;"></div>`

    const placemark = new ymaps.Placemark([rider.latitude, rider.longitude], {
      balloonContentHeader: isLooking
        ? `<b style="color:#067647;">🤝 @${safeUsername} — Ищу компанию</b>`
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
    const fallbackAvatar = 'https://ui-avatars.com/api/?name=' + encodeURIComponent(rider.username || 'rider')
    const avatar = rider.avatarUrl
      ? sanitizeUrl(resolveMediaUrl(rider.avatarUrl), fallbackAvatar)
      : fallbackAvatar
    const safeUsername = escapeHtml(rider.username)
    const safeVehicleName = escapeHtml(rider.vehicleName)
    const timeStr = escapeHtml(new Date(rider.updatedAt).toLocaleTimeString('ru-RU', { hour: '2-digit', minute: '2-digit', second: '2-digit' }))

    const placemark = new ymaps.Placemark([rider.latitude, rider.longitude], {
      balloonContentHeader: `<b>🟢 @${safeUsername} (LIVE)</b>`,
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
    const sourceBadge = escapeHtml(sos.source === 'SMS' ? '📡 Офлайн SMS' : '📱 Приложение')
    const safeSosUsername = escapeHtml(sos.username)
    const safeProblemLabel = escapeHtml(sos.problemLabel)
    const safeSosMessage = escapeHtml(sos.message)
    const safeLat = Number(sos.latitude)
    const safeLng = Number(sos.longitude)
    const routeUrl = `https://yandex.ru/maps/?rtext=~${encodeURIComponent(String(safeLat))},${encodeURIComponent(String(safeLng))}&rtt=auto`

    const placemark = new ymaps.Placemark([safeLat, safeLng], {
      balloonContentHeader: `<b style="color:#d92d20;">🚨 SOS: @${safeSosUsername}</b>`,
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
  } else if (authStore.isAuthenticated() && authStore.user?.username) {
    try {
      const res = await api.get(`/profile/${authStore.user.username}`)
      if (res.data) {
        if (res.data.cityLat) {
          centerLat = res.data.cityLat
          centerLng = res.data.cityLng
        }
        isLookingForCompany.value = !!res.data.isLookingForCompany
        companyNote.value = res.data.lookingForCompanyNote || ''
      }
    } catch {
      // keep default center
    }
  }

  ymaps = (window as any).ymaps
  ymaps.ready(() => {
    if (!mapContainer.value) return
    map = new ymaps.Map(mapContainer.value, {
      center: [centerLat, centerLng],
      zoom: initialZoom,
      controls: []
    })

    // Place controls safely below top tactical bar
    map.controls.add('zoomControl', {
      size: 'small',
      position: { right: 10, top: 72 }
    })
    map.controls.add('typeSelector', {
      position: { right: 10, top: 158 }
    })

    map.setType('yandex#hybrid')

    map.events.add('boundschange', (e: any) => {
      fetchEvents(e.get('newBounds'))
    })

    map.events.add('click', (e: any) => {
      if (!authStore.isAuthenticated()) return
      const coords = e.get('coords')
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

  if (navigator.geolocation && authStore.isAuthenticated()) {
    navigator.geolocation.getCurrentPosition(async (position) => {
      currentLat = position.coords.latitude
      currentLng = position.coords.longitude
      if (map && route.query.lat === undefined) map.setCenter([currentLat, currentLng])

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
  if (map) {
    map.destroy()
  }
})
</script>

<template>
  <div class="map-wrapper">
    <div ref="mapContainer" class="map-container"></div>

    <!-- Top Tactical Bar (season switch + GPS + quick actions) -->
    <div class="tactical-map-bar">
      <div class="season-segmented">
        <button
          class="seg-btn"
          :class="{ active: props.season === 'enduro' }"
          @click="setSeason('enduro')"
        >
          🏍️ Эндуро
        </button>
        <button
          class="seg-btn"
          :class="{ active: props.season === 'snowmobile' }"
          @click="setSeason('snowmobile')"
        >
          ❄️ Зима
        </button>
      </div>

      <div class="bar-actions">
        <button
          class="tac-icon-btn"
          :disabled="gpsBusy"
          @click="centerOnMyGps"
          title="Моё местоположение"
        >
          {{ gpsBusy ? '…' : '🎯' }}
        </button>
        <template v-if="authStore.isAuthenticated()">
          <button
            class="tac-company-btn"
            :class="{ active: isLookingForCompany }"
            @click="showCompanyPopover = !showCompanyPopover; showCreateForm = false"
            title="Ищу компанию на покатушку"
          >
            🤝 <span class="company-btn-text">{{ isLookingForCompany ? 'Ищу!' : 'Компания' }}</span>
          </button>
          <button class="tac-action-btn" @click="openCreateSpot">+ Спот</button>
          <router-link to="/rides/new" class="tac-action-btn primary">+ Рейд</router-link>
        </template>
      </div>
    </div>

    <!-- Looking for Company Popover -->
    <div v-if="showCompanyPopover" class="company-popover">
      <div class="form-header">
        <h3>🤝 Ищу компанию</h3>
        <button class="close-form-btn" @click="showCompanyPopover = false">✕</button>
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
          {{ savingCompany ? 'Сохраняем...' : (isLookingForCompany ? 'Обновить метку' : '🤝 Включить на 4 часа') }}
        </button>
      </div>
    </div>

    <!-- Nearby Looking For Company Matches Banner -->
    <div v-if="showCompanyBanner && nearbyCompanyMatches.length > 0 && !liveRideStore.activeRideId" class="company-match-banner">
      <span>
        🤝 Рядом ещё <strong>{{ nearbyCompanyMatches.length }}</strong> райдер(ов) тоже ищут компанию!
      </span>
      <div class="company-banner-actions">
        <button class="banner-show-btn" @click="showNearbyCompanyInSheet">Показать</button>
        <button class="banner-close-btn" @click="showCompanyBanner = false">✕</button>
      </div>
    </div>

    <!-- Live Convoy Telemetry HUD -->
    <div v-if="liveRideStore.activeRideId" class="live-hud-bar">
      <div class="live-hud-left">
        <span class="live-hud-dot"></span>
        <div class="live-hud-info">
          <span class="live-hud-title">{{ liveRideStore.activeRideTitle }}</span>
          <span class="live-hud-stats">
            ⚡ {{ Math.round(liveRideStore.mySpeedKmh) }} км/ч · 📏 {{ liveRideStore.myDistanceKm.toFixed(1) }} км · 👥 {{ liveRideStore.liveCount }}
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
          💾 GPX
        </button>
        <button class="hud-btn stop" @click="stopLiveOnly">⏹</button>
      </div>
    </div>

    <!-- Create Spot Modal Panel -->
    <div v-if="showCreateForm" class="create-form">
      <div class="form-header">
        <h3>📍 Новый спот</h3>
        <button class="close-form-btn" @click="showCreateForm = false">✕</button>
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
          <option :value="1">Лето (Эндуро)</option>
          <option :value="2">Зима (Снегоходы / Дрифт)</option>
          <option :value="3">Всесезон</option>
        </select>
      </div>

      <div v-if="createError" class="form-error">⚠️ {{ createError }}</div>

      <div class="form-actions">
        <button @click="showCreateForm = false" class="btn-secondary">Отмена</button>
        <button @click="createSpot" class="btn-primary save-spot-btn">Сохранить</button>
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
        <div class="sheet-summary-row">
          <div class="summary-chips">
            <button
              class="summary-chip"
              :class="{ active: sheetExpanded && activeTab === 'rides' }"
              @click.stop="openSheetTab('rides')"
            >
              🏍️ <strong>{{ rides.length }}</strong>
            </button>
            <button
              class="summary-chip"
              :class="{ active: sheetExpanded && activeTab === 'spots' }"
              @click.stop="openSheetTab('spots')"
            >
              📍 <strong>{{ spots.length }}</strong>
            </button>
            <button
              class="summary-chip"
              :class="{
                active: sheetExpanded && activeTab === 'riders',
                'company-alert': lookingCount > 0
              }"
              @click.stop="openSheetTab('riders')"
            >
              {{ lookingCount > 0 ? '🤝' : '👥' }} <strong>{{ activeRiders.length }}</strong>
            </button>
            <button
              class="summary-chip sos-chip"
              :class="{
                active: sheetExpanded && activeTab === 'sos',
                alert: appStore.activeSosSignals.length > 0
              }"
              @click.stop="openSheetTab('sos')"
            >
              🚨 <strong>{{ appStore.activeSosSignals.length }}</strong>
            </button>
          </div>
          <button class="sheet-chevron" type="button" :aria-label="sheetExpanded ? 'Свернуть' : 'Развернуть'">
            {{ sheetExpanded ? '▼' : '▲' }}
          </button>
        </div>
      </div>

      <div v-if="sheetExpanded" class="sheet-body">
        <div class="sheet-tabs">
          <button :class="{ active: activeTab === 'rides' }" @click="activeTab = 'rides'">
            Покатушки ({{ rides.length }})
          </button>
          <button :class="{ active: activeTab === 'spots' }" @click="activeTab = 'spots'">
            Споты ({{ spots.length }})
          </button>
          <button :class="{ active: activeTab === 'riders' }" @click="activeTab = 'riders'">
            Райдеры ({{ activeRiders.length }})
          </button>
          <button :class="['sos-tab', { active: activeTab === 'sos' }]" @click="activeTab = 'sos'">
            SOS ({{ appStore.activeSosSignals.length }})
          </button>
        </div>

        <div class="sheet-list">
          <!-- Rides -->
          <template v-if="activeTab === 'rides'">
            <div v-if="rides.length === 0" class="empty-state">
              <p>В этой области пока нет покатушек для выбранного сезона.</p>
              <router-link v-if="authStore.isAuthenticated()" to="/rides/new" class="empty-cta">
                + Создать рейд
              </router-link>
              <router-link v-else to="/auth/login" class="empty-cta">
                Войти и создать
              </router-link>
            </div>
            <div
              v-for="ride in rides"
              :key="ride.id"
              class="tac-item-card"
              :style="{ borderLeftColor: complexityColors[ride.complexity] || 'var(--accent-primary)' }"
              @click="openRideItem(ride)"
            >
              <div class="item-top">
                <span class="item-title">{{ ride.title }}</span>
                <span class="item-badge">{{ complexityLabels[ride.complexity] || 'Рейд' }}</span>
              </div>
              <div class="item-meta">🗓️ {{ formatRideDate(ride.eventDate) }}</div>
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
                <span class="item-title">📍 {{ spot.title }}</span>
                <span class="item-badge">{{ complexityLabels[spot.complexity] || 'Спот' }}</span>
              </div>
              <div v-if="spot.description" class="item-desc">{{ spot.description }}</div>
              <div v-if="canDeleteSpot(spot)" class="spot-card-actions">
                <button
                  class="mini-btn danger"
                  :disabled="removingSpotId === spot.id"
                  @click.stop="deleteSpot(spot)"
                >
                  {{ removingSpotId === spot.id ? 'Удаляем...' : '🗑 Удалить спот' }}
                </button>
              </div>
            </div>
          </template>

          <!-- Riders -->
          <template v-else-if="activeTab === 'riders'">
            <div v-if="liveRideStore.liveRidersList.length === 0 && activeRiders.length === 0" class="empty-state">
              <p>Сейчас на карте нет активных райдеров.</p>
            </div>
            <div
              v-for="lr in liveRideStore.liveRidersList"
              :key="`live-${lr.userId}`"
              class="tac-item-card live-rider-card"
              @click="focusOnMap(lr.latitude, lr.longitude, 15)"
            >
              <div class="item-top">
                <span class="item-title">🟢 @{{ lr.username }}</span>
                <span class="item-badge live-badge">{{ Math.round(lr.speedKmh || 0) }} км/ч · LIVE</span>
              </div>
              <div class="item-meta">
                {{ lr.vehicleName ? `🏍️ ${lr.vehicleName}` : 'В колонне активного рейда' }}
              </div>
            </div>
            <div
              v-for="rider in activeRiders"
              :key="rider.userId"
              class="tac-item-card"
              :class="rider.isLookingForCompany ? 'company-rider-card' : 'rider-card'"
              @click="focusOnMap(rider.latitude, rider.longitude, 14)"
            >
              <div class="item-top">
                <span class="item-title">{{ rider.isLookingForCompany ? '🤝 ' : '' }}@{{ rider.username }}</span>
                <span class="item-badge" :class="rider.isLookingForCompany ? 'company-badge' : 'online'">
                  {{ rider.isLookingForCompany ? 'Ищу компанию' : 'В сети' }}
                </span>
              </div>
              <div class="item-meta">
                {{ rider.vehicleName ? `🏍️ ${rider.vehicleName}` : 'Техника не указана' }}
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
                  {{ joiningUserId === rider.userId ? 'Отправка...' : '🤝 Присоединиться' }}
                </button>
              </div>
            </div>
          </template>

          <!-- SOS -->
          <template v-else-if="activeTab === 'sos'">
            <div v-if="appStore.activeSosSignals.length === 0" class="empty-state">
              <p>Активных сигналов бедствия нет. Всё спокойно.</p>
              <button class="empty-cta sos-cta" @click="appStore.showSosModal = true">
                🚨 Открыть SOS
              </button>
            </div>
            <div
              v-for="sos in appStore.activeSosSignals"
              :key="sos.id"
              class="tac-item-card sos-item-card"
            >
              <div class="item-top">
                <span class="item-title">🚨 @{{ sos.username }}</span>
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
                  Маршрут →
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
    padding: 6px 7px;
    font-size: 0.72rem;
  }

  .bar-actions {
    gap: 4px;
    flex-shrink: 0;
  }

  .tac-icon-btn {
    min-width: 32px;
    width: 32px;
    height: 32px;
    font-size: 0.9rem;
    padding: 0;
  }

  .tac-company-btn {
    height: 32px;
    min-width: 32px;
    padding: 0 7px;
    font-size: 0.8rem;
  }

  .tac-action-btn {
    height: 32px;
    padding: 0 7px;
    font-size: 0.72rem;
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
</style>
