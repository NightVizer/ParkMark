# ParkMark backend

Для запуска контракта API нужен .NET 10 SDK. Откройте [ParkMark.slnx](ParkMark.slnx) в Visual Studio и запустите `ParkMark.Input` или выполните из каталога `backend`:

```bash
dotnet run --project ParkMark.Input
```

- [Swagger UI](http://localhost:5118/swagger)
- [Документ OpenAPI](http://localhost:5118/openapi/v1.json)

HTTP-контракт публикует 40 операций. Их обработчики возвращают `501 Not Implemented`. Координация сценариев реализована в [ParkMark.Coordination](ParkMark.Coordination/) и проверяется напрямую в интеграционных тестах. Входное приложение пока не подключает координаторов, обработчики заданий и реализации Web Push или обновления карты.

Для работы с БД укажите `ConnectionStrings:ParkMark`, например переменной окружения `ConnectionStrings__ParkMark`. Конфигурация чтения строки подключения выполняется при создании контекста, поэтому для просмотра OpenAPI сервер PostgreSQL не требуется.

```bash
dotnet test ParkMark.slnx
```

В полном прогоне выполняются тесты бизнес-логики, координации и HTTP-контракта. Тесты координации используют Docker и PostgreSQL 17 через Testcontainers. Схема тестовой БД создаётся миграциями [ParkMark.DataAccess](ParkMark.DataAccess/Migrations/).
