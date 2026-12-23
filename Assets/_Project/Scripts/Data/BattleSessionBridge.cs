#nullable enable
using LimboTales.Core.Citadel;
using LimboTales.Core.Endgame;
using LimboTales.Core.Exploration;
using LimboTales.Core.Localization;
using LimboTales.Core.Progression;
using LimboTales.Core.Squad;

namespace LimboTales.Data
{
    /// <summary>
    /// Scene-persistent session handoff across CitadelScene, ExplorationScene, and BattlePrototype.
    /// Keeps active EconomySimulator, SquadManager, ExplorationRunState, and PendingBattleEncounter intact across SceneManager.LoadScene calls.
    /// </summary>
    public static class BattleSessionBridge
    {
        public static EconomySimulator? ActiveEconomy { get; set; }
        public static SquadManager? ActiveSquad { get; set; }
        public static GraveyardManager? ActiveGraveyard { get; set; }
        public static MarketService? ActiveMarket { get; set; }
        public static InfirmaryService? ActiveInfirmary { get; set; }
        public static TavernService? ActiveTavern { get; set; }
        public static BondManager? ActiveBonds { get; set; }
        public static QuestManager? ActiveQuests { get; set; }
        public static CodexManager? ActiveCodex { get; set; }
        public static EmergencyTransportService? ActiveTransport { get; set; }
        public static ArenaService? ActiveArena { get; set; }
        public static InvasionService? ActiveInvasion { get; set; }
        public static FactionWarService? ActiveFactionWar { get; set; }
        public static NemesisRaidService? ActiveNemesis { get; set; }
        public static int SelectedExpeditionFloor { get; set; } = 1;
        public static int HighestClearedFloor { get; set; }
        public static bool SaveLoadedThisSession { get; set; }
        public static SupplyPresetType SelectedSupplyPreset { get; set; } = SupplyPresetType.Light;
        public static AppLanguage CurrentLanguage { get; set; } = AppLanguage.Ko;
        public static bool LowPowerGraphicsMode { get; set; }
        public static RunResources? PreparedExpeditionResources { get; set; }
        public static ExpeditionPrepConfig? PreparedExpeditionConfig { get; set; }
        public static int SelectedAviciTier { get; set; } = 1;
        public static bool HasChronoCompass { get; set; }
        public static string? LastCitadelBanner { get; set; }

        public static ExplorationRunState? ActiveRun { get; set; }
        public static ExplorationSimulator? ActiveSimulator { get; set; }
        public static PendingBattleEncounter? PendingEncounter { get; set; }
        public static string? ReturnSceneName { get; set; }
        public static string? LastBattleSummary { get; set; }

        public static bool HasPendingBattle => ActiveRun != null && PendingEncounter != null;

        public static void Clear()
        {
            ActiveEconomy = null;
            ActiveSquad = null;
            ActiveGraveyard = null;
            ActiveMarket = null;
            ActiveInfirmary = null;
            ActiveTavern = null;
            ActiveBonds = null;
            ActiveQuests = null;
            ActiveCodex = null;
            ActiveTransport = null;
            ActiveArena = null;
            ActiveInvasion = null;
            ActiveFactionWar = null;
            ActiveNemesis = null;
            SelectedExpeditionFloor = 1;
            HighestClearedFloor = 0;
            SaveLoadedThisSession = false;
            SelectedSupplyPreset = SupplyPresetType.Light;
            CurrentLanguage = AppLanguage.Ko;
            LowPowerGraphicsMode = false;
            PreparedExpeditionResources = null;
            PreparedExpeditionConfig = null;
            SelectedAviciTier = 1;
            HasChronoCompass = false;
            LastCitadelBanner = null;
            ActiveRun = null;
            ActiveSimulator = null;
            PendingEncounter = null;
            ReturnSceneName = null;
            LastBattleSummary = null;
        }
    }
}
