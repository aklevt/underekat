# Первый запуск бэкенда

Нужны Git, .NET SDK 10, Docker Engine и Docker Compose. Все команды выполняются из корня репозитория бэкенда

## Подготовка

Восстановить зависимости и инструменты:

```bash
dotnet restore UnderEkat.slnx
dotnet tool restore
```

Создать локальный файл настроек Docker:

```bash
cp .env.example .env
```

В `.env` задать `POSTGRES_PASSWORD`

## БД и подключение

```bash
docker compose up -d --wait
```

Сохранить строку подключения API. Вместо `POSTGRES_PASSWORD` подставить тот же пароль, что в `.env`:

```bash
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Port=5432;Database=underekat;Username=underekat;Password=POSTGRES_PASSWORD" --project src/UnderEkat.Api/UnderEkat.Api.csproj
```

## Таблицы и данные

Создать таблицы из готовых миграций:

```bash
dotnet ef database update --project src/UnderEkat.Infrastructure/UnderEkat.Infrastructure.csproj --startup-project src/UnderEkat.Api/UnderEkat.Api.csproj -- --environment Development
```

Загрузить места из файла:

```bash
dotnet run --project src/UnderEkat.Api/UnderEkat.Api.csproj --launch-profile http -- import data/import/places.json
```

Дальше - [локальный запуск](local-run.md).
При обычном запуске эти шаги повторять не надо, но если в Git появились новые
миграции, база обновляется через через `dotnet ef database update` из блока выше
