<script setup lang="ts">
import { useRouter } from 'vue-router'
import { ArrowLeft, Send, Smartphone, Download, WifiOff } from 'lucide-vue-next'
const router = useRouter()
</script>

<template>
  <div class="download-page">
    <div class="download-head">
      <button class="back-btn" type="button" @click="router.push('/')">
        <ArrowLeft :size="16" :stroke-width="1.85" /> На карту
      </button>
      <h1>Установить PROHVAT</h1>
      <p class="download-sub">Найди компанию на покатушку — на телефоне или прямо в Telegram</p>
    </div>

    <div class="download-grid">
      <section class="download-card glass-panel">
        <div class="card-icon"><Send :size="28" :stroke-width="1.85" /></div>
        <h2>Telegram Mini App</h2>
        <p class="card-desc">
          Работает на <strong>iPhone и Android без установки</strong>: карта, покатушки, «Ищу компанию»
          и уведомления прямо внутри Telegram.
        </p>
        <a
          href="https://t.me/ProhvatApp"
          target="_blank"
          rel="noopener noreferrer"
          class="download-btn tg-btn"
        >
          Открыть @ProhvatApp в Telegram
        </a>
        <ul class="card-list">
          <li>Не занимает память устройства</li>
          <li>Быстрый вход через Telegram</li>
          <li>Автоматические обновления</li>
        </ul>
      </section>

      <section class="download-card glass-panel">
        <div class="card-icon"><Smartphone :size="28" :stroke-width="1.85" /></div>
        <h2>Android APK</h2>
        <p class="card-desc">
          Приложение для Android с картой, Live Tracking, бортжурналом и офлайн-SMS SOS.
        </p>
        <a href="/downloads/prohvat-app.apk" download="prohvat-app.apk" class="download-btn apk-btn">
          <Download :size="17" :stroke-width="1.85" /> Скачать APK для Android
        </a>
        <ol class="card-steps">
          <li>Скачайте файл <code>prohvat-app.apk</code>.</li>
          <li>Откройте его и разрешите установку из этого источника, если система попросит.</li>
          <li>Подтвердите установку и войдите в аккаунт.</li>
        </ol>
        <div class="sos-note">
          <WifiOff :size="16" :stroke-width="1.85" />
          <span>Офлайн-SMS SOS: приложение умеет сформировать SMS с координатами и причиной,
          даже если нет мобильного интернета.</span>
        </div>
      </section>
    </div>

    <div class="free-banner glass-panel">
      <strong>100% бесплатно навсегда</strong> — без подписок, платных тарифов и рекламы.
      <router-link to="/privacy">Политика конфиденциальности →</router-link>
    </div>
  </div>
</template>

<style scoped>
.download-page {
  max-width: 900px;
  margin: 0 auto;
  padding: 16px 16px 32px;
  color: #fff;
  box-sizing: border-box;
}

.download-head {
  margin-bottom: 20px;
}

.back-btn {
  display: inline-flex;
  align-items: center;
  min-height: 44px;
  padding: 8px 12px;
  margin-bottom: 14px;
  border-radius: 9px;
  border: 1px solid rgba(255, 255, 255, 0.14);
  background: #1c222e;
  color: #fff;
  font-weight: 700;
  font-size: 0.83rem;
  cursor: pointer;
}

.download-head h1 {
  margin: 0 0 6px;
  font-size: 1.8rem;
}

.download-sub {
  margin: 0;
  color: var(--text-muted);
  font-size: 0.92rem;
}

.download-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(280px, 1fr));
  gap: 16px;
}

.download-card {
  display: flex;
  flex-direction: column;
  gap: 10px;
  padding: 22px;
  border-radius: 16px;
  background: #141820;
  border: 1px solid rgba(255, 255, 255, 0.1);
  box-sizing: border-box;
  min-width: 0;
}

.card-icon {
  display: flex;
  align-items: center;
  color: var(--accent-primary);
  line-height: 0;
}

.download-card h2 {
  margin: 0;
  font-size: 1.25rem;
}

.card-desc {
  margin: 0;
  color: #d0d5dd;
  font-size: 0.9rem;
  line-height: 1.55;
}

.download-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  min-height: 44px;
  padding: 10px 14px;
  border-radius: 10px;
  font-weight: 800;
  font-size: 0.88rem;
  text-align: center;
  text-decoration: none;
  box-sizing: border-box;
}

.tg-btn {
  background: #24a1de;
  color: #fff;
  border: 1px solid rgba(255, 255, 255, 0.16);
}

.apk-btn {
  background: var(--accent-primary);
  color: #0b0e13;
  border: none;
}

.card-list {
  margin: 2px 0 0;
  padding-left: 20px;
  color: var(--text-muted);
  font-size: 0.84rem;
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.card-steps {
  margin: 2px 0 0;
  padding-left: 20px;
  color: #d0d5dd;
  font-size: 0.84rem;
  line-height: 1.5;
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.card-steps code {
  color: var(--accent-primary);
}

.sos-note {
  margin-top: 4px;
  padding: 10px 12px;
  border-radius: 10px;
  background: rgba(217, 45, 32, 0.12);
  border: 1px solid rgba(240, 68, 56, 0.35);
  color: #fec84b;
  font-size: 0.82rem;
  line-height: 1.45;
}

.free-banner {
  margin-top: 16px;
  padding: 14px 16px;
  border-radius: 12px;
  background: rgba(18, 183, 106, 0.1);
  border: 1px solid rgba(18, 183, 106, 0.35);
  color: #d0f5e2;
  font-size: 0.88rem;
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
}

.free-banner strong {
  color: #6ce9a6;
}

.free-banner a {
  color: var(--accent-primary);
  text-decoration: none;
  font-weight: 700;
}

@media (max-width: 768px) {
  .download-page {
    padding: 8px 12px 20px;
    overflow-x: hidden;
  }

  .download-head {
    margin-bottom: 10px;
  }

  .back-btn {
    margin-bottom: 8px;
  }

  .download-head h1 {
    font-size: 1.4rem;
  }

  .download-sub {
    font-size: 0.85rem;
  }

  .download-grid {
    grid-template-columns: 1fr;
    gap: 10px;
  }

  .download-card {
    padding: 13px;
    width: 100%;
    gap: 7px;
  }

  .card-icon {
    font-size: 1.5rem;
  }

  .download-card h2 {
    font-size: 1.12rem;
  }

  .card-desc,
  .card-list,
  .card-steps {
    font-size: 0.8rem;
  }
  .free-banner a { min-height: 40px; display: inline-flex; align-items: center; }

  .download-head h1 {
    font-size: 1.45rem;
  }

  .download-grid {
    grid-template-columns: 1fr;
  }

  .download-card {
    padding: 16px;
    width: 100%;
  }

  .download-btn {
    width: 100%;
  }

  .free-banner {
    flex-direction: column;
    align-items: flex-start;
  }
}
</style>
