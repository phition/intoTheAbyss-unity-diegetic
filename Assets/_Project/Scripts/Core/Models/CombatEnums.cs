namespace LimboTales.Core.Models
{
    public enum PositionSlot
    {
        Front = 0,
        Mid = 1,
        Back = 2
    }

    public enum UnitSide
    {
        Hero = 0,
        Enemy = 1
    }

    public enum CharacterClassRole
    {
        Tank,
        DealerPhy,
        DealerMag,
        Healer,
        Gunner,
        Berserker
    }

    public enum MonsterType
    {
        Normal,
        Elite,
        Boss
    }

    public enum MonsterFaction
    {
        Beast,
        Construct,
        Undead,
        Corrupted,
        Cultist,
        Demon
    }

    public enum TargetType
    {
        SingleEnemy,
        AllEnemies,
        SingleAlly,
        AllAllies,
        Self
    }

    public enum SkillEffectType
    {
        Damage,
        Heal,
        Shield,
        Buff,
        BuffAtk,
        BuffDef,
        Debuff,
        DebuffAtk,
        DebuffDef,
        Stun,
        Bleed,
        Poison,
        Burn,
        Freeze,
        Regen,
        Blind,
        Drain,
        Cleanse
    }

    public enum MagicSchool
    {
        None = 0,
        Elemental = 1,
        Dark = 2,
        Holy = 3
    }

    public enum ElementalSubtype
    {
        None = 0,
        Fire = 1,
        Ice = 2,
        Lightning = 3,
        Earth = 4
    }

    public enum StatusEffectType
    {
        Bleed,
        Poison,
        Burn,
        Freeze,
        Frostbite,
        Stun,
        DebuffAtk,
        DebuffDef,
        Shield,
        BuffAtk,
        BuffDef,
        BuffHit,
        Buff,
        Debuff,
        Regen,
        Blind,
        Riposte,
        Immunity,
        BuffDrain,
        Stealth
    }

    public enum FeverBadgeType
    {
        Assist,
        Extra,
        Crit,
        Guard,
        Heal,
        Counter,
        Break,
        Evade
    }

    public enum FeverAffinity
    {
        Neutral,
        Burst,
        Guard,
        Trick,
        Joker
    }

    public enum PositionSpecialization
    {
        None = 0,
        Front = 1,
        Back = 2,
        Any = 3
    }

    public enum DisruptPositionType
    {
        None = 0,
        Knockback = 1,
        Pull = 2,
        Shuffle = 3
    }

    public enum CombatEventType
    {
        BattleStarted,
        RoundStarted,
        TurnStarted,
        TurnSkipped,
        StatusTick,
        StatusApplied,
        ActionMissed,
        ActionEvaded,
        SkillExecuted,
        DamageDealt,
        HealApplied,
        ShieldApplied,
        ComboDetonated,
        AssistTriggered,
        FeverBadgeAdded,
        FeverTriggered,
        BossChargingStarted,
        BossChargingBroken,
        BossChargingReleased,
        BossPhase2Enraged,
        HeroEnteredDeathsDoor,
        HeroRevived,
        UnitDied,
        BattleEnded,
        FleeSucceeded,
        FleeFailed,
        EnemyComboDetonated
    }

    public enum BattleOutcome
    {
        Ongoing = 0,
        Victory = 1,
        Defeat = 2,
        Fled = 3
    }
}
