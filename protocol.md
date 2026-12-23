# Протокол MiniMessenger

Сервер и клиент этого решения реализуют эталонный протокол преподавателя (protocol.pdf).
Поэтому наш сервер можно проверять MiniMessenger.SmokeTest, а наш клиент — подключать к серверам других студентов.
Все тексты — UTF-8. JSON — camelCase. Время — UTC, ISO 8601.

## Порты
| Порт | Протокол | Назначение |
| --- | --- | --- |
| 5080 | HTTP | REST API |
| 5081 | TCP | сообщения и статусы в реальном времени |
| 5082 | UDP | поиск сервера, heartbeat |

## Объекты
    UserDto     { "id", "userName", "isOnline", "lastSeenAt" (или null) }
    MessageDto  { "id", "senderId", "senderName", "recipientId" (null - общий чат), "text", "sentAt" }
    ErrorDto    { "error" }

Ограничения: логин 3-32 символа (буквы, цифры, _, -), без учёта регистра; пароль от 4 символов; сообщение 1-2000 символов.

## UDP (5082)
| Направление | Датаграмма |
| --- | --- |
| клиент -> broadcast 255.255.255.255:5082 и 127.0.0.1:5082 | MINIMSG DISCOVER |
| сервер -> отправителю | MINIMSG HERE <имя>\|<httpPort>\|<tcpPort> |
| клиент -> сервер, каждые 3 с | MINIMSG ALIVE <токен> |

«В сети» с первого ALIVE, «не в сети» через 10 секунд без ALIVE или после logout. LastSeenAt записывается в БД.

## HTTP (5080)
Авторизация: `Authorization: Bearer <токен>`. Ошибки: код + ErrorDto.

| Запрос | Тело | Успех | Ошибки |
| --- | --- | --- | --- |
| GET /api/health | - | 200 {"name","httpPort","tcpPort","udpPort"} | - |
| POST /api/auth/register | {"userName","password"} | 201 UserDto | 400, 409 |
| POST /api/auth/login | {"userName","password"} | 200 {"token","user"} | 401 |
| POST /api/auth/logout | - | 204 | 401 |
| GET /api/users | - | 200 UserDto[] по алфавиту | 401 |
| GET /api/messages?with=&before=&take= | - | 200 MessageDto[] от старых к новым | 401 |
| POST /api/messages | {"recipientId","text"} | 201 MessageDto (+ доставка по TCP) | 400, 401, 404 |

Без `with` — общий чат. `before` — сообщения с id меньше указанного. `take` — 1-100, по умолчанию 50.
Неизвестный путь — 404, неверный метод — 405, плохой JSON — 400.

## TCP (5081)
Кадр: 4 байта длины (int32 big-endian) + JSON в UTF-8 (до 64 КБ). Пакет: `{"type":"...","data":{...}}`.

| Направление | type | data |
| --- | --- | --- |
| клиент -> сервер | auth | {"token"} (первым, не позже 10 с) |
| сервер -> клиент | auth_ok | UserDto |
| сервер -> клиент | auth_error | ErrorDto, затем разрыв |
| клиент -> сервер | send | {"recipientId","text"} |
| сервер -> клиент | message | MessageDto (общий — всем, личное — отправителю и получателю) |
| сервер -> клиент | presence | {"userId","userName","isOnline"} |
| сервер -> клиент | error | ErrorDto, соединение не закрывается |
| клиент -> сервер | ping (раз в 15 с) | - |
| сервер -> клиент | pong | - |

После auth_ok сервер присылает пакеты presence для всех, кто уже в сети.

## Наши дополнения (эталонные клиенты их просто не используют)
- TCP: пакет `typing` {"recipientId"} от клиента и {"userId","userName","recipientId"} от сервера («печатает...»).
- HTTP: GET /api/users/{id}, DELETE /api/users/{id} (только себя), GET /api/users?search=, GET /api/messages?search=.
- Не больше 5 сообщений в секунду от пользователя: ответ error по TCP или HTTP 429.
