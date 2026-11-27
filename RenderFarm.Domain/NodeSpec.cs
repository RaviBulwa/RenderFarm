namespace RenderFarm.Domain;

//Definicja specyfikacji wezla. Powerem mozna zmienic szybkosc wezla.
public sealed record NodeSpec(int Cpu, int RamGb, double Power = 1.0);
