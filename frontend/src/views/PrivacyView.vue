<script setup lang="ts">
import { useRouter } from 'vue-router'
const router = useRouter()
</script>

<template>
  <div class="legal-page">
    <div class="legal-head">
      <button class="back-btn" type="button" @click="router.push('/')">← На карту</button>
      <h1>Политика конфиденциальности</h1>
      <p class="legal-sub">PROHVAT.APP — бесплатный сервис для поиска компании на покатушку</p>
    </div>

    <div class="legal-card glass-panel">
      <h2>Какие данные мы храним</h2>
      <ul>
        <li>Данные аккаунта: имя, username, email или Telegram ID, аватар и описание профиля.</li>
        <li>Геолокацию — только при вашем явном согласии и разрешении браузера/устройства. Вы можете скрыть себя с карты или отключить режим «Ищу компанию» в настройках.</li>
        <li>Приватную домашнюю зону: координаты дома и радиус используются только для защиты — на карте точка смещается на границу радиуса, а начало и конец GPX-трека рядом с домом обрезаются.</li>
        <li>Технику, записи бортжурнала, покатушки, споты, комментарии, сообщения и жалобы — для работы функций сервиса.</li>
      </ul>

      <h2>Как используются данные</h2>
      <ul>
        <li>Для отображения райдеров, покатушек и спотов рядом с вами и упрощения поиска компании.</li>
        <li>Для отправки уведомлений о покатушках, комментариях, лайках, статусе «Ищу компанию» и сигналах SOS.</li>
        <li>Для модерации жалоб и защиты сообщества от спама и злоупотреблений.</li>
      </ul>

      <h2>Геолокация и домашняя зона</h2>
      <p>
        Мы не отслеживаем вас без разрешения и не продаём данные о местоположении. Точные координаты
        используются для карты, Live Tracking и SOS. Включённая домашняя зона скрывает точные координаты
        дома при показе другим райдерам.
      </p>

      <h2>Передача данных</h2>
      <p>
        Мы не продаём и не передаём персональные данные рекламным сетям. Данные могут обрабатываться
        техническими сервисами, необходимыми для работы приложения (хостинг, база данных, хранилище медиа,
        Telegram-бот), и предоставляться только по законному требованию.
      </p>

      <h2>Правила сообщества</h2>
      <ul>
        <li>Уважайте других райдеров: без оскорблений, угроз, травли и спама.</li>
        <li>Не публикуйте чужие персональные данные и опасный контент.</li>
        <li>О нарушениях сообщайте кнопкой «🚩 Пожаловаться» в профиле или карточке покатушки.</li>
        <li>Запрещён контент, нарушающий законодательство Российской Федерации.</li>
      </ul>

      <h2>Экстренная помощь и SOS</h2>
      <div class="legal-warning">
        PROHVAT оповещает райдеров рядом и не заменяет экстренную службу <strong>112</strong>.
        В критической ситуации звоните в экстренные службы.
      </div>

      <h2>Удаление данных и вопросы</h2>
      <p>
        Вы можете изменить или отключить передачу геолокации в настройках профиля. По вопросам удаления
        аккаунта и данных свяжитесь с администрацией через Telegram-бота
        <a href="https://t.me/ProhvatApp" target="_blank" rel="noopener noreferrer">@ProhvatApp</a>.
      </p>

      <p class="legal-note">PROHVAT.APP — 100% бесплатно навсегда, без подписок и рекламы.</p>
    </div>
  </div>
</template>

<style scoped>
.legal-page {
  max-width: 820px;
  margin: 0 auto;
  padding: 16px 16px 32px;
  color: #fff;
  box-sizing: border-box;
}

.legal-head {
  margin-bottom: 18px;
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

.legal-head h1 {
  margin: 0 0 6px;
  font-size: 1.7rem;
  line-height: 1.2;
}

.legal-sub {
  margin: 0;
  color: var(--text-muted);
  font-size: 0.9rem;
}

.legal-card {
  padding: 22px;
  background: #141820;
  border: 1px solid rgba(255, 255, 255, 0.1);
  border-radius: 16px;
  line-height: 1.6;
}

.legal-card h2 {
  margin: 20px 0 8px;
  font-size: 1.08rem;
  color: var(--accent-primary);
}

.legal-card h2:first-child {
  margin-top: 0;
}

.legal-card p,
.legal-card li {
  color: #d0d5dd;
  font-size: 0.9rem;
}

.legal-card ul {
  margin: 0;
  padding-left: 20px;
  display: flex;
  flex-direction: column;
  gap: 5px;
}

.legal-card a {
  color: var(--accent-primary);
}

.legal-warning {
  margin-top: 8px;
  padding: 12px 14px;
  border-radius: 10px;
  background: rgba(217, 45, 32, 0.14);
  border: 1px solid rgba(240, 68, 56, 0.4);
  color: #fec84b;
  font-size: 0.88rem;
}

.legal-note {
  margin-top: 20px;
  padding-top: 14px;
  border-top: 1px solid rgba(255, 255, 255, 0.08);
  color: #6ce9a6 !important;
  font-weight: 700;
}

@media (max-width: 768px) {
  .legal-page {
    padding: 12px 12px 20px;
    overflow-x: hidden;
  }

  .legal-head h1 {
    font-size: 1.4rem;
  }

  .legal-card {
    padding: 16px;
  }

  .legal-card h2 {
    font-size: 1rem;
  }
}
</style>
