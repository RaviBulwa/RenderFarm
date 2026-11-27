namespace RenderFarm.Orchestration;

public sealed class SimulationOptions
{
    //Tutaj mozna dostosowac czas symulacji.
    public TimeSpan TimeUnit { get; init; } = TimeSpan.FromMilliseconds(500);
}
