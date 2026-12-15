namespace Gifteds.Core.Combat;

public enum CapacitorModKind
{
    None = 0,
    Boiling,
    Cryo,
    HighPressure,
    OverclockedDrain,
    ChainArc
}

public readonly record struct CapacitorMod(
    CapacitorModKind Kind,
    string Name,
    string Description)
{
    public static CapacitorMod None => new(CapacitorModKind.None, "Standard", "Default capacitor configuration.");
    public static CapacitorMod Boiling => new(CapacitorModKind.Boiling, "Wrzątek", "Hydro-Cięcie applies Fire+Water Dense Steam on hit.");
    public static CapacitorMod Cryo => new(CapacitorModKind.Cryo, "Krio", "Hydro-Cięcie chills and slows hit targets.");
    public static CapacitorMod HighPressure => new(CapacitorModKind.HighPressure, "Wysokie Ciśnienie", "Hydro-Cięcie bounces off solid walls.");
    public static CapacitorMod OverclockedDrain => new(CapacitorModKind.OverclockedDrain, "Przetaktowany Drenaż", "Volt's Drain Beam deals +40% damage, faster Stagger, and extra MP.");
    public static CapacitorMod ChainArc => new(CapacitorModKind.ChainArc, "Łuk Łańcuchowy", "Volt's Spięcie and Drain arc to an additional nearby target.");
}
