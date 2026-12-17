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

HTTP-контракт публикует 40 операций. Входной слой подключён к координации для проверки ID, регистрации, входа, обмена refresh-токена, выхода (`/api/v1/auth/*`), профиля (`/api/v1/me`: просмотр, смена пароля, логина и меток), поиска сотрудников (`POST /api/v1/admin/users/search`), карты парковки (`GET /api/v1/parking/map`), действий над местом (`/api/v1/spots/{spotId}/*`: «Занял», «Освободить», ответы на ночной вопрос и вопрос администратора), брони (`/api/v1/bookings/*`: создание, текущая бронь, продление, «Я приехал», отмена), уведомлений (`/api/v1/notifications/*`: список постранично, число непрочитанных, уведомление, отметка прочтения), push-подписки (`/api/v1/push/*`: открытый ключ VAPID, подписка и отписка устройства), действий администратора над местом (`/api/v1/admin/spots/{spotId}/*`: закрыть, открыть, освободить с вопросом владельцу или без, назначить; `POST /api/v1/admin/parking/release-all`), истории (`/api/v1/admin/history/*`: поиск и подробности записи), аналитики (`/api/v1/admin/analytics/*`: загрузка этажей, запросы брони), пакета офлайн-действий (`POST /api/v1/offline-sync`: исход каждого действия) и разбора офлайн-конфликтов (`/api/v1/admin/conflicts/*`: список с фильтром, разрешение с исправлением места). Заглушек не осталось: все 40 операций подключены. Операции `/api/v1/admin/*` требуют роль `Admin` в access-токене, иначе `403 forbidden`. Операции, кроме проверки ID, регистрации, входа и обмена токена, требуют access-токен в заголовке `Authorization: Bearer`; без него или с истёкшим токеном — `401 unauthenticated`. Любая ошибка приходит в формате `ApiProblem` с `traceId`, включая неизвестный путь (`404 route_not_found`) и неподдерживаемый метод (`405 method_not_allowed`); тот же ID есть в заголовке `X-Trace-Id` любого ответа и в журнале. Для операций с БД нужны `ConnectionStrings:ParkMark` и `Coordination:ParkingId`.

«Запуск по времени» — фоновый цикл в том же процессе: раз в интервал по очереди обрабатывает наступившие сроки броней (предложение продления, истечение), полночь парковки (ночная проверка) и повторы доставки push. Сбой одного задания пишется в журнал (`time-trigger.failed`) и не мешает остальным.

## Внешние каналы

**Web Push.** Клиент получает открытый ключ через `GET /api/v1/push/public-key` и передаёт подписку браузера через `PUT /api/v1/push/subscription`. Для отправки нужны `Push:VapidPrivateKey` и `Push:VapidSubject` (например, `mailto:push@example.com`). В окружении им соответствуют `Push__VapidPrivateKey` и `Push__VapidSubject`. Если задан только открытый ключ, API запускается и уведомления остаются доступны в списке, а попытки отправки push завершаются ошибкой. По умолчанию разрешены push-сервисы Chrome, Firefox, Safari и Edge. Дополнительные доверенные домены задаются по одному полному имени в `Push:AllowedEndpointHosts`.

**Обновление карты.** Подключитесь к SignalR по `/hubs/map` с текущим access-токеном через `accessTokenFactory`. После подключения вызовите `Subscribe(parkingId)`, где `parkingId` берётся из `GET /api/v1/parking/map`. Событие `MapUpdated` несёт `parkingId` и `spotIds`. Получив его, перечитайте карту через GET. При смене парковки вызовите `Unsubscribe(parkingId)`. После переподключения повторите подписку и перечитайте карту. Для отдельного адреса фронтенда задайте его origin в `Cors:AllowedOrigins`.

## Настройки и тесты

| Ключ | По умолчанию | Что задаёт |
| --- | --- | --- |
| `Jwt:Issuer`, `Jwt:Audience` | `ParkMark` | издатель и аудитория access-токена |
| `Jwt:AccessTokenLifetime` | `00:15:00` | срок access-токена |
| `Cors:AllowedOrigins` | пусто | адреса клиента, которым браузер разрешает запросы; в разработке фронтенд ходит через прокси Vite, и CORS не нужен |
| `RateLimiting:PermitLimit`, `RateLimiting:Window` | `20`, `00:01:00` | сколько попыток проверки ID, входа, обмена токена (по IP) и смены пароля (по пользователю) разрешено за окно у каждой операции; сверх — `429 too_many_requests` с `Retry-After` |
| `TimeTriggers:Enabled` | `true` | выключатель «Запуска по времени»; выключенный цикл не вызывает ни одного задания |
| `TimeTriggers:Interval` | `00:00:05` | интервал между проходами цикла, от 1 мс до 49 суток; иначе приложение не стартует |

Для работы с БД укажите `ConnectionStrings:ParkMark`, например переменной окружения `ConnectionStrings__ParkMark`. Конфигурация чтения строки подключения выполняется при создании контекста, поэтому для просмотра OpenAPI сервер PostgreSQL не требуется.

```bash
dotnet test ParkMark.slnx
```

В полном прогоне выполняются тесты бизнес-логики, координации и входного слоя. Тесты координации и HTTP-тесты входного слоя используют Docker и PostgreSQL 17 через Testcontainers. Схема тестовой БД создаётся миграциями [ParkMark.DataAccess](ParkMark.DataAccess/Migrations/).
