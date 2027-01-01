import { Capacitor } from '@capacitor/core'

const STORAGE_SERVER_URL = 'prohvat_server_url'
const STORAGE_SOS_PHONE = 'prohvat_sos_phone'
const DEFAULT_MOBILE_SERVER_URL = 'http://192.168.1.197:8080'
const DEFAULT_SOS_SMS_PHONE = '+79000000000'

// Добровольная поддержка проекта (Boosty / ЮMoney / СБП). Можно задать через VITE_DONATE_URL.
export const DONATE_URL = ((import.meta.env.VITE_DONATE_URL as string | undefined) || '').trim()

export function isNativeApp(): boolean {
  return Capacitor.isNativePlatform()
}

export function getPlatformName(): string {
  return Capacitor.getPlatform()
}

export function getServerOrigin(): string {
  const custom = localStorage.getItem(STORAGE_SERVER_URL)?.trim()
  if (custom) {
    return custom.replace(/\/+$/, '')
  }

  if (isNativeApp()) {
    const envOrigin = (import.meta.env.VITE_MOBILE_SERVER_URL as string | undefined)?.trim()
    return (envOrigin || DEFAULT_MOBILE_SERVER_URL).replace(/\/+$/, '')
  }

  const webOrigin = (import.meta.env.VITE_API_ORIGIN as string | undefined)?.trim()
  return webOrigin ? webOrigin.replace(/\/+$/, '') : ''
}

export function setServerOrigin(url: string): void {
  const normalized = url.trim().replace(/\/+$/, '')
  if (!normalized) {
    localStorage.removeItem(STORAGE_SERVER_URL)
  } else {
    localStorage.setItem(STORAGE_SERVER_URL, normalized)
  }
}

export function getApiBaseUrl(): string {
  return `${getServerOrigin()}/api`
}

export function getHubUrl(): string {
  return `${getServerOrigin()}/hubs/prohvat`
}

export function resolveMediaUrl(path?: string | null): string {
  if (!path) return ''
  if (/^https?:\/\//i.test(path)) return path
  const origin = getServerOrigin()
  if (path.startsWith('/s3')) return `${origin}${path}`
  return `${origin}/s3${path.startsWith('/') ? '' : '/'}${path}`
}

export function getSosSmsPhone(): string {
  const stored = localStorage.getItem(STORAGE_SOS_PHONE)?.trim()
  if (stored) return stored
  const envPhone = (import.meta.env.VITE_SOS_SMS_PHONE as string | undefined)?.trim()
  return envPhone || DEFAULT_SOS_SMS_PHONE
}

export function setSosSmsPhone(phone: string): void {
  const normalized = phone.trim()
  if (!normalized) {
    localStorage.removeItem(STORAGE_SOS_PHONE)
  } else {
    localStorage.setItem(STORAGE_SOS_PHONE, normalized)
  }
}
