import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import api from '../services/api'
import { signalRService } from '../services/signalr'
import { startLocationWatch, stopLocationWatch, type LiveWatchPosition } from '../services/native'
import { useAuthStore } from './auth'

export interface LiveRiderPosition {
  rideId: string
  userId: string
  username: string
  userFullName: string
  avatarUrl?: string | null
  vehicleName?: string | null
  latitude: number
  longitude: number
  speedKmh?: number | null
  heading?: number | null
  accuracy?: number | null
  updatedAt: string
}

function haversineKm(lat1: number, lng1: number, lat2: number, lng2: number): number {
  const R = 6371
  const dLat = ((lat2 - lat1) * Math.PI) / 180
  const dLng = ((lng2 - lng1) * Math.PI) / 180
  const a =
    Math.sin(dLat / 2) * Math.sin(dLat / 2) +
    Math.cos((lat1 * Math.PI) / 180) *
      Math.cos((lat2 * Math.PI) / 180) *
      Math.sin(dLng / 2) *
      Math.sin(dLng / 2)
  const c = 2 * Math.atan2(Math.sqrt(a), Math.sqrt(1 - a))
  return R * c
}

export const useLiveRideStore = defineStore('liveRide', () => {
  const activeRideId = ref<string | null>(null)
  const activeRideTitle = ref('')
  const isBroadcasting = ref(false)
  const isOrganizer = ref(false)
  const liveRiders = ref<Record<string, LiveRiderPosition>>({})
  const myTrail = ref<[number, number][]>([])
  const mySpeedKmh = ref(0)
  const myDistanceKm = ref(0)
  const gpsError = ref('')
  const startedAt = ref<string | null>(null)
  const savingTrack = ref(false)

  let watchId: string | null = null
  let lastSentAt = 0
  let lastSentCoords: [number, number] | null = null
  let listenersBound = false

  const liveRidersList = computed(() =>
    Object.values(liveRiders.value).sort((a, b) => a.username.localeCompare(b.username))
  )

  const liveCount = computed(() => liveRidersList.value.length)

  const handleReceiveLocation = (pos: LiveRiderPosition) => {
    if (!pos || pos.rideId !== activeRideId.value) return
    liveRiders.value = {
      ...liveRiders.value,
      [pos.userId]: pos
    }
  }

  const handleMemberStopped = (payload: { rideId: string; userId: string }) => {
    if (!payload || payload.rideId !== activeRideId.value) return
    const next = { ...liveRiders.value }
    delete next[payload.userId]
    liveRiders.value = next
  }

  const handleReconnected = async () => {
    if (!activeRideId.value) return
    try {
      const active = await signalRService.joinRideTracking(activeRideId.value)
      const map: Record<string, LiveRiderPosition> = {}
      active.forEach((p: LiveRiderPosition) => {
        map[p.userId] = p
      })
      liveRiders.value = map
    } catch {
      // ignore reconnect join error
    }
  }

  const bindListeners = () => {
    if (listenersBound) return
    signalRService.on('ReceiveRideLocation', handleReceiveLocation)
    signalRService.on('RideMemberStoppedTracking', handleMemberStopped)
    signalRService.on('Reconnected', handleReconnected)
    listenersBound = true
  }

  const unbindListeners = () => {
    if (!listenersBound) return
    signalRService.off('ReceiveRideLocation', handleReceiveLocation)
    signalRService.off('RideMemberStoppedTracking', handleMemberStopped)
    signalRService.off('Reconnected', handleReconnected)
    listenersBound = false
  }

  const handleGpsTick = async (pos: LiveWatchPosition) => {
    if (!activeRideId.value || !isBroadcasting.value) return

    gpsError.value = ''
    const speed = pos.speedKmh ?? 0
    mySpeedKmh.value = speed

    // Update breadcrumb trail and Haversine distance
    const lastPt = myTrail.value[myTrail.value.length - 1]
    if (!lastPt) {
      myTrail.value.push([pos.latitude, pos.longitude])
    } else {
      const deltaKm = haversineKm(lastPt[0], lastPt[1], pos.latitude, pos.longitude)
      // Ignore tiny jitter (< 8m) and obvious GPS teleport glitches (> 5km)
      if (deltaKm >= 0.008 && deltaKm <= 5.0) {
        myTrail.value.push([pos.latitude, pos.longitude])
        myDistanceKm.value += deltaKm
      }
    }

    // Update own local marker immediately
    const authStore = useAuthStore()
    if (authStore.user?.userId) {
      liveRiders.value = {
        ...liveRiders.value,
        [authStore.user.userId]: {
          rideId: activeRideId.value,
          userId: authStore.user.userId,
          username: authStore.user.username || 'me',
          userFullName: authStore.user.username || 'Я',
          latitude: pos.latitude,
          longitude: pos.longitude,
          speedKmh: speed,
          heading: pos.heading,
          accuracy: pos.accuracy,
          updatedAt: new Date().toISOString()
        }
      }
    }

    // Throttle SignalR broadcasts: every 3s or > 12m moved
    const now = Date.now()
    const movedKm = lastSentCoords
      ? haversineKm(lastSentCoords[0], lastSentCoords[1], pos.latitude, pos.longitude)
      : 1

    if (now - lastSentAt >= 3000 || movedKm >= 0.012) {
      lastSentAt = now
      lastSentCoords = [pos.latitude, pos.longitude]
      try {
        await signalRService.sendRideLocation(
          activeRideId.value,
          pos.latitude,
          pos.longitude,
          pos.speedKmh,
          pos.heading,
          pos.accuracy
        )
      } catch {
        // tolerate transient cell drops in forest
      }
    }
  }

  const startLiveRide = async (
    rideId: string,
    rideTitle: string,
    organizerMode: boolean,
    broadcast = true
  ) => {
    await stopLiveRide(false)

    activeRideId.value = rideId
    activeRideTitle.value = rideTitle
    isOrganizer.value = organizerMode
    isBroadcasting.value = broadcast
    myTrail.value = []
    mySpeedKmh.value = 0
    myDistanceKm.value = 0
    gpsError.value = ''
    startedAt.value = new Date().toISOString()
    lastSentAt = 0
    lastSentCoords = null

    bindListeners()

    // Initial live snapshot (works for both guests via REST and logged-in users via SignalR)
    try {
      const authStore = useAuthStore()
      if (authStore.isAuthenticated()) {
        const snapshot = await signalRService.joinRideTracking(rideId)
        const map: Record<string, LiveRiderPosition> = {}
        snapshot.forEach((p: LiveRiderPosition) => {
          map[p.userId] = p
        })
        liveRiders.value = map
      } else {
        const res = await api.get(`/rides/${rideId}/live`)
        const map: Record<string, LiveRiderPosition> = {}
        ;(res.data || []).forEach((p: LiveRiderPosition) => {
          map[p.userId] = p
        })
        liveRiders.value = map
      }
    } catch {
      try {
        const res = await api.get(`/rides/${rideId}/live`)
        const map: Record<string, LiveRiderPosition> = {}
        ;(res.data || []).forEach((p: LiveRiderPosition) => {
          map[p.userId] = p
        })
        liveRiders.value = map
      } catch {
        liveRiders.value = {}
      }
    }

    if (organizerMode && broadcast) {
      try {
        await api.post(`/rides/${rideId}/start`)
      } catch {
        // ignore if already started
      }
    }

    if (broadcast) {
      try {
        watchId = await startLocationWatch(
          (pos) => {
            void handleGpsTick(pos)
          },
          () => {
            gpsError.value = 'Нет сигнала GPS'
          }
        )
      } catch {
        gpsError.value = 'Не удалось запустить GPS-трекинг'
      }
    }
  }

  const stopLiveRide = async (saveTrackToRide = false): Promise<boolean> => {
    const rideId = activeRideId.value
    if (!rideId) return false

    let saved = false
    if (saveTrackToRide && isOrganizer.value && myTrail.value.length >= 2) {
      savingTrack.value = true
      try {
        await api.post(`/rides/${rideId}/live/save-track`, {
          points: myTrail.value.map(([lat, lng]) => ({ lat, lng }))
        })
        saved = true
      } catch {
        saved = false
      } finally {
        savingTrack.value = false
      }
    }

    if (watchId) {
      await stopLocationWatch(watchId)
      watchId = null
    }

    try {
      await signalRService.leaveRideTracking(rideId)
    } catch {
      // ignore
    }

    unbindListeners()
    activeRideId.value = null
    activeRideTitle.value = ''
    isBroadcasting.value = false
    isOrganizer.value = false
    liveRiders.value = {}
    myTrail.value = []
    mySpeedKmh.value = 0
    myDistanceKm.value = 0
    gpsError.value = ''
    startedAt.value = null
    lastSentAt = 0
    lastSentCoords = null
    return saved
  }

  return {
    activeRideId,
    activeRideTitle,
    isBroadcasting,
    isOrganizer,
    liveRiders,
    liveRidersList,
    liveCount,
    myTrail,
    mySpeedKmh,
    myDistanceKm,
    gpsError,
    startedAt,
    savingTrack,
    startLiveRide,
    stopLiveRide
  }
})
