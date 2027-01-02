import { Capacitor } from '@capacitor/core'
import { Geolocation } from '@capacitor/geolocation'
import { Haptics, ImpactStyle } from '@capacitor/haptics'
import { LocalNotifications } from '@capacitor/local-notifications'
import { Network } from '@capacitor/network'
import { StatusBar, Style } from '@capacitor/status-bar'

const LAST_COORDS_KEY = 'prohvat_last_coords'

export interface PositionResult {
  latitude: number
  longitude: number
  fromCache: boolean
  accuracy?: number
}

function saveLastCoords(latitude: number, longitude: number) {
  try {
    localStorage.setItem(LAST_COORDS_KEY, JSON.stringify({
      latitude,
      longitude,
      timestamp: Date.now()
    }))
  } catch {
    // ignore storage errors
  }
}

export function getCachedCoords(): PositionResult | null {
  try {
    const raw = localStorage.getItem(LAST_COORDS_KEY)
    if (!raw) return null
    const parsed = JSON.parse(raw)
    if (typeof parsed.latitude === 'number' && typeof parsed.longitude === 'number') {
      return {
        latitude: parsed.latitude,
        longitude: parsed.longitude,
        fromCache: true
      }
    }
  } catch {
    // ignore parse errors
  }
  return null
}

export async function configureNativeShell(): Promise<void> {
  if (!Capacitor.isNativePlatform()) return

  document.documentElement.classList.add('native-app')

  try {
    await StatusBar.setOverlaysWebView({ overlay: false })
    await StatusBar.setStyle({ style: Style.Dark })
    await StatusBar.setBackgroundColor({ color: '#0b0e13' })
  } catch {
    // ignore if unsupported
  }

  try {
    const perm = await LocalNotifications.checkPermissions()
    if (perm.display !== 'granted') {
      await LocalNotifications.requestPermissions()
    }
  } catch {
    // ignore if unsupported
  }
}

export async function getBestPosition(timeoutMs = 7000): Promise<PositionResult> {
  try {
    if (Capacitor.isNativePlatform()) {
      const status = await Geolocation.checkPermissions()
      if (status.location !== 'granted' && status.coarseLocation !== 'granted') {
        await Geolocation.requestPermissions()
      }
      const pos = await Geolocation.getCurrentPosition({
        enableHighAccuracy: true,
        timeout: timeoutMs,
        maximumAge: 15000
      })
      const result: PositionResult = {
        latitude: pos.coords.latitude,
        longitude: pos.coords.longitude,
        accuracy: pos.coords.accuracy,
        fromCache: false
      }
      saveLastCoords(result.latitude, result.longitude)
      return result
    }

    if (!navigator.geolocation) {
      throw new Error('Геолокация не поддерживается вашим устройством')
    }

    const pos = await new Promise<GeolocationPosition>((resolve, reject) => {
      navigator.geolocation.getCurrentPosition(resolve, reject, {
        enableHighAccuracy: true,
        timeout: timeoutMs,
        maximumAge: 15000
      })
    })

    const result: PositionResult = {
      latitude: pos.coords.latitude,
      longitude: pos.coords.longitude,
      accuracy: pos.coords.accuracy,
      fromCache: false
    }
    saveLastCoords(result.latitude, result.longitude)
    return result
  } catch (err) {
    const cached = getCachedCoords()
    if (cached) {
      return cached
    }
    throw err
  }
}

export async function isNetworkOnline(): Promise<boolean> {
  if (Capacitor.isNativePlatform()) {
    try {
      const status = await Network.getStatus()
      return status.connected
    } catch {
      return navigator.onLine
    }
  }
  return navigator.onLine
}

export async function addNetworkStatusListener(
  callback: (connected: boolean) => void
): Promise<() => void> {
  if (!Capacitor.isNativePlatform()) {
    return () => {}
  }

  try {
    const handle = await Network.addListener('networkStatusChange', (status) => {
      callback(status.connected)
    })
    return () => {
      handle.remove().catch(() => {})
    }
  } catch {
    return () => {}
  }
}

export async function notifyUrgentSos(title: string, body: string): Promise<void> {
  if (Capacitor.isNativePlatform()) {
    try {
      await Haptics.impact({ style: ImpactStyle.Heavy })
      await Haptics.vibrate({ duration: 500 })
    } catch {
      // ignore haptic errors
    }

    try {
      const perm = await LocalNotifications.checkPermissions()
      if (perm.display === 'granted') {
        await LocalNotifications.schedule({
          notifications: [
            {
              id: Math.floor(Date.now() % 2147483647),
              title,
              body,
              schedule: { at: new Date(Date.now() + 100) }
            }
          ]
        })
      }
    } catch {
      // ignore notification errors
    }
    return
  }

  try {
    navigator.vibrate?.([300, 100, 300, 100, 500])
  } catch {
    // ignore
  }
}

export function buildOfflineSosSms(userId: string, lat: number, lng: number, problemCode: string): string {
  const compactId = (userId || '00000000000000000000000000000000').replace(/-/g, '')
  return `SOS_${compactId}_${lat.toFixed(5)}_${lng.toFixed(5)}_${problemCode.toUpperCase()}`
}

export interface LiveWatchPosition {
  latitude: number
  longitude: number
  speedKmh: number | null
  heading: number | null
  accuracy: number | null
  timestamp: number
}

export async function startLocationWatch(
  onPosition: (pos: LiveWatchPosition) => void,
  onError?: (err: any) => void
): Promise<string> {
  if (Capacitor.isNativePlatform()) {
    const status = await Geolocation.checkPermissions()
    if (status.location !== 'granted' && status.coarseLocation !== 'granted') {
      await Geolocation.requestPermissions()
    }

    const watchId = await Geolocation.watchPosition(
      {
        enableHighAccuracy: true,
        timeout: 10000,
        maximumAge: 3000
      },
      (position, err) => {
        if (err) {
          onError?.(err)
          return
        }
        if (!position) return
        const { latitude, longitude, speed, heading, accuracy } = position.coords
        saveLastCoords(latitude, longitude)
        onPosition({
          latitude,
          longitude,
          speedKmh: typeof speed === 'number' && speed >= 0 ? speed * 3.6 : null,
          heading: typeof heading === 'number' ? heading : null,
          accuracy: typeof accuracy === 'number' ? accuracy : null,
          timestamp: position.timestamp || Date.now()
        })
      }
    )

    return watchId
  }

  if (!navigator.geolocation) {
    throw new Error('Геолокация не поддерживается вашим устройством')
  }

  const webId = navigator.geolocation.watchPosition(
    (position) => {
      const { latitude, longitude, speed, heading, accuracy } = position.coords
      saveLastCoords(latitude, longitude)
      onPosition({
        latitude,
        longitude,
        speedKmh: typeof speed === 'number' && speed >= 0 ? speed * 3.6 : null,
        heading: typeof heading === 'number' ? heading : null,
        accuracy: typeof accuracy === 'number' ? accuracy : null,
        timestamp: position.timestamp || Date.now()
      })
    },
    (err) => onError?.(err),
    {
      enableHighAccuracy: true,
      timeout: 10000,
      maximumAge: 3000
    }
  )

  return `web:${webId}`
}

export async function stopLocationWatch(watchId: string): Promise<void> {
  if (!watchId) return
  if (watchId.startsWith('web:')) {
    const id = Number(watchId.slice(4))
    if (!Number.isNaN(id)) {
      navigator.geolocation?.clearWatch(id)
    }
    return
  }

  try {
    await Geolocation.clearWatch({ id: watchId })
  } catch {
    // ignore cleanup errors
  }
}

export function openSmsComposer(phone: string, body: string): void {
  const separator = Capacitor.getPlatform() === 'ios' ? '&' : '?'
  window.location.href = `sms:${phone}${separator}body=${encodeURIComponent(body)}`
}
