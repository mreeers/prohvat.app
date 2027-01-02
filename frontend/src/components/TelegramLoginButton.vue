<script setup lang="ts">
import { ref, onMounted, onUnmounted, nextTick } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import api from '../services/api'
import { useAuthStore } from '../stores/auth'
import { isTelegramMiniApp } from '../services/telegram'
import { friendlyApiError } from '../utils/errors'
import { Send } from 'lucide-vue-next'

const props = defineProps<{
  redirect?: string
}>()

const authStore = useAuthStore()
const route = useRoute()
const router = useRouter()

const container = ref<HTMLElement | null>(null)
const enabled = ref(false)
const botUsername = ref('')
const loading = ref(false)
const errorMsg = ref('')
const widgetError = ref(false)
let scriptEl: HTMLScriptElement | null = null
let renderTimer: ReturnType<typeof setTimeout> | null = null

const handleTelegramAuth = async (user: Record<string, unknown>) => {
  if (!user || loading.value) return
  loading.value = true
  errorMsg.value = ''
  try {
    const res = await api.post('/auth/telegram/widget', user)
    if (res.data?.token) {
      authStore.setToken(res.data.token)
      const redirectTo = props.redirect || (route.query.redirect as string) || '/'
      await router.push(redirectTo)
    } else {
      errorMsg.value = 'Не удалось выполнить вход через Telegram.'
    }
  } catch (err: any) {
    console.error('Telegram login failed', err)
    errorMsg.value = friendlyApiError(err, 'Не удалось выполнить вход через Telegram.')
  } finally {
    loading.value = false
  }
}

onMounted(async () => {
  if (isTelegramMiniApp()) return

  try {
    const res = await api.get('/auth/telegram/config')
    enabled.value = !!res.data?.enabled
    botUsername.value = String(res.data?.botUsername || '').replace(/^@/, '')
    if (!enabled.value || !botUsername.value) return

    await nextTick()
    if (!container.value) return

    ;(window as any).onTelegramAuth = handleTelegramAuth
    container.value.innerHTML = ''
    scriptEl = document.createElement('script')
    scriptEl.async = true
    scriptEl.src = 'https://telegram.org/js/telegram-widget.js?22'
    scriptEl.setAttribute('data-telegram-login', botUsername.value)
    scriptEl.setAttribute('data-size', 'large')
    scriptEl.setAttribute('data-radius', '10')
    scriptEl.setAttribute('data-onauth', 'onTelegramAuth(user)')
    scriptEl.setAttribute('data-request-access', 'write')
    widgetError.value = false
    scriptEl.onerror = () => {
      widgetError.value = true
      scriptEl?.remove()
      scriptEl = null
    }
    container.value.appendChild(scriptEl)
    renderTimer = setTimeout(() => {
      if (container.value && !container.value.querySelector('iframe')) {
        widgetError.value = true
      }
    }, 4000)
  } catch {
    enabled.value = false
    widgetError.value = true
  }
})

onUnmounted(() => {
  if (renderTimer) {
    clearTimeout(renderTimer)
    renderTimer = null
  }
  if (scriptEl) {
    scriptEl.remove()
    scriptEl = null
  }
  if ((window as any).onTelegramAuth === handleTelegramAuth) {
    delete (window as any).onTelegramAuth
  }
})
</script>

<template>
  <div v-if="enabled && botUsername" class="tg-login-block">
    <div class="tg-divider">
      <span>или</span>
    </div>
    <p class="tg-title">Войти через Telegram</p>
    <div v-if="!widgetError" ref="container" class="tg-widget-slot"></div>
    <p v-if="widgetError" class="tg-widget-fallback-copy">
      Виджет Telegram недоступен на этом домене. Откройте бота по ссылке ниже.
    </p>
    <a
      class="tg-fallback-link"
      :href="`https://t.me/${botUsername}`"
      target="_blank"
      rel="noopener noreferrer"
    >
      <Send :size="15" :stroke-width="1.85" />
      Открыть в Telegram (@{{ botUsername }})
    </a>
    <p v-if="loading" class="tg-status">Входим через Telegram...</p>
    <p v-if="errorMsg" class="tg-error">{{ errorMsg }}</p>
  </div>
</template>

<style scoped>
.tg-login-block {
  margin-top: 18px;
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 10px;
}

.tg-divider {
  width: 100%;
  display: flex;
  align-items: center;
  gap: 10px;
  color: var(--text-muted);
  font-size: 0.78rem;
}

.tg-divider::before,
.tg-divider::after {
  content: '';
  flex: 1;
  height: 1px;
  background: rgba(255, 255, 255, 0.1);
}

.tg-title {
  margin: 0;
  font-size: 0.85rem;
  font-weight: 700;
  color: #d0d5dd;
}

.tg-widget-slot {
  min-height: 48px;
  display: flex;
  align-items: center;
  justify-content: center;
  max-width: 100%;
  padding: 4px 6px;
  border-radius: 12px;
  background: #eef2f6;
  box-sizing: border-box;
  overflow: hidden;
}

.tg-widget-slot :deep(iframe) {
  max-width: 100%;
  color-scheme: light;
}

.tg-widget-fallback-copy {
  margin: 0;
  font-size: 0.78rem;
  color: var(--text-muted);
}

.tg-fallback-link {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 7px;
  min-height: 40px;
  padding: 9px 14px;
  border-radius: 10px;
  border: 1px solid rgba(255, 255, 255, 0.14);
  background: var(--bg-surface-elevated);
  color: var(--text-secondary);
  font-size: 0.82rem;
  font-weight: 600;
  text-decoration: none;
}

.tg-fallback-link:hover {
  color: #fff;
  border-color: rgba(255, 255, 255, 0.24);
}

.tg-status {
  margin: 0;
  font-size: 0.82rem;
  color: var(--text-muted);
}

.tg-error {
  margin: 0;
  width: 100%;
  color: #fda29b;
  background: rgba(217, 45, 32, 0.15);
  border: 1px solid rgba(240, 68, 56, 0.35);
  padding: 8px 10px;
  border-radius: 8px;
  font-size: 0.82rem;
}
</style>
