import type { Router } from 'vue-router'
import api from './api'
import { useAuthStore } from '../stores/auth'

interface TelegramBackButton {
  show: () => void
  hide: () => void
  onClick: (cb: () => void) => void
  offClick?: (cb: () => void) => void
}

interface TelegramWebApp {
  initData: string
  ready: () => void
  expand: () => void
  setHeaderColor?: (color: string) => void
  setBackgroundColor?: (color: string) => void
  BackButton?: TelegramBackButton
}

function getWebApp(): TelegramWebApp | null {
  const tg = (window as unknown as { Telegram?: { WebApp?: TelegramWebApp } }).Telegram?.WebApp
  return tg ?? null
}

let cachedInitData = ''

function extractInitDataFromHash(): string {
  try {
    const hash = window.location.hash.startsWith('#') ? window.location.hash.slice(1) : window.location.hash
    if (!hash) return ''
    const params = new URLSearchParams(hash)
    return params.get('tgWebAppData') || ''
  } catch {
    return ''
  }
}

if (typeof window !== 'undefined') {
  cachedInitData = extractInitDataFromHash()
}

export function getTelegramInitData(): string {
  const fromSdk = getWebApp()?.initData || ''
  if (fromSdk) {
    cachedInitData = fromSdk
    return fromSdk
  }
  const fromHash = extractInitDataFromHash()
  if (fromHash) {
    cachedInitData = fromHash
    return fromHash
  }
  return cachedInitData
}

export function isTelegramMiniApp(): boolean {
  const initData = getTelegramInitData()
  return initData.length > 0
}

export function initTelegramMiniApp(router: Router): void {
  const tg = getWebApp()
  if (!tg || !tg.initData) return

  document.documentElement.classList.add('telegram-app')

  try {
    tg.ready()
    tg.expand()
    tg.setHeaderColor?.('#0b0e13')
    tg.setBackgroundColor?.('#0b0e13')
  } catch {
    // ignore unsupported client methods
  }

  if (tg.BackButton) {
    const syncBackButton = () => {
      if (router.currentRoute.value.path === '/') {
        tg.BackButton?.hide()
      } else {
        tg.BackButton?.show()
      }
    }

    tg.BackButton.onClick(() => {
      if (router.currentRoute.value.path !== '/') {
        router.back()
      }
    })

    router.afterEach(syncBackButton)
    syncBackButton()
  }
}

export async function tryTelegramAutoLogin(): Promise<boolean> {
  const initData = getTelegramInitData()
  if (!initData) return false

  const authStore = useAuthStore()
  if (authStore.isAuthenticated()) return false

  try {
    const res = await api.post('/auth/telegram', { initData })
    if (res.data?.token) {
      authStore.setToken(res.data.token)
      return true
    }
  } catch {
    // ignore when bot token isn't configured yet or signature invalid
  }
  return false
}

export async function linkCurrentAccountToTelegram(): Promise<string> {
  const initData = getTelegramInitData()
  if (!initData) {
    throw new Error('Откройте приложение внутри Telegram для привязки аккаунта.')
  }
  const res = await api.post('/auth/telegram/link', { initData })
  return res.data?.telegramUsername || 'Telegram'
}
