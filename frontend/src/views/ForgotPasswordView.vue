<script setup lang="ts">
import { ref } from 'vue'
import api from '../services/api'
import { friendlyApiError } from '../utils/errors'
import { AlertTriangle } from 'lucide-vue-next'

const email = ref('')
const loading = ref(false)
const sent = ref(false)
const errorMsg = ref('')

const submit = async () => {
  if (!email.value.trim() || loading.value) return
  loading.value = true
  errorMsg.value = ''
  try {
    await api.post('/auth/forgot-password', { email: email.value.trim() })
    sent.value = true
  } catch (err) {
    console.error('Failed to request password reset', err)
    errorMsg.value = friendlyApiError(err, 'Не удалось отправить запрос. Попробуйте ещё раз чуть позже.')
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <div class="auth-wrapper">
    <div class="auth-card glass-panel">
      <div class="auth-badge">PROHVAT<span class="dot">.</span>APP</div>
      <h2>Восстановление пароля</h2>
      <p class="subtitle">Укажите email аккаунта — мы отправим ссылку для сброса пароля. Она действует 30 минут.</p>

      <div v-if="sent" class="success" data-testid="forgot-success">
        Если аккаунт с таким email существует, мы отправили инструкцию по сбросу пароля.
        Проверьте почту и перейдите по ссылке.
      </div>

      <form v-else @submit.prevent="submit" class="auth-form">
        <div class="input-group">
          <label>Email</label>
          <input
            type="email"
            v-model="email"
            class="input-glass"
            required
            placeholder="rider@prohvat.app"
            autocomplete="email"
          />
        </div>

        <div v-if="errorMsg" class="error">
          <AlertTriangle :size="15" :stroke-width="1.85" /> {{ errorMsg }}
        </div>

        <button type="submit" class="btn-primary full-width" :disabled="loading">
          {{ loading ? 'Отправляем...' : 'Отправить ссылку' }}
        </button>
      </form>

      <p class="switch-mode">
        <router-link to="/auth/login">← Вернуться ко входу</router-link>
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
}

.switch-mode a {
  color: var(--accent-primary);
  text-decoration: none;
  font-weight: 700;
}
</style>
