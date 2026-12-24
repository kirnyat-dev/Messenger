подготовка
git clone https://github.com/ВАШ_ЛОГИН/messenger.git
cd messenger
dotnet --list-sdks
dotnet tool restore
dotnet build

Ожидается Build succeeded. Если SDK 8 нет, а прав администратора нет, поставьте его в свою папку (без администратора):
Invoke-WebRequest https://dot.net/v1/dotnet-install.ps1 -OutFile dotnet-install.ps1
.\dotnet-install.ps1 -Channel 8.0 -InstallDir $HOME\dotnet8
.\dotnet-install.ps1 -Runtime windowsdesktop -Channel 8.0 -InstallDir $HOME\dotnet8
$env:DOTNET_ROOT = "$HOME\dotnet8"
$env:PATH = "$HOME\dotnet8;$env:PATH"

Один раз для показа с двух компьютеров (PowerShell от администратора, на компьютере с сервером):
netsh http add urlacl url=http://+:5080/ user=Все
New-NetFirewallRule -DisplayName "Messenger TCP" -Direction Inbound -Protocol TCP -LocalPort 5080,5081 -Action Allow
New-NetFirewallRule -DisplayName "Messenger UDP" -Direction Inbound -Protocol UDP -LocalPort 5082 -Action Allow

Без администратора, один компьютер:
dotnet run --project Messenger.Server -- messenger-server Класс-101

С администратором, любой набор компьютеров:
dotnet run --project Messenger.Server -- messenger-server Класс-101 all

Окна 2 и 3 — два WPF-клиента:
dotnet run --project Messenger.Client
dotnet .\Messenger.Client\bin\Debug\net8.0-windows\Messenger.Client.dll

Консольный клиент (по желанию):
dotnet run --project Messenger.Server -- messenger-client localhost

Показ HTTP (занятие 3)
Сервер должен быть запущен. Второе окно, PowerShell:
curl.exe -i http://localhost:5080/api/health
Invoke-RestMethod -Method Post -Uri http://localhost:5080/api/auth/register -ContentType "application/json" -Body '{"userName":"anna","password":"1234"}'
$r = Invoke-RestMethod -Method Post -Uri http://localhost:5080/api/auth/login -ContentType "application/json" -Body '{"userName":"anna","password":"1234"}'
$token = $r.token
Invoke-RestMethod -Uri http://localhost:5080/api/users -Headers @{ Authorization = "Bearer $token" }
Invoke-RestMethod -Method Post -Uri http://localhost:5080/api/messages -ContentType "application/json" -Headers @{ Authorization = "Bearer $token" } -Body '{"text":"hello"}'
Invoke-RestMethod -Uri "http://localhost:5080/api/messages?take=20" -Headers @{ Authorization = "Bearer $token" }
Invoke-RestMethod -Method Post -Uri http://localhost:5080/api/auth/logout -Headers @{ Authorization = "Bearer $token" }
curl.exe -i http://localhost:5080/api/users
curl.exe -i http://localhost:5080/nothing

Показ миграций (занятие 5)
dotnet ef migrations list --project Messenger.Server
dotnet ef database update InitialCreate --project Messenger.Server
dotnet ef database update --project Messenger.Server

Учебные режимы занятий 1, 2, 4
Каждая команда запускается так: dotnet run --project Messenger.Server -- <режим>.
server
client 127.0.0.1

chat-server
chat-client 127.0.0.1 qwe

discover-server Класс-101
discover-client

presence-server
presence-client 127.0.0.1 qwe

flood-receiver
flood-sender 127.0.0.1 100000
reliable-receiver 30
reliable-sender 127.0.0.1

db-demo
