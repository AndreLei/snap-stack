using SnapStack.Organize.Grouping;

namespace SnapStack.CLI.Infrastructure;

/// <summary>Maps the <c>--strategy</c> option to an album grouping strategy.</summary>
public static class GroupingStrategies
{
    public const string Date = "date";
    public const string CountryCity = "country-city";
    public const string Names = $"{Date}, {CountryCity}";

    public static bool IsKnown(string name) => name is Date or CountryCity;

    public static IGroupingStrategy Create(string name) => name switch
    {
        Date => new DateGroupingStrategy(),
        CountryCity => new CountryCityGroupingStrategy(),
        _ => throw new ArgumentException($"Unknown grouping strategy '{name}'. Known: {Names}")
    };
}
