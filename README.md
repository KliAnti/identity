# Identity

Сервис хранит пользователей и роли ASP.NET Core Identity в PostgreSQL. gRPC-контракт находится в `contracts/Contracts.Identity/Protos/identity.proto`; модель данных и EF Core — в `identity/Infrastructure/Persistence/`.

## Создание миграции

Выполняйте команды из корня репозитория. Сначала установите EF CLI (один раз) и настройте строку подключения в User Secrets — EF запускает приложение для получения конфигурации:

```bash
dotnet tool install --global dotnet-ef --version 10.0.14
dotnet user-secrets set "ConnectionStrings:IdentityDb" "Host=localhost;Port=5432;Database=identity;Username=identity;Password=<пароль>" --project identity/identity/identity.csproj
```

После изменения модели создайте миграцию, указав короткое имя в PascalCase:

```bash
dotnet ef migrations add AddPhoneNumber \
  --project identity/identity/identity.csproj \
  --startup-project identity/identity/identity.csproj \
  --output-dir Migrations
```

Проверьте сгенерированные `Up` и `Down`, затем примените миграции к локальной базе:

```bash
dotnet ef database update \
  --project identity/identity/identity.csproj \
  --startup-project identity/identity/identity.csproj
```

Для production можно сформировать идемпотентный SQL-скрипт:

```bash
dotnet ef migrations script --idempotent \
  --project identity/identity/identity.csproj \
  --startup-project identity/identity/identity.csproj \
  --output identity-migrations.sql
```

Добавляйте в репозиторий исходники миграции и snapshot, но не строку подключения или созданный SQL-файл с секретами.

## Локальный запуск

Запустите PostgreSQL, задайте строку подключения в User Secrets командами выше и примените миграции:

```bash
docker run --name identity-postgres --publish 5432:5432 \
  --env POSTGRES_DB=identity --env POSTGRES_USER=identity \
  --env POSTGRES_PASSWORD=<пароль> --detach postgres:17
dotnet ef database update \
  --project identity/identity/identity.csproj \
  --startup-project identity/identity/identity.csproj
dotnet run --project identity/identity/identity.csproj
```

## gRPC API

Все операции доступны через gRPC (`identity.proto`):

- `Register` — создать аккаунт (анонимно)
- `Logout` / `LogoutAll` — отозвать сессию / все сессии (требует Bearer токен)
- `CreateDeviceRegistrationCode` — выдать одноразовый код для привязки устройства (требует Bearer токен)
- `BootstrapDevice` — погасить код, зарегистрировать устройство и выдать клиентский сертификат (анонимно)

Вход (`/connect/token`) и обновление токена (`refresh_token`) используют стандартный OAuth2 HTTP endpoint.

## Вход и устройства

Запрос `POST /connect/token` с `grant_type=password` требует OAuth-параметр `device_id` — GUID, который native-клиент генерирует один раз и сохраняет для последующих входов. При первом входе Identity регистрирует устройство за пользователем. Каждый успешный вход создаёт новую сессию; access token содержит `sid` и `device_id`. Ограничитель входа разрешает до пяти попыток в минуту и работает в памяти одного процесса; при нескольких репликах нужен общий rate-limit store.

## Регистрация MQTT-устройства

```
sequenceDiagram
    participant U as Мобильное приложение
    participant I as Identity Service
    participant D as IoT-устройство
    participant R as RabbitMQ

    U->>I: POST /connect/token (логин)
    I-->>U: access_token

    U->>I: gRPC CreateDeviceRegistrationCode (Bearer access_token)
    I-->>U: { code, expires_at }

    Note over U,D: Пользователь вводит код на устройстве (QR, экран, NFC)

    D->>D: Генерирует приватный ключ локально
    D->>D: Создаёт CSR с UUID устройства в URI SAN
    D->>I: gRPC BootstrapDevice { code, csr_pem }
    I->>I: Проверяет код, выпускает сертификат
    I->>R: Создаёт RabbitMQ user + ACL
    I-->>D: { device_id, certificate_pem, ca_certificate_pem, not_after }

    D->>R: MQTT connect (TLS mTLS с сертификатом)
```

Авторизованный пользователь вызывает `CreateDeviceRegistrationCode` — в ответе `code` (43 символа base64url, 256 бит случайности, срок 5 минут). Код хранится в PostgreSQL только как SHA-256 hash и заменяет предыдущий непогашенный код пользователя.

Устройство генерирует и хранит private key локально. Создаёт подписанный PKCS#10 CSR с ровно одним URI SAN вида `urn:va:device:<uuid>`; UUID в SAN становится `Device.Id`. Допускаются RSA 2048–4096 бит или ECDSA P-256. CN выданного сертификата равен UUID. Сертификат имеет EKU `clientAuth`, действует до 90 дней и никогда не содержит private key.

Успешная проверка CSR атомарно погашает код, регистрирует Device и сохраняет сертификат. Повтор с тем же кодом допускается только для того же device UUID и public key до исходного срока истечения; другой CSR получает `InvalidArgument`. Identity создаёт RabbitMQ user с CN равным UUID, ограничивает MQTT clientId значением `urn:va:device:<uuid>`. Временная ошибка брокера возвращает `Unavailable`. Pending provisioning повторяет hosted worker после рестарта.

## Настройка production

### Ключ подписи JWT

Identity подписывает access-токены отдельным PFX (PKCS#12). Это не сертификат для HTTPS. Файл должен быть постоянным — после перезапуска Identity должен использовать тот же ключ. Закрытый ключ и пароль нельзя добавлять в Git или образ Docker.

```bash
cp infra/.env.example infra/.env
mkdir -p infra/secrets

openssl rand -base64 32 > infra/secrets/identity-signing-password.txt
openssl req -x509 -newkey rsa:3072 -sha256 -days 3650 \
  -keyout infra/secrets/identity-signing.key \
  -out infra/secrets/identity-signing.crt.pem \
  -subj "/CN=VA Identity JWT signing" \
  -passout pass:ignored
openssl pkcs12 -export \
  -out infra/secrets/identity-signing.pfx \
  -inkey infra/secrets/identity-signing.key \
  -in infra/secrets/identity-signing.crt.pem \
  -name "VA Identity JWT signing" \
  -passout file:infra/secrets/identity-signing-password.txt
```

Укажите пути к файлам в `infra/.env`:

```
IDENTITY_SIGNING_CERTIFICATE_FILE=./secrets/identity-signing.pfx
IDENTITY_SIGNING_CERTIFICATE_PASSWORD_FILE=./secrets/identity-signing-password.txt
```

### Device CA (сертификат для устройств)

Identity использует отдельный CA для подписи клиентских сертификатов IoT-устройств. RabbitMQ проверяет эти сертификаты при mTLS-входе по MQTT и извлекает device UUID из URI SAN. Файл CA не является JWT signing ключом — это отдельная роль.

CA должен быть PKCS#12 файлом с `BasicConstraints CA=true` и `KeyUsage KeyCertSign`. Создайте его один раз:

```bash
openssl rand -base64 32 > infra/secrets/device-ca-password.txt

# Генерируем CA ключ и самоподписанный сертификат
openssl req -x509 -newkey ec -pkeyopt ec_paramgen_curve:P-256 -sha256 -days 3650 \
  -keyout infra/secrets/device-ca.key \
  -out infra/secrets/device-ca.crt.pem \
  -subj "/CN=VA Device CA" \
  -addext "basicConstraints=critical,CA:TRUE" \
  -addext "keyUsage=critical,keyCertSign,cRLSign" \
  -passout pass:ignored

# Упаковываем в PFX (с private key — он нужен Identity для подписи)
openssl pkcs12 -export \
  -out infra/secrets/device-ca.pfx \
  -inkey infra/secrets/device-ca.key \
  -in infra/secrets/device-ca.crt.pem \
  -name "VA Device CA" \
  -passout file:infra/secrets/device-ca-password.txt
```

Укажите пути в `infra/.env`:

```
DEVICE_CA_CERTIFICATE_FILE=./secrets/device-ca.pfx
DEVICE_CA_CERTIFICATE_PASSWORD_FILE=./secrets/device-ca-password.txt
```

Compose читает эти переменные и передаёт файлы Identity контейнеру как Docker secrets:
- PFX → `/run/secrets/device-ca.pfx`
- Пароль → `/run/secrets/device-ca-password`

**Важно:** PFX содержит private key CA — храните его и пароль безопасно. Потеря ключа означает невозможность выпуска новых сертификатов устройств; компрометация — возможность подделки клиентских сертификатов.

Публичную часть CA (`device-ca.crt.pem`) нужно также передать RabbitMQ для верификации входящих MQTT соединений. Пока эта конфигурация не реализована: RabbitMQ TLS listener `8883` отключён.

### HTTPS и сеть

Внешний клиент должен отправлять email и пароль в Gateway только по HTTPS. Identity должен оставаться доступен только Gateway во внутренней сети. Nginx сейчас настроен только на HTTP-порт 80.

Роли `user` и `admin` добавляются миграцией. Назначение `admin` — контролируемая операция.
