# Messenger — занятие 1
    dotnet new sln -n Messenger
    dotnet sln add Messenger.Shared/Messenger.Shared.csproj
    dotnet sln add Messenger.Server/Messenger.Server.csproj
    dotnet sln add Messenger.ClientCore/Messenger.ClientCore.csproj
    dotnet sln add Messenger.Client/Messenger.Client.csproj

## Задание 1
    dotnet run --project Messenger.Server -- server
    dotnet run --project Messenger.Server -- client 127.0.0.1

## Задание 2
    dotnet run --project Messenger.Server -- chat-server
    dotnet run --project Messenger.Server -- chat-client 127.0.0.1 qwe
    dotnet run --project Messenger.Server -- chat-client 192.168.1.5 ewq

## Задание 3:
- /list — список участников
- /w Имя текст — личное сообщение


# Занятие 2
    dotnet run --project Messenger.Server -- discover-server Класс-101
    dotnet run --project Messenger.Server -- discover-client

    dotnet run --project Messenger.Server -- presence-server
    dotnet run --project Messenger.Server -- presence-client 127.0.0.1 qwe

Шаг проекта (UDP-канал сервера мессенджера) теперь в занятии 6: messenger-server и messenger-client.

## Задание 3:
    dotnet run --project Messenger.Server -- flood-receiver
    dotnet run --project Messenger.Server -- flood-sender 127.0.0.1 100000
    dotnet run --project Messenger.Server -- reliable-receiver 30
    dotnet run --project Messenger.Server -- reliable-sender 127.0.0.1

# Занятие 3 (HTTP)
Теперь HTTP-сервер — часть сервера мессенджера, порт 5080.

    dotnet run --project Messenger.Server -- http-server
    dotnet run --project Messenger.Server -- http-client

Для доступа из сети: `http-server all` (от администратора или один раз:
netsh http add urlacl url=http://+:5080/ user=Все), клиент: `http-client <IP сервера>`.

Проверка через curl:
    curl.exe -i http://localhost:5080/api/health
    curl.exe -i -X POST http://localhost:5080/api/auth/register -H "Content-Type: application/json" -d "{\"userName\":\"anna\",\"password\":\"1234\"}"
    curl.exe -i -X POST http://localhost:5080/api/auth/register -H "Content-Type: application/json" -d "{\"userName\":\"anna\",\"password\":\"1234\"}"
    curl.exe -i -X POST http://localhost:5080/api/auth/login -H "Content-Type: application/json" -d "{\"userName\":\"anna\",\"password\":\"1234\"}"
    curl.exe -i http://localhost:5080/api/users
    curl.exe -i http://localhost:5080/api/users -H "Authorization: Bearer ТОКЕН"
    curl.exe -i "http://localhost:5080/api/users?search=an" -H "Authorization: Bearer ТОКЕН"
    curl.exe -i http://localhost:5080/api/users/1 -H "Authorization: Bearer ТОКЕН"
    curl.exe -i -X DELETE http://localhost:5080/api/users/1 -H "Authorization: Bearer ТОКЕН"
    curl.exe -i http://localhost:5080/nothing

Сообщения:
    curl.exe -i -X POST http://localhost:5080/api/messages -H "Content-Type: application/json" -H "Authorization: Bearer ТОКЕН" -d "{\"text\":\"Привет\"}"
    curl.exe -i -X POST http://localhost:5080/api/messages -H "Content-Type: application/json" -H "Authorization: Bearer ТОКЕН" -d "{\"text\":\"Лично\",\"recipientId\":2}"
    curl.exe -i "http://localhost:5080/api/messages?take=20" -H "Authorization: Bearer ТОКЕН"
    curl.exe -i "http://localhost:5080/api/messages?with=2&take=20" -H "Authorization: Bearer ТОКЕН"
    curl.exe -i "http://localhost:5080/api/messages?search=при" -H "Authorization: Bearer ТОКЕН"

# Занятие 4 (EF Core)
    dotnet run --project Messenger.Server -- db-demo

Меню проверки: регистрация, вход, список пользователей, общие и личные сообщения, диалог (с beforeId), топ-3, поиск, сравнение SQL Include и Select.
База lesson4.db создаётся рядом с решением (EnsureCreated только для неё), откройте её в DB Browser for SQLite.
Перезапустите программу — данные на месте.
Пароль при регистрации — не короче 4 символов, логин — 3-32 символа.

# Занятие 5 (миграции)
Все команды — из папки решения (где лежит Messenger.sln). База сервера — messenger.db в этой же папке (её создают только миграции).
Сессии (Session) и поле LastSeenAt уже включены в модель (Messenger.Server/Data): так нужно серверу занятия 6.

## Задание 1
    dotnet tool restore
    dotnet build
    dotnet ef migrations add InitialCreate --project Messenger.Server
    dotnet ef database update --project Messenger.Server

Откройте messenger.db в DB Browser for SQLite: таблицы Users, Messages, Sessions, __EFMigrationsHistory.

Если у вас уже есть папка Migrations (InitialCreate и AddSessions из занятия 5) — оставьте её.
Если EF пишет про pending model changes — создайте ещё одну миграцию:
    dotnet ef migrations add SyncModel --project Messenger.Server

## Задание 2
Откат и повторное применение:
    dotnet ef database update InitialCreate --project Messenger.Server
    dotnet ef database update --project Messenger.Server

## Задание 3
Сервер сам выводит неприменённые миграции и применяет их при старте. Удалите messenger.db — сервер создаст базу сам.

## Задание 4*
    dotnet ef migrations script --idempotent -o migrate.sql --project Messenger.Server

# Занятие 6 (сервер мессенджера)
Протокол — эталонный (protocol.md). Порты: HTTP 5080, TCP 5081, UDP 5082.
Сервер запускает все каналы сразу, при старте применяет миграции, Ctrl+C останавливает его.

    dotnet run --project Messenger.Server -- messenger-server Класс-101
    dotnet run --project Messenger.Server -- messenger-client
    dotnet run --project Messenger.Server -- messenger-client 127.0.0.1

Для доступа из сети: `messenger-server Класс-101 all` (права администратора или netsh, как в занятии 3).
Консольный клиент без адреса сам ищет сервер по UDP.

Команды консольного клиента:
- текст — в общий чат
- /w 2 текст — личное сообщение пользователю с id 2
- /users — пользователи и кто в сети
- /history [id] — последние сообщения
- /typing [id] — «печатает...»
- /ping, /logout (или пустая строка) — выход

Проверка через curl (регистрация двух пользователей, вход, logout):
    curl.exe -i -X POST http://localhost:5080/api/auth/register -H "Content-Type: application/json" -d "{\"userName\":\"anna\",\"password\":\"1234\"}"
    curl.exe -i -X POST http://localhost:5080/api/auth/register -H "Content-Type: application/json" -d "{\"userName\":\"boris\",\"password\":\"1234\"}"
    curl.exe -i -X POST http://localhost:5080/api/auth/login -H "Content-Type: application/json" -d "{\"userName\":\"anna\",\"password\":\"1234\"}"
    curl.exe -i http://localhost:5080/api/users -H "Authorization: Bearer ТОКЕН"
    curl.exe -i "http://localhost:5080/api/messages?with=2&before=100&take=20" -H "Authorization: Bearer ТОКЕН"
    curl.exe -i -X POST http://localhost:5080/api/auth/logout -H "Authorization: Bearer ТОКЕН"

## Задание 4*
Сделано: пакет typing, не больше 5 сообщений в секунду (ответ error / HTTP 429).
Не сделано: отметка о прочтении и комнаты (нужны новые миграции).

# Занятие 7 (WPF-клиент)
Новые проекты: Messenger.ClientCore (сеть, без WPF) и Messenger.Client (окна WPF, только Windows).

## Что установить
- .NET 8 SDK (dotnet --version должно показать 8.x или новее; для запуска нужен именно .NET 8 Runtime/Desktop Runtime, он ставится вместе с SDK)
- по желанию: Visual Studio 2022 (нагрузка «Разработка классических приложений .NET») или Rider
- по желанию: DB Browser for SQLite, Wireshark

## Первый запуск
    dotnet sln add Messenger.ClientCore/Messenger.ClientCore.csproj
    dotnet sln add Messenger.Client/Messenger.Client.csproj
    dotnet tool restore
    dotnet build
    dotnet ef migrations add InitialCreate --project Messenger.Server
    dotnet run --project Messenger.Server -- messenger-server Класс-101

Последняя пара команд — только если папки Migrations ещё нет. В другом окне терминала (можно несколько раз):
    dotnet run --project Messenger.Client

В окне входа: «Найти в сети» (или адрес сервера вручную), логин, пароль, «Регистрация» или «Войти».

## Проверка (по практике)
1. Два клиента на одном компьютере, разные пользователи: общий чат, личные сообщения, статусы.
2. Клиент соседа подключается к вашему серверу: сервер запускайте с `all`, на его компьютере в окне входа «Найти в сети».
3. Остановите сервер (Ctrl+C) и запустите снова — клиенты переподключаются сами, история на месте.
4. Закройте клиент — у собеседника сразу «не в сети» (logout). Убейте процесс — через ~10 секунд.

## Если клиент с другого компьютера не подключается (PowerShell от администратора, на компьютере с сервером)
    netsh http add urlacl url=http://+:5080/ user=Все
    New-NetFirewallRule -DisplayName "Messenger TCP" -Direction Inbound -Protocol TCP -LocalPort 5080,5081 -Action Allow
    New-NetFirewallRule -DisplayName "Messenger UDP" -Direction Inbound -Protocol UDP -LocalPort 5082 -Action Allow
В английской Windows вместо user=Все пишите user=Everyone.

## Задание 4*
Сделано: «Загрузить раньше», «печатает...», звук при новом сообщении в неактивном окне, сохранение адреса и логина (%AppData%\MessengerClient\settings.json).
Не сделано: поиск по сообщениям в клиенте (на сервере он есть: GET /api/messages?search=).


# Краткая сводка: что и как запускать
Все команды из папки решения. Первый раз: dotnet tool restore, dotnet build, при необходимости миграции (занятие 5).

Основное (итоговый мессенджер):
    dotnet run --project Messenger.Server -- messenger-server Класс-101 [all]
    dotnet run --project Messenger.Client
    dotnet run --project Messenger.Server -- messenger-client [host]

Только HTTP API (без TCP и UDP):
    dotnet run --project Messenger.Server -- http-server [all]
    dotnet run --project Messenger.Server -- http-client [host]

Учебные режимы по занятиям:
- 1: server, client, chat-server, chat-client (порт 5000)
- 2: discover-server, discover-client, presence-server, presence-client, flood-receiver, flood-sender, reliable-receiver, reliable-sender (порт 5001)
- 4: db-demo

Порты сервера мессенджера: 5080 HTTP, 5081 TCP, 5082 UDP.
Файлы: messenger.db — база сервера, lesson4.db — база db-demo, %AppData%\MessengerClient\settings.json — настройки клиента.
Если с другого компьютера не работает — брандмауэр и `all` для сервера (см. занятие 7).
