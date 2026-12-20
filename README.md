# ВышМаркет — КПО, домашнее задание № 4

Асинхронный маркетплейс на C# / ASP.NET Core с отдельными Orders и Payments микросервисами, API Gateway, RabbitMQ и PostgreSQL. В проекте реализованы Transactional Outbox, Transactional Inbox, доставка at-least-once и effectively-once списание по идентификатору заказа.

## 1. Технологии и запуск

- .NET 8 / C# 12 / ASP.NET Core Minimal API.
- Entity Framework Core 8 и PostgreSQL 17.
- RabbitMQ 4 и RabbitMQ.Client 7 с асинхронным API.
- YARP Reverse Proxy.
- Swagger/OpenAPI, Postman, Docker Compose, xUnit.

Для запуска всего стенда необходим Docker Desktop с Linux containers и Docker Compose.

### Запуск через Docker Compose

В корне решения выполните:

```bash
docker compose up --build -d
```

Проверить состояние контейнеров:

```bash
docker compose ps
```

Адреса сервисов:

| Компонент | Адрес |
|---|---|
| API Gateway | `http://localhost:8080` |
| Gateway health | `http://localhost:8080/health` |
| Orders Swagger | `http://localhost:8081/swagger` |
| Payments Swagger | `http://localhost:8082/swagger` |
| Orders liveness | `http://localhost:8081/health/live` |
| Orders readiness | `http://localhost:8081/health/ready` |
| Payments liveness | `http://localhost:8082/health/live` |
| Payments readiness | `http://localhost:8082/health/ready` |
| RabbitMQ Management | `http://localhost:15672` |

Локальные учётные данные RabbitMQ по умолчанию: `vyshmarket` / `change_me_for_local_dev`. Эти значения предназначены только для локального учебного стенда.

PostgreSQL и RabbitMQ используют именованные Docker volumes. Поэтому обычный `docker compose down` не удаляет базы и сохранённые сообщения брокера. Полное удаление данных выполняется только через `docker compose down -v`.

Для остановки контейнеров:

```bash
docker compose down
```

Для полного сброса локальных баз данных и демонстрационных данных:

```bash
docker compose down -v
```

Переменные окружения можно задать в `.env`. Пример находится в `.env.example`.

### Запуск из Visual Studio

1. Открыть `VyshMarket.sln`.
2. Использовать .NET 8 SDK (установленный .NET 9 SDK также подходит для сборки net8.0) и восстановить NuGet-пакеты.
3. Запустить PostgreSQL и RabbitMQ отдельно.
4. Создать базы `orders_db` и `payments_db`.
5. Создать пользователя RabbitMQ `vyshmarket` с паролем `change_me_for_local_dev` либо изменить URI в `appsettings.json` обоих API.
6. Запустить три проекта: `VyshMarket.Orders.Api`, `VyshMarket.Payments.Api`, `VyshMarket.ApiGateway`.

Профили запуска используют порты 8081, 8082 и 8080 соответственно. Для локального запуска Gateway назначения настроены на `localhost:8081` и `localhost:8082`.

При старте каждый API выполняет `EnsureCreatedAsync`, после чего идемпотентно добавляет ограничения целостности, отсутствующие в ранее созданной локальной схеме. Это упрощённый механизм для учебного стенда; при промышленной эксплуатации схема должна управляться версионируемыми EF Core migrations.

## 2. Архитектура

```mermaid
flowchart LR
    Client[Клиент / Swagger / Postman] --> Gateway[API Gateway / YARP]
    Gateway --> Orders[Orders Service]
    Gateway --> Payments[Payments Service]
    Orders --> OrdersDb[(orders_db)]
    Payments --> PaymentsDb[(payments_db)]
    Orders <-->|payment.requested / payment.result| Broker[(RabbitMQ)]
    Payments <-->|payment.requested / payment.result| Broker
```

Каждый микросервис разделён на слои:

- **Domain** — сущности и бизнес-правила.
- **Application** — сценарии использования, модели и интерфейсы хранилищ.
- **Infrastructure** — EF Core, PostgreSQL, Inbox/Outbox, RabbitMQ consumers и publishers.
- **Api** — HTTP endpoints, контракты запросов, Swagger и регистрация зависимостей.

`VyshMarket.Contracts` содержит интеграционные события и их проверку. `VyshMarket.Messaging` отвечает за подключение и топологию RabbitMQ. API Gateway только маршрутизирует HTTP-запросы и не содержит бизнес-логики.

Orders и Payments используют отдельные базы данных. Один сервис не читает таблицы другого сервиса. Складские остатки не моделируются, как указано в задании.

## 3. Сценарий асинхронной оплаты

```mermaid
sequenceDiagram
    participant C as Client
    participant O as Orders API
    participant OD as Orders DB
    participant R as RabbitMQ
    participant P as Payments Service
    participant PD as Payments DB
    C->>O: POST /api/orders
    O->>OD: Order NEW + Outbox event, one commit
    O-->>C: 202 Accepted
    OD->>R: PaymentRequested, publisher confirm
    R->>P: Delivery, manual ACK
    P->>PD: Inbox + debit + PaymentTransaction + result Outbox
    P-->>R: ACK after database commit
    PD->>R: PaymentResult, publisher confirm
    R->>O: Delivery, manual ACK
    O->>OD: Inbox + FINISHED / CANCELLED
    C->>O: GET /api/orders/{id}
    O-->>C: Current order status
```

1. Клиент отправляет `POST /api/orders` с заголовком `X-User-Id`. Orders Service создаёт заказ со статусом `NEW`.
2. Заказ и событие `PaymentRequestedEvent` в `orders_outbox` сохраняются одним коммитом БД.
3. Orders Outbox Publisher выбирает непубликованные записи, публикует persistent-сообщения в durable exchange `vyshmarket.events` с publisher confirms и только после подтверждения отмечает запись опубликованной.
4. Payments Service получает событие с `autoAck=false`, проверяет его и начинает транзакцию PostgreSQL.
5. В одной транзакции Payments Service проверяет Inbox, атомарно списывает сумму при достаточном балансе, сохраняет `PaymentTransaction`, Inbox и результат в `payments_outbox`.
6. ACK брокеру отправляется только после коммита БД. При временной ошибке сообщение возвращается в очередь; при некорректном или конфликтующем событии оно направляется в Dead Letter Queue.
7. Payments Outbox Publisher отправляет `PaymentResultEvent`. Orders Service проверяет событие, записывает Inbox и переводит заказ в `FINISHED` или `CANCELLED`.

Статусы заказа:

- `NEW` — заказ создан, результат оплаты ещё не обработан.
- `FINISHED` — платёж успешно завершён.
- `CANCELLED` — платёж не прошёл из-за отсутствующего счёта или недостатка средств.

Создание заказа возвращает `202 Accepted`. Статус нужно запрашивать отдельным GET-запросом.

## 4. Надёжность и идемпотентность

### Transactional Outbox

Заказ и сообщение о необходимости оплаты сохраняются в одной транзакции Orders DB. В Payments DB аналогично сохраняются результат платежа и соответствующая запись Outbox. Если сервис завершится после коммита БД, но до публикации, фоновый publisher отправит сохранённое событие после восстановления RabbitMQ.

Publisher использует durable exchange/queues, persistent messages и publisher confirms. Запись Outbox помечается опубликованной после подтверждения брокера. При ошибке публикации следующая попытка назначается с экспоненциальной задержкой, ограниченной 60 секундами.

### Transactional Inbox

Каждый consumer использует manual ACK. В Inbox хранится уникальный `MessageId`. Запись Inbox и бизнес-изменение фиксируются одной транзакцией. Повторно доставленное сообщение с тем же `MessageId` не повторяет операцию.

### Effectively-once списание

Есть два независимых уровня защиты:

1. **Транспортная идемпотентность:** первичный ключ `payments_inbox.MessageId` исключает повторную обработку того же события.
2. **Бизнес-идемпотентность:** уникальный индекс `payment_transactions.OrderId` исключает повторное списание по одному заказу даже при новом `MessageId`.

Списание, платёжная транзакция, Inbox и результат Outbox входят в одну транзакцию PostgreSQL. Если конкурентная обработка проигрывает конфликт уникальности, вся транзакция откатывается, включая изменение баланса. При повторной доставке уже созданная транзакция будет обнаружена.

### Параллельные операции с балансом

Пополнение выполняется атомарным SQL `UPDATE` с условием, что новый баланс не превысит предел `numeric(18,2)`. Списание выполняется атомарным SQL `UPDATE` с условием `Balance >= Amount`. Приложение не читает баланс, не меняет его в памяти и не записывает обратно, поэтому параллельные операции не затирают результаты друг друга. Ограничение БД дополнительно запрещает отрицательный баланс.

### Обработка ошибок сообщений

- Некорректный JSON, payload больше 16 KiB или невалидный контракт — NACK без повторной постановки в основную очередь; сообщение попадает в DLQ.
- Конфликт события с уже сохранённой бизнес-сущностью — NACK без повторной постановки в основную очередь.
- Временная ошибка БД или инфраструктуры — NACK с повторной доставкой.
- Неопубликованные сообщения Outbox остаются в БД и повторно отправляются после восстановления брокера.

Гарантия at-least-once допускает повторную публикацию в окне между broker confirm и сохранением `PublishedAtUtc`. Повторная доставка безопасна за счёт Inbox и уникального бизнес-ключа.

## 5. API

Все пользовательские запросы требуют `X-User-Id`. В учебной среде его нужно задавать вручную. Допускается от 1 до 128 печатных символов; значение обрезается по краям.

### Payments Service

| Метод | URL | Назначение | Успешный ответ |
|---|---|---|---|
| `POST` | `/api/payments/accounts` | Создать счёт | `201 Created` |
| `POST` | `/api/payments/accounts/deposit` | Пополнить счёт | `200 OK` |
| `GET` | `/api/payments/accounts/balance` | Посмотреть баланс | `200 OK` |

### Orders Service

| Метод | URL | Назначение | Успешный ответ |
|---|---|---|---|
| `POST` | `/api/orders` | Создать заказ и асинхронно запустить оплату | `202 Accepted` |
| `GET` | `/api/orders?limit=50&offset=0` | Получить страницу заказов текущего пользователя | `200 OK` |
| `GET` | `/api/orders/{id}` | Получить заказ текущего пользователя | `200 OK` |

Для просмотра Swagger откройте `http://localhost:8082/swagger` или `http://localhost:8081/swagger`. Нажмите **Try it out**, задайте `X-User-Id` и выполните запрос. Для списка заказов доступны параметры `limit` (по умолчанию 50, от 1 до 100) и `offset` (по умолчанию 0, от 0 до 1 000 000). Пагинация не позволяет одному запросу бесконтрольно выгружать всю историю пользователя.

### Пример полного сценария в Swagger

1. В Payments выполните `POST /api/payments/accounts` с `X-User-Id: student-test-001`. Тело не требуется.
2. В Payments выполните `POST /api/payments/accounts/deposit` с тем же заголовком и телом. Успешный ответ содержит `status: DEPOSITED` и сумму пополнения; для чтения текущего баланса используется отдельный GET-запрос:

   ```json
   {
     "amount": 1000
   }
   ```

3. В Payments выполните `GET /api/payments/accounts/balance`. Ожидается баланс `1000.00 RUB`.
4. В Orders выполните `POST /api/orders` с тем же заголовком и телом:

   ```json
   {
     "amount": 250,
     "description": "Термокружка ВышМаркет"
   }
   ```

5. Сохраните `id` из ответа `202 Accepted`.
6. Выполните `GET /api/orders/{id}`. Повторяйте запрос, пока статус не станет `FINISHED`.
7. Повторите `GET /api/payments/accounts/balance`. Ожидается `750.00 RUB`.

В корне `postman/VyshMarket.postman_collection.json` находится готовая коллекция Postman. Она использует Gateway на `http://localhost:8080`, задаёт `X-User-Id` и сохраняет идентификатор созданного заказа. При повторном прохождении коллекции укажи новый `userId` либо сбрось локальные данные командой `docker compose down -v`, поскольку создание второго счёта для того же пользователя намеренно возвращает `409 Conflict`.

## 6. Проверки граничных значений

Валидация выполняется не только в HTTP endpoint, но и на уровне Application/Domain. Ограничения целостности дополнительно задаются в PostgreSQL.

| Поле | Допустимые значения | Недопустимые примеры |
|---|---|---|
| `X-User-Id` | 1–128 печатных символов после Trim | пустая строка, 129 символов, управляющие символы |
| Сумма пополнения | от `0.01` до `1,000,000,000.00`, не более 2 знаков после запятой; завершающие нули допускаются | `0`, отрицательная сумма, `0.001`, `12.345`, сумма выше лимита |
| Сумма заказа | от `0.01` до `1,000,000,000.00`, не более 2 знаков после запятой | `0`, отрицательная сумма, `0.001`, `12.345`, сумма выше лимита |
| Описание заказа | от 1 до 250 печатных символов после Trim | пустое описание, 251 символ, управляющие символы |
| Баланс счёта | от `0` до предела `numeric(18,2)` | отрицательный баланс, переполнение типа |
| Результат оплаты | существующий заказ, совпадающие пользователь и сумма, допустимый статус | неизвестный заказ, другой пользователь, несовпадающая сумма, неизвестный enum |

Значения `0.01`, `1,000,000,000.00`, `128` символов UserId и `250` символов описания являются допустимыми граничными значениями. Суммы с дополнительным ненулевым знаком после копеек отклоняются, а не округляются: фактически списанная сумма не может отличаться от суммы заказа. Дополнительные нули справа, например `12.3400`, допускаются как то же денежное значение `12.34`.

### Ручной чек-лист для демонстрации

1. Создать счёт и повторно отправить создание с тем же `X-User-Id`: второй запрос должен вернуть `409 Conflict`.
2. Пополнить счёт на `0.01`: операция должна пройти.
3. Попробовать пополнить на `0`, `-1`, `0.001`, `12.345` и `1,000,000,000.01`: ожидается `400 Bad Request`.
4. Пополнить несуществующий счёт: ожидается `404 Not Found`.
5. Создать заказ на `0.01` и на `1,000,000,000`: оба значения должны пройти проверку Domain.
6. Создать заказ с суммой `12.345`, нулевой суммой или суммой выше максимума: ожидается `400 Bad Request`.
7. Передать `null` вместо JSON-объекта, пустое описание, управляющий символ или описание длиной 251 символ: ожидается `400 Bad Request`.
8. Создать заказ на сумму больше текущего баланса: ожидается `CANCELLED`, баланс не меняется.
9. Запросить заказ с другим `X-User-Id`: ожидается `404 Not Found`.
10. Повторно опубликовать `PaymentRequestedEvent` с исходным `MessageId`, затем с новым `MessageId`, но тем же `OrderId`: баланс должен уменьшиться не более одного раза.
11. Выполнить несколько параллельных пополнений и оплат: сумма всех успешных операций должна соответствовать итоговому балансу, отрицательный баланс невозможен.
12. Остановить RabbitMQ, создать заказ, затем восстановить брокер: заказ должен оставаться `NEW` до возобновления обработки, после чего перейти в конечный статус.
13. Отправить некорректное событие: оно должно попасть в соответствующую DLQ, а не образовывать бесконечный цикл повторной доставки.
14. Получить список заказов с `limit=0`, `limit=101`, `offset=-1` или `offset=1000001`: ожидается `400 Bad Request`; без параметров используется страница из 50 записей.

Для теста переполнения баланса можно установить значение близко к максимуму `numeric(18,2)` через SQL-клиент, затем пополнить счёт на `0.01`. Операция должна завершиться `409 Conflict`, а не `500 Internal Server Error`.

## 7. Автоматические тесты

В решении есть проект `tests/VyshMarket.UnitTests`. Тесты покрывают:

- минимальную и максимальную сумму, отрицательные значения, ноль и точность до копеек;
- граничную длину UserId и описания, пустые строки и управляющие символы;
- создание счёта, заказ в статусе `NEW` и допустимые переходы в конечные статусы;
- запрет повторного перехода и результата оплаты с временем раньше создания заказа;
- проверку полей интеграционных событий, некорректных enum и предельного размера payload;
- валидацию сумм пополнения и обработку отсутствующего счёта/переполнения баланса на уровне Application;
- создание пары Order + Outbox event в одном сценарии сохранения;
- модель БД: уникальность `OrderId` платежа, первичный ключ Inbox, ограничения диапазонов и статусов, concurrency token заказа.

Запуск из корня решения:

```bash
dotnet restore VyshMarket.sln
dotnet test VyshMarket.sln -c Release
```

Проверки PostgreSQL-конкурентности, повторной доставки RabbitMQ, работы DLQ и восстановления брокера выполняются интеграционным чек-листом выше на запущенном Docker Compose стенде.

## 8. Состав решения

```text
VyshMarket/
├── src/
│   ├── Gateway/VyshMarket.ApiGateway/
│   ├── Orders/
│   │   ├── VyshMarket.Orders.Api/
│   │   ├── VyshMarket.Orders.Application/
│   │   ├── VyshMarket.Orders.Domain/
│   │   └── VyshMarket.Orders.Infrastructure/
│   ├── Payments/
│   │   ├── VyshMarket.Payments.Api/
│   │   ├── VyshMarket.Payments.Application/
│   │   ├── VyshMarket.Payments.Domain/
│   │   └── VyshMarket.Payments.Infrastructure/
│   └── Shared/
│       ├── VyshMarket.Contracts/
│       └── VyshMarket.Messaging/
├── tests/VyshMarket.UnitTests/
├── postman/VyshMarket.postman_collection.json
├── deploy/postgres/init-databases.sql
├── docker-compose.yml
└── VyshMarket.sln
```
