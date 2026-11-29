namespace RenderFarm.Logic;
//Tutaj mozna parametryzowac jak dziala 
public sealed class SchedulerOptions
{
    //Parameter co ile ma byc wysylany ping
    public TimeSpan PingInterval { get; init; } = TimeSpan.FromSeconds(1);

    //Czas po ktorym uwaza sie wezel za martwy. (Brak odpowiedzi na ping)
    public TimeSpan NodeTimeout { get; init; } = TimeSpan.FromSeconds(4);
    public TimeSpan AckTimeout { get; init; } = TimeSpan.FromSeconds(2);
    public TimeSpan Tick { get; init; } = TimeSpan.FromMilliseconds(100);

    //Maksymalna liczba prob ponownego przydzielenia podzadania. Cale zadanie jest anulowane
    //jezeli ta wartosc zostanie przekroczona
    public int MaxAttempts { get; init; } = 3;
}
