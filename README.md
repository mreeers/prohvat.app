# PROHVAT.APP

**PROHVAT.APP** — платформа для поиска компании на покатушку, живой карты спотов и рейдов, Live Tracking колонны и экстренной системы SOS.

> **Принципы проекта:**
> - **Главная цель сервиса — найти компанию на покатушку.** Все интерфейсные решения строятся вокруг поиска райдеров рядом, сбора группы и совместного выезда. Бортжурналы, тюнинг, лента и достижения работают на поддержку этого ядра.
> - **100% бесплатный функционал.** Никаких платных подписок, paywall, PRO-тарифов и искусственных ограничений (включая SOS, Live Tracking, карты, GPX-треки и телеметрию).
> - **Добровольная поддержка сообщества.** Развитие проекта и оплата серверов поддерживаются исключительно добровольными донатами без функционального преимущества над другими райдерами.

---

## Возможности

### 🤝 Поиск компании («Ищу компанию»)
* Переключатель **«Ищу компанию»** прямо на верхней панели карты (действует 4 часа) с короткой заметкой о локации и темпе.
* Мгновенный подбор других райдеров с таким же статусом в радиусе **25 км** через PostGIS (`geography(Point, 4326)`) + уведомления обоим через SignalR и Telegram.
* Кнопка **«Присоединиться»** в балуне маркера или шторке автоматически создаёт личный чат, отправляет приветственное сообщение и открывает переписку.
* Карта активных райдеров и меток «Ищу компанию» доступна и гостям без авторизации.

### 🗺️ Интерактивная карта, сезоны и GPX-маршруты
* Тактический тёмный интерфейс (матовый карбон) с адаптацией акцентов под сезон:
  * **Лето (Эндуро / Питбайки / ATV / Дорожные)** — оранжевый акцент `#ff5a1f`.
  * **Зима (Снегоходы / Боевая Классика)** — ледяной акцент `#00c8ff`.
* Выдвижная свайпаемая шторка снизу с вкладками **Покатушки**, **Споты**, **Райдеры** и **SOS**.
* Загрузка `.gpx` файлов в MinIO S3, парсинг точек и расчёт дистанции по формуле Haversine, отображение нитки маршрута с маркерами старта и финиша.

### 📡 Live Tracking колонны
* Потоковая трансляция GPS-координат участников активного рейда через **SignalR** (`ProhvatHub`).
* Live Telemetry HUD поверх карты: текущая скорость, пройденная дистанция, количество участников, зелёная полилиния трека.
* Автообновление позиции в PostGIS (раз в 30 сек) для точной работы SOS в движении.
* Сохранение пройденного трека прямо в карточку покатушки в формате GPX 1.1 (`POST /api/rides/{id}/live/save-track`).
* Автопереподключение при кратковременной потере сети.

### 🚨 Система экстренного оповещения SOS
* Крупная кнопка **SOS** в нижней мобильной навигации и в шапке на десктопе.
* Выбор причины (`Травма`, `Застрял / Утопил`, `Поломка`, `Нет топлива`, `Потерялся`, `Другое`).
* Точный расчёт радиуса **15 км** через PostGIS `geography(Point, 4326)` + гарантированное оповещение всех участников активного рейда.
* Пульсирующие красные маяки на карте с построением маршрута до пострадавшего.
* **Офлайн-режим через SMS:** генерация компактной строки `SOS_<UserId>_<Lat>_<Lng>_<Code>`, запуск нативного SMS-приложения и универсальный серверный webhook `POST /api/sos/sms` (`X-Sos-Webhook-Key`).

### 📱 Web, Android / iOS (Capacitor) и Telegram Mini App
* Единая кодовая база **Vue 3 + TypeScript + Capacitor** для веба, нативных приложений (Android/iOS) и Telegram Mini App.
* Нативная геолокация, вибрация, локальные уведомления и проверка сети в мобильном приложении.
* **Telegram Mini App:** автовход по подписи `initData` (`HMAC-SHA256("WebAppData", botToken)`), привязка существующего аккаунта, нативная `BackButton`.
* **Telegram-бот:** команды `/start`, `/company`, `/sos`, `/help`, push-уведомления о «Ищу компанию», сообщениях, комментариях и **экстренных SOS с нативной GPS-меткой (`sendLocation`)**.

### 🏍️ Социальный слой и гараж
* Гараж с динамическим тюнинг-конфигуратором под тип техники (Боевая Классика, Эндуро, Снегоходы).
* Бортжурналы с фото и видео (MongoDB + MinIO S3), лента активности с сезонными фильтрами.
* Друзья, личные и групповые чаты (SignalR), комментарии, лайки, отзывы и достижения райдеров.

---

## Архитектура и стек

| Слой | Технологии |
| :--- | :--- |
| **Backend** | .NET 9 (ASP.NET Core Web API), Clean Architecture, CQRS (`MediatR`), FluentValidation, JWT |
| **Real-time** | SignalR (`ProhvatHub`: чаты, уведомления, SOS, Live Tracking) |
| **Базы данных** | PostgreSQL 16 + **PostGIS** (`NetTopologySuite`), **MongoDB 4.4** (бортжурналы), **Redis** |
| **Хранилище и очереди** | **MinIO** (S3-совместимое хранилище фото/видео/GPX), **RabbitMQ** + MassTransit |
| **Frontend** | Vue 3 (Composition API), TypeScript, Vite 8, Pinia, Vue Router, Яндекс.Карты |
| **Mobile & Mini App** | Capacitor 9 (Android / iOS), Telegram WebApp SDK (`telegram-web-app.js`) |
| **Инфраструктура** | Docker Compose (7 сервисов), Nginx reverse proxy, автодеплой через Git `post-receive` hook |
| **Тесты** | xUnit, Moq, MockQueryable, FluentAssertions, Playwright (E2E) |

### Структура репозитория

```text
prohvat.app/
├── src/
│   ├── ProhvatApp.Domain/              # Сущности и перечисления
│   ├── ProhvatApp.Application/         # CQRS-команды, запросы, DTO, Live Tracker, валидаторы
│   ├── ProhvatApp.Infrastructure/      # EF Core + PostGIS, миграции, MongoDB, MinIO, TelegramBotService
│   ├── ProhvatApp.WebAPI/              # REST-контроллеры, SignalR Hub, сидер демо-данных
│   └── ProhvatApp.Application.Tests/   # Unit-тесты (SOS SMS, Live Tracking, Ищу компанию, Telegram)
├── frontend/
│   ├── src/
│   │   ├── components/                 # MapComponent, SosModal, RideDetailModal, TuningConfigEditor...
│   │   ├── services/                   # api, signalr, native (Capacitor), telegram
│   │   ├── stores/                     # auth, app, liveRide
│   │   └── views/                      # HomeView, FeedView, GarageView, ProfileView, SettingsView...
│   ├── android/                        # Нативный Android-проект (Capacitor)
│   └── capacitor.config.ts
├── docker-compose.yml                  # 7 сервисов: db, backend, frontend, minio, redis, rabbitmq, mongo
├── deploy.sh                           # Скрипт развёртывания
└── PROJECT_STATUS.md                   # Живой журнал статуса и бэклога
```

---

## Быстрый старт

### 1. Запуск через Docker Compose (всё включено)

```bash
git clone https://github.com/mreeers/prohvat.app.git
cd prohvat.app
docker compose up -d --build
```

После запуска:
* **Web-интерфейс:** `http://localhost:8080` (или `http://localhost:80`)
* **Backend API / Swagger:** `http://localhost:8081/swagger`
* **MinIO Console:** `http://localhost:9001` (`minioadmin` / `minioadmin`)
* **RabbitMQ UI:** `http://localhost:15672` (`guest` / `guest`)

Миграции PostgreSQL + PostGIS и реалистичные демо-данные применяются автоматически при старте `backend`.

**Тестовый аккаунт:**
* Email: `alex@prohvat.app` / Пароль: `0102`
* Остальные демо-пользователи: пароль `password123`

---

### 2. Локальная разработка и тесты

**Backend:**
```bash
dotnet build ProhvatApp.sln
dotnet test src/ProhvatApp.Application.Tests/ProhvatApp.Application.Tests.csproj
```
*(Если установлен только runtime .NET 10, запустите с переменной `DOTNET_ROLL_FORWARD=Major`.)*

**Frontend:**
```bash
cd frontend
npm install
npm run dev
```

Проверка типов и production-сборка:
```bash
cd frontend
npm run build
```

---

### 3. Сборка Android APK (Capacitor)

Требуются **JDK 21** и **Android SDK** (`ANDROID_HOME`, `platforms/android-37.0`, `build-tools/37.0.0`).

```bash
cd frontend
npm run mobile:build          # Сборка веба + синхронизация с android/
cd android
./gradlew assembleDebug       # Windows: .\gradlew.bat assembleDebug
```

Готовый APK появится в `frontend/android/app/build/outputs/apk/debug/app-debug.apk`.
Открыть проект в Android Studio: `npm run android:open`.

> В разделе **Настройки → Подключение к серверу API** в мобильном приложении можно указать адрес своего сервера (например, `http://192.168.1.197:8080`).

---

### 4. Подключение Telegram-бота и Mini App

Создайте бота в `@BotFather` и задайте переменные окружения (например, в `.env` рядом с `docker-compose.yml`):

```env
TELEGRAM_BOT_TOKEN=<токен_от_BotFather>
TELEGRAM_BOT_USERNAME=<username_бота_без_@>
TELEGRAM_WEBAPP_URL=https://<ваш_https_домен>
TELEGRAM_WEBHOOK_SECRET=<случайная_строка>
```

После перезапуска `docker compose up -d backend` зарегистрируйте webhook:

```text
https://api.telegram.org/bot<TOKEN>/setWebhook?url=https://<ДОМЕН>/api/telegram/webhook&secret_token=<SECRET>
```

> При пустом `TELEGRAM_BOT_TOKEN` сервис запускается и работает штатно — отправка Telegram-уведомлений автоматически отключается.

---

### 5. Настройка офлайн-SMS шлюза SOS

В `src/ProhvatApp.WebAPI/appsettings.json` (или через переменные окружения `Sos__SmsWebhookSecret` и `Sos__SystemPhoneNumber`) задаются секретный ключ webhook и системный номер телефона:

```text
POST /api/sos/sms
Header: X-Sos-Webhook-Key: <секрет>
Body (JSON или form-urlencoded): { "text": "SOS_<UserId>_<Lat>_<Lng>_<CODE>", "from": "+79991234567" }
```

Поддерживаемые коды: `INJURY` (`1`), `STUCK` (`2`), `BREAKDOWN` (`3`), `FUEL` (`4`), `LOST` (`5`), `OTHER` (`6`).

---

## Roadmap и бэклог

* [ ] Подключение боевого токена Telegram-бота и настройка HTTPS-домена для Mini App.
* [ ] Фирменная иконка и splash-экран PROHVAT для Android APK.
* [ ] Мобильная полировка второстепенных экранов (Лента, Гараж, Профиль, Чаты) и ненавязчивый блок «Поддержать донатом».
* [ ] Фоновая автовыдача достижений (`BackgroundService`: «Железная задница», «Утопленник», «Царь гаража», «Лидер стаи»).
* [ ] Расширение экосистемы дисциплин:
  * **Сноуборд** (сетап, углы, фрирайд-линии, Live Tracking на склоне, горный SOS)
  * **Горные лыжи** (талия/ростовка, крепления DIN, лавинное снаряжение, бэккантри)
  * **Велосипед** (MTB / Эндуро / Гравий / Шоссе, трейлы с GPX, сервис-логи ТО)
  * **Ролики** (фрискейт / агрессив / спидскейтинг, скейтпарки, карта асфальта)
* [ ] Релизные подписанные сборки `.apk` / `.ipa`.
