# ParkMark backend

Для запуска контракта API нужен .NET 10 SDK. Откройте [ParkMark.slnx](ParkMark.slnx) в Visual Studio и запустите `ParkMark.Input` или выполните из каталога `backend`:

```bash
dotnet user-secrets set "Jwt:SigningKey" "<случайная строка не короче 32 символов>" --project ParkMark.Input
dotnet user-secrets set "Push:VapidPublicKey" "<открытый ключ VAPID>" --project ParkMark.Input
dotnet user-secrets set "Push:VapidPrivateKey" "<закрытый ключ той же пары VAPID>" --project ParkMark.Input
dotnet user-secrets set "Push:VapidSubject" "mailto:<контактный адрес>" --project ParkMark.Input
dotnet run --project ParkMark.Input
```

Без ключа подписи access-токенов (`Jwt:SigningKey`, не короче 256 бит в UTF-8) приложение не стартует. Ключ хранится только в user-secrets или переменной окружения `Jwt__SigningKey`, не в `appsettings`. Без открытого ключа VAPID (`Push:VapidPublicKey`, непустой; переменная окружения `Push__VapidPublicKey`) приложение тоже не стартует: его отдаёт клиенту `GET /api/v1/push/public-key`.

- [Swagger UI](http://localhost:5118/swagger)
- [Документ OpenAPI](http://localhost:5118/openapi/v1.json)

HTTP-контракт публикует 41 операцию. Входной слой подключён к координации для проверки ID, регистрации, входа, обмена refresh-токена, выхода (`/api/v1/auth/*`), профиля (`/api/v1/me`: просмотр, смена пароля, логина и меток), поиска сотрудников (`POST /api/v1/admin/users/search`), карты парковки (`GET /api/v1/parking/map`), действий над местом (`/api/v1/spots/{spotId}/*`: «Занял», «Освободить», ответы на ночной вопрос и вопрос администратора), брони (`/api/v1/bookings/*`: создание, текущая бронь, продление, «Я приехал», отмена; `DELETE /api/v1/admin/bookings/{bookingId}`: отмена администратором до приезда), уведомлений (`/api/v1/notifications/*`: список постранично, число непрочитанных, уведомление, отметка прочтения), push-подписки (`/api/v1/push/*`: открытый ключ VAPID, подписка и отписка устройства), действий администратора над местом (`/api/v1/admin/spots/{spotId}/*`: закрыть, открыть, освободить с вопросом владельцу или без, назначить; `POST /api/v1/admin/parking/release-all`), истории (`/api/v1/admin/history/*`: поиск и подробности записи), аналитики (`/api/v1/admin/analytics/*`: загрузка этажей, запросы брони), пакета офлайн-действий (`POST /api/v1/offline-sync`: исход каждого действия) и разбора офлайн-конфликтов (`/api/v1/admin/conflicts/*`: список с фильтром, разрешение с исправлением места). Все операции подключены. Операции `/api/v1/admin/*` требуют роль `Admin` в access-токене, иначе `403 forbidden`. Операции, кроме проверки ID, регистрации, входа, обмена токена и выхода, требуют access-токен в заголовке `Authorization: Bearer`; без него или с истёкшим токеном — `401 unauthenticated`. Выход определяет сотрудника по refresh-токену и работает с истёкшим access-токеном. Повтор refresh-токена, заменённого не раньше окна терпимости (по умолчанию 30 секунд), отклоняется без отзыва остальных сеансов; повтор позже — признак кражи, и все сеансы сотрудника отзываются. Любая ошибка приходит в формате `ApiProblem` с `traceId`, включая неизвестный путь (`404 route_not_found`) и неподдерживаемый метод (`405 method_not_allowed`); тот же ID есть в заголовке `X-Trace-Id` любого ответа и в журнале. `404` означает только «нет объекта, ID которого стоит в пути запроса»; не найденный ID сотрудника при проверке и регистрации, получатель при назначении места и удалённый автор конфликта при исправлении `Assign` — ошибка ввода `400` с прежним кодом (`employee_not_found`, `user_not_found`). Смена пароля выпускает access-токен с ролью из БД, а не из токена запроса. Для операций с БД нужны `ConnectionStrings:ParkMark` и `Coordination:ParkingId`.

«Запуск по времени» — фоновый цикл в том же процессе: раз в интервал по очереди обрабатывает наступившие сроки броней (предложение продления, истечение) и напоминания о бронях за 15 минут до срока, полночь парковки (ночная проверка) и повторы доставки push. Сбой одного задания пишется в журнал (`time-trigger.failed`) и не мешает остальным.

## Внешние каналы

**Web Push.** Клиент получает открытый ключ через `GET /api/v1/push/public-key` и передаёт подписку браузера через `PUT /api/v1/push/subscription`. Для отправки нужны `Push:VapidPrivateKey` и `Push:VapidSubject` (например, `mailto:push@example.com`). В окружении им соответствуют `Push__VapidPrivateKey` и `Push__VapidSubject`. Если задан только открытый ключ, API запускается и уведомления остаются доступны в списке, а попытки отправки push завершаются ошибкой. По умолчанию разрешены push-сервисы Chrome, Firefox, Safari и Edge. Дополнительные доверенные домены задаются по одному полному имени в `Push:AllowedEndpointHosts`.

**Обновление карты.** Подключитесь к SignalR по `/hubs/map` с текущим access-токеном через `accessTokenFactory`. После подключения вызовите `Subscribe(parkingId)`, где `parkingId` берётся из `GET /api/v1/parking/map`. Событие `MapUpdated` несёт `parkingId` и `spotIds`. Событие приходит и тогда, когда предварительная бронь закрепляет место, снимает закрепление или переносит его на другое место: такое место на карте имеет статус `Booked`. Получив его, перечитайте карту через GET. При смене парковки вызовите `Unsubscribe(parkingId)`. После переподключения повторите подписку и перечитайте карту. Для отдельного адреса фронтенда задайте его origin в `Cors:AllowedOrigins`.

**Уведомления в открытом приложении.** Подключитесь к `/hubs/notifications` через `accessTokenFactory`. Хаб определяет получателя по JWT и отправляет событие `NotificationsUpdated` с полем `notificationId` во все его активные подключения при создании уведомления и первой отметке прочтения. При получении события и после переподключения обновите список через `GET /api/v1/notifications` и счётчик через `GET /api/v1/notifications/unread-count`.

Первую отправку push и повторы выполняет фоновый планировщик. Push открывает страницу `/notifications/{notificationId}`. Для предложения продления и напоминания срок хранения сообщения ограничен дедлайном брони.

## PostgreSQL в Docker

1. В каталоге `backend` скопируйте `.env.example` в `.env` и задайте пароль в `PARKMARK_DB_PASSWORD`. Запустите базу командой `docker compose up -d --wait`. По умолчанию она слушает `127.0.0.1:55433`, а данные хранятся в томе `parkmark_postgres_data`. Для подключения через pgAdmin используйте базу и имя пользователя `parkmark` и тот же пароль.
2. Укажите API строку подключения `Host=127.0.0.1;Port=55433;Database=parkmark;Username=parkmark;Password=<пароль из .env>` в `ConnectionStrings:ParkMark` через user-secrets или переменную `ConnectionStrings__ParkMark`. Переменная `Coordination__ParkingId` должна содержать ID выбранной парковки.
3. Примените миграции из `backend` командой `dotnet run --project ParkMark.Input -- --prepare-database`. Для пустой локальной базы можно выбрать GUID для `Coordination__ParkingId` и добавить аргумент `--seed-demo-parking`. Он создаст парковку с одним этажом и тремя местами, если парковки с этим ID ещё нет.
4. Запустите API через `dotnet run --project ParkMark.Input` и проверьте `GET /api/v1/parking/map` с access-токеном.

При выкладке новой версии сначала проверьте миграции на копии, затем сделайте резервную копию рабочей базы и выполните `--prepare-database` отдельным шагом перед запуском нового API. Этот режим применяет недостающие миграции и завершается. ZIP с SQL-дампом от 17 декабря можно обновить тем же способом после восстановления в отдельную базу.

## Настройки и тесты

| Ключ | По умолчанию | Что задаёт |
| --- | --- | --- |
| `Jwt:Issuer`, `Jwt:Audience` | `ParkMark` | издатель и аудитория access-токена |
| `Jwt:AccessTokenLifetime` | `00:15:00` | срок access-токена |
| `Cors:AllowedOrigins` | пусто | адреса клиента, которым браузер разрешает запросы; в разработке фронтенд ходит через прокси Vite, и CORS не нужен |
| `RateLimiting:PermitLimit`, `RateLimiting:Window` | `20`, `00:01:00` | сколько попыток проверки ID, входа и выхода (по IP), обмена токена (по refresh-токену), смены пароля (по пользователю) разрешено за окно у каждой операции; сверх — `429 too_many_requests` с `Retry-After` |
| `RateLimiting:RefreshAddressPermitLimit` | `300` | сколько обменов refresh-токена (с любыми токенами) разрешено одному IP за то же окно: сдерживает перебор случайных токенов, не мешая офису за общим IP |
| `ForwardedHeaders:KnownProxies`, `ForwardedHeaders:KnownNetworks` | пусто | адреса (`10.0.0.5`) и сети (`10.0.0.0/8`) доверенных обратных прокси: только от них принимается `X-Forwarded-For`, и лимит частоты считается по IP клиента из заголовка. Пусто — заголовок не учитывается. Неверный адрес или сеть — приложение не стартует |
| `Coordination:RefreshTokenReuseGrace` | `00:00:30` | окно терпимости к повтору только что заменённого refresh-токена, от `00:00:00` до `00:05:00`; иначе приложение не стартует |
| `TimeTriggers:Enabled` | `true` | выключатель «Запуска по времени»; выключенный цикл не вызывает ни одного задания |
| `TimeTriggers:Interval` | `00:00:05` | интервал между проходами цикла, от 1 мс до 49 суток; иначе приложение не стартует |

Для работы с БД укажите `ConnectionStrings:ParkMark`, например переменной окружения `ConnectionStrings__ParkMark`. Конфигурация чтения строки подключения выполняется при создании контекста, поэтому для просмотра OpenAPI сервер PostgreSQL не требуется.

```bash
dotnet test ParkMark.slnx
```

В полном прогоне выполняются тесты бизнес-логики, координации и входного слоя. Тесты координации и HTTP-тесты входного слоя используют Docker и PostgreSQL 18 через Testcontainers. Схема тестовой БД создаётся миграциями [ParkMark.DataAccess](ParkMark.DataAccess/Migrations/).
