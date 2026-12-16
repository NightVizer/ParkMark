# ParkMark backend

Для запуска контракта API нужен .NET 10 SDK. Откройте [ParkMark.slnx](ParkMark.slnx) в Visual Studio и запустите `ParkMark.Input` или выполните из каталога `backend`:

```bash
dotnet run --project ParkMark.Input
```

- [Swagger UI](http://localhost:5118/swagger)
- [Документ OpenAPI](http://localhost:5118/openapi/v1.json)

HTTP-контракт публикует 40 операций. Входной слой подключён к координации для `POST /api/v1/auth/identify`, остальные обработчики пока возвращают `501 Not Implemented`. Любая ошибка приходит в формате `ApiProblem` с `traceId`, включая неизвестный путь (`404 route_not_found`) и неподдерживаемый метод (`405 method_not_allowed`); тот же ID есть в заголовке `X-Trace-Id` любого ответа и в журнале. Push и сигнал карты пока только пишутся в журнал. Для операций с БД нужны `ConnectionStrings:ParkMark` и `Coordination:ParkingId`.

Для работы с БД укажите `ConnectionStrings:ParkMark`, например переменной окружения `ConnectionStrings__ParkMark`. Конфигурация чтения строки подключения выполняется при создании контекста, поэтому для просмотра OpenAPI сервер PostgreSQL не требуется.

```bash
dotnet test ParkMark.slnx
```

В полном прогоне выполняются тесты бизнес-логики, координации и входного слоя. Тесты координации и HTTP-тесты входного слоя используют Docker и PostgreSQL 17 через Testcontainers. Схема тестовой БД создаётся миграциями [ParkMark.DataAccess](ParkMark.DataAccess/Migrations/).
