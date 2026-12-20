# RenderFarm

Symulator farmy renderującej. **Prototyp #2**: trwała baza danych (SQLite), interfejs webowy, walidacja i obsługa błędów.

## Uruchomienie

Wymagane: .NET 9 SDK.

```
dotnet run --project RenderFarm.Web
```

Aplikacja: http://localhost:5080 (port w `RenderFarm.Web/appsettings.json`).
Przy pierwszym starcie powstaje plik `renderfarm.db` oraz konta testowe **admin/admin** i **user/user**.

Tryb bez bazy (dane znikają po zamknięciu): `Persistence__Provider=InMemory dotnet run --project RenderFarm.Web`

Konsolowy Prototyp #1 nadal działa: `dotnet run --project RenderFarm.App` (repozytoria w pamięci).

## Architektura

| Projekt | Rola |
|---|---|
| `RenderFarm.Domain` | encje, enumy, interfejsy repozytoriów |
| `RenderFarm.Data` | repozytoria w pamięci |
| `RenderFarm.Data.Sqlite` | **nowe** – EF Core + SQLite (Code First), repozytoria `Ef*` |
| `RenderFarm.Logic` | serwisy, planista, walidacja |
| `RenderFarm.Protocol`, `RenderFarm.Orchestration` | protokół węzeł↔planista, symulowane węzły |
| `RenderFarm.Web` | **nowe** – ASP.NET Core (minimal API) + `wwwroot/index.html` |
| `RenderFarm.App` | konsolowe UI z Prototypu #1 |

Warstwa Logic zna tylko interfejsy repozytoriów, więc wymiana pamięci na SQLite nie dotknęła planisty ani serwisów.
Planista działa w tle jako `BackgroundService`; po błędzie (np. chwilowy problem z bazą) jest restartowany.

## Funkcje

**Użytkownik:** logowanie, zmiana własnego hasła, tworzenie zadania, lista własnych zadań z postępem, szczegóły (podzadania), anulowanie, usuwanie zakończonych.

**Administrator:** wszystko powyższe dla wszystkich zadań oraz: przegląd stanu farmy, dodawanie węzłów, zamrażanie / odmrażanie / zabijanie / zamykanie węzłów, usuwanie martwych węzłów, CRUD użytkowników (rola, reset hasła, usuwanie).

## Obsługa błędów i walidacja

Reguły są w warstwie Logic (`InputRules`, `JobService`, `AdminService`, `UserService`), więc obowiązują też w konsoli.
Warstwa Web mapuje wyjątki na odpowiedzi `{ "error": "..." }`:

| Wyjątek | HTTP |
|---|---|
| `ArgumentException` (zła wartość) | 400 |
| brak logowania / nieudane logowanie | 401 |
| `UnauthorizedAccessException` (brak uprawnień) | 403 |
| `KeyNotFoundException` (brak obiektu, także cudzego zadania) | 404 |
| `InvalidOperationException` (konflikt, np. duplikat, ostatni admin) | 409 |
| inne | 500 (logowane, bez szczegółów dla klienta) |

Limity: klatki 1–100000, czas klatki 0–1000, priorytet 0–10, węzły zadania 1–100, nazwa użytkownika 3–32 znaki (`A-Za-z0-9_.-`), hasło min. 4 znaki, spawn 1–50 węzłów o mocy do 100.

## API (skrót)

```
POST /api/auth/login | /api/auth/logout | /api/auth/password      GET /api/auth/me
GET  /api/jobs[?all=true]    POST /api/jobs    GET /api/jobs/{id}
POST /api/jobs/{id}/cancel   DELETE /api/jobs/{id}
GET  /api/admin/stats | /api/admin/nodes | /api/admin/users
POST /api/admin/nodes   POST /api/admin/nodes/{id}/{close|kill|freeze|unfreeze}   DELETE /api/admin/nodes/{id}
POST /api/admin/users   PUT|DELETE /api/admin/users/{id}
```

## Uwagi / ograniczenia prototypu

- Schemat bazy tworzy `EnsureCreated()`; migracje EF dojdą, gdy schemat się ustabilizuje.
- Po restarcie aplikacji `RecoveryService` usuwa stare węzły (symulowane węzły nie przeżywają restartu) i oddaje przydzielone podzadania do kolejki. Zadania i użytkownicy zostają.
- Hasła: PBKDF2 z solą. Sesja: ciasteczko `HttpOnly`, `SameSite=Strict`. Brak HTTPS i limitu prób logowania – to prototyp.
- UI odświeża się przez polling co 1,5 s (bez WebSocketów).
