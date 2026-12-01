namespace RegexCrafter.Helpers
{
    public static class CraftStepFactory
    {
        // Rarity checks are anchored to the "Rarity: X" line, otherwise map mods like "more Magic Monsters" match.
        private const string Normal = "\"^rarity: normal\"";
        private const string Magic = "\"^rarity: magic\"";
        private const string Rare = "\"^rarity: rare\"";
        private const string NotMagic = "\"!^rarity: magic\"";
        private const string NotRare = "\"!^rarity: rare\"";

        public static CraftStep ScouringStep => new() { Currency = CurrencyNames.OrbOfScouring, UseCondition = "\"^rarity: (rare|magic)\"", StopUseCondition = Normal };

        public static CraftStep OnlyMagicScouringStep => new() { Currency = CurrencyNames.OrbOfScouring, UseCondition = Magic, StopUseCondition = Normal };

        public static CraftStep ChaosSpamStep => new() { Currency = CurrencyNames.ChaosOrb, UseCondition = Rare, StopUseCondition = NotRare };

        public static CraftStep OnlyRareScouringStep => new() { Currency = CurrencyNames.OrbOfScouring, UseCondition = Rare, StopUseCondition = NotRare };

        public static CraftStep AlterationStep => new() { Currency = CurrencyNames.OrbOfAlteration, UseCondition = Magic, StopUseCondition = NotMagic };

        public static CraftStep AlchemyStep => new() { Currency = CurrencyNames.OrbOfAlchemy, UseCondition = Normal, StopUseCondition = Rare };

        public static CraftStep TransmutationStep => new() { Currency = CurrencyNames.OrbOfTransmutation, UseCondition = Normal, StopUseCondition = Magic };

        public static CraftStep ChiselOfAvariceStep { get; } = new CraftStep
        {
            Currency = CurrencyNames.ChiselOfAvarice,
            UseCondition = "\"!urr.*([2-9].|1..)%\" \"map\"",
            StopUseCondition = "\"!map\" \"urr.*([2-9].|1..)%\"",
            IsOneTimeUse = true
        };

        public static CraftStep ChiselOfDivinationStep { get; } = new CraftStep
        {
            Currency = CurrencyNames.ChiselOfDivination,
            UseCondition = "\"!div.*([2-9].|1..)%\" \"map\"",
            StopUseCondition = "\"!map\" \"div.*([2-9].|1..)%\"",
            IsOneTimeUse = true
        };

        public static CraftStep ChiselOfProcurementStep { get; } = new CraftStep
        {
            Currency = CurrencyNames.ChiselOfProcurement,
            UseCondition = "\"!ty\\).*([2-9].|1..)%\" \"map\"",
            StopUseCondition = "\"!map\" \"ty\\).*([2-9].|1..)%\"",
            IsOneTimeUse = true
        };

        public static CraftStep ChiselOfThreadsStep { get; } = new CraftStep
        {
            Currency = CurrencyNames.ChiselOfThreads,
            UseCondition = "\"!\\(thr.*([2-9].|1..)%\" \"map\"",
            StopUseCondition = "\"!map\" \"\\(thr.*([2-9].|1..)%\"",
            IsOneTimeUse = true
        };

        public static CraftStep ChiselOfProliferationStep { get; } = new CraftStep
        {
            Currency = CurrencyNames.ChiselOfProliferation,
            UseCondition = "\"!ze\\).*([2-9].|1..)%\" \"map\"",
            StopUseCondition = "\"!map\" \"ze\\).*([2-9].|1..)%\"",
            IsOneTimeUse = true
        };
    }
}
