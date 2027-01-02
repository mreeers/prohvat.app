<script setup lang="ts">
import { ref } from 'vue'
import { useRoute } from 'vue-router'
import api from '../services/api'
import { friendlyApiError } from '../utils/errors'
import { AlertTriangle } from 'lucide-vue-next'

const route = useRoute()
const token = ref(typeof route.query.token === 'string' ? route.query.token : '')

const newPassword = ref('')
const confirmPassword = ref('')
const loading = ref(false)
const done = ref(false)
const errorMsg = ref('')

const submit = async () => {
  if (loading.value) return
  errorMsg.value = ''
  if (!token.value) {
    errorMsg.value = 'Ссылка не содержит токен сброса. Запросите новое письмо.'
    return
  }
  if (newPassword.value.length < 6) {
    errorMsg.value = 'Новый пароль должен содержать минимум 6 символов.'
    return
  }
  if (newPassword.value !== confirmPassword.value) {
    errorMsg.value = 'Пароли не совпадают.'
    return
  }

  loading.value = true
  try {
    await api.post('/auth/reset-password', {
      token: token.value,
      newPassword: newPassword.value
    })
    done.value = true
  } catch (err: any) {
    console.error('Password reset failed', err)
    errorMsg.value = friendlyApiError(err, 'Ссылка недействительна или истекла. Запросите новую.')
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <div class="auth-wrapper">
    <div class="auth-card glass-panel">
      <div class="auth-badge">PROHVAT<span class="dot">.</span>APP</div>
      <h2>Новый пароль</h2>
      <p class="subtitle">Придумайте новый пароль для входа в аккаунт (минимум 6 символов).</p>

      <div v-if="done" class="success" data-testid="reset-success">
        Пароль успешно изменён. Теперь вы можете войти с новым паролем.
        <div style="margin-top: 12px;">
          <router-link to="/auth/login" class="btn-primary" style="display: inline-block; text-decoration: none;">Войти</router-link>
        </div>
      </div>

      <form v-else @submit.prevent="submit" class="auth-form">
        <div v-if="!token" class="error">
          <AlertTriangle :size="15" :stroke-width="1.85" />
          В ссылке нет токена сброса. Запросите новое письмо на странице восстановления.
        </div>

        <div class="input-group">
          <label>Новый пароль</label>
          <input
            type="password"
            v-model="newPassword"
            class="input-glass"
            required
            minlength="6"
            placeholder="••••••••"
            autocomplete="new-password"
          />
        </div>

        <div class="input-group">
          <label>Повторите пароль</label>
          <input
            type="password"
            v-model="confirmPassword"
            class="input-glass"
            required
            minlength="6"
            placeholder="••••••••"
            autocomplete="new-password"
          />
        </div>

        <div v-if="errorMsg" class="error">
          <AlertTriangle :size="15" :stroke-width="1.85" /> {{ errorMsg }}
        </div>

        <button type="submit" class="btn-primary full-width" :disabled="loading || !token">
          {{ loading ? 'Сохраняем...' : 'Сменить пароль' }}
        </button>
      </form>

      <p class="switch-mode">
        <router-link to="/auth/forgot-password">Запросить новую ссылку</router-link>
        ·
        <router-link to="/auth/login">Ко входу</router-link>
      </p>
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
  background: var(--bg-surface-elevated);
  border: 1px solid rgba(255, 255, 255, 0.12);
  padding: 4px 12px;
  border-radius: 999px;
  margin-bottom: 14px;
}

.dot {
  color: var(--accent-primary);
}

h2 {
  font-size: 1.6rem;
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
}

.success {
  color: #86efac;
  background: rgba(18, 183, 106, 0.14);
  border: 1px solid rgba(18, 183, 106, 0.4);
  padding: 12px 14px;
  border-radius: 8px;
  font-size: 0.9rem;
  line-height: 1.5;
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
</style>
