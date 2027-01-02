<script setup lang="ts">
import { ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useAuthStore } from '../stores/auth'
import api from '../services/api'
import TelegramLoginButton from '../components/TelegramLoginButton.vue'
import OAuthButtons from '../components/OAuthButtons.vue'
import { friendlyApiError } from '../utils/errors'
import { AlertTriangle } from 'lucide-vue-next'

const name = ref('')
const email = ref('')
const password = ref('')
const errorMsg = ref('')
const loading = ref(false)
const router = useRouter()
const route = useRoute()
const authStore = useAuthStore()

const register = async () => {
  if (loading.value) return
  errorMsg.value = ''
  if (password.value.length < 4) {
    errorMsg.value = 'Пароль должен содержать минимум 4 символа.'
    return
  }
  loading.value = true
  try {
    const response = await api.post('/auth/register', {
      name: name.value.trim(),
      email: email.value.trim(),
      password: password.value
    })
    authStore.setToken(response.data.token)
    const redirectTo = (route.query.redirect as string) || '/'
    router.push(redirectTo)
  } catch (err: any) {
    console.error('Registration failed', err)
    errorMsg.value = friendlyApiError(err, 'Не удалось зарегистрироваться. Возможно, такой email уже используется.')
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <div class="auth-wrapper">
    <div class="auth-card glass-panel">
      <div class="auth-badge">PROHVAT<span class="dot">.</span>APP</div>
      <h2>Регистрация райдера</h2>
      <p class="subtitle">Создайте аккаунт, чтобы находить компанию на покатушку, отмечать споты и быть на связи с колонной</p>

      <form @submit.prevent="register" class="auth-form">
        <div class="input-group">
          <label>Имя или никнейм</label>
          <input type="text" v-model="name" class="input-glass" required placeholder="Например: EnduroRider" autocomplete="nickname" />
        </div>

        <div class="input-group">
          <label>Email</label>
          <input type="email" v-model="email" class="input-glass" required placeholder="rider@prohvat.app" autocomplete="email" />
        </div>

        <div class="input-group">
          <label>Пароль</label>
          <input type="password" v-model="password" class="input-glass" required minlength="4" placeholder="••••••••" autocomplete="new-password" />
        </div>

        <div v-if="errorMsg" class="error">
          <AlertTriangle :size="15" :stroke-width="1.85" /> {{ errorMsg }}
        </div>

        <button type="submit" class="btn-primary full-width" :disabled="loading">
          {{ loading ? 'Создаём аккаунт...' : 'Зарегистрироваться' }}
        </button>
      </form>

      <TelegramLoginButton />
      <OAuthButtons />

      <p class="switch-mode">
        Уже есть аккаунт? <router-link to="/auth/login">Войти</router-link>
      </p>

      <div class="legal-links">
        <router-link to="/privacy">Политика конфиденциальности</router-link>
      </div>
    </div>
  </div>
</template>

<style scoped>
.auth-wrapper {
  display: flex;
  justify-content: center;
  align-items: center;
  min-height: calc(100vh - 140px);
  padding: 16px;
}

.auth-card {
  width: 100%;
  max-width: 400px;
  padding: 28px 24px;
  text-align: center;
  background: #141820;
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
  font-size: 1.75rem;
  margin-bottom: 6px;
}

.subtitle {
  color: var(--text-muted);
  font-size: 0.9rem;
  margin-bottom: 24px;
}

.auth-form {
  display: flex;
  flex-direction: column;
  gap: 16px;
}

.input-group {
  text-align: left;
}

.input-group label {
  display: block;
  margin-bottom: 6px;
  font-weight: 600;
  font-size: 0.85rem;
  color: var(--text-muted);
}

.full-width {
  width: 100%;
  margin-top: 6px;
  padding: 14px;
  font-size: 1rem;
}

.error {
  color: #fda29b;
  background: rgba(217, 45, 32, 0.15);
  border: 1px solid rgba(240, 68, 56, 0.35);
  padding: 10px 12px;
  border-radius: 8px;
  font-size: 0.85rem;
  text-align: left;
}

.switch-mode {
  margin-top: 20px;
  font-size: 0.9rem;
  color: var(--text-muted);
}

.switch-mode a {
  color: var(--accent-primary);
  text-decoration: none;
  font-weight: 700;
}

.legal-links {
  margin-top: 14px;
  font-size: 0.8rem;
}

.legal-links a {
  color: var(--text-muted);
  text-decoration: underline;
}

.legal-links a:hover {
  color: var(--accent-primary);
}

@media (max-width: 480px) {
  .auth-wrapper {
    padding: 12px;
    align-items: flex-start;
    padding-top: 24px;
  }
  .auth-card {
    padding: 22px 16px;
  }
  h2 {
    font-size: 1.45rem;
  }
}
</style>
