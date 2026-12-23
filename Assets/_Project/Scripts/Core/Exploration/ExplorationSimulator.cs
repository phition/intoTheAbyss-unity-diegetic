#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Data;
using LimboTales.Core.Models;
using LimboTales.Core.Squad;

namespace LimboTales.Core.Exploration
{
    public sealed class ExplorationSimulator
    {
        private readonly PrototypeDataBundle _bundle;
        private readonly IRandomProvider _rng;

        public ExplorationRunState State { get; private set; } = new ExplorationRunState();

        public ExplorationSimulator(PrototypeDataBundle bundle, IRandomProvider? rng = null)
        {
            _bundle = bundle ?? throw new ArgumentNullException(nameof(bundle));
            _rng = rng ?? new SystemRandomProvider();
        }

        public ExplorationRunState StartFloorRun(int floor, List<CombatUnitState> party, RunResources? resources = null)
        {
            var catalog = FloorEncounterCatalog.GetFloor(floor);
            State = new ExplorationRunState
            {
                Floor = catalog.Floor,
                FloorName = catalog.Name,
                Distance = 0,
                MaxDistance = 100,
                TorchPercent = 100,
                DangerPercent = 0,
                StepsTaken = 0,
                BattlesWon = 0,
                BossDefeated = false,
                ActiveAtkBuffPct = 0.0,
                Party = party ?? new List<CombatUnitState>(),
                Resources = resources ?? new RunResources(),
                ActiveEvent = null,
                PendingBattle = null
            };
            return State;
        }

        public ExplorationStepResult AdvanceStep()
        {
            if (State.PendingBattle != null)
            {
                return new ExplorationStepResult
                {
                    NodeType = ExplorationNodeType.Skirmish,
                    Distance = State.Distance,
                    MaxDistance = State.MaxDistance,
                    BannerMessage = "진행 중인 전투가 있습니다.",
                    PendingBattle = State.PendingBattle
                };
            }

            if (State.AtBossPortal)
            {
                return new ExplorationStepResult
                {
                    NodeType = ExplorationNodeType.BossPortal,
                    Distance = State.Distance,
                    MaxDistance = State.MaxDistance,
                    BannerMessage = "보스 차원문 앞에 도달했습니다."
                };
            }

            State.StepsTaken++;
            int gain = _rng.NextInt(16, 23);
            State.Distance = Math.Min(State.MaxDistance, State.Distance + gain);
            State.TorchPercent = Math.Max(0, State.TorchPercent - 8);
            int dangerGain = State.TorchPercent < 30 ? 12 : 7;
            State.DangerPercent = Math.Min(100, State.DangerPercent + dangerGain);

            if (State.StepsTaken % 2 == 0 && State.Resources.Food > 0)
            {
                State.Resources.Food--;
            }

            // Reached Boss Portal
            if (State.Distance >= State.MaxDistance)
            {
                return new ExplorationStepResult
                {
                    NodeType = ExplorationNodeType.BossPortal,
                    Distance = State.Distance,
                    MaxDistance = State.MaxDistance,
                    BannerMessage = $"{State.FloorName} 보스 차원문 발견!"
                };
            }

            double roll = _rng.NextDouble();
            double skirmishThreshold = State.DangerPercent >= 60 ? 0.50 : 0.36;
            if (roll < skirmishThreshold)
            {
                var encounter = FloorEncounterCatalog.BuildSkirmishEncounter(State.Floor, _rng, _bundle);
                State.PendingBattle = encounter;
                return new ExplorationStepResult
                {
                    NodeType = ExplorationNodeType.Skirmish,
                    Distance = State.Distance,
                    MaxDistance = State.MaxDistance,
                    BannerMessage = $"{encounter.EncounterTitle}!",
                    PendingBattle = encounter
                };
            }

            if (roll < skirmishThreshold + 0.34)
            {
                var ev = FloorEncounterCatalog.PickFloorEvent(State.Floor, _rng, _bundle);
                State.ActiveEvent = ev;
                return new ExplorationStepResult
                {
                    NodeType = ExplorationNodeType.Event,
                    Distance = State.Distance,
                    MaxDistance = State.MaxDistance,
                    BannerMessage = ev.Title,
                    TriggeredEvent = ev
                };
            }

            if (roll < skirmishThreshold + 0.50)
            {
                int bonusGold = 45 + State.Floor * 25;
                State.Resources.Gold += bonusGold;
                return new ExplorationStepResult
                {
                    NodeType = ExplorationNodeType.Treasure,
                    Distance = State.Distance,
                    MaxDistance = State.MaxDistance,
                    DeltaGold = bonusGold,
                    BannerMessage = $"보물 상자 발견! +{bonusGold} 골드"
                };
            }

            return new ExplorationStepResult
            {
                NodeType = ExplorationNodeType.Empty,
                Distance = State.Distance,
                MaxDistance = State.MaxDistance,
                BannerMessage = "어두운 회랑을 따라 전진했습니다."
            };
        }

        public ExplorationStepResult ResolveEventOption(string optionId)
        {
            var ev = State.ActiveEvent;
            if (ev == null)
            {
                return new ExplorationStepResult { NodeType = ExplorationNodeType.Empty, Distance = State.Distance, MaxDistance = State.MaxDistance };
            }

            ExplorationEventOptionDef? chosen = null;
            for (int i = 0; i < ev.Options.Count; i++)
            {
                if (string.Equals(ev.Options[i].Id, optionId, StringComparison.OrdinalIgnoreCase))
                {
                    chosen = ev.Options[i];
                    break;
                }
            }
            chosen ??= ev.Options[0];
            State.ActiveEvent = null;

            switch (chosen.Effect)
            {
                case ExplorationOptionEffect.HealPartyPct:
                    HealPartyPercent(chosen.Value, chosen.Value * 0.6);
                    break;
                case ExplorationOptionEffect.RestoreMpPct:
                    RestorePartyMpPercent(chosen.Value);
                    break;
                case ExplorationOptionEffect.GainGold:
                    State.Resources.Gold += (int)Math.Round(chosen.Value);
                    break;
                case ExplorationOptionEffect.GainSupplies:
                    int count = Math.Max(1, (int)Math.Round(chosen.Value));
                    State.Resources.Food += count;
                    State.Resources.Torches += 1;
                    State.Resources.Potions += 1;
                    break;
                case ExplorationOptionEffect.RestoreTorch:
                    State.TorchPercent = Math.Min(100, State.TorchPercent + (int)Math.Round(chosen.Value));
                    break;
                case ExplorationOptionEffect.BuffAtkPct:
                    State.ActiveAtkBuffPct += chosen.Value;
                    break;
                case ExplorationOptionEffect.TriggerAmbush:
                    var enc = FloorEncounterCatalog.BuildSkirmishEncounter(State.Floor, _rng, _bundle);
                    enc.EncounterTitle = $"{ev.Title} 기습전";
                    State.PendingBattle = enc;
                    return new ExplorationStepResult
                    {
                        NodeType = ExplorationNodeType.Skirmish,
                        Distance = State.Distance,
                        MaxDistance = State.MaxDistance,
                        BannerMessage = chosen.ResultText,
                        PendingBattle = enc
                    };
            }

            return new ExplorationStepResult
            {
                NodeType = ExplorationNodeType.Empty,
                Distance = State.Distance,
                MaxDistance = State.MaxDistance,
                BannerMessage = chosen.ResultText
            };
        }

        public bool UseTorch()
        {
            if (State.Resources.Torches <= 0 || State.TorchPercent >= 100) return false;
            State.Resources.Torches--;
            State.TorchPercent = Math.Min(100, State.TorchPercent + 40);
            return true;
        }

        public bool UsePotion()
        {
            if (State.Resources.Potions <= 0) return false;
            bool anyHurt = false;
            for (int i = 0; i < State.Party.Count; i++)
            {
                if (State.Party[i].CurrentHp < State.Party[i].MaxHp) { anyHurt = true; break; }
            }
            if (!anyHurt) return false;

            State.Resources.Potions--;
            HealPartyPercent(0.35, 0.20);
            return true;
        }

        public bool UseCamp()
        {
            if (State.Resources.CampKits <= 0) return false;
            State.Resources.CampKits--;
            HealPartyPercent(0.55, 0.55);
            State.TorchPercent = Math.Min(100, State.TorchPercent + 35);
            State.DangerPercent = Math.Max(0, State.DangerPercent - 20);
            return true;
        }

        public PendingBattleEncounter EnterBossPortal(bool overcharged)
        {
            var bossEnc = FloorEncounterCatalog.BuildBossEncounter(State.Floor, overcharged, _bundle);
            State.PendingBattle = bossEnc;
            return bossEnc;
        }

        public string ApplyBattleResult(BattleOutcome outcome, IReadOnlyList<CombatUnitState> postBattleHeroes)
        {
            // Persist post-battle HP & MP back to the run party (resetting temporary battle statuses)
            for (int i = 0; i < State.Party.Count && i < postBattleHeroes.Count; i++)
            {
                var src = postBattleHeroes[i];
                var dst = State.Party[i];
                dst.CurrentHp = (outcome == BattleOutcome.Victory || outcome == BattleOutcome.Fled)
                    ? Math.Max(src.IsInDeathsDoor ? 1 : (outcome == BattleOutcome.Victory ? 1 : 0), Math.Min(dst.MaxHp, src.CurrentHp))
                    : Math.Max(0, Math.Min(dst.MaxHp, src.CurrentHp));
                dst.CurrentMp = Math.Max(0, Math.Min(dst.MaxMp, src.CurrentMp));
                dst.IsDead = dst.CurrentHp <= 0;
                dst.IsPermanentlyDead = false;
                dst.DeathCountdown = null;
                dst.StatusEffects.Clear();
                dst.SkillCooldowns.Clear();
            }

            var enc = State.PendingBattle;
            State.PendingBattle = null;

            if (outcome == BattleOutcome.Victory && enc != null)
            {
                State.BattlesWon++;
                State.Resources.Gold += enc.RewardGold;
                State.Resources.Ether += enc.RewardEther;
                State.Resources.Wood += enc.RewardWood;
                State.Resources.Stone += enc.RewardStone;
                if (enc.IsBoss) State.BossDefeated = true;
                return $"{enc.EncounterTitle} 승리! (+{enc.RewardGold}G, +{enc.RewardEther} 에테르)";
            }

            if (outcome == BattleOutcome.Fled)
            {
                return "전투에서 성공적으로 이탈했습니다.";
            }

            return "전투에서 철수했습니다.";
        }

        private void HealPartyPercent(double hpPct, double mpPct)
        {
            for (int i = 0; i < State.Party.Count; i++)
            {
                var h = State.Party[i];
                if (h.CurrentHp <= 0) h.CurrentHp = 1;
                h.CurrentHp = Math.Min(h.MaxHp, h.CurrentHp + (int)Math.Round(h.MaxHp * hpPct));
                h.CurrentMp = Math.Min(h.MaxMp, h.CurrentMp + (int)Math.Round(h.MaxMp * mpPct));
            }
        }

        private void RestorePartyMpPercent(double mpPct)
        {
            for (int i = 0; i < State.Party.Count; i++)
            {
                var h = State.Party[i];
                h.CurrentMp = Math.Min(h.MaxMp, h.CurrentMp + (int)Math.Round(h.MaxMp * mpPct));
            }
        }

        // =====================================================================
        // Canonical Legacy-Bible Exploration Mechanics (Phase 2)
        // =====================================================================

        /// <summary>30 boss milestones across 11F Avici (1..10,000).</summary>
        public static readonly int[] AviciBossMilestones =
        {
            350, 700, 1000, 1350, 1700, 2000, 2350, 2700, 3000,
            3350, 3700, 4000, 4350, 4700, 5000, 5350, 5700, 6000,
            6350, 6700, 7000, 7350, 7700, 8000, 8350, 8700, 9000,
            9350, 9700, 10000
        };

        public static int GetCanonicalMaxDanger(int floor) => floor >= 11 ? 10_000 : (100 + Math.Max(0, floor - 1) * 30);

        public static int GetAviciStartDangerForTier(int tier) => (Math.Clamp(tier, 1, 10) - 1) * 1000 + 1;

        public ExplorationRunState StartCanonicalRun(
            int floor,
            List<CombatUnitState> party,
            ExpeditionPrepConfig prep,
            int aviciEntryTier = 1)
        {
            int clampedFloor = Math.Clamp(floor, 1, 11);
            var catalog = FloorEncounterCatalog.GetFloor(Math.Min(clampedFloor, FloorEncounterCatalog.MaxFloor));
            int maxDanger = GetCanonicalMaxDanger(clampedFloor);
            int startDanger = clampedFloor >= 11 ? GetAviciStartDangerForTier(aviciEntryTier) : 0;

            State = new ExplorationRunState
            {
                Floor = clampedFloor,
                FloorName = clampedFloor >= 11 ? "11F 무간도" : catalog.Name,
                Distance = 0,
                MaxDistance = maxDanger,
                TorchTurns = 0,
                IsEtherTorchActive = false,
                TorchPercent = 0,
                DangerValue = startDanger,
                MaxDanger = maxDanger,
                DangerPercent = (int)Math.Round(startDanger * 100.0 / Math.Max(1, maxDanger)),
                CampCooldown = 0,
                EscapeCooldown = 0,
                AviciEntryTier = Math.Clamp(aviciEntryTier, 1, 10),
                BagOption = prep.BagOption,
                Party = party ?? new List<CombatUnitState>(),
                Resources = new RunResources()
            };

            State.Bag.ConfigureForBagOption(prep.BagOption);
            State.Bag.Slots.Clear();
            State.Bag.PendingOverflowLoot.Clear();

            int supStack = State.Bag.IsWagonStack99 ? 99 : 20;
            int foodStack = State.Bag.IsWagonStack99 ? 99 : 3;
            foreach (string baseId in SupplyItemId.AllBase)
            {
                int qty = prep.GetSupplyCount(baseId);
                if (qty <= 0) continue;
                string itemKey = prep.UseEnhancedSupplies ? SupplyItemId.GetEnhancedVariant(baseId) : baseId;
                int cap = baseId == SupplyItemId.DungeonFood ? foodStack : supStack;
                State.Bag.AddItem(itemKey, qty, "supply", cap, 10, SupplyItemId.GetDisplayName(itemKey));
            }

            State.ActiveCatalysts.Clear();
            for (int i = 0; i < prep.SelectedCatalysts.Count && i < ExpeditionPrepConfig.MaxCatalysts; i++)
            {
                State.ActiveCatalysts.Add(prep.SelectedCatalysts[i]);
            }

            // Initialize Avici next boss milestone index
            State.AviciNextMilestoneIndex = 0;
            if (clampedFloor >= 11)
            {
                while (State.AviciNextMilestoneIndex < AviciBossMilestones.Length &&
                       AviciBossMilestones[State.AviciNextMilestoneIndex] <= startDanger)
                {
                    State.AviciNextMilestoneIndex++;
                }
            }

            return State;
        }

        public bool UseTorchCanonical(bool preferEtherTorch = true)
        {
            if (preferEtherTorch && State.Bag.TryConsume(SupplyItemId.EnhancedTorch, 1))
            {
                State.TorchTurns += 3;
                State.IsEtherTorchActive = true;
                State.TorchPercent = 100;
                return true;
            }
            if (State.Bag.TryConsume(SupplyItemId.Torch, 1))
            {
                State.TorchTurns += 3;
                State.IsEtherTorchActive = false;
                State.TorchPercent = 66;
                return true;
            }
            if (State.Bag.TryConsume(SupplyItemId.EnhancedTorch, 1))
            {
                State.TorchTurns += 3;
                State.IsEtherTorchActive = true;
                State.TorchPercent = 100;
                return true;
            }
            return false;
        }

        public int GetCurrentTorchDangerStep()
        {
            if (State.TorchTurns <= 0) return 8;
            return State.IsEtherTorchActive ? 32 : 16;
        }

        public ExplorationStepResult AdvanceStepCanonical(BondManager? bonds = null)
        {
            State.LastTrap = null;
            State.StepsTaken++;
            if (State.CampCooldown > 0) State.CampCooldown--;
            if (State.EscapeCooldown > 0) State.EscapeCooldown--;

            int dangerGain = GetCurrentTorchDangerStep();
            State.DangerValue = Math.Min(State.MaxDanger, State.DangerValue + dangerGain);
            State.Distance = State.DangerValue;
            State.DangerPercent = (int)Math.Clamp(Math.Round(State.DangerValue * 100.0 / Math.Max(1, State.MaxDanger)), 0, 100);

            if (State.TorchTurns > 0)
            {
                State.TorchTurns--;
                if (State.TorchTurns <= 0)
                {
                    State.IsEtherTorchActive = false;
                    State.TorchPercent = 0;
                }
                else
                {
                    State.TorchPercent = State.IsEtherTorchActive ? 100 : 66;
                }
            }

            // Non-lethal exploration status ticks (max(1, hp - dot))
            TickExplorationStatusesNonLethal();

            // Danger band bond friction
            var band = State.CurrentDangerBand;
            if (bonds != null && State.Party.Count >= 2)
            {
                bool friction = band == DangerBand.High || (band == DangerBand.Mid && _rng.NextDouble() < 0.35);
                if (friction)
                {
                    for (int i = 0; i < State.Party.Count; i++)
                    {
                        for (int j = i + 1; j < State.Party.Count; j++)
                        {
                            bonds.AddBondCanonical(State.Party[i].Id, State.Party[j].Id, -1);
                        }
                    }
                }
            }

            // Compass catalyst: 10% fixed portal spawn
            if (State.ActiveCatalysts.Contains(CatalystType.Compass) && _rng.NextDouble() < 0.10)
            {
                return new ExplorationStepResult
                {
                    NodeType = ExplorationNodeType.BossPortal,
                    Distance = State.DangerValue,
                    MaxDistance = State.MaxDanger,
                    BannerMessage = "차원의 나침반 공명! 포탈 출현!"
                };
            }

            // 11F Avici 30-boss milestone or 1..10F 100% critical boss
            bool hitAviciMilestone = State.Floor >= 11 &&
                State.AviciNextMilestoneIndex < AviciBossMilestones.Length &&
                State.DangerValue >= AviciBossMilestones[State.AviciNextMilestoneIndex];
            if (hitAviciMilestone)
            {
                State.AviciNextMilestoneIndex++;
                return new ExplorationStepResult
                {
                    NodeType = ExplorationNodeType.BossPortal,
                    Distance = State.DangerValue,
                    MaxDistance = State.MaxDanger,
                    BannerMessage = $"무간도 수호자 조우! (위험도 {State.DangerValue})"
                };
            }
            if (State.DangerValue >= State.MaxDanger)
            {
                return new ExplorationStepResult
                {
                    NodeType = ExplorationNodeType.BossPortal,
                    Distance = State.DangerValue,
                    MaxDistance = State.MaxDanger,
                    BannerMessage = $"{State.FloorName} 보스 조우!"
                };
            }

            // Band encounter probabilities modified by torch & blood_contract
            double monsterPct = band switch { DangerBand.High => 50, DangerBand.Mid => 33, _ => 25 };
            double eventPct = band switch { DangerBand.High => 25, DangerBand.Mid => 33, _ => 25 };
            if (State.ActiveCatalysts.Contains(CatalystType.BloodContract)) monsterPct += 10;
            if (State.TorchTurns > 0)
            {
                double shift = State.IsEtherTorchActive ? 20 : 10;
                monsterPct = Math.Max(State.IsEtherTorchActive ? 5 : 10, monsterPct - shift);
                eventPct += shift;
            }

            double roll = _rng.NextDouble() * 100.0;
            if (roll < monsterPct)
            {
                var enc = FloorEncounterCatalog.BuildSkirmishEncounter(Math.Min(State.Floor, FloorEncounterCatalog.MaxFloor), _rng, _bundle);
                State.PendingBattle = enc;
                return new ExplorationStepResult
                {
                    NodeType = ExplorationNodeType.Skirmish,
                    Distance = State.DangerValue,
                    MaxDistance = State.MaxDanger,
                    BannerMessage = enc.EncounterTitle,
                    PendingBattle = enc
                };
            }

            if (roll < monsterPct + eventPct)
            {
                // Trap check: clamp(round(6 + ratio*24), 6, 30)%
                double trapChance = Math.Clamp(Math.Round(6.0 + State.DangerRatio * 24.0), 6.0, 30.0);
                if (_rng.NextDouble() * 100.0 < trapChance)
                {
                    var trap = TriggerRandomTrap();
                    State.LastTrap = trap;
                    return new ExplorationStepResult
                    {
                        NodeType = ExplorationNodeType.Event,
                        Distance = State.DangerValue,
                        MaxDistance = State.MaxDanger,
                        BannerMessage = trap.Evaded ? $"함정 회피: {trap.Label}" : $"함정 발동: {trap.Label}"
                    };
                }

                var ev = FloorEncounterCatalog.PickFloorEvent(Math.Min(State.Floor, FloorEncounterCatalog.MaxFloor), _rng, _bundle);
                State.ActiveEvent = ev;
                return new ExplorationStepResult
                {
                    NodeType = ExplorationNodeType.Event,
                    Distance = State.DangerValue,
                    MaxDistance = State.MaxDanger,
                    BannerMessage = ev.Title,
                    TriggeredEvent = ev
                };
            }

            return new ExplorationStepResult
            {
                NodeType = ExplorationNodeType.Empty,
                Distance = State.DangerValue,
                MaxDistance = State.MaxDanger,
                BannerMessage = $"전진 (+{dangerGain} 위험도)"
            };
        }

        public TrapResolutionResult TriggerRandomTrap()
        {
            var trapType = (DungeonTrapType)_rng.NextInt(0, 5);
            var (label, status, turns, mag) = trapType switch
            {
                DungeonTrapType.Spike => ("가시 함정", StatusEffectType.Bleed, 3, 0.07),
                DungeonTrapType.PoisonGas => ("독가스 함정", StatusEffectType.Poison, 3, 0.14),
                DungeonTrapType.Flame => ("화염 함정", StatusEffectType.Burn, 3, 0.08),
                DungeonTrapType.Frost => ("냉기 함정", StatusEffectType.Freeze, 2, 0.04),
                _ => ("낙석 함정", StatusEffectType.Stun, 1, 0.0)
            };

            double avgLuck = 0;
            for (int i = 0; i < State.Party.Count; i++) avgLuck += State.Party[i].BaseLuck;
            if (State.Party.Count > 0) avgLuck /= State.Party.Count;

            double evadeChance = Math.Clamp(Math.Round(30.0 + avgLuck * 1.5), 25.0, 70.0);
            bool evaded = _rng.NextDouble() * 100.0 < evadeChance;
            if (!evaded)
            {
                for (int i = 0; i < State.Party.Count; i++)
                {
                    if (State.Party[i].CurrentHp <= 0) continue;
                    StatusEffectHelper.ApplyStatusEffect(State.Party[i].StatusEffects, new StatusEffectState
                    {
                        Type = status,
                        TurnsLeft = turns,
                        TotalTurns = turns,
                        Magnitude = mag,
                        Source = label
                    });
                }
            }

            return new TrapResolutionResult
            {
                TrapType = trapType,
                Label = label,
                Evaded = evaded,
                AppliedStatus = status,
                DurationTurns = turns
            };
        }

        public double CalculateCampAmbushRate(bool isEnhancedFood)
        {
            double baseRate = (State.DangerPercent >= 50 ? 0.45 : 0.30) -
                (State.TorchTurns > 0 ? (State.IsEtherTorchActive ? 0.20 : 0.10) : 0.0);
            return Math.Max(0.05, baseRate * (isEnhancedFood ? 0.5 : 1.0));
        }

        public CampCanonicalResult UseCampCanonical(
            BondManager? bonds = null,
            IReadOnlyList<CampBanterTemplate>? banters = null,
            IReadOnlyList<RosterHeroState>? roster = null)
        {
            if (State.CampCooldown > 0)
            {
                return new CampCanonicalResult { Success = false, Summary = $"야영 쿨다운 {State.CampCooldown}걸음" };
            }

            bool usedEnhFood = State.Bag.TryConsume(SupplyItemId.EnhancedFood, 1);
            bool usedFood = usedEnhFood || State.Bag.TryConsume(SupplyItemId.DungeonFood, 1);
            if (!usedFood)
            {
                return new CampCanonicalResult { Success = false, Summary = "던전 식량 부족" };
            }

            State.CampCooldown = 3;
            double ambushRate = CalculateCampAmbushRate(usedEnhFood);
            bool ambushed = _rng.NextDouble() < ambushRate;

            if (ambushed)
            {
                double heal = usedEnhFood ? 0.25 : 0.15;
                double dmgPct = usedEnhFood ? 0.08 : 0.12;
                HealPartyPercent(heal, heal);
                for (int i = 0; i < State.Party.Count; i++)
                {
                    var h = State.Party[i];
                    if (h.CurrentHp <= 0) continue;
                    int dmg = Math.Max(1, (int)Math.Round(h.MaxHp * dmgPct));
                    h.CurrentHp = Math.Max(1, h.CurrentHp - dmg);
                }
                State.DangerValue = Math.Min(State.MaxDanger, State.DangerValue + (usedEnhFood ? 5 : 10));
                State.DangerPercent = (int)Math.Clamp(Math.Round(State.DangerValue * 100.0 / Math.Max(1, State.MaxDanger)), 0, 100);
            }
            else
            {
                double heal = usedEnhFood ? 0.45 : 0.35;
                HealPartyPercent(heal, heal);
            }

            bool usedEnhBandage = State.Bag.TryConsume(SupplyItemId.EnhancedBandage, 1);
            bool usedBandage = usedEnhBandage || State.Bag.TryConsume(SupplyItemId.Bandage, 1);
            if (usedBandage)
            {
                for (int i = 0; i < State.Party.Count; i++)
                {
                    StatusEffectHelper.RemoveAllHarmful(State.Party[i].StatusEffects);
                    if (usedEnhBandage)
                    {
                        StatusEffectHelper.ApplyStatusEffect(State.Party[i].StatusEffects, new StatusEffectState
                        {
                            Type = StatusEffectType.Immunity,
                            TurnsLeft = 3,
                            TotalTurns = 3,
                            Magnitude = 1.0,
                            Source = "성유 붕대"
                        });
                    }
                }
            }

            CampBanterResult? banterRes = null;
            if (bonds != null && banters != null && banters.Count > 0 && roster != null && roster.Count >= 2)
            {
                banterRes = bonds.TriggerCampBanter(roster, banters, _rng);
            }

            return new CampCanonicalResult
            {
                Success = true,
                WasAmbushed = ambushed,
                UsedEnhancedFood = usedEnhFood,
                UsedBandage = usedBandage,
                UsedEnhancedBandage = usedEnhBandage,
                AmbushRate = ambushRate,
                Banter = banterRes,
                Summary = ambushed ? "야영 기습 발생!" : (usedEnhFood ? "안전 야영 (도시락 +45%)" : "안전 야영 (+35%)")
            };
        }

        public ReturnEscapeResult ExecuteReturnOrEscapeCanonical(
            bool atPortal,
            bool useEmergencyEscape,
            LimboTales.Core.Citadel.EconomySimulator econ,
            bool? forcedEscapeSuccess = null)
        {
            var res = new ReturnEscapeResult();
            if (atPortal || State.Bag.TryConsume(SupplyItemId.EnhancedRiftAnchor, 1))
            {
                State.Bag.SettleReturnToCitadel(econ, out int burned, out int returned);
                res.Escaped = true;
                res.BurnedSuppliesCount = burned;
                res.ReturnedSuppliesCount = returned;
                res.Summary = "안전 귀환 (손실 0%)";
                return res;
            }

            if (State.Bag.TryConsume(SupplyItemId.RiftAnchor, 1))
            {
                double lossProb = State.DangerPercent >= 50 ? 0.55 : 0.35;
                if (State.Bag.Slots.Count > 2 && _rng.NextDouble() < lossProb)
                {
                    int idx = _rng.NextInt(0, State.Bag.Slots.Count);
                    State.Bag.Slots.RemoveAt(idx);
                    res.LostSlotsCount = 1;
                }
                State.Bag.SettleReturnToCitadel(econ, out int burned, out int returned);
                res.Escaped = true;
                res.BurnedSuppliesCount = burned;
                res.ReturnedSuppliesCount = returned;
                res.Summary = res.LostSlotsCount > 0 ? "닻 귀환 (1슬롯 손실)" : "닻 귀환 완료";
                return res;
            }

            if (useEmergencyEscape)
            {
                State.EscapeCooldown = 1;
                bool success = forcedEscapeSuccess ?? (_rng.NextDouble() < 0.30);
                if (!success)
                {
                    for (int i = 0; i < State.Party.Count; i++)
                    {
                        var h = State.Party[i];
                        if (h.CurrentHp <= 0) continue;
                        h.CurrentHp = Math.Max(1, (int)Math.Round(h.CurrentHp * 0.90));
                    }
                    res.TriggeredChase = true;
                    res.Summary = "탈출 실패! -10% HP & 추격전";
                    return res;
                }

                // 80% destruction on non-torch/non-food slots
                for (int i = State.Bag.Slots.Count - 1; i >= 0; i--)
                {
                    var s = State.Bag.Slots[i];
                    if (SupplyItemId.IsBurnedOnReturn(s.Key)) continue;
                    if (s.Quantity <= 1)
                    {
                        if (_rng.NextDouble() >= 0.20)
                        {
                            State.Bag.Slots.RemoveAt(i);
                            res.LostSlotsCount++;
                        }
                    }
                    else
                    {
                        int keep = Math.Max(0, (int)Math.Floor(s.Quantity * 0.20));
                        res.LostSlotsCount += s.Quantity - keep;
                        if (keep <= 0) State.Bag.Slots.RemoveAt(i);
                        else s.Quantity = keep;
                    }
                }
                State.Bag.SettleReturnToCitadel(econ, out int burned, out int returned);
                res.Escaped = true;
                res.BurnedSuppliesCount = burned;
                res.ReturnedSuppliesCount = returned;
                res.Summary = "긴급 탈출 성공 (비식량 80% 손실)";
                return res;
            }

            res.Summary = "귀환 수단 없음";
            return res;
        }

        private void TickExplorationStatusesNonLethal()
        {
            for (int i = 0; i < State.Party.Count; i++)
            {
                var h = State.Party[i];
                if (h.CurrentHp <= 0) continue;
                for (int s = h.StatusEffects.Count - 1; s >= 0; s--)
                {
                    var st = h.StatusEffects[s];
                    double pct = st.Type switch
                    {
                        StatusEffectType.Freeze => -0.04,
                        StatusEffectType.Bleed => -0.07,
                        StatusEffectType.Poison => -0.14,
                        StatusEffectType.Burn => -0.08,
                        StatusEffectType.Regen => 0.08,
                        _ => 0.0
                    };
                    if (pct < 0)
                    {
                        int dmg = Math.Max(1, (int)Math.Round(h.MaxHp * (-pct)));
                        h.CurrentHp = Math.Max(1, h.CurrentHp - dmg);
                    }
                    else if (pct > 0)
                    {
                        int heal = Math.Max(1, (int)Math.Round(h.MaxHp * pct));
                        h.CurrentHp = Math.Min(h.MaxHp, h.CurrentHp + heal);
                    }
                    st.TurnsLeft--;
                    if (st.TurnsLeft <= 0) h.StatusEffects.RemoveAt(s);
                }
            }
        }
    }
}
