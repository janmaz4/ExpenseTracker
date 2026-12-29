namespace ExpenseTracker.Api.Models;

/// <summary>Picks colors for new categories.</summary>
public static class CategoryColors
{
    /// <summary>Default colors. The order keeps neighbors easy to tell apart, also for color-blind people.</summary>
    public static readonly string[] Palette =
    [
        "#257de0", "#f47230", "#00b894", "#f2a600", "#ee7fac", "#008a17",
        "#6a4ce2", "#ec4647", "#8a5a2b", "#5b6b7f", "#8bb800", "#0e3d7e"
    ];

    /// <summary>Returns the first default color that is not used yet, or a random one when all are.</summary>
    public static string PickUnused(ICollection<string> used) =>
        Palette.FirstOrDefault(c => !used.Contains(c)) ?? $"#{Random.Shared.Next(0x1000000):x6}";
}
