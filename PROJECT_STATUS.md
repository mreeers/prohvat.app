# Статус проекта "Prohvat"

## 🚀 Что уже реализовано

### Backend (ASP.NET Core Web API)
* **Архитектура:** Построена на CQRS с использованием MediatR, Entity Framework Core (PostgreSQL) в качестве ORM.
* **Аутентификация и авторизация:** Реализована на базе JWT-токенов. Настроены кастомные claims (например, `username` и `sub`) для удобной работы на клиенте.
* **Покатушки (Rides):**
  * Создание покатушек с указанием гео-координат.
  * Получение покатушек в заданной области карты (Bounding Box).
  * Возможность присоединиться и покинуть покатушку.
  * Публичный просмотр списка покатушек на карте.
* **Споты (Spots):**
  * Добавление интересных мест на карту.
  * Публичное отображение спотов.
* **Бортжурналы (Vehicles):**
  * Добавление транспортных средств (мотоциклов и др.).
  * Ведение логов обслуживания/поездок с привязкой к ТС.
  * Публичный просмотр профиля ТС и истории логов (без необходимости авторизации).
  * Редактирование и добавление логов доступно только владельцу.
* **Профили пользователей:**
  * Просмотр профиля по уникальному username.
  * Отображение связанной информации (добавленные ТС).
  * Загрузка аватарок и медиафайлов через **MinIO (S3-совместимое хранилище)**.
  * **Режим «Ищу компанию» (Ядро продукта — ✅ РЕАЛИЗОВАНО):**
    * Поля в `User` (`IsLookingForCompany`, `LookingForCompanyNote`, `LookingForCompanySince`) и EF Core миграция `20261231170000_AddLookingForCompany`.
    * CQRS: `SetLookingForCompanyCommand` (`PUT /api/profile/looking-for-company`), `GetNearbyLookingForCompanyQuery` (`GET /api/profile/looking-for-company/nearby`), `JoinCompanyRequestCommand` (`POST /api/profile/{targetUserId}/join-company`).
    * Автоматический поиск других райдеров в радиусе 25 км (PostGIS `geography(Point, 4326)` + точный Haversine), которые тоже ищут компанию, и мгновенные уведомления обоим через БД + SignalR.
    * Кнопка «Присоединиться» в балуне маркера и в карточке шторки автоматически создаёт/открывает личный чат (`ConversationType.Direct`), отправляет приветствие и переводит в `/messages`.
    * Публичный `GET /api/profile/active-riders` (`[AllowAnonymous]`): гости видят активных райдеров и тех, кто ищет компанию, сразу на карте.
    * UI в `MapComponent.vue`: кнопка `🤝 Компания` / `Ищу!` в верхней тактической панели, компактный поповер с заметкой (на 4 часа), зелёные маркеры `🤝 Ищу компанию`, баннер о соседних райдерах и карточки в шторке; дубль-настройка в `SettingsView.vue`.
    * Unit-тесты: `LookingForCompanyTests.cs` (16/16 тестов проходят).
* **Социальное взаимодействие (Social Core):**
  * Комментарии к бортжурналам, покатушкам и спотам.
  * Система лайков (оценок).
  * Оставление отзывов с рейтингом.
* **Real-time (SignalR):**
  * Живой приватный чат внутри покатушек (только для участников).
  * Мгновенные In-App уведомления о новых лайках и комментариях.
  * **Live Tracking колонны в реальном времени (✅ РЕАЛИЗОВАНО):**
    * Добавлен статус `RideStatus.InProgress = 4` (без необходимости новой миграции БД).
    * Потокобезопасный сервис `IRideLiveTracker` / `InMemoryRideLiveTracker` (в `ProhvatApp.Application/Rides/Services/`) с хранением активных позиций, TTL-очисткой через 5 минут, записью трека с фильтром шага >=5 м и экспортом в GPX 1.1 (`InvariantCulture`).
    * SignalR-методы `ProhvatHub`: `JoinRideTracking`, `LeaveRideTracking`, `SendRideLocation` (события `ReceiveRideLocation`, `RideMemberStoppedTracking`, `RideStatusChanged`) + троттлинг (раз в 30 сек) синхронизации `User.LastKnownLocation` в PostGIS для точности SOS 15 км в движении.
    * REST-эндпоинты `RidesController`: `GET /api/rides/{id}/live`, `POST /api/rides/{id}/start`, `POST /api/rides/{id}/live/save-track` (сохранение записанного трека в MinIO S3 и привязкой к покатушке).
    * Unit-тесты `RideLiveTrackerTests.cs` (проходят все тесты приложения).
    * Фронтенд/Mobile: непрерывный GPS-вотчер `startLocationWatch` / `stopLocationWatch` (`@capacitor/geolocation` + Web fallback) в `native.ts`, персистентный Pinia store `liveRide.ts` (автореконнект SignalR, Haversine-дистанция, троттлинг 3 с / 12 м), панель запуска Live-колонны в `RideDetailModal.vue`, Live Telemetry HUD (скорость, дистанция, участники, `SOS`, `💾 GPX`, `⏹`) и зелёные маркеры колонны с линией трека на `MapComponent.vue`, автоподстановка `rideId` в `SosModal.vue`.

* **Социальная лента активности (Feed - ✅ РЕАЛИЗОВАНО):**
  * CQRS-запрос `GetFeedQuery` с фильтрацией «Все записи» / «Новости друзей» и поддержкой сезонности (Лето/Зима).
  * Агрегация бортжурналов техники (`VehicleLog` из MongoDB) и покатушек (`Ride` из PostgreSQL).
  * Интеграция с базой тюнинга (`PartReview`): подтягивание установленных деталей, артикулов и ссылок на магазины.
  * Полноценная статистика лайков и комментариев с признаком `isLikedByCurrentUser`.
  * Эндпоинт `GET /api/feed` (`FeedController`).
* **Сидер реалистичных тестовых данных (Seed Data - ✅ РЕАЛИЗОВАНО):**
  * Автоматическое создание 4 райдеров (Алексей Гончаров `rider_alex`, Дарья Ветрова `daria_drift`, Иван Черепанов `ivan_enduro`, Сергей Морозов `sergey_snow`).
  * Полные профили с аватарами, геолокацией и описанием.
  * Гаражи с техникой: KTM 300 EXC, ВАЗ-2105 «Боевая Классика» (дрифт), ВАЗ-2107 «Дрифт-пушка», Kawasaki Ninja 650, Husqvarna TE 300, BRP Ski-Doo Summit 850 (снегоход).
  * Записи бортжурналов с фотоотчетами, видео и метриками.
  * Взаимная дружба, активные покатушки, взаимные лайки и комментарии.
  * Тестовый вход: `alex@prohvat.app` (пароль `0102`), остальные `password123`.
  * Решена проблема сериализации `Guid` в MongoDB 4.4 (`GuidSerializer.Standard`).
  * Обеспечена автоматическая дозагрузка бортжурналов в MongoDB при перезапуске сервера без сброса PostgreSQL.

* **GPX-треки и детальный просмотр маршрутов покатушек (Rides & GPX - ✅ РЕАЛИЗОВАНО):**
  * Эндпоинт `GET /api/rides/{id}`: детальные данные покатушки, точки трека, организатор, участники и статус заезда.
  * Эндпоинт `POST /api/rides/{id}/gpx`: загрузка `.gpx` файлов в MinIO S3 и парсинг точек.
  * Поддержка прикрепления GPX-трека сразу при создании покатушки (`POST /api/rides`).
  * Утилита `GpxHelper`: парсинг XML-точек трека и расчет точной дистанции по формуле Haversine.
  * Модальное окно `RideDetailModal.vue`: интерактивная карта с неоновой линией трека, маркерами «Старт» и «Финиш», бейджем дистанции, списком участников и кнопкой загрузки трека организатором.
  * Драг-энд-дроп загрузка GPX в `CreateRideView.vue` с мгновенным предпросмотром нитки маршрута на карте.
  * Интерактивная кнопка «Маршрут и GPX-трек» на карточках покатушек в социальной ленте (`FeedView.vue`).

* **Динамический Тюнинг-Конфигуратор гаража (Tuning Configurator - ✅ РЕАЛИЗОВАНО):**
  * Компонент `TuningConfigEditor.vue`, динамически адаптирующийся под категорию техники:
    * *Боевая Классика / Дрифт (ВАЗ):* выворот передней подвески (Красноярский, Турботема, We Ride), блокировка редуктора (Заварка 4.1, 4.3, 3.9), гидроручник, двигатель (карб спорт, 16v шеснарь атмо/турбо), каркас и распорки.
    * *Эндуро / Кросс:* подвеска (WP XACT Pro, KYB Factory, ревавлинг), защита (комплект Арма: радиаторы+картер), шины и муссы (Mitas 754 + Tubliss, Michelin + Mousse), выхлоп, впуск.
    * *Снегоходы:* трак и зацеп (3.0" PowderMax, 2.6"), лыжи (Blade DS+), бамперы Voevoda, проставка руля.
  * Интеграция конфигуратора в формы добавления (`NewVehicleView.vue`) и детального просмотра ТС (`VehicleDetailView.vue`).
  * Отображение спек-листа на карточках техники в гараже (`GarageView.vue`).
  * Реалистичные спеки тюнинга для всех демо-машин и мотоциклов.

* **Модуль Геймификации и Достижений (Achievements - ✅ РЕАЛИЗОВАНО):**
  * Сущности `Achievement` и `UserAchievement` в Domain Core и PostgreSQL.
  * Эндпоинт `GET /api/achievements/user/{username}` (`AchievementsController`).
  * 6 аутентичных наград райдеров: «Железная задница» (рейд >150 км), «Утопленник» (затопление/брод), «Первый лед» (ледовый дрифт), «Покоритель вершин» (хард-эндуро скалы), «Царь гаража» (2+ ТС со спеками), «Лидер стаи» (организация покатушки).
  * Вкладка «Достижения» в профиле райдера (`ProfileView.vue`): прогресс-бар наград и очков XP, сетка золотых бейджей с описаниями и датами получения.

* **Технические фиксы и API уведомлений (✅ РЕАЛИЗОВАНО):**
  * Убрана дублирующая регистрация `IJwtProvider` в `ProhvatApp.Infrastructure/DependencyInjection.cs`.
  * Добавлен `SocialController` (`GET /api/social/notifications`, `PUT /api/social/notifications/{id}/read`).
  * Синхронизирован SignalR-контракт `ReceiveNotification` (`Id`, `Title`, `Message`, `Link`, `Url`, `IsRead`, `CreatedAt`) в `IRealtimeNotificationService`, `RealtimeNotificationService`, `AddCommentCommand` и `ToggleLikeCommand`.
  * Расширена политика CORS для Capacitor (`capacitor://localhost`, `http://localhost`, `https://localhost`, `http://localhost:5173`).

* **Аудит безопасности, стабильности и Mobile UX (QA-фиксы BUG-01..BUG-13 — ✅ РЕАЛИЗОВАНО):**
  * **BUG-01 (P0 IDOR в чатах):** добавлена проверка участия в `ConversationParticipants` в `GetChatMessagesQuery`, передаётся `CurrentUserId` в `ConversationsController.GetMessages` и `ChatController.GetChatMessages` (`ResolveByRideId: true`).
  * **BUG-02 (P1 Stored/DOM XSS):** создан хелпер `frontend/src/utils/html.ts` (`escapeHtml`, `sanitizeUrl`), экранированы все пользовательские данные в балунах/шаблонах Яндекс.Карт (`MapComponent.vue`, `RideDetailModal.vue`) и в комментариях (`CommentSection.vue`).
  * **BUG-03 & BUG-10 (P1/P2 HTTP-статусы):** в `GlobalExceptionHandlingMiddleware.cs` добавлен маппинг `AuthenticationException` → `401`, `KeyNotFoundException` → `404`, `InvalidOperationException` → `409`; обновлены `LoginUserCommandHandler`, `RegisterUserCommandHandler` и `UpdateVehicleConfigCommandHandler`.
  * **BUG-04 (P1 504 на `save-track`):** в `MinioFileService.cs` настроен `AmazonS3Config` для `AWSSDK.S3` v4 + MinIO (`AuthenticationRegion`, `Timeout = 15s`, `RequestChecksumCalculation.WHEN_REQUIRED`, `ResponseChecksumValidation.WHEN_REQUIRED`), кэширование проверки бакета с `SemaphoreSlim` и прямая загрузка `PutObjectAsync` с `DisableDefaultChecksumValidation = true` (без `DisablePayloadSigning`, т.к. внутренний MinIO работает по HTTP); в `docker-compose.yml` добавлен `depends_on: minio`.
  * **BUG-05 & BUG-12 (P1/P3 SignalR и Live Privacy):** в `ProhvatHub.cs` добавлена проверка членства в `JoinConversation`, `SendMessage`, `JoinRideTracking` и `SendRideLocation` (с 30с кэшем доступа) + вспомогательный метод `SendRideLocationBasic(rideId, lat, lng)`; эндпоинт `GET /api/rides/{id}/live` закрыт `[Authorize]` и проверкой членства/организатора; `RideDetailModal.vue` запрашивает `/live` только для участников/организатора.
  * **BUG-06 (P1 скролл `/rides/new` на 390×844):** в `CreateRideView.vue` для `<= 768px` добавлена вертикальная раскладка `.form-row`, `min-width: 0` и адаптивные отступы.
  * **BUG-07 (P1 скролл `/messages` на 390×844):** в `MessagesView.vue` реализован одноколоночный мобильный master-detail с кнопкой `← Чаты`, убран `backdrop-filter: blur(10px)` и исправлены CSS-переменные.
  * **BUG-08 (P2 идемпотентность `join-company`):** в `JoinCompanyRequestCommand.cs` повторный вызов без кастомного сообщения не дублирует приветствие и уведомление, если в существующем диалоге уже есть сообщения.
  * **BUG-09 (P2 верхняя панель `/` на 390×844):** в `MapComponent.vue` ужаты отступы/размеры `.tactical-map-bar` на `<= 768px`, чтобы кнопка `+ Рейд` полностью помещалась в экран.
  * **BUG-11 (P2 Telegram Webhook):** в `TelegramController.Webhook` возвращается `503`, если бот или `Telegram:WebhookSecret` не заданы, и всегда проверяется заголовок `X-Telegram-Bot-Api-Secret-Token` (`401`).
  * **BUG-13 (P3 предупреждения сборки):** в `frontend/vite.config.ts` через `build.rolldownOptions.onwarn` подавлено известное предупреждение `INVALID_ANNOTATION` из `@microsoft/signalr`.
  * **Регрессионные unit-тесты:** добавлен `src/ProhvatApp.Application.Tests/Security/QaRegressionTests.cs` (8 новых тестов: IDOR чата, `AuthenticationException` при логине, дубликат email, чужая/несуществующая техника, идемпотентность `join-company`).
  * **Секреты в Git:** в `.gitignore` добавлены правила для `.env` / `.env.*` (с исключением `!.env.example`).

* **Система Экстренного Оповещения SOS (✅ РЕАЛИЗОВАНО):**
  * Расширена сущность `SosSignal` (`RideId`, `ProblemCode`, `Source`: `"App"` / `"SMS"`, `ResolvedAt`).
  * Миграция `20261231093000_UpgradeSosAndSpatialGeography`: поля `User.LastKnownLocation` и `SosSignal.Location` переведены с `geometry` на `geography(Point, 4326)` с GiST-индексами (точный расчет радиуса **15 000 метров** в PostGIS).
  * Эндпоинты `SosController`: `GET /api/sos/active`, `GET /api/sos/config`, `POST /api/sos`, `PUT /api/sos/{id}/resolve`, а также универсальный webhook `POST /api/sos/sms` с проверкой `X-Sos-Webhook-Key` (или `?key=`) и поддержкой JSON/form-urlencoded.
  * CQRS-обработчики: `CreateSosSignalCommand` (оповещение райдеров в радиусе 15 км и участников рейда через БД + SignalR), `ResolveSosSignalCommand`, `GetActiveSosSignalsQuery`, `ProcessIncomingSmsSosCommand` (парсинг `SOS_<UserId>_<Lat>_<Lng>_<ProblemCode>`).
  * Real-time SignalR события: `ReceiveSosAlert`, `ReceiveUrgentSos`, `SosResolved`.
  * Unit-тесты парсинга офлайн-SMS в `ProhvatApp.Application.Tests/Sos/ProcessIncomingSmsSosCommandTests.cs` (все 9/9 тестов проходят).

* **Мобильное приложение Capacitor (Android / iOS) и Mobile-First UI (✅ БАЗОВО НАСТРОЕНО):**
  * Подключены плагины Capacitor v9 (`@capacitor/core`, `@capacitor/cli`, `@capacitor/android`, `@capacitor/ios`, `@capacitor/geolocation`, `@capacitor/local-notifications`, `@capacitor/haptics`, `@capacitor/network`, `@capacitor/status-bar`).
  * Добавлен `frontend/capacitor.config.ts`, `frontend/.dockerignore` и сгенерирован нативный проект `frontend/android/` (права `INTERNET`, `ACCESS_COARSE_LOCATION`, `ACCESS_FINE_LOCATION`, `VIBRATE`, `POST_NOTIFICATIONS`, `usesCleartextTraffic="true"`, `<queries>` для `sms`/`smsto`).
  * В `frontend/Dockerfile` обновлен образ сборки на `node:24-alpine` (требование `@capacitor/cli` v9).
  * Созданы `frontend/src/config/env.ts` (динамический адрес сервера/API/Hub/S3 и телефон SMS-шлюза) и `frontend/src/services/native.ts` (GPS с кэшем, проверка сети, вибрация/локальные уведомления, генератор и запуск нативного SMS).
  * Создано окно `SosModal.vue` (выбор причины 2x3, онлайн-отправка в радиусе 15 км, отмена активного SOS, офлайн-SMS карточка).
  * На `MapComponent.vue` добавлены пульсирующие красные SOS-маяки с маршрутом до пострадавшего, переход по query-параметрам (`lat`, `lng`, `zoom`, `sosId`) и фикс ссылки `/auth/login`.
  * В `App.vue` добавлены срочный баннер входящего SOS, глобальная модалка SOS и фиксированное мобильное нижнее меню (`<= 768px`) с центральной кнопкой `SOS` и выдвижным меню.
  * В `SettingsView.vue` добавлены настройки видимости на карте, номера SMS-шлюза SOS и адреса сервера для мобильной сборки.

* **Тактический оффроуд редизайн мобильного приложения и BlueStacks-тестирование (✅ РЕАЛИЗОВАНО):**
  * Полный переход на палитру **матовый тёмный карбон** (`#0b0e13` / `#141820` / `#1c222e`) с динамическими сезонными акцентами (`.season-enduro` — `#ff5a1f`, `.season-snowmobile` — `#00c8ff`) и отказом от `backdrop-filter: blur()` на мобильных/WebView (`style.css`, `App.vue`, `SosModal.vue`).
  * Настроен системный статус-бар и навигационная панель Android (`StatusBar.setOverlaysWebView({ overlay: false })`, `styles.xml`, `capacitor.config.ts`).
  * Нижняя мобильная навигация в `App.vue` теперь доступна всем пользователям, включая гостей (`Карта` · `Лента` · центральная кнопка `SOS` · `Гараж` · `Меню`/`Войти`).
  * Переработан стартовый экран карты (`HomeView.vue` + `MapComponent.vue`):
    * Верхняя тактическая панель с переключателем сезона (`Эндуро` / `Зима`), кнопкой GPS-центрирования и быстрыми кнопками `+ Спот` / `+ Рейд`.
    * Контролы Яндекс.Карт разнесены ниже верхней панели, убраны перекрывающиеся старые оверлеи.
    * Выдвижная свайпаемая шторка снизу (`Покатушки`, `Споты`, `Райдеры`, `SOS`) со счетчиками и тактическими карточками.
  * Локализован и адаптирован под мобильный экран `LoginView.vue`.
  * Установлены JDK 21 (Temurin) и Android SDK 37 (`cmdline-tools`, `platform-tools`, `platforms/android-37.0`, `build-tools/37.0.0`). Собран `frontend/android/app/build/outputs/apk/debug/app-debug.apk` (15.26 МБ) и проверен запуск в BlueStacks (`Pie64`).
  * Выявлено, что в BlueStacks была включена опция разработчика «Эмуляция доп. экранов» (`overlay_display_devices=1920x720/240`), перекрывающая нижнюю часть экрана при снятии скриншотов и тапах.

* **Telegram Mini App & Bot интеграция (✅ РЕАЛИЗОВАНО И ПОДКЛЮЧЕНО — @ProhvatApp, https://prohvat.app):**
  * Поля `TelegramId` (уникальный индекс), `TelegramUsername`, `TelegramNotificationsEnabled` в `User` и миграция `20270101070000_AddTelegramUserFields`.
  * `TelegramInitDataValidator` (официальная проверка `HMAC-SHA256("WebAppData", botToken)` + проверка срока действия `auth_date`), без сторонних NuGet-пакетов.
  * CQRS-команды `TelegramAuthCommand` (`POST /api/auth/telegram`) и `LinkTelegramCommand` (`POST /api/auth/telegram/link`), плюс `GET /api/auth/telegram/config`.
  * `TelegramBotService` (`ITelegramBotService`): отправка сообщений с inline `web_app` кнопками и нативных GPS-меток (`sendLocation`) при SOS. При пустом `Telegram:BotToken` безопасно работает в режиме no-op.
  * `TelegramController`: `POST /api/telegram/webhook` (команды `/start`, `/company`, `/sos`, `/help` с проверкой `X-Telegram-Bot-Api-Secret-Token`) и `PUT /api/telegram/notifications`.
  * Подключено в `RealtimeNotificationService` (единый SOS-пуш с GPS-меткой без дублей + пуши для «Ищу компанию», комментариев, лайков и заявок).
  * Frontend/Mini App: `telegram-web-app.js` с `async` (безопасно для офлайн-APK), `services/telegram.ts` (`initTelegramMiniApp`, `BackButton`, автовход по `initData`, привязка аккаунта), бейдж `TG` в `App.vue`, карточка настроек Telegram в `SettingsView.vue`.
  * Unit-тесты: `TelegramAuthTests.cs`.
  * В `docker-compose.yml` добавлены env-переменные `TELEGRAM_BOT_TOKEN`, `TELEGRAM_BOT_USERNAME`, `TELEGRAM_WEBAPP_URL`, `TELEGRAM_WEBHOOK_SECRET`.

* **Production HTTPS, домен prohvat.app и Telegram webhook (✅ РЕАЛИЗОВАНО 01.01.2027):**
  * Домен `prohvat.app` (A-записи `prohvat.app`, `www.prohvat.app`, `*.prohvat.app` → `5.53.20.25`) направлен на домашний сервер; авторитетные NS Jino и публичные DoH (Google/Cloudflare) отдают `5.53.20.25`, Hairpin NAT работает.
  * HTTPS реализован через существующий **Nginx Proxy Manager** (VM 103, `192.168.1.180`), который уже обслуживает порты 80/443 и другие сайты; Caddy на VM 101 не разворачивался, чтобы не перехватывать 80/443 у остальных сайтов.
  * В NPM создан proxy host #32: `prohvat.app`, `www.prohvat.app` → `http://192.168.1.197:8080`, `allow_websocket_upgrade=true`, `http2_support=true`, `ssl_forced=true`.
  * Let's Encrypt сертификат #9 для `prohvat.app` и `www.prohvat.app` (issuer YE1) выпущен 01.01.2027, действует до 01.04.2027; автообновление выполняется штатным таймером NPM.
  * `http://prohvat.app` → `301` на `https://prohvat.app`; `https://prohvat.app` и `https://www.prohvat.app` → `200 OK`; WebSocket SignalR проверен через `wss://prohvat.app/hubs/prohvat` (negotiate/join/send/leave).
  * В `/home/alex/prohvat.app/.env` (`chmod 600`, вне Git) установлено `TELEGRAM_WEBAPP_URL=https://prohvat.app`; backend пересоздан, `GET /api/auth/telegram/config` возвращает `{"enabled":true,"botUsername":"ProhvatApp","webAppUrl":"https://prohvat.app"}`.
  * Telegram webhook `@ProhvatApp` зарегистрирован на `https://prohvat.app/api/telegram/webhook` с `secret_token` из `.env`; `getWebhookInfo` подтверждает URL и `pending_update_count: 0`; POST webhook без секрета возвращает `401`.
  * CORS в `Program.cs` дополнен `https://prohvat.app` и `https://www.prohvat.app`; в `frontend/nginx.conf` добавлены `server_name _`, `client_max_body_size 25m`, `X-Forwarded-Proto`/`X-Forwarded-For` для `/api/`, `/hubs/` и `/s3/`. Локальный доступ `http://192.168.1.197:8080` сохранён.

* **Спринт 1 — Тактический UI, базовый CRUD, брендинг и донат (✅ РЕАЛИЗОВАНО):**
  * **Единый тактический UI и Mobile 390×844:** `FeedView`, `GarageView`, `NewVehicleView`, `VehicleDetailView`, `ProfileView`, `FriendsView`, `RegisterView`, `SettingsView` приведены к палитре матового тёмного карбона (`#0b0e13` / `#141820` / `#1c222e`, акцент `var(--accent-primary)`); на `<= 768px` глобально отключён `backdrop-filter` (`style.css`), добавлены адаптивные сетки, одноколоночные карточки, скроллируемые табы и защита от горизонтального переполнения. `RegisterView.vue` полностью переведена на русский в стиле `LoginView.vue`.
  * **Умные Empty States:** для ленты, друзей, гаража, покатушек профиля и бортжурнала добавлены русские подсказки и кнопки целевого действия («Открыть карту и найти компанию», «Найти друзей», «Добавить технику» и др.).
  * **CRUD покатушек, спотов, техники и комментариев:** `PUT /api/rides/{id}`, `DELETE /api/rides/{id}`, `POST /api/rides/{id}/leave` (только организатор / участник; `403` для чужих, `404` для отсутствующих, `400` при невалидных данных); `DELETE /api/spots/{id}`; `DELETE /api/vehicles/{id}` (с очисткой логов MongoDB); `DELETE /api/interactions/comments/{id}`; удаление рейда чистит участников, приглашения, отзывы, чаты, комментарии и лайки. В `SpotDto` добавлен `CreatorId`.
  * **UI управления контентом:** в `RideDetailModal.vue` — форма редактирования, удаление с подтверждением, выход из заезда, кнопка «Поделиться»; на карте (`MapComponent.vue`) — удаление своих спотов; в `VehicleDetailView.vue` — удаление техники; в `CommentSection.vue` — иконка удаления своих комментариев. В `SosModal.vue` добавлен дисклеймер «PROHVAT оповещает райдеров рядом и не заменяет экстренную службу 112».
  * **Прямая ссылка и шеринг рейда:** поддержан переход `/?rideId={guid}` с открытием модалки рейда на карте; кнопка «🔗 Поделиться» формирует приглашение со ссылкой, использует `navigator.share` или копирование в буфер обмена.
  * **Брендинг SEO/OG и донат:** в `index.html` — заголовок «PROHVAT.APP — Найди компанию на покатушку», `meta description`, OpenGraph/Twitter-теги, SVG-favicon в стиле бренда (`favicon.svg`). В `SettingsView.vue` — карточка добровольной поддержки без paywall, ссылка «❤️ Поддержать проект» в мобильном меню `App.vue`; `DONATE_URL` задаётся через `VITE_DONATE_URL` в `config/env.ts`.
  * **Unit-тесты CRUD:** `src/ProhvatApp.Application.Tests/Crud/ContentCrudTests.cs` (13 тестов: `403` для чужих, успешное редактирование/удаление владельцем, выход участника, запрет выхода организатора; всего 40/40 PASS).

* **Спринт 2 — Ядро поиска компании, комфорт выездов и вход через Telegram (✅ РЕАЛИЗОВАНО):**
  * **Карта — город и фильтры (`MapComponent.vue`):** выбор центра сохраняется в `localStorage` (`prohvat_map_location_v1`); при первом входе приоритет у GPS, при недоступности — город из профиля или `/api/location/cities`. Добавлен быстрый селектор города с поиском и кнопкой «Моё местоположение». В шторке появились фильтры покатушек по дате («Все даты» / «Сегодня» / «На выходных») и сложности («Все» / «Лайт» / «Средний» / «Хард»), фильтр «Только ищут компанию» на вкладке райдеров; фильтры учитываются и в списках, и на маркерах карты.
  * **Погода и чек-ин (`RideDetailModal.vue`, `RidesController`):** плашка погоды на время старта из бесплатного Open-Meteo API (температура, вероятность/мм осадков, ветер, иконка; ошибки тихо скрывают блок). Добавлен `POST /api/rides/{id}/checkin` (`status`: `None` / `OnSite` / `Late10` / `Late30`, `CheckedInAt`), запись в `RideMember`, UI-панель чек-ина для организатора и участников, бейджи статуса рядом с именами в списке участников. Для не-участников возвращается `403`.
  * **Приватная домашняя зона (`User`, `ProfileController`, `SettingsView.vue`):** поля `HomePrivacyLat/Lng/RadiusMeters` (0 = выкл., 500–5000 м), эндпоинты `GET/PUT /api/profile/privacy-zone`, настройка в приложении с радиусом 500 м / 1 км / 2 км и кнопкой GPS. В `active-riders` и `looking-for-company/nearby` координаты внутри радиуса детерминированно смещаются на границу зоны; при загрузке GPX (`UploadRideGpxCommandHandler`) начальные и конечные точки внутри домашней зоны обрезаются, очищенный GPX загружается в S3.
  * **Сжатие фото (`utils/image.ts`):** клиентское сжатие через Canvas до 1600px в WebP с fallback на JPEG, пропуск не-изображений и файлов `< 300 КБ`; подключено в аватар профиля, фото техники, фото записей бортжурнала и форме быстрого поста в ленте.
  * **Telegram Login Widget и APK:** `TelegramLoginWidgetValidator` (`secret_key = SHA256(botToken)`, HMAC-SHA256, `auth_date <= 24h`), `POST /api/auth/telegram/widget` с общей логикой поиска/создания пользователя; кнопка/виджет «Войти через Telegram» в `LoginView.vue` и `RegisterView.vue` (только вне Mini App и при настроенном боте). Для Capacitor дефолтный сервер — `https://prohvat.app`, локальный URL по-прежнему переопределяется в Настройках.
  * **Миграция и тесты:** EF Core миграция `20270101120000_AddCheckInAndHomePrivacyZone`, авто-применение миграций при старте backend (`Program.cs`). Unit-тесты `Sprint2FeaturesTests.cs` (Telegram Login Widget, домашняя зона и GPX-обрезка, чек-ин участника/организатора/не-участника); всего 52/52 PASS. `npm run mobile:build` и debug APK (`frontend/android/app/build/outputs/apk/debug/app-debug.apk`, ~15.99 МБ) собраны успешно.

* **Спринт 3 — Защита, модерация, бэкапы VM 101, `/health`, `/privacy`, `/download` и фирменная иконка Android (✅ РЕАЛИЗОВАНО):**
  * **Rate Limiting и Healthcheck (`Program.cs`, `HealthController.cs`):** подключены `AddRateLimiter`/`UseRateLimiter` и `UseForwardedHeaders` (`X-Forwarded-For` / `X-Forwarded-Proto` от Nginx/NPM). Политики: `auth` — 10 запросов/мин на IP (`login`, `register`, `telegram`, `telegram/widget`); `sos` — 5 запросов/10 мин на пользователя/IP; `write` — 30 запросов/мин на пользователя/IP (создание рейдов, спотов, комментариев, жалоб, `join-company`). При превышении — `429` с JSON `{"error":"Слишком много запросов. Попробуйте чуть позже."}`. Добавлен `GET /health` (`[AllowAnonymous]`): проверка PostgreSQL (`SELECT 1`) → `200 {"status":"ok","db":"ok","utc":...}` или `503`. В `frontend/nginx.conf` добавлен прокси `/health` на backend.
  * **Модерация жалоб (`ContentReport`, `SocialController`, UI):** сущность `ContentReport`, enum `ContentReportTargetType` (User/Ride/Spot/Comment), EF Core миграция `20270101160000_AddContentReports`, команда `CreateContentReportCommand` с валидацией; `POST /api/social/reports` (`[Authorize]`, `write` rate-limit) сохраняет жалобу и при заданном `Telegram:AdminChatId` отправляет уведомление админу через `ITelegramBotService`. В `ProfileView.vue` и `RideDetailModal.vue` добавлены кнопки «🚩 Пожаловаться» с выбором причины и подробностями.
  * **Управляемый demo-сидер (`DataSeederService`, `appsettings.json`, `docker-compose.yml`):** добавлен флаг `Seeding:SeedDemoData` (по умолчанию `true`, переопределяется env `Seeding__SeedDemoData=false` / `SEED_DEMO_DATA`). Обязательные справочники (города/регионы, категории техники, достижения) сидятся всегда; фейковые райдеры/рейды/посты отключаются флагом.
  * **Страницы `/privacy` и `/download`:** созданы `PrivacyView.vue` (политика конфиденциальности, данные и геолокация, домашняя зона, правила сообщества, дисклеймер SOS ≠ 112) и `DownloadView.vue` (Telegram Mini App `https://t.me/ProhvatApp`, Android APK `/downloads/prohvat-app.apk`, инструкция установки, офлайн-SMS SOS, баннер «100% бесплатно навсегда»). Роуты добавлены в `router/index.ts`; ссылки — в `LoginView.vue`, `RegisterView.vue`, `SettingsView.vue`; пункт «📲 Скачать приложение» — в мобильном меню `App.vue`. Собранный APK скопирован в `frontend/public/downloads/prohvat-app.apk` и раздаётся фронтендом.
  * **Android-иконка и splash:** adaptive icon переведён на векторный `drawable/ic_launcher_foreground.xml` (щит + молния `#ff5a1f` на карбоне `#0b0e13`), обновлены `ic_launcher_background` (`#0b0e13`), `mipmap-*/ic_launcher*.png`, все `splash.png` (тёмный фон + логотип) и `styles.xml` (`windowBackground #0b0e13`).
  * **Автобэкапы VM 101:** создан `/home/alex/scripts/backup-prohvat.sh` (PostgreSQL `pg_dump | gzip`, MongoDB `mongodump --archive --gzip`, ротация старше 7 дней), добавлен в `crontab` пользователя `alex` ежедневно в `03:30`; тестовый запуск создал ненулевые архивы в `/home/alex/backups/2027-01-01/` (`postgres-2027-01-01.sql.gz`, `mongo-2027-01-01.archive.gz`).
  * **Unit-тесты Спринта 3:** `Sprint3FeaturesTests.cs` (успешная жалоба, пустая причина → `ArgumentException`, жалоба на себя → `ArgumentException`); всего 55/55 PASS. `npm run mobile:build` и debug APK (`15,999,114 байт`) собраны успешно.

* **Спринт 4 — Умные уведомления, пароли по email, автодостижения, 0 warnings и E2E (✅ РЕАЛИЗОВАНО):**
  * **Уведомления о покатушках рядом (`CreateRideCommandHandler`, `TelegramBotService`):** после сохранения рейда выбираются райдеры (кроме организатора) с тем же `CityId` или `LastKnownLocation` в радиусе 30 км по Haversine, сортировка по расстоянию и лимит до 100. Для каждого создаётся `Notification` в БД и отправляется `IRealtimeNotificationService` (SignalR + Telegram при `TelegramNotificationsEnabled`) со ссылкой `/?rideId={ride.Id}`; в Telegram для ссылок на рейд используется inline-кнопка «🗺️ Открыть рейд» на `https://prohvat.app/?rideId=...`. Ошибки уведомлений перехватываются `try/catch` и не ломают создание рейда.
  * **Смена и восстановление пароля (`AuthController`, `PasswordResetToken`, `SmtpEmailService`):** `PUT /api/auth/change-password` (`[Authorize]`, rate-limit `auth`, проверка текущего BCrypt-хэша, минимум 6 символов); `POST /api/auth/forgot-password` и `POST /api/auth/reset-password` (`[AllowAnonymous]`, rate-limit `auth`). Токен сброса генерируется криптостойко (`RandomNumberGenerator`), в БД хранится только SHA-256 (`PasswordResetToken`: `Id`, `UserId`, `TokenHash`, `ExpiresAt` UTC+30 мин, `UsedAt`); после сброса токен помечается использованным. Миграция `20270101170000_AddPasswordResetToken`. `IEmailService`/`SmtpEmailService` читает `Smtp:Host/Port/User/Pass/From`; при пустом `Smtp:Host` — no-op с Information-логом без токена. В `SettingsView.vue` добавлена форма «🔑 Сменить пароль»; созданы `ForgotPasswordView.vue` (`/auth/forgot-password`) и `ResetPasswordView.vue` (`/auth/reset-password`), ссылка «Забыли пароль?» в `LoginView.vue`.
  * **Автовыдача достижений (`IAchievementEvaluator` / `AchievementEvaluator`):** идемпотентное начисление без дублей в `UserAchievements` + уведомление через `IRealtimeNotificationService`. «Лидер стаи» — в `CreateRideCommandHandler`; «Царь гаража» — в `CreateVehicleCommandHandler` и `UpdateVehicleConfigCommandHandler` при 2+ ТС с непустым `TechnicalConfigJson`; «Железная задница» — в `UploadRideGpxCommandHandler` при `distanceKm >= 150`; «Утопленник» — в `AddVehicleLogCommandHandler` при словах `утопил`, `затопил`, `гидроудар`, `глубокий брод` в заголовке/тексте.
  * **Чистота сборки и SEO:** устранены все 9 nullable-предупреждений (`GetFriendsQuery`, `GetCommentsQuery`, `GetRideMembersQueryHandler`, `DataSeederService`); `dotnet build ProhvatApp.sln --no-restore` — 0 ошибок и 0 предупреждений. Добавлены `frontend/public/robots.txt` (разрешены `/`, `/download`, `/privacy`; запрещены `/api/`, `/settings`, `/messages`) и `frontend/public/sitemap.xml` для `https://prohvat.app`.
  * **Playwright E2E (`frontend/e2e/`):** конфиг с `PLAYWRIGHT_BASE_URL` (по умолчанию `https://prohvat.app`), specs `smoke-guest.spec.ts` (6 публичных маршрутов: HTTP 200, отсутствие uncaught `pageerror`, `scrollWidth <= 390` на `390×844`), `company-and-xss.spec.ts` (XSS-строка в «Ищу компанию», `window.__xss` не появляется, выключение статуса), `ride-lifecycle.spec.ts` (создание, deep link `/?rideId=...`, чек-ин `OnSite`, редактирование названия, удаление с проверкой `404`); очистка тестовых данных в `finally`.
  * **Unit-тесты Спринта 4:** `Sprint4FeaturesTests.cs` — смена пароля (успех/неверный старый), forgot/reset (хэш, ссылка, успешный сброс, повторное использование и истёкший токен), `AchievementEvaluator` (все 4 ачивки + идемпотентность), уведомления райдеров в `CreateRideCommandHandler` (ближайший/городской уведомлены, организатор и дальний — нет); всего **64/64 PASS**. `npm run build` во frontend — без ошибок.

* **Спринт 5 — Универсальная OAuth-архитектура (VK ID, Яндекс ID, Сбер ID, MAX) и привязка/отвязка провайдеров (✅ РЕАЛИЗОВАНО):**
  * **Модель данных `ExternalLogin`:** сущность `ExternalLogin` (`Id`, `UserId`, `Provider`, `ProviderUserId`, `ProviderUsername`, `ProviderEmail`, `LinkedAt`) с FK на `User` (каскадное удаление), навигацией `User.ExternalLogins`, уникальным индексом `(Provider, ProviderUserId)`; `DbSet<ExternalLogin>` в `IApplicationDbContext`/`ApplicationDbContext`; EF Core миграция `20270101180000_AddExternalLogins` и синхронизированный `ApplicationDbContextModelSnapshot`.
  * **OAuth2 + PKCE движок:** `IExternalAuthProvider` и реализации в `Infrastructure/Services/OAuth/`: `VkIdAuthProvider` (VK ID OAuth 2.1 + PKCE, `id.vk.com/authorize`, `id.vk.com/oauth2/auth`, `id.vk.com/oauth2/user_info`), `YandexAuthProvider` (Яндекс ID, `oauth.yandex.ru/authorize`, `oauth.yandex.ru/token`, `login.yandex.ru/info`), `SberIdAuthProvider` (Сбер ID OAuth 2.0/OIDC с настраиваемыми URL из `OAuth:Sber:*`) и `MaxAuthProvider` (MAX: OAuth2 с настраиваемыми URL `OAuth:Max:*` + заготовка HMAC-валидации `initData` по аналогии с Telegram). `IExternalAuthProviderRegistry` собирает провайдеров; конфигурация `OAuth:Vk/Yandex/Sber/Max` добавлена в `appsettings.json` (пустые значения) и проброшена env-переменными `OAUTH_*` в `docker-compose.yml` без секретов в Git.
  * **State/PKCE и одноразовые коды:** `OAuthPkceHelper` (S256), потокобезопасное `InMemoryOAuthFlowStore` (`IOAuthStateStore`: одноразовый `state` с TTL 10 мин, привязка к `provider`, `codeVerifier`, `linkToUserId`, `returnUrl`; `IOAuthExchangeCodeStore`: одноразовый `exchangeCode` TTL 60 сек). JWT не передаётся в URL: callback редиректит на `/auth/oauth-callback?code=...`, обмен на JWT выполняется через `POST /api/auth/oauth/exchange`.
  * **Endpoints (`OAuthController`, `/api/auth`):** `GET /api/auth/providers` (`email`, `telegram`, `vk`, `yandex`, `sber`, `max` — флаги доступности); `GET /api/auth/oauth/{provider}/start` (302 на провайдера или JSON при `?mode=json`; `503` если провайдер не настроен); `GET /api/auth/oauth/{provider}/callback` (state, обмен кода, вход/привязка/создание пользователя по подтверждённому email либо с уникальным `Username` и пустым паролем); `POST /api/auth/oauth/exchange`; `GET /api/auth/linked-providers` (`[Authorize]`, `hasPassword`, `email`, список провайдеров включая `telegram`); `POST /api/auth/oauth/{provider}/link-start` (`[Authorize]`); `DELETE /api/auth/linked-providers/{provider}` (`[Authorize]`, запрет отвязки последнего способа входа без пароля → `400`). В `LoginUserCommandHandler` и `ChangePasswordCommandHandler` добавлена защита от пустого BCrypt-хэша у OAuth-пользователей.
  * **Frontend OAuth-UI:** `OAuthCallbackView.vue` (`/auth/oauth-callback`: обмен кода на JWT, редирект на `/` или `/settings`, русские toast-ошибки); `OAuthButtons.vue` с брендовыми кнопками VK ID, Яндекс ID, Сбер ID, MAX (показываются только при `enabled: true`, при всех выключенных UI остаётся чистым) подключён в `LoginView.vue` и `RegisterView.vue`; в `SettingsView.vue` добавлена карточка «🔗 Способы входа и привязка аккаунтов» (Email/Пароль, Telegram, VK ID, Яндекс ID, Сбер ID, MAX, статусы, кнопки «Привязать»/«Отвязать», защита последнего способа входа, адаптив под 390×844).
  * **Unit-тесты Спринта 5:** `src/ProhvatApp.Application.Tests/Auth/ExternalOAuthTests.cs` — создание пользователя при первом OAuth-входе и повторный вход без дубля; привязка к существующему аккаунту и конфликт занятого `ProviderUserId` (`InvalidOperationException`); успешная отвязка при наличии пароля или второго провайдера; запрет отвязки последнего способа входа без пароля (`ArgumentException`), включая Telegram; одноразовый `exchangeCode` (повторно отклоняется); всего **72/72 PASS**. `npm run mobile:build` и debug APK пересобраны, APK обновлён в `frontend/public/downloads/prohvat-app.apk`.
  * **Попутный фикс категорий техники:** `VehiclesController.GetCategories` теперь сериализует кэш в camelCase (`vehicle_categories_v2`, `JsonSerializerDefaults.Web`), а `CreateRideView.vue` нормализует `id/name` (в т.ч. для старых ответов), чтобы селект типа техники и создание рейда работали стабильно.

* **Спринт 6 — Фикс рекурсивной упаковки APK, дисциплины бэклога, «⚡ Быстрый выезд» и мониторинг VM 101 (✅ РЕАЛИЗОВАНО):**
  * **Фикс APK (30 МБ → ~16 МБ):** удалён `frontend/public/downloads/prohvat-app.apk` из репозитория, `*.apk` добавлен в `.gitignore`, создан каталог `downloads/` с `.gitkeep`. В `frontend/nginx.conf` добавлен `location ^~ /downloads/` (`alias /usr/share/nginx/downloads/`), в `docker-compose.yml` — volume `./downloads:/usr/share/nginx/downloads:ro`. Пересобранный debug APK — **15 999 904 байт (15,26 МБ)**, внутри `frontend/android/app/src/main/assets/public/` нет вложенных `.apk`; свежий APK загружается на VM 101 в `/home/alex/prohvat.app/downloads/prohvat-app.apk`.
  * **Дисциплины бэклога:** вынесен идемпотентный `VehicleCategorySeedData.EnsureCategoriesAsync` (работает и при `SeedDemoData=false`), добавлены категории `Сноуборд` (Winter/Kilometers), `Горные лыжи` (Winter/Kilometers), `Велосипед (MTB / Гравий)` (Summer/Kilometers), `Ролики` (Summer/Kilometers); `VehiclesController.GetCategories` читает категории из БД (кэш `vehicle_categories_v3`). В `TuningConfigEditor.vue` добавлены пресеты для сноуборда, горных лыж, велосипеда и роликов; в `MapComponent.vue` обновлены подписи сезонов: `☀️ Лето` (Эндуро / Мото / Вело / Ролики) и `❄️ Зима` (Снегоходы / Дрифт / Борд / Лыжи).
  * **«⚡ Быстрый выезд» на карте (`MapComponent.vue`):** кнопка в верхней тактической панели (на мобильных — компактная `⚡`) и в пустом списке покатушек; модалка с 3 шагами: точка сбора (по центру карты / GPS, клик по карте переносит точку), время старта (`Через 30 мин`, `Через 1 час`, `Через 2 часа`, `Сегодня 19:00`), формат (`Лайт / Средний / Хард` + название/комментарий). Отправляет стандартный `POST /api/rides` (уведомления райдерам в 30 км и Telegram), закрывает модалку, обновляет карту и открывает созданный рейд; проверена вёрстка `390×844` (`scrollWidth <= 390`).
  * **Мониторинг VM 101:** создан `/home/alex/scripts/health-monitor.sh` (`chmod +x`): `http://127.0.0.1:8080/health` (таймаут 5с), проверка 7 контейнеров Docker, заполненность `/` (порог 85%), компактный лог `/home/alex/backups/health.log` с ограничением размера (1 МБ), Telegram-алерты из `.env` с антиспам-защитой 30 мин по каждой ошибке. Добавлен в `crontab` (`*/10 * * * *`), тестовый прогон: `health=OK containers=OK disk=74%`, exit code `0`.
  * **Unit-тесты и проверки Спринта 6:** `VehicleCategorySeedTests.cs` (наличие 4 новых дисциплин с корректными сезоном/метрикой и идемпотентность без дублей); всего **74/74 PASS**. `dotnet build` — 0 ошибок/0 предупреждений, `npm run mobile:build` и `gradlew assembleDebug` — успешно.

* **Спринт 7 — Очистка диска VM 101, Redis-кэш и глубокий QA Спринтов 1–6 (✅ РЕАЛИЗОВАНО):**
  * **Очистка VM 101:** до очистки `/` — 74% (21G/30G, build cache 10.09 ГБ), выполнены `docker image prune -af` и `docker builder prune -af --filter until=24h` (без томов `pgdata`, `minio_data`, `mongo_data`); после — **66%** (19G/30G, build cache 8.81 ГБ), `health-monitor.sh` → `health=OK containers=OK disk=66%`. В `deploy.sh` и `/home/alex/prohvat.git/hooks/post-receive` добавлена мягкая автоочистка: `docker image prune -f` + `docker builder prune -f --filter "until=72h"`.
  * **Redis-кэш (`ICacheService` / `RedisCacheService`):** интерфейс в `Application/Common/Interfaces`, реализация в `Infrastructure/Services/RedisCacheService.cs`; при ошибках Redis логирует `Warning` и безопасно отдаёт данные из БД (fallback). `GetCitiesQueryHandler` кэширует `/api/location/cities` на 6 часов, `VehiclesController.GetCategories` — `/api/vehicles/categories` на 6 часов, `GetRidesFeedQueryHandler` — `/api/rides/feed` на 30 секунд с версионируемым ключом (`RideFeedCache`), инвалидация версии при create/update/delete рейда. Unit-тесты `RedisCacheServiceTests.cs` (hit/miss/fallback) — всего **77/77 PASS**.
  * **Замеры времени ответа на проде:** `/api/location/cities` — **380 мс cold → 34 мс cache**; `/api/vehicles/categories` — **122 мс cold → 21 мс cache**; `/health` — 31 мс; `/api/rides/feed` — 219 мс; `/api/profile/active-riders` — 116 мс; `/api/rides/bounds` — 74 мс; `/api/feed` — 400 мс. Redis-ключи `cache:location:cities:all`, `cache:vehicles:categories`, `cache:rides:feed:v1:all:all:20` подтверждены.
  * **Глубокий QA Спринтов 1–6 (живьём на `https://prohvat.app`, `390×844`):**
    * «⚡ Быстрый выезд»: создание с GPS рядом с сид-райдером → уведомление `ivan@prohvat.app` в БД (организатор исключён) → погода Open-Meteo `200` (`☀️ -17°C`, ветер 4.2 м/с) → чек-ин `OnSite` → редактирование названия → инвалидация `/api/rides/feed` (новый рейд появился, после удаления исчез) → удаление и очистка уведомлений; `scrollWidth=390`, pageerrors нет.
    * Дисциплины: создана техника «Сноуборд» через `NewVehicleView`, проверены все пресеты `TuningConfigEditor` (`Доска`, `Жёсткость`, `Крепления`, `Ботинки`, `Стойка/углы`, `Сервис`), сохранён спек `{"board":"Burton Custom 156"}`, тестовая техника удалена (`404` после удаления), `scrollWidth=390`.
    * Домашняя зона: включена через `SettingsView` (GPS 55.7500/37.6000, радиус 1000 м), в `active-riders` координаты смещены на границу (**1001 м**, исходные координаты не раскрыты), GPX из 6 точек с крайними точками внутри зоны обрезан до **2 точек** (1.11 км), зона выключена, локация/видимость восстановлены.
    * Логи backend после прогона: необработанных `Exception`/`500` нет; QA-рейды, техника, уведомления и настройки зоны очищены (0 записей).
  * **E2E:** добавлен `frontend/e2e/quick-ride-and-disciplines.spec.ts` (модалка «⚡ Быстрый выезд» на `390×844`, все 4 новые дисциплины и пресеты в `NewVehicleView`, `scrollWidth <= 390`); в наборе **12 тестов**.

* **Спринт 8 (часть 1) — Нагрузочное тестирование VM 101, стабилизация прокси и индексы PostgreSQL (✅ РЕАЛИЗОВАНО 02.01.2027):**
  * **Исправлены две критические деградации под нагрузкой:**
    * `frontend/nginx.conf` (коммит `5300838`): добавлен `upstream backend_upstream { keepalive 128; }`, `proxy_http_version 1.1` и `Connection ""` для `/api/` и `/health`. До фикса на ~100 concurrency / ~1 000 RPS исчерпывались эфемерные порты контейнера (`connect() to 172.18.0.5:8080 failed (99: Address not available)`), ~47% ответов `502`; backend при этом не падал (`restarts=0`, ошибок в логах нет).
    * Nginx Proxy Manager (VM 103, proxy host #32): добавлен keepalive-upstream для `prohvat.app` (`/data/nginx/custom/http_top.conf`: `upstream prohvat_backend { server 192.168.1.197:8080; keepalive 64; }`, map для WebSocket `$prohvat_connection`) и custom `location /` в `advanced_config` хоста #32. До фикса NPM исчерпывал эфемерные порты (`connect() to 192.168.1.197:8080 failed (99: Cannot assign requested address)`); после — 0 ошибок, остальные сайты не затронуты.
  * **Пул PostgreSQL:** после нагрузки Npgsql занимал все 100 соединений (`max_connections=100`), `psql` получал `FATAL: too many clients already`; в `docker-compose.yml` и `appsettings.json` добавлен `Maximum Pool Size=50`. После финального прогона backend держит 50 idle-соединений, админский доступ к PostgreSQL сохранён.
  * **Миграция индексов `20270102100000_AddLoadPerformanceIndexes` (коммиты `b87707c`, `67483f9`):** добавлены `IX_Rides_EventDate`, `IX_Rides_CityId_EventDate`, `IX_Rides_Season_EventDate` (вместо избыточного `IX_Rides_CityId`), частичные `IX_Users_VisibleOnMap_LocationUpdatedAt` и `IX_Users_LookingForCompany_Since` для `/api/profile/active-riders`, а также `IX_Comments_TargetId` и `IX_Likes_TargetId` для `/api/feed`. `EXPLAIN (ANALYZE, BUFFERS)` подтвердил использование новых индексов; существующий GiST `IX_Rides_StartPoint` уже используется для `/api/rides/bounds`.
  * **HTTP-нагрузка (финальный прогон после всех фиксов, 7 публичных эндпоинтов):** ступени 10 / 50 / 100 / 150 / 200 / 300 concurrency за 57 с — **81 441 запрос, 0 ошибок (100% `200`)**; RPS: 898 / 1 164 / 1 374 / 1 646 / 1 602 / 1 539; p95: 24 / 78 / 129 / 196 / 365 / 659 мс; плато ~1,5–1,65 тыс. RPS. На 300 concurrency backend ~200% CPU (~2 ядра), PostgreSQL ~103% (~1 ядро), Redis ~5%, RAM VM ~1,6 ГБ из 7,7 ГБ; после теста `/health` 200, необработанных ошибок в логах нет. Самый тяжёлый эндпоинт — `/api/feed` (avg 645 мс, p95 723 мс на 300 concurrency).
  * **SignalR-нагрузка (`@microsoft/signalr`, JWT + `JoinRideTracking`):** 50→500 подключений — 500/500, 0 ошибок, p95 подключения 75–210 мс; расширенный прогон: 600/600, 1000/1000, 1500/1500 без ошибок, на 2000 подключились 1998 (2 ошибки `502` на negotiate, 0 обрывов). Причина предела — frontend nginx (`worker_processes auto` = 4, `worker_connections 1024`; в логах `1024 worker_connections are not enough`), backend при 1998 подключениях использовал ~268 МБ RAM. Рекомендация при росте: поднять `worker_connections` до `4096` (потребуется кастомный `nginx.conf` в образе frontend); для ожидаемой аудитории запас 1500+ соединений достаточен.
  * **Проверки:** `dotnet build ProhvatApp.sln --no-restore` — 0 ошибок / 0 предупреждений; `dotnet test` — **77/77 PASS**; миграция применена, все 7 индексов на месте, все 7 контейнеров запущены, `/health` — `200`; диск VM 101 — 69% (20G/30G).

* **Спринт 8 (часть 2) — PWA + офлайн-режим, аудит индексов, короткий нагрузочный тест и подписанный Release APK (✅ РЕАЛИЗОВАНО 02.01.2027):**
  * **PWA:** добавлены `frontend/public/manifest.webmanifest` (name/short_name/start_url/standalone/background_color/theme_color/lang и иконки 192/512 + favicon.svg), PNG-иконки `icon-192.png` (8 184 байт) и `icon-512.png` (36 481 байт), сгенерированные из `favicon.svg` на фоне `#0b0e13`; в `frontend/index.html` подключены manifest, theme-color, Apple PWA meta и `apple-touch-icon`. В `frontend/src/main.ts` Service Worker `/sw.js` регистрируется только в веб-браузере (`!Capacitor.isNativePlatform() && 'serviceWorker' in navigator`). SW версии `prohvat-static-v1`: не кэширует `/api/`, `/hubs/`, `/downloads/`, `/s3/`; навигация — network-first с fallback на `/index.html`; `/assets/*` и иконки — cache-first; старые кэши `prohvat-*` удаляются на `activate`. В `frontend/nginx.conf` для `/manifest.webmanifest` выставлен `application/manifest+json`.
  * **Офлайн-баннер:** в `App.vue` добавлена компактная контрастная плашка «📡 Нет сети — доступен офлайн-SMS SOS» с кнопкой `SOS`, открывающей `SosModal`; слушаются `window` `online/offline` и Capacitor `Network` через `addNetworkStatusListener` в `native.ts`; проверено `390×844` (`scrollWidth <= 390`, `pageerror` нет).
  * **Индексы `20270102120000_AddPerformanceIndexes`:** добавлены `IX_Rides_Status`, `IX_Notifications_UserId_IsRead_CreatedAt`, `IX_ChatMessages_ConversationId_CreatedAt`; одиночные `IX_Notifications_UserId` и `IX_ChatMessages_ConversationId` заменены композитными. Аудит подтвердил наличие `IX_Rides_StartPoint` (GiST), `IX_Rides_Season_EventDate`, `IX_Rides_OrganizerId`, `IX_Spots_Location` (GiST), `IX_Spots_CreatorId`; `dotnet ef migrations has-pending-model-changes` — `No changes have been made to the model since the last migration`; миграция применена на VM 101.
  * **Короткий нагрузочный тест (30 concurrency × 10 сек на эндпоинт, 6 read-эндпоинтов, 185 911 запросов, 0 ошибок):** `/health` — 2 418,86 RPS, p50 11,32 мс, p95 20,57 мс; `/api/location/cities` — 3 062,55 RPS, p50 8,83 мс, p95 15,96 мс; `/api/vehicles/categories` — 4 501,75 RPS, p50 6,05 мс, p95 10,94 мс; `/api/profile/active-riders` — 1 680,58 RPS, p50 16,87 мс, p95 25,75 мс; `/api/rides/bounds` — 2 189,59 RPS, p50 12,96 мс, p95 18,53 мс; `/api/rides/feed` — 4 724,29 RPS, p50 5,82 мс, p95 9,44 мс; все ответы `200`, p95 < 500 мс, оптимизация не потребовалась. `docker stats --no-stream` под нагрузкой: backend CPU до 290,02%, RAM до ~168 МБ; PostgreSQL CPU до 136,72%, RAM до 290,1 МБ; frontend CPU до 86,74%; Redis CPU до 18,78%; после нагрузки backend 0,71% / 143,7 МБ, db 0,01% / 290,1 МБ.
  * **Подписанный Release APK:** в `.gitignore` добавлены `*.jks`, `*.keystore`, `keystore.properties`; в `frontend/android/app/build.gradle` добавлены `signingConfigs.release` (читает `frontend/android/keystore.properties` или env `PROHVAT_KEYSTORE_*`/`PROHVAT_KEY_*`) и `minifyEnabled false` с безопасным fallback для debug-сборки. Release keystore создан вне Git: `F:\ssh\prohvat-release.jks` (alias `prohvat-release`, RSA 2048, SHA-256 `94:78:D3:05:68:3E:2E:B7:E5:98:B9:CC:35:34:42:68:F5:8D:41:09:8A:DB:6F:A0:13:40:15:BD:45:E4:0F:56`); локальный `frontend/android/keystore.properties` игнорируется Git. `.\gradlew.bat assembleRelease` успешен; APK `app-release.apk` — **11 089 627 байт**, вложенных `.apk` нет, `apksigner verify` — `Verifies` (APK Signature Scheme v2), DN `CN=PROHVAT.APP, OU=Mobile, O=PROHVAT, L=Yekaterinburg, C=RU`; загружен в `/home/alex/prohvat.app/downloads/prohvat-app.apk`, `curl -I https://prohvat.app/downloads/prohvat-app.apk` — `200 OK`, `Content-Length: 11089627`.
  * **Проверки:** `dotnet build` — 0 ошибок / 0 предупреждений, `dotnet test` — **77/77 PASS**, `npm run mobile:build` — 0 ошибок, `npx playwright test e2e/pwa-and-offline.spec.ts` — **2/2 PASS**; полный Playwright E2E-набор против `https://prohvat.app` — **14/14 PASS**; `/manifest.webmanifest` отдаётся с `Content-Type: application/manifest+json`.

* **Редизайн фирменной иконки и favicon PROHVAT (✅ РЕАЛИЗОВАНО 02.01.2027):**
  * Заменён старый «щит с молнией» на чистый универсальный знак: **оранжевый GPS-пин + изгиб трека + наклонная монограмма «P»** на матовом тёмном карбоне (`#0b0e13` / `#171d28` + градиент `#ff8742 → #ff5a1f → #d93a0a`).
  * Обновлены `frontend/public/favicon.svg`, `frontend/public/icon-192.png` (17 130 байт), `frontend/public/icon-512.png` (88 922 байт), Android adaptive vectors (`drawable/ic_launcher_foreground.xml`, `drawable-v24/ic_launcher_foreground.xml`) и все mipmap-иконки (`mdpi`..`xxxhdpi`: `ic_launcher.png`, `ic_launcher_round.png`, `ic_launcher_foreground.png`).
  * Версия кэша Service Worker в `frontend/public/sw.js` поднята до `prohvat-static-v2` для мгновенного обновления иконок у пользователей.
  * Пересобран и переподписан Release APK (`app-release.apk`, **11 218 203 байт**, `apksigner verify` V2 Signer OK), залит на VM 101 в `/home/alex/prohvat.app/downloads/prohvat-app.apk`.

* **Telegram Long Polling + UI-фикс кнопки входа в ленте (✅ РЕАЛИЗОВАНО 02.01.2027):**
  * **Причина:** при живом тесте `@ProhvatApp` в BlueStacks обнаружено, что входящий webhook (`https://prohvat.app/api/telegram/webhook`) от серверов Telegram ловит `Connection timed out` (`pending_update_count: 2` на `5.53.20.25`), тогда как исходящий HTTPS с VM 101 к `api.telegram.org` отвечает за `0.39s`.
  * Вынесена общая логика команд (`/start`, `/company`, `/sos`, `/help`) в `ITelegramUpdateHandler` / `TelegramUpdateHandler` (`TelegramController` оставлен как совместимый защищённый webhook).
  * Добавлен фоновый сервис `TelegramPollingHostedService` (`Telegram:UsePolling = true` по умолчанию, `TELEGRAM_USE_POLLING` в `docker-compose.yml`): вызывает `deleteWebhook?drop_pending_updates=false` и получает обновления через `getUpdates` с длинным таймаутом 25 с и защитой смещения `offset`.
  * В `frontend/src/services/telegram.ts` добавлен fallback чтения `tgWebAppData` напрямую из `window.location.hash` (чтобы Mini App автовход и бейдж `TG` срабатывали мгновенно, даже если асинхронный `telegram-web-app.js` ещё не загрузился).
  * В `FeedView.vue` добавлен `gap: 8px` и `inline-flex` для `.btn-join-ride` / `.btn-login-join` (иконка больше не прилипает к тексту).
  * Добавлены 6 unit-тестов в `TelegramUpdateHandlerTests.cs` (`dotnet build`: **0 ошибок / 0 предупреждений**, `dotnet test`: **83/83 PASS**).
  * **Живая проверка в BlueStacks (`127.0.0.1:5555`):** оверлей `overlay_display_devices` сброшен; `@ProhvatApp` мгновенно ответил на оба `/start` кнопкой `🗺️ Открыть карту PROHVAT`; Telegram Mini App открывается с реальной геолокацией и UI v2; обновлённый Release APK (`11 245 426 байт`, залит на VM 101) показывает чистый отступ иконки на кнопке входа в `/feed`.

* **Документация репозитория (✅ РЕАЛИЗОВАНО):**
  * Создан корневой `README.md` для GitHub (продуктовые константы, возможности, архитектура/стек, быстрый старт через Docker Compose, локальные тесты, сборка Android APK, подключение Telegram-бота и SMS-шлюза SOS, Roadmap).

### Frontend (Vue 3 + Vite)
* **Стек:** Vue 3 (Composition API), Pinia (стейт-менеджмент), Vue Router.
* **Карта:** Интеграция с Яндекс.Картами для отображения интерактивной карты, покатушек, спотов и GPX-треков.
* **UX/UI (Редизайн в стиле VK 2015):** 
  * Глобальный редизайн с сохранением темной премиальной темы.
  * Фиксированная верхняя шапка и классическое левое меню (Моя страница, Новости, Друзья, Карта, Споты, Гараж, Настройки).
  * Разделение контента на тематические View для упрощения навигации.
* **Социальная лента (FeedView.vue - ✅ РЕАЛИЗОВАНО):**
  * Вкладки «Все записи» и «Новости друзей».
  * Сезонные фильтры: «Все сезоны», «☀️ Лето (Эндуро)», «❄️ Зима (Дрифт / Снегоходы)».
  * Быстрый виджет публикации новой записи в бортжурнал техники («Что у вас нового?»).
  * Карточки постов: автор с аватаром и временем, тег техники с пробегом/моточасами, галерея картинок с лайтбоксом, видео-плееры, блок установленного тюнинга.
  * Интерактивные лайки (сердечки) с мгновенным откликом.
  * Разворачиваемые комментарии под каждым постом с возможностью отправки новых комментариев без перезагрузки.
* **Социальные функции (Фронтенд):**
  * Управление друзьями (заявки, удаление) прямо из профиля.
  * Выделенная страница "Мои друзья" (разделение на активных друзей и заявки).

---

## 🎨 UI/UX-аудит и доведение интерфейса (02.01.2027)

* **Аудит живого сайта `https://prohvat.app`:** Playwright + Chrome проверили 20 маршрутов в 4 режимах (`390×844` гость/авторизованный, `1440×900` гость/авторизованный), а также интерактив главной карты, модалок `RideDetailModal`/`SosModal`, чата, ленты, настроек, профиля, регистрации и шторки карты.
* **Брендинг и шапка:** в шапку `App.vue` добавлен фирменный `/favicon.svg`; скрыты пустые пункты «Видео»; добавлен catch-all маршрут `NotFoundView` и редирект `/login` → `/auth/login`; ссылки на вход из ленты ведут на рабочий маршрут с `redirect`.
* **Русский язык и понятные тексты:** единый словарь сложностей (`utils/format.ts`: числа 1–5 и строки `Easy/Middle/Hard`) для ленты, карты, профиля и модалки покатушки; исправлены даты со временем (`toLocaleString`), «Username» → «Имя пользователя (ник)», сезон «Эндуро», `Mobile (android)/Web` → русские подписи, статус бота без технического «Ожидает токен @BotFather», read-only тюнинг показывает русские названия характеристик вместо ключей.
* **Модалки и панели:** `RideDetailModal`, `SosModal`, модалки профиля и мобильное меню закрываются по `Esc` и фону; подняты `z-index` модалок выше нижнего меню; добавлены прокрутка/ограничение высоты и блокировка прокрутки body; вкладки модалки прокручиваются горизонтально; панели карты (город, «Ищу компанию», быстрый выезд, спот) закрываются по `Esc` и клику вне; лайтбокс скрывает кнопку закрытия внутрь экрана.
* **Обратная связь и защита форм:** добавлены состояния загрузки/ошибок (`/messages`, друзья, комментарии, гараж, тюнинг, карточка техники, создание покатушки), `disabled` + текст процесса на отправке сообщений/комментариев/отзывов/приглашений/форм; защита от двойных кликов (лайки, присоединение к покатушке, друзья, споты, тюнинг); единый маппер ошибок `utils/errors.ts` вместо сырых `Network Error/401/Error` от API.
* **Путь новичка:** гостю показываются действия карты («Компания», «+ Спот», «Выезд», «+ Рейд») и мягкое модальное приглашение войти с переходом на `/auth/login?redirect=…`; в ленте и модалке покатушки guest CTA «Войти, чтобы присоединиться»; в профиле и бортжурнале — понятные приглашения; `Лайк` и комментарии объясняют необходимость входа.
* **Геометрия и мобильная вёрстка:** убран двойной верхний отступ на страницах с `page-layout`; исправлено перекрытие чата нижним меню (`calc(100dvh - 64px - 66px - safe-area)`); тактическая панель карты на узких экранах переносится в две строки, панели/контролы Яндекс.Карт сдвинуты; увеличены тап-зоны до 40–44px (кнопки карты, шторки, фильтры, лайки, комментарии, вкладки, крестики, поля); исправлены неопределённые CSS-переменные `--text-light`, `--border-color`, `--primary-color`; заменены ручные `/s3`-склейки на `resolveMediaUrl()`; внешние `ui-avatars.com` заменены локальным SVG-аватаром; карточки техники/аватары скрывают битые картинки.
* **Сеть и консоль:** погодный запрос Open-Meteo выполняется только для дат в окне прогноза (устранён 400); отзывы покатушек получили публичный `GET /api/social/reviews/{rideId}` и `POST /api/social/reviews` (`SocialController`) с пустым списком вместо 404; ошибки загрузки не выводятся сырыми; консольные ошибки сведены к нулю на публичных сценариях.
* **Проверка сборки и деплоя:** `npm run mobile:build` — успешно (0 ошибок), `dotnet build ProhvatApp.sln --no-restore` — 0 ошибок/0 предупреждений, `dotnet test ProhvatApp.sln --no-build` — **77/77 PASS**, Playwright E2E против `https://prohvat.app` — **14/14 PASS** (обновлены подписи сложностей в `quick-ride.spec.ts`), Release APK пересобран и залит на VM 101 (`app-release.apk`, **11 228 929 байт**, SHA-256 `25164966F8BC09983296D1AD08DDDC67029A651F9574F2394F4C333741455652`, `apksigner verify` V2 Signer OK, `/downloads/prohvat-app.apk` отдаёт 200).
* **Контрольный аудит после деплоя:** 20 маршрутов × 4 режима — `scrollWidth <= innerWidth` на всех, горизонтального скролла нет, битых картинок нет, неопределённых CSS-переменных нет, header/bottom перекрытий на auth-экранах и `/download` нет (длинные страницы докручиваются с `padding-bottom >= 82px`), консоль приложения без `pageerror`/`console.error` (внешние запросы Яндекс.Карт только `ERR_ABORTED` логов), чат `/messages` не перекрывается нижним меню (`chatInput.bottom=778 = navTop`), чекбоксы настроек 50×44, E2E-проверка пройдена. UI-коммиты: `1229139`, `3fd4b7b`, `846d9ec`; QA-поездка `QA audit test ride 2027` удалена из прода.
* **Инфраструктурные предложения (вне UI-аудита):** вынести редизайн бэкенда отзывов в отдельные поля (автор, дата, ограничение одного отзыва на пользователя), добавить автоначисление достижений и серверный rate-limit на жалобы/отзывы.

---

## 🎨 Дизайн-спринт UI v2 — строгий тёмный премиум (02.01.2027)

* **Единая дизайн-система:** установлен `lucide-vue-next`, обновлены токены в `frontend/src/style.css` (`--bg-dark`, `--bg-card`, `--bg-surface`, `--bg-surface-elevated`, границы, акценты лета/зимы, текст), включены `color-scheme: dark` и тонкие тёмные скроллбары; старые оранжевые `#ff5722/#ff6b00/#ff8c42` заменены на `var(--accent-primary)`; веса подзаголовков снижены до 600–700.
* **Навигация:** в `App.vue` убран левый VK-сайдбар, добавлен единый десктопный топбар для гостей и авторизованных (Карта, Лента, Гараж, Сообщения, Друзья, Скачать, SOS, профиль/настройки/выход, «Войти» для гостя), мобильное нижнее меню и шторка переведены на Lucide без дубля «Войти» в мобильной шапке.
* **Карта:** в `MapComponent.vue` верхняя панель собрана в одну капсулу (город + Лето/Зима), исправлен дубль «Москва / Москва», стандартные белые контролы Яндекса отключены и заменены тёмным блоком (`+`, `−`, слои Схема/Спутник/Гибрид, геолокация), шторка получила один ряд вкладок с бейджами и подписанные действия «Ищу компанию» / «+ Выезд» / «+ Спот».
* **Эмодзи и иконки:** по всему `frontend/src` системные эмодзи заменены на векторные `lucide-vue-next` в шапке, карте, ленте, гараже, профиле, настройках, друзьях, бортжурнале, тюнинге, SOS, деталях покатушки, загрузке, документах и auth-экранах.
* **Исправленные баги:** `FeedView.vue` — аватар автора 42×42, мобильные media-правила только для галерей/видео, скрытие «Новостей друзей» для гостя, вкладки и фильтры в одну строку; `DataSeederService.cs` — тематические фото и ремонт старых Mongo-URL; `RideDetailModal.vue` — сетка 2×2, «Поделиться» в шапке, стабильная высота вкладок, тёмная карта без белых контролов; `SosModal.vue` — компактная сетка 2×3, одинаковые кнопки 48px, короткий плейсхолдер, видимый дисклеймер 112 и гостевая подсказка без фиктивных SMS-данных; `TelegramLoginButton.vue`/`LoginView.vue` — светлая подложка виджета, запасная ссылка на `@ProhvatApp`, без тёмного оверлея.
* **Локальная проверка:** `npm run mobile:build` — успешно; `dotnet build ProhvatApp.sln --no-restore` — 0 ошибок / 0 предупреждений; `dotnet test ProhvatApp.sln --no-build` — **77/77 PASS**; `gradlew.bat assembleRelease` — BUILD SUCCESSFUL, `apksigner verify` V2 OK, APK **11 245 446 байт**, SHA-256 `3302C44BAE71FE75BAB0D4ACD71CE4A1C4D47931718BBEC10D0294BD28E368EA`, залит на VM 101 в `/home/alex/prohvat.app/downloads/prohvat-app.apk`.
* **Проверка после деплоя (`https://prohvat.app`, Playwright/Chrome):** полный E2E — **14/14 PASS**; `console.error`/`pageerror` — 0 на мобильных и десктопных сценариях; горизонтального скролла нет (`scrollWidth === innerWidth`: 390/390 и 1440/1440).
  * `/feed` 390×844: все 6 `.author-avatar` — **42×42**, `object-fit: cover`; видимых кнопок «Войти» в шапке — 0, в нижнем меню — 1.
  * Карта: 4 тёмных контрола (42×42 на мобильном, 40×40 на десктопе), белых/стандартных контролов Яндекса — 0, рядов вкладок шторки — 1 (4 вкладки), действия «Ищу компанию / + Выезд / + Спот»; в списке 50 городов дублей региона нет, «Москва / Москва» отсутствует.
  * `SosModal` 390×844: высота модалки 614 px, дисклеймер 112 полностью виден без прокрутки (673–714 px), 6 кнопок ровно по 48 px, плейсхолдер укорочен, фиктивных SMS-данных у гостя нет.
  * `RideDetailModal`: десктоп — сетка **2×2** (4 карточки, колонки 379 px), мобильный — **1 колонка** (340 px); «Поделиться» только в шапке; `min-height` вкладок 420/360 px; карта с фильтром `brightness(0.82)`, контролов Яндекса внутри — 0.
  * `/auth/login`: ссылка «Политика конфиденциальности» видима и не перекрыта; у Telegram-виджета светлая подложка `rgb(238, 242, 246)`, запасная ссылка «Открыть в Telegram (@ProhvatApp)» ведёт на `https://t.me/ProhvatApp`.
* **Коммиты и деплой:** `1e87499` (UI v2), `405332c` (мобильная сетка `RideDetailModal`); оба запушены в `origin main` и `vm main`, CI/CD пересобрал и перезапустил контейнеры, `/health` — 200.

---

## 🛠 Предложения по оптимизации для Production

Для подготовки проекта к высоким нагрузкам и развертыванию в Production, рекомендуется внедрить следующие технологии и подходы:

### 1. Кэширование (Redis)
* **Зачем:** Для снижения нагрузки на базу данных PostgreSQL и ускорения отдачи данных.
* **Что кэшировать:** 
  * Справочники (список регионов, категорий транспорта).
  * Активные покатушки в популярных регионах.
  * Сессии пользователей и токены (если используется stateful подход или для отзывов токенов/refresh tokens).
  * Данные профилей, которые редко меняются.

### 2. Асинхронная обработка и очереди (RabbitMQ / Kafka)
* **Зачем:** Для развязки компонентов системы, повышения отказоустойчивости и асинхронного выполнения тяжелых задач.
* **Где применить:**
  * Отправка Email / Push-уведомлений (например, "В вашем регионе создана новая покатушка").
  * Асинхронная обработка загружаемых изображений (ресайз, компрессия, создание превью для бортжурналов).
  * Сбор и агрегация аналитики (кто куда кликал, какие споты самые популярные).

### 3. Real-time взаимодействие (SignalR / WebSockets) - **✅ РЕАЛИЗОВАНО (Чат + Уведомления + SOS + Live Tracking)**
* Полностью реализована потоковая трансляция геолокации участников активного рейда через `ProhvatHub` (`RideLive_{rideId}`), запись пройденного маршрута и сохранение в GPX.

### 4. Хранение медиафайлов (MinIO / AWS S3) - **✅ РЕАЛИЗОВАНО**
* Интегрирован `MinioFileService`. Все аватарки и фото теперь надежно сохраняются в отдельном бакете S3, что разгружает основной сервер.

### 5. Поиск и фильтрация (Elasticsearch)
* **Зачем:** Если появится сложный поиск по тексту (поиск пользователей, полнотекстовый поиск по бортжурналам, комментариям, тегам).
* **Как реализовать:** Синхронизация данных из PostgreSQL в Elasticsearch через RabbitMQ или напрямую (Debezium/CDC).

### 6. Инфраструктура и DevOps (Docker, CI/CD) - **✅ РАЗВЕРНУТО НА ТЕСТОВОМ СЕРВЕРЕ**
* **Тестовый сервер (192.168.1.197):**
  * Настроен SSH-доступ по ed25519-ключу (`alex@192.168.1.197`).
  * Настроен автоматический CI/CD деплой: команда `git push vm main` отправляет код в `prohvat.git` на сервере, где Git hook `post-receive` мгновенно собирает и перезапускает контейнеры.
  * Скрипт `deploy.sh` обновлен и поддерживает как автоматический деплой, так и ручной запуск на сервере.
  * Все 7 сервисов (Postgres+PostGIS, Redis, RabbitMQ, MongoDB 4.4, MinIO, Backend, Frontend) успешно работают в Docker.
  * Reverse Proxy (Nginx) маршрутизирует веб-интерфейс (порт 80/8080), API (`/api/`), SignalR (`/hubs/`) и хранилище S3 (`/s3/`).
* **UI/UX и TypeScript фиксы:** 
  * Исправлен полноэкранный режим карты при редизайне под VK-стиль.
  * Добавлен корневой `tsconfig.json` со ссылками на проекты frontend, исправлен `frontend/tsconfig.node.json` (устранены ошибки обнаружения типов Node в IDE).

### 7. Мониторинг и логирование (Prometheus + Grafana, ELK / Seq)
* Настроить сбор метрик (.NET EventCounters, Prometheus endpoint) для отслеживания нагрузки (CPU, Memory, GC) и RPS.
* Централизованный сбор логов (например, с использованием Serilog + Seq или Elastic Stack), чтобы быстро находить ошибки в проде.

---

## 📝 Что в планах на реализацию (Roadmap)

### Киллер-фичи для Мобильного приложения и Telegram Mini App:
1. **✅ HTTPS-домен / webhook Telegram-бота `@ProhvatApp` (выполнено 01.01.2027):** `https://prohvat.app` подключён через Nginx Proxy Manager + Let's Encrypt, `TELEGRAM_WEBAPP_URL` и `setWebhook` настроены.
2. **✅ Фирменная иконка и splash-экран PROHVAT для Android APK (частично выполнено):** добавлены SVG-favicon и SEO/OG-брендинг; полировка мобильной вёрстки `FeedView`, `GarageView`, `ProfileView`, `SettingsView`, `VehicleDetailView`, `FriendsView` и блок добровольного доната реализованы в Спринте 1. Остаётся фирменный splash-экран для Android APK.
3. **Повторный прогон Playwright/QA E2E на VM 101** после всех P0–P3 фиксов.
4. **Автовыдача достижений (BackgroundService, ТЗ п. 4.3):**
   * Автоначисление ачивок «Железная задница» (трек >150 км), «Утопленник» (по триггерным словам в БЖ), «Царь гаража», «Лидер стаи».
5. **Сборка релизных мобильных пакетов (`.apk` / `.ipa`):**
   * Подписать Android APK (Android Studio / Gradle) и iOS (Xcode на macOS).
   * Проверить `Sos:SmsWebhookSecret` и `Sos:SystemPhoneNumber` на тестовом сервере/проде.

### Бэклог: Авторизация и регистрация (OAuth / мессенджеры / почта)
Цель — максимальное снижение порога входа, чтобы райдер мог в один тап зайти и сразу найти компанию на покатушку:

* **Telegram:** расширение текущего входа из Mini App (`initData`) — добавить Telegram Login Widget / OAuth-вход для обычного веб-браузера и Android/iOS APK.
* **Мессенджер MAX:** регистрация и авторизация через MAX ID / Mini App SDK (по аналогии с интеграцией Telegram).
* **VK ID:** вход и регистрация через OAuth 2.1 / PKCE (веб + мобильный клиент).
* **Яндекс ID:** вход и регистрация через OAuth 2.0.
* **Сбер ID:** вход и регистрация через OAuth 2.0 / OIDC.
* **Электронная почта (Email):** доработка существующей регистрации — подтверждение почты, восстановление/сброс пароля по одноразовой ссылке и защита от спама.
* **Мультипровайдерный аккаунт:** привязка нескольких способов входа (TG / MAX / VK / Яндекс / Сбер / Email) к одному профилю райдера, чтобы не терялись гараж, друзья и треки.

### Бэклог: Расширение дисциплин (Экосистема активного экстрима)
Текущая архитектура (`VehicleCategory`, `Vehicle.TechnicalConfigJson`, `TuningConfigEditor.vue`, `PartReview`, `Spot`, `Ride` с GPX и Live Tracking, `SosSignal`) позволяет без переписывания ядра расширить платформу на спортивный инвентарь и новые сообщества:

* **Сноуборд (`SeasonType.Winter`):** бортжурнал/инвентарь (доска, жесткость, крепления, ботинки, углы, парафин/канты), споты и фрирайд-линии, метрики (спуски, вертикальный сброс, км), Live Tracking компании на склоне и фрирайд-SOS.
* **Горные лыжи (`SeasonType.Winter`):** инвентарь (лыжи, талия/ростовка, крепления DIN, ботинки, лавинное снаряжение), трассы и бэккантри-споты, Live Tracking группы и SOS в горах.
* **Велосипед — MTB / Эндуро-вело / Гравий / Шоссе (`SeasonType.Summer` / `AllSeason`):** конфиг байка (рама, вилка/аморт, трансмиссия, тормоза, покрышки/бескамерка), велоспоты и трейлы с GPX, групповые заезды, Live Tracking и сервис-логи ТО.
* **Ролики — Фрискейт / Агрессив / Спидскейтинг (`SeasonType.Summer`):** сетап (ботинок, рама, диаметр/жесткость колёс, подшипники), городские маршруты, скейтпарки и карта качественного асфальта, Live Tracking колонны.

### Идеи монетизации (при росте аудитории)
> **Константа проекта (зафиксировано в `GEMINI.md`):** весь функционал для пользователей **на 100% бесплатный** — без подписок, paywall и урезанных тарифов.

1. **Добровольные донаты сообщества (база):** ненавязчивое предложение поддержать проект на серверы и развитие (при желании — косметический бейдж благодарности «Поддержал проект», без функциональных преимуществ).
2. **Коммерческие туры, гиды и прокат (`RideType.Commercial`):** размещение, продвижение и комиссия с бронирований (эндуро/снегоходы/борды/MTB, фрирайд-гиды, дрифт-школы, инструкторы).
3. **Партнёрка и витрина запчастей/экипировки (`PartReview.MarketplaceLink`):** CPA/affiliate-ссылки (Ozon, Wildberries, Яндекс.Маркет, профильные магазины) прямо из бортжурналов и спек-листов.
4. **B2B-кабинеты для спотов, горнолыжек, байк-парков и мастерских:** верифицированные точки на карте (мото-, вело-, ски- и автосервисы, базы отдыха), гео-промо рядом с райдером, купоны и запись на ТО.
5. **Платные ивенты, челленджи и брендированные ачивки:** спонсорские сезонные челленджи с призами и фирменными значками, продажа билетов/слотов на гонки и фестивали.
6. **Барахолка техники и снаряжения (с историей ТО):** платные поднятия и безопасная сделка для б/у мотоциклов, бордов, лыж, велосипедов и запчастей с подтверждённым бортжурналом.

