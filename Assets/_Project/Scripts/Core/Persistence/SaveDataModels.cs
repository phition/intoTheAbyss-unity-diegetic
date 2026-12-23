#nullable enable
using System.Collections.Generic;
using LimboTales.Core.Models;

namespace LimboTales.Core.Persistence
{
    public sealed class SavedBuildingEntry
    {
        public string Id { get; set; } = string.Empty;
        public int Level { get; set; }
        public bool Unlocked { get; set; }
    }

    public sealed class SavedHeroEntry
    {
        public string HeroId { get; set; } = string.Empty;
        public string ClassId { get; set; } = string.Empty;
        public int Level { get; set; } = 1;
        public int PartySlotIndex { get; set; } = -1;
        public PositionSlot Position { get; set; } = PositionSlot.Front;
        public string EquippedWeaponId { get; set; } = string.Empty;
        public string EquippedArmorId { get; set; } = string.Empty;
        public string EquippedAccessoryId { get; set; } = string.Empty;
        public List<string> LearnedSkillBookIds { get; } = new List<string>();
    }

    public sealed class SavedMemorialEntry
    {
        public string MemorialId { get; set; } = string.Empty;
        public string HeroName { get; set; } = string.Empty;
        public string ClassId { get; set; } = string.Empty;
        public string Grade { get; set; } = "rookie";
        public int Level { get; set; } = 1;
        public int FloorFallen { get; set; } = 1;
        public string BlessingId { get; set; } = string.Empty;
        public int OfferingEtherCost { get; set; } = 30;
        public double GradeMult { get; set; } = 1.0;
        public bool IsBlessed { get; set; }
    }

    public sealed class GameSaveData
    {
        public int Version { get; set; } = 1;
        public int SelectedExpeditionFloor { get; set; } = 1;
        public int HighestClearedFloor { get; set; }
        public long SavedUnixSeconds { get; set; }
        public int SupplyPreset { get; set; }
        public string LanguageCode { get; set; } = "KO";

        public int Gold { get; set; }
        public int Wood { get; set; }
        public int Stone { get; set; }
        public int Iron { get; set; }
        public int Ether { get; set; }
        public bool BonfireWarmthActive { get; set; } = true;
        public int BonfireWarmthStacks { get; set; } = 1;

        public List<SavedBuildingEntry> Buildings { get; } = new List<SavedBuildingEntry>();
        public List<SavedHeroEntry> Roster { get; } = new List<SavedHeroEntry>();
        public List<string> OwnedSkillBookIds { get; } = new List<string>();
        public List<SavedMemorialEntry> Memorials { get; } = new List<SavedMemorialEntry>();
    }
}
