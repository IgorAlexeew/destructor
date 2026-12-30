# Сборка и доставка Destructor

GitHub Actions проверяет API, клиент Windows и приложение Android. Сборка основной ветки передаётся по SSH прямо на сервер владельца. На исполнителях GitHub файлы существуют только во время выполнения заданий. В проекте не используются GitHub Artifacts, Releases, кэш сборок или контейнерный реестр.

## Что запускается и когда

[Build and verify](../.github/workflows/build.yml) разделяет проверку клиента на Windows и упаковку на Ubuntu. Оба задания получают один и тот же коммит. У версий есть идентификатор `<полный SHA>-<run_id>-<run_attempt>`.

| Событие | Действия |
| --- | --- |
| Запрос на слияние или отправка ветки, отличной от `main` | Исполнитель Windows проверяет настоящий WebView2 с временным API. Исполнитель Ubuntu запускает тесты .NET, Node.js и доставки, собирает Linux x64, Windows x64, тестовый и рабочий APK. Он проверяет комплект в изолированном каталоге. Удалённая доставка и подпись рабочим ключом пропускаются. |
| Отправка `main` или ручной запуск сборки для `main` | После проверок [скрипт подписи](../scripts/sign-android.sh) подписывает рабочий APK. [Упаковщик](../scripts/package-release.py) объединяет три пакета. [Контрольная установка](../scripts/check-release.py) проверяет суммы, распаковку и запуск API с временной базой. [Доставка](../scripts/send-release.sh) отправляет весь комплект на сервер. |
| Ручной запуск [Activate a server build](../.github/workflows/deploy.yml) с `main` | Приёмник повторно проверяет комплект и запускает выбранную версию API. Клиентские приложения устанавливаются на устройствах отдельно. |

Настройку ниже выполняют один раз перед первой отправкой `main`. Яндекс ID и DNS нужны до начала работы с API. Сохранить пакет на сервере можно до их настройки.

## Подготовка сервера

Сценарии рассчитаны на Ubuntu 24.04 x64 с systemd, Python 3.12 и Caddy. Архив API включает среду выполнения .NET. Выделите для доставки отдельную пару ключей Ed25519. Передайте каталог [deploy](../deploy) и открытый ключ на сервер, затем от администратора в каталоге `deploy` запустите `bash install.sh /путь/к/открытому-ключу.pub`. Личный закрытый ключ администратора для GitHub не нужен.

[Установщик](../deploy/install.sh) проверяет свободный порт 5187, системные имена и пути. Он создаёт пользователя `destructor` для [службы API](../deploy/destructor.service) и `destructor-publish` для доставки. Ключу доставки разрешён только [приёмник](../deploy/receive.py) с командами `store` и `activate`. [Правило sudoers](../deploy/destructor.sudoers) позволяет ему перезапустить или остановить только `destructor.service`. Служба слушает `127.0.0.1:5187`. Первый запуск происходит при активации.

## Настройки GitHub Actions

Добавьте значения в репозитории в разделе **Settings → Secrets and variables → Actions**. Используйте [секреты GitHub Actions](https://docs.github.com/en/actions/how-tos/write-workflows/choose-what-workflows-do/use-secrets) для закрытых ключей, пароля и ID владельца. Вкладка Variables предназначена для остальных значений.

| Вкладка | Имя | Значение и момент использования |
| --- | --- | --- |
| Variables | `DEPLOY_HOST` | Имя или IPv4-адрес сервера. Клиент подключается как `destructor-publish` на порт 22. |
| Variables | `DEPLOY_HOST_KEY` | Проверенный открытый ключ сервера в формате `ssh-ed25519 AAAA…` без комментария. Сверьте его с `/etc/ssh/ssh_host_ed25519_key.pub` на сервере по доверенному каналу. |
| Secrets | `DEPLOY_SSH_KEY` | Закрытый ключ доставки Ed25519 в формате OpenSSH с переводами строк. Соответствующий открытый ключ передают установщику. |
| Secrets | `ANDROID_KEYSTORE_BASE64` | Base64 без переводов строк от файла PKCS12 с ключом `destructor` для подписи рабочих APK. |
| Secrets | `ANDROID_KEY_PASSWORD` | Общий пароль хранилища PKCS12 и ключа `destructor`. |
| Variables | `YANDEX_CLIENT_ID` | Client ID из [настроек Яндекс OAuth](authorization.md). Нужен при активации сервера. |
| Secrets | `YANDEX_OWNER_ID` | Числовой ID единственного владельца в Яндекс ID. Нужен при активации сервера. |

Для обновления приложения Android нужен [тот же ключ подписи](https://developer.android.com/studio/publish/app-signing). Сохраните восстановимую резервную копию хранилища и пароля вне репозитория. При первоначальном создании ключа подойдёт `keytool -genkeypair -storetype PKCS12 -keystore destructor.p12 -alias destructor -keyalg RSA -keysize 3072 -validity 12000 -dname "CN=Destructor"`. Команда запросит пароль. Если ключ уже выпущен, используйте его. Заново создавать хранилище для каждой сборки нельзя.

Закрытый ключ SSH и хранилище APK извлекаются только на время соответствующего шага основного задания. Идентификаторы Яндекса передаются приёмнику через стандартный ввод SSH при активации. Процесс API читает их из `appsettings.Production.json` в каталоге развернутой версии. Файл настроек не входит в архив сборки. Изменять рабочую ветку и сценарии CI должны только доверенные участники.

## Где находятся сборки

Приёмник проверяет SHA-256 входящего файла и состав комплекта. Только после этого каталог `/opt/destructor/artifacts/<release>` с тремя пакетами и `SHA256SUMS` становится доступен целиком. Уже существующий идентификатор нельзя перезаписать.

| Файл на сервере | Назначение |
| --- | --- |
| `destructor-linux-x64.tar.gz` | API с зависимостями и средой выполнения для Ubuntu x64. |
| `destructor-windows-x64.zip` | Панель Windows x64 с .NET. После распаковки откройте `Destructor.exe`. |
| `destructor-android.apk` | Приложение с виджетом, подписанное постоянным ключом. Устанавливается на Android 8.0 и новее. |
| `SHA256SUMS` | SHA-256 всех трёх файлов этого комплекта. |

Идентификатор `Release` появляется в сводке успешного запуска Actions. Скачивать клиенты можно через SSH от имени администратора сервера. Пример для PowerShell получает два клиента и сверяет их с манифестом. Замените значения `$server` и `$release` своими.

```powershell
$server = 'ssh-alias'
$release = 'идентификатор-из-сводки-Actions'
$remote = "${server}:/opt/destructor/artifacts/$release"
scp "$remote/SHA256SUMS" .
if ($LASTEXITCODE) { throw 'Не удалось получить контрольные суммы' }
foreach ($name in 'destructor-windows-x64.zip','destructor-android.apk') {
    scp "$remote/$name" .
    if ($LASTEXITCODE) { throw "Не удалось получить $name" }
    $expected = (Get-Content SHA256SUMS | Where-Object { $_.EndsWith("  $name") }) -split '  '
    if ((Get-FileHash -LiteralPath $name -Algorithm SHA256).Hash -ne $expected[0]) { throw "Ошибка проверки $name" }
}
```

## Активация и HTTPS

Создайте A-запись `destructor.lucerna-studio.ru` с публичным IPv4-адресом сервера. Зарегистрируйте [приложение Яндекс OAuth](authorization.md). В Actions выберите **Activate a server build**, ветку `main` и проверенный идентификатор `Release`. Приёмник распакует серверный архив в новый подкаталог `/opt/destructor/releases`, переключит ссылку `/opt/destructor/current` и перезапустит службу. Проверка требует совпадения версии и статуса в `/health`.

При первом включении сайта от администратора выполните из каталога `deploy` команду `bash enable-https.sh <публичный-IPv4>`, подставив адрес сервера. [Скрипт](../deploy/enable-https.sh) проверит DNS и локальный процесс, сохранит резервную копию Caddyfile, подключит [файл сайта](../deploy/destructor.caddy) и проверит конфигурацию перед перезагрузкой. При ошибке перезагрузки он вернёт исходный Caddyfile.

После выпуска сертификата проверьте, что `GET https://destructor.lucerna-studio.ru/health` возвращает выбранный идентификатор, а `GET /api/v1/tasks` без сессии отвечает `401`. Завершите проверку входом владельца с обоих устройств.

## Возврат предыдущей версии и данные

Если проверка новой сборки не прошла, приёмник возвращает предыдущую ссылку, перезапускает службу и проверяет её идентификатор. Если это первая активация, он останавливает службу. Откат приложения не откатывает изменения схемы базы данных. Перед несовместимыми миграциями нужна согласованная резервная копия и план восстановления.

Данные и сессии лежат в `/var/lib/destructor/destructor.db`. Для резервной копии на сервере используйте API резервного копирования SQLite. Следующие команды выполняются с правом чтения базы и создают отдельный файл только для владельца.

```sh
umask 077
python3 - <<'PY'
import datetime
import sqlite3

name = datetime.datetime.now(datetime.timezone.utc).strftime("/var/backups/destructor-%Y%m%d-%H%M%S.db")
with sqlite3.connect("file:/var/lib/destructor/destructor.db?mode=ro", uri=True) as db:
    with sqlite3.connect(name) as backup:
        db.backup(backup)
        assert backup.execute("PRAGMA integrity_check").fetchone() == ("ok",)
print(name)
PY
```

Архивы и распакованные версии автоматически не удаляются. Следите за свободным местом и сохраняйте хотя бы одну исправную версию для возврата.
