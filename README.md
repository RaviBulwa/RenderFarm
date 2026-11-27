# RenderFarm – Prototyp #1 (chodzący szkielet)

Symulator farmy renderującej: kolejka zadań, planista, orkiestrator udający węzły, konsolowy interfejs.
Wszystko działa w jednym procesie, ale komunikacja planista ↔ węzły idzie przez interfejs transportu,
więc później można ją podmienić na gRPC i wydzielić orkiestrator do osobnego programu.

## Wymagania
- Visual Studio (Community wystarczy) z obciążeniem **.NET desktop development** (zawiera SDK i szablony konsolowe).
- Sprawdź zainstalowane SDK: `dotnet --list-sdks`. Kod celuje w `net10.0` (plik `Directory.Build.props`);
  przy starszym SDK zmień tam tylko `TargetFramework` (np. `net8.0`).

## Utworzenie solucji (raz)
W katalogu z tym plikiem:

    dotnet new sln -n RenderFarm
    dotnet sln add RenderFarm.Domain RenderFarm.Protocol RenderFarm.Data RenderFarm.Logic RenderFarm.Orchestration RenderFarm.App

Potem otwórz `RenderFarm.sln` w Visual Studio, ustaw `RenderFarm.App` jako projekt startowy i uruchom (F5).
Konta startowe: `admin/admin` oraz `user/user`.

## Warstwy i projekty
| Projekt | Rola |
|---|---|
| RenderFarm.Domain | encje, enumy, interfejsy repozytoriów |
| RenderFarm.Protocol | wiadomości protokołu, polecenia orkiestratora, transport (w pamięci) |
| RenderFarm.Data | dostęp do danych (na razie repozytoria w pamięci; potem EF Core + SQLite) |
| RenderFarm.Logic | planista, serwisy, strategia przydzielania, podział zadania |
| RenderFarm.Orchestration | orkiestrator, symulowane węzły, fabryka węzłów |
| RenderFarm.App | warstwa prezentacji (konsola) i złożenie całości |

## Wzorce w kodzie
Repository (Domain + Data), Strategy (`ISchedulingStrategy`), Factory (`NodeFactory`).
Interfejs transportu (`IPlannerTransport` / `INodeTransport`) to szew pod przyszłe gRPC.

## Scenariusz demo
1. Zaloguj się jako `admin` → "Spawn nodes" (np. 3 węzły) → "List nodes".
2. Zaloguj się jako `user` → "Create job" → "My jobs" (obserwuj postęp).
3. Jako `admin` zamroź węzeł w trakcie pracy (Freeze) i zobacz, że po timeoucie podzadanie wraca do kolejki.
4. Jako `user` anuluj zadanie (Cancel job).

## Czego jeszcze nie ma
- baza danych (EF Core + SQLite), trwałość po restarcie
- powrót węzła po awarii (UNFREEZE po uznaniu za martwy), SET_FAIL_RATE
- gRPC, interfejs webowy, osobny proces orkiestratora
- testy automatyczne
