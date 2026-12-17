namespace Football.Relational.Infrastructure;

// Tabele słownikowe zamiast typów ENUM: nowa wartość to INSERT, a nie zmiana schematu.
// Każda tabela ma osobną klasę, bo EF Core mapuje jedną klasę na jedną tabelę.

public abstract class DictionaryRow
{
    public string Code { get; set; } = "";
    public string NamePl { get; set; } = "";
}

public sealed class PositionRow : DictionaryRow;
public sealed class InjuryTypeRow : DictionaryRow;
public sealed class CoachRoleRow : DictionaryRow;
public sealed class MatchStatusRow : DictionaryRow;
public sealed class EventTypeRow : DictionaryRow;
public sealed class CurrencyRow : DictionaryRow;
