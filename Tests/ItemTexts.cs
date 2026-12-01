namespace RegexCrafter.Tests;

/// <summary>Clipboard texts (Ctrl+C) of real items.</summary>
public static class ItemTexts
{
    public const string BlightThread = """
        Item Class: Map Fragments
        Rarity: Normal
        Blight Thread
        --------
        Stack Size: 3/100
        --------
        Threads a Blight Encounter into an Area
        --------
        Can be used in a personal Map Device to add content to a Map.
        """;

    public const string ChiselOfThreads = """
        Item Class: Stackable Currency
        Rarity: Currency
        Maven's Chisel of Threads
        --------
        Stack Size: 3/20
        --------
        Improves the quality of a map enhancing Threads found
        Replaces other quality types
        --------
        Right click this item then left click a map to apply it. The maximum quality is 20%.
        Shift click to unstack.
        """;

    /// <summary>Rare T8 map with 20% Threads quality.</summary>
    public const string RareMapThreads20 = """
        Item Class: Maps
        Rarity: Rare
        Cruel Gambit
        Map (Tier 8)
        --------
        Atlas Drops: +65% (augmented)
        Item Rarity: +39% (augmented)
        Monster Pack Size: +25% (augmented)
        More Threads: +50% (augmented)
        Quality (Threads): +20% (augmented)
        --------
        Item Level: 76
        --------
        Monster Level: 75
        --------
        { Prefix Modifier "Titan's" (Tier: 1) — Life }
        Unique Boss has 30% increased Life
        Unique Boss has 55% increased Area of Effect
        { Prefix Modifier "Impervious" (Tier: 1) — Physical, Chaos, Attack, Ailment }
        Monsters have a 35% chance to avoid Poison, Impale, and Bleeding
        { Prefix Modifier "Impaling" (Tier: 1) }
        Monsters' Attacks have 40% chance to Impale on Hit
        { Suffix Modifier "of Miring" (Tier: 1) — Attack }
        Monsters have 40% increased Accuracy Rating
        Players have -15% to amount of Suppressed Spell Damage Prevented
        { Suffix Modifier "of Imprecision" (Tier: 1) }
        Players have 20% less Accuracy Rating
        --------
        Travel to a Map of this tier or lower by using this in a personal Map Device. Maps can only be used once.
        """;

    /// <summary>Same map with only 10% quality: chisel should still be used.</summary>
    public static readonly string RareMapThreads10 = RareMapThreads20.Replace("Quality (Threads): +20%", "Quality (Threads): +10%");

    /// <summary>Rare map whose mod mentions "Magic Monsters": must not be treated as a magic map.</summary>
    public static readonly string RareMapWithMagicMonstersMod =
        RareMapThreads20.Replace("Players have 20% less Accuracy Rating", "Area has 25% more Magic Monsters");

    public static readonly string MagicMap = RareMapThreads20.Replace("Rarity: Rare", "Rarity: Magic");
    public static readonly string NormalMap = RareMapThreads20.Replace("Rarity: Rare", "Rarity: Normal");
    public static readonly string CorruptedMap = RareMapThreads20 + "\n--------\nCorrupted";
}
