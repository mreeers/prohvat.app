<script setup lang="ts">
import { ref, onMounted } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useToast } from 'vue-toastification'
import api from '../services/api'
import { friendlyApiError } from '../utils/errors'
import { useAuthStore } from '../stores/auth'
import { AlertTriangle } from 'lucide-vue-next'

const route = useRoute()
const router = useRouter()
const toast = useToast()
const authStore = useAuthStore()

const loading = ref(true)
const errorMsg = ref('')

const errorMessages: Record<string, string> = {
  invalid_state: 'Сессия входа устарела или была прервана. Попробуйте войти ещё раз.',
  missing_code: 'Провайдер не вернул код авторизации. Попробуйте ещё раз.',
  provider_not_configured: 'Этот способ входа пока не настроен на сервере.',
  link_conflict: 'Этот аккаунт провайдера уже привязан к другому пользователю.',
  access_denied: 'Вход через провайдер был отменён.',
  oauth_failed: 'Не удалось завершить вход через провайдер. Попробуйте ещё раз.',
}

const redirectToLogin = () => {
  setTimeout(() => { router.replace('/auth/login') }, 2000)
}

onMounted(async () => {
  const error = typeof route.query.error === 'string' ? route.query.error : ''
  const code = typeof route.query.code === 'string' ? route.query.code : ''

  if (error) {
    loading.value = false
    errorMsg.value = errorMessages[error] || 'Не удалось выполнить вход через внешний сервис.'
    toast.error(errorMsg.value)
    redirectToLogin()
    return
  }

  if (!code) {
    loading.value = false
    errorMsg.value = 'Не получен код авторизации. Попробуйте войти ещё раз.'
    toast.error(errorMsg.value)
    redirectToLogin()
    return
  }

  try {
    const res = await api.post('/auth/oauth/exchange', { code })
    const token = res.data?.token || res.data?.Token || res.data?.accessToken
    if (!token) {
      throw new Error('missing token')
    }

    authStore.setToken(token)
    toast.success('Вход выполнен')
    const returnUrl = res.data?.returnUrl || res.data?.ReturnUrl
    const target = returnUrl === '/settings' ? '/settings' : '/'
    await router.replace(target)
  } catch (err: any) {
    console.error('OAuth callback failed', err)
    loading.value = false
    errorMsg.value = friendlyApiError(
      err,
      'Ссылка входа устарела или уже использована. Попробуйте войти снова.'
    )
    toast.error(errorMsg.value)
    redirectToLogin()
  }
})
</script>

<template>
  <div class="oauth-callback-wrapper">
    <div class="oauth-callback-card glass-panel">
      <div class="auth-badge">PROHVAT<span class="dot">.</span>APP</div>
      <h2>{{ loading ? 'Завершаем вход...' : 'Не удалось войти' }}</h2>
      <p v-if="loading" class="subtitle" data-testid="oauth-loading">
        Проверяем код авторизации и выполняем безопасный вход.
      </p>
      <p v-else class="error-text" data-testid="oauth-error">
        <AlertTriangle :size="16" :stroke-width="1.85" /> {{ errorMsg }}
      </p>
      <p v-if="!loading" class="subtitle">Сейчас вернём вас на страницу входа.</p>
      <router-link to="/auth/login" class="btn-primary back-link">Ко входу</router-link>
    </div>
  </div>
</template>

<style scoped>
.oauth-callback-wrapper {
  display: flex;
  justify-content: center;
  align-items: center;
  min-height: calc(100vh - 140px);
  padding: 16px;
  box-sizing: border-box;
}

.oauth-callback-card {
  width: 100%;
  max-width: 400px;
  padding: 28px 24px;
  text-align: center;
  background: #141820;
  box-sizing: border-box;
}

.auth-badge {
  display: inline-block;
  font-family: var(--font-heading);
  font-weight: 800;
  font-size: 0.85rem;
  letter-spacing: 0.1em;
  color: #fff;
  background: var(--bg-surface-elevated, #1c222e);
  border: 1px solid rgba(255, 255, 255, 0.12);
  padding: 4px 12px;
  border-radius: 999px;
  margin-bottom: 14px;
}

.dot {
  color: var(--accent-primary);
}

h2 {
  font-size: 1.55rem;
  margin-bottom: 10px;
}

.subtitle {
  color: var(--text-muted);
  font-size: 0.9rem;
  line-height: 1.5;
  margin-bottom: 18px;
}

.error-text {
  color: #fda29b;
  background: rgba(217, 45, 32, 0.15);
  border: 1px solid rgba(240, 68, 56, 0.35);
  padding: 10px 12px;
  border-radius: 8px;
  font-size: 0.88rem;
  line-height: 1.45;
  margin-bottom: 14px;
  word-break: break-word;
}

.back-link {
  display: inline-block;
  text-decoration: none;
  padding: 12px 18px;
  box-sizing: border-box;
}
</style>
