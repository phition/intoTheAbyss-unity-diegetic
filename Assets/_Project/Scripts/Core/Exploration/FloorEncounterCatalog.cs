#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Data;
using LimboTales.Core.Models;

namespace LimboTales.Core.Exploration
{
    public sealed class FloorCatalogEntry
    {
        public int Floor { get; set; }
        public string Name { get; set; } = string.Empty;
        public string BossId { get; set; } = string.Empty;
        public string[] NormalMonsterPool { get; set; } = Array.Empty<string>();
        public string[] EscortMonsterIds { get; set; } = Array.Empty<string>();
        public int BaseGoldReward { get; set; }
        public int BaseEtherReward { get; set; }
    }

    public static class FloorEncounterCatalog
    {
        public const int MaxFloor = 11;

        private static readonly FloorCatalogEntry[] Floors =
        {
            new FloorCatalogEntry
            {
                Floor = 1,
                Name = "1F 침묵의 회랑",
                BossId = "boss_floor_1",
                NormalMonsterPool = new[] { "monster_cave_bat", "monster_stalker", "monster_rot_slime" },
                EscortMonsterIds = new[] { "monster_cave_bat", "monster_stalker" },
                BaseGoldReward = 140,
                BaseEtherReward = 6
            },
            new FloorCatalogEntry
            {
                Floor = 2,
                Name = "2F 망자의 납골당",
                BossId = "boss_floor_2",
                NormalMonsterPool = new[] { "monster_cursed_revenant", "monster_shadow_imp", "monster_tomb_banshee" },
                EscortMonsterIds = new[] { "monster_cursed_revenant", "monster_shadow_imp" },
                BaseGoldReward = 220,
                BaseEtherReward = 10
            },
            new FloorCatalogEntry
            {
                Floor = 3,
                Name = "3F 에테르 동굴",
                BossId = "boss_floor_3",
                NormalMonsterPool = new[] { "monster_iron_golem", "monster_crypt_ghoul", "monster_crypt_necromancer" },
                EscortMonsterIds = new[] { "monster_iron_golem", "monster_crypt_ghoul" },
                BaseGoldReward = 320,
                BaseEtherReward = 15
            },
            new FloorCatalogEntry
            {
                Floor = 4,
                Name = "4F 균열의 회랑",
                BossId = "boss_floor_4",
                NormalMonsterPool = new[] { "monster_crystal_scorpion", "monster_mana_gargoyle", "monster_aether_basilisk" },
                EscortMonsterIds = new[] { "monster_crystal_scorpion", "monster_mana_gargoyle" },
                BaseGoldReward = 440,
                BaseEtherReward = 22
            },
            new FloorCatalogEntry
            {
                Floor = 5,
                Name = "5F 심연의 근원",
                BossId = "monster_void_overlord",
                NormalMonsterPool = new[] { "monster_dread_knight", "monster_stalker", "monster_rift_stalker" },
                EscortMonsterIds = new[] { "monster_dread_knight", "monster_stalker" },
                BaseGoldReward = 680,
                BaseEtherReward = 35
            },
            new FloorCatalogEntry
            {
                Floor = 6,
                Name = "6F 핏빛 성당",
                BossId = "boss_floor_6",
                NormalMonsterPool = new[] { "monster_blood_wolf", "monster_fallen_priest", "monster_crimson_vampire" },
                EscortMonsterIds = new[] { "monster_blood_wolf", "monster_fallen_priest" },
                BaseGoldReward = 850,
                BaseEtherReward = 48
            },
            new FloorCatalogEntry
            {
                Floor = 7,
                Name = "7F 망각의 묘지",
                BossId = "boss_floor_7",
                NormalMonsterPool = new[] { "monster_oblivion_ghost", "monster_bone_golem", "monster_grave_specter" },
                EscortMonsterIds = new[] { "monster_oblivion_ghost", "monster_bone_golem" },
                BaseGoldReward = 1050,
                BaseEtherReward = 62
            },
            new FloorCatalogEntry
            {
                Floor = 8,
                Name = "8F 이단의 심문실",
                BossId = "boss_floor_8",
                NormalMonsterPool = new[] { "monster_fallen_paladin", "monster_inquisitor", "monster_iron_torturer" },
                EscortMonsterIds = new[] { "monster_fallen_paladin", "monster_inquisitor" },
                BaseGoldReward = 1280,
                BaseEtherReward = 78
            },
            new FloorCatalogEntry
            {
                Floor = 9,
                Name = "9F 거울의 미궁",
                BossId = "boss_floor_9",
                NormalMonsterPool = new[] { "monster_mirror_phantom", "monster_prism_weaver", "monster_fallen_paladin" },
                EscortMonsterIds = new[] { "monster_mirror_phantom", "monster_prism_weaver" },
                BaseGoldReward = 1550,
                BaseEtherReward = 96
            },
            new FloorCatalogEntry
            {
                Floor = 10,
                Name = "10F 심연의 왕좌",
                BossId = "boss_floor_10",
                NormalMonsterPool = new[] { "monster_abyssal_fiend", "monster_void_stalker", "monster_abyssal_harbinger" },
                EscortMonsterIds = new[] { "monster_abyssal_fiend", "monster_void_stalker" },
                BaseGoldReward = 1900,
                BaseEtherReward = 120
            },
            new FloorCatalogEntry
            {
                Floor = 11,
                Name = "11F 무간도 (Avici)",
                BossId = "boss_avici_final",
                NormalMonsterPool = new[] { "monster_abyssal_behemoth", "monster_abyssal_harbinger", "monster_void_stalker" },
                EscortMonsterIds = new[] { "monster_abyssal_behemoth", "monster_abyssal_harbinger" },
                BaseGoldReward = 2600,
                BaseEtherReward = 180
            }
        };

        private static readonly ExplorationEventDef[] Events =
        {
            new ExplorationEventDef
            {
                Id = "ev_1_altar", Floor = 1, Title = "척후병의 유해", Description = "이끼 낀 석벽 옆에 낡은 보급품과 경보 룬이 보입니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "search", Label = "보급품 수습 (+식량/횃불)", Effect = ExplorationOptionEffect.GainSupplies, Value = 2, ResultText = "식량과 횃불을 챙겼습니다." },
                    new ExplorationEventOptionDef { Id = "alarm", Label = "경보 해체 (+120 골드)", Effect = ExplorationOptionEffect.GainGold, Value = 120, ResultText = "룬 핵심을 분해해 골드를 얻었습니다." },
                    new ExplorationEventOptionDef { Id = "ambush", Label = "룬 고의 격발 (기습 전투)", Effect = ExplorationOptionEffect.TriggerAmbush, Value = 1, ResultText = "심연 마물이 모습을 드러냅니다!" }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_1_spring", Floor = 1, Title = "어둠 속 성수 제단", Description = "희미하게 빛나는 치유 수조가 회랑 중앙에 놓여 있습니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "drink", Label = "성수 마시기 (체력 +25%)", Effect = ExplorationOptionEffect.HealPartyPct, Value = 0.25, ResultText = "파티 체력이 회복되었습니다." },
                    new ExplorationEventOptionDef { Id = "torch", Label = "성화 점화 (횃불 +30%)", Effect = ExplorationOptionEffect.RestoreTorch, Value = 30, ResultText = "횃불이 다시 환하게 타오릅니다." }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_2_ossuary", Floor = 2, Title = "망자의 공양함", Description = "납골당 석관 위에 봉인된 금화와 양초가 남아 있습니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "open", Label = "봉인 해제 (+180 골드)", Effect = ExplorationOptionEffect.GainGold, Value = 180, ResultText = "은닉된 금화를 수거했습니다." },
                    new ExplorationEventOptionDef { Id = "pray", Label = "안식 기도 (마력 +35%)", Effect = ExplorationOptionEffect.RestoreMpPct, Value = 0.35, ResultText = "정신이 맑아지며 MP가 회복되었습니다." }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_2_brazier", Floor = 2, Title = "꺼진 영혼 화로", Description = "에테르 심지가 남은 고대 화로가 찬 기운을 내뿜습니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "kindle", Label = "심지 점화 (횃불 +35%)", Effect = ExplorationOptionEffect.RestoreTorch, Value = 35, ResultText = "푸른 불꽃이 시야를 밝혔습니다." },
                    new ExplorationEventOptionDef { Id = "bless", Label = "전투 기원 (공격력 +15%)", Effect = ExplorationOptionEffect.BuffAtkPct, Value = 0.15, ResultText = "전투 공격력이 상승했습니다." }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_3_vein", Floor = 3, Title = "에테르 수정 맥", Description = "동굴 벽면에서 푸른 에테르 마력이 흘러나옵니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "absorb", Label = "마력 흡수 (HP/MP +25%)", Effect = ExplorationOptionEffect.HealPartyPct, Value = 0.25, ResultText = "푸른 마력이 상처를 감쌌습니다." },
                    new ExplorationEventOptionDef { Id = "mine", Label = "수정 채굴 (+240 골드)", Effect = ExplorationOptionEffect.GainGold, Value = 240, ResultText = "순도 높은 에테르 원석을 챙겼습니다." }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_3_camp", Floor = 3, Title = "버려진 탐사대 막사", Description = "과거 탐사대가 남긴 방수 천막과 야영 물자입니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "loot", Label = "보급 회수 (보급 +2)", Effect = ExplorationOptionEffect.GainSupplies, Value = 2, ResultText = "물약과 식량을 보충했습니다." },
                    new ExplorationEventOptionDef { Id = "leave", Label = "조용히 지나가기", Effect = ExplorationOptionEffect.Leave, Value = 0, ResultText = "위험 없이 복도를 통과했습니다." }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_4_rift", Floor = 4, Title = "일렁이는 차원 균열", Description = "균열 너머에서 강렬한 에테르 파동이 뿜어져 나옵니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "focus", Label = "파동 공명 (공격력 +20%)", Effect = ExplorationOptionEffect.BuffAtkPct, Value = 0.20, ResultText = "칼날에 균열 에너지가 깃들었습니다." },
                    new ExplorationEventOptionDef { Id = "challenge", Label = "수호체 유인 (기습 전투)", Effect = ExplorationOptionEffect.TriggerAmbush, Value = 1, ResultText = "균열 수호자가 소환되었습니다!" }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_4_cache", Floor = 4, Title = "석화된 기사 보급고", Description = "굳은 석상 손아귀에 고대 마도 병기가 쥐여 있습니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "gold", Label = "보석 회수 (+320 골드)", Effect = ExplorationOptionEffect.GainGold, Value = 320, ResultText = "값진 에테르 보석을 획득했습니다." },
                    new ExplorationEventOptionDef { Id = "mana", Label = "마력 정제 (마력 +45%)", Effect = ExplorationOptionEffect.RestoreMpPct, Value = 0.45, ResultText = "파티 MP가 크게 충전되었습니다." }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_5_sanctum", Floor = 5, Title = "심연의 결전 제단", Description = "보스 방 직전, 붉은 달빛 아래 마지막 성소가 모습을 드러냈습니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "heal", Label = "결전 축복 (체력 +35%)", Effect = ExplorationOptionEffect.HealPartyPct, Value = 0.35, ResultText = "성소의 축복으로 체력을 정비했습니다." },
                    new ExplorationEventOptionDef { Id = "wrath", Label = "전투 결의 (공격력 +25%)", Effect = ExplorationOptionEffect.BuffAtkPct, Value = 0.25, ResultText = "파티의 투지가 극한으로 올라갑니다." }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_5_ambush", Floor = 5, Title = "공허의 근위 초소", Description = "침식자의 호위병들이 심연 제단 앞에서 순찰 중입니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "engage", Label = "선제 기습 (전투 개시)", Effect = ExplorationOptionEffect.TriggerAmbush, Value = 1, ResultText = "호위 편대와 교전에 돌입합니다!" },
                    new ExplorationEventOptionDef { Id = "sneak", Label = "그림자 우회 (횃불 +20%)", Effect = ExplorationOptionEffect.RestoreTorch, Value = 20, ResultText = "감시를 피해 횃불을 재정비했습니다." }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_6_chalice", Floor = 6, Title = "피로 물든 성배", Description = "성당 제단 위에서 붉은 광휘가 소용돌이칩니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "drink", Label = "성배 축복 (공격력 +20%)", Effect = ExplorationOptionEffect.BuffAtkPct, Value = 0.20, ResultText = "전투 의지가 붉게 타오릅니다." },
                    new ExplorationEventOptionDef { Id = "purge", Label = "성소 정화 (+360 골드)", Effect = ExplorationOptionEffect.GainGold, Value = 360, ResultText = "정화 의식으로 금화를 회수했습니다." }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_6_crypt", Floor = 6, Title = "붉은 사제의 고해소", Description = "타락한 수도사의 보급 궤짝이 방치되어 있습니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "loot", Label = "보급 회수 (보급 +2)", Effect = ExplorationOptionEffect.GainSupplies, Value = 2, ResultText = "성당의 횃불과 식량을 챙겼습니다." },
                    new ExplorationEventOptionDef { Id = "heal", Label = "성가 공명 (체력 +30%)", Effect = ExplorationOptionEffect.HealPartyPct, Value = 0.30, ResultText = "파티의 상처가 아물었습니다." }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_7_epitaph", Floor = 7, Title = "망각의 비석", Description = "지워진 영웅들의 이름이 차가운 안개 속에 잠겨 있습니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "kindle", Label = "추모 점화 (횃불 +35%)", Effect = ExplorationOptionEffect.RestoreTorch, Value = 35, ResultText = "푸른 불꽃이 묘지의 안개를 걷어냅니다." },
                    new ExplorationEventOptionDef { Id = "meditate", Label = "영혼 정화 (마력 +45%)", Effect = ExplorationOptionEffect.RestoreMpPct, Value = 0.45, ResultText = "맑은 에테르가 마력을 채웁니다." }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_7_tomb", Floor = 7, Title = "고대 기사단의 석관", Description = "뼈 골렘이 지키던 무구함에 유물이 보입니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "collect", Label = "유물 수습 (+450 골드)", Effect = ExplorationOptionEffect.GainGold, Value = 450, ResultText = "고대 금화와 보석을 회수했습니다." },
                    new ExplorationEventOptionDef { Id = "confront", Label = "망령 진압 (기습 전투)", Effect = ExplorationOptionEffect.TriggerAmbush, Value = 1, ResultText = "묘지 수호령이 깨어납니다!" }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_8_rack", Floor = 8, Title = "이단 심문관의 무기고", Description = "철제 고문실 한쪽 벽에 강화 보급품이 걸려 있습니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "supply", Label = "장비 징발 (보급 +2)", Effect = ExplorationOptionEffect.GainSupplies, Value = 2, ResultText = "심문실의 성유 횃불과 약병을 확보했습니다." },
                    new ExplorationEventOptionDef { Id = "temper", Label = "전열 각성 (공격력 +25%)", Effect = ExplorationOptionEffect.BuffAtkPct, Value = 0.25, ResultText = "압도적 투지로 무기가 달궈집니다." }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_8_confess", Floor = 8, Title = "침묵의 참회실", Description = "성기사들이 봉인해 둔 치유의 향로가 타오릅니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "rest", Label = "향로 휴식 (체력 +35%)", Effect = ExplorationOptionEffect.HealPartyPct, Value = 0.35, ResultText = "따뜻한 성광이 대원들을 회복시킵니다." },
                    new ExplorationEventOptionDef { Id = "treasure", Label = "헌금함 개봉 (+520 골드)", Effect = ExplorationOptionEffect.GainGold, Value = 520, ResultText = "봉인된 교단 금화를 챙겼습니다." }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_9_mirror", Floor = 9, Title = "환영의 거울 회랑", Description = "수많은 수정 거울이 파티의 미래를 비춥니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "align", Label = "위상 공명 (마력 +50%)", Effect = ExplorationOptionEffect.RestoreMpPct, Value = 0.50, ResultText = "거울 마력이 순식간에 충전됩니다." },
                    new ExplorationEventOptionDef { Id = "shatter", Label = "환영 격파 (기습 전투)", Effect = ExplorationOptionEffect.TriggerAmbush, Value = 1, ResultText = "거울 속 그림자가 실체화됩니다!" }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_9_prism", Floor = 9, Title = "빛나는 프리즘 분수", Description = "굴절된 별빛이 어둠의 미궁을 밝힙니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "light", Label = "광휘 포집 (횃불 +40%)", Effect = ExplorationOptionEffect.RestoreTorch, Value = 40, ResultText = "눈부신 빛이 시야를 가득 채웁니다." },
                    new ExplorationEventOptionDef { Id = "harvest", Label = "결정 채취 (+620 골드)", Effect = ExplorationOptionEffect.GainGold, Value = 620, ResultText = "희귀 프리즘 파편을 수거했습니다." }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_10_throne", Floor = 10, Title = "심연 군주의 제단", Description = "왕좌로 향하는 계단 아래 고대 왕관의 잔해가 놓여 있습니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "oath", Label = "결전 서약 (공격력 +30%)", Effect = ExplorationOptionEffect.BuffAtkPct, Value = 0.30, ResultText = "군주에 맞설 극한의 힘이 깨어납니다." },
                    new ExplorationEventOptionDef { Id = "heal", Label = "성빛 수호 (체력 +40%)", Effect = ExplorationOptionEffect.HealPartyPct, Value = 0.40, ResultText = "파티의 생기가 온전히 복구됩니다." }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_10_armory", Floor = 10, Title = "전초기지 유물함", Description = "선발대가 남긴 비상 보급 상자와 에테르 금고가 보입니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "resupply", Label = "비상 보급 (보급 +3)", Effect = ExplorationOptionEffect.GainSupplies, Value = 3, ResultText = "풍부한 최심부 보급품을 확보했습니다." },
                    new ExplorationEventOptionDef { Id = "gold", Label = "금고 해체 (+780 골드)", Effect = ExplorationOptionEffect.GainGold, Value = 780, ResultText = "막대한 군자금을 획득했습니다." }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_11_avici", Floor = 11, Title = "무간도의 검은 성소", Description = "시간과 공간이 멈춘 최심부, 진정한 끝이 눈앞에 있습니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "bless", Label = "최후 축복 (체력 +45%)", Effect = ExplorationOptionEffect.HealPartyPct, Value = 0.45, ResultText = "아크의 성화가 최심부에서도 타오릅니다." },
                    new ExplorationEventOptionDef { Id = "ascend", Label = "초월 개방 (공격력 +35%)", Effect = ExplorationOptionEffect.BuffAtkPct, Value = 0.35, ResultText = "한계를 넘어선 힘이 온몸을 감쌉니다!" }
                }
            },
            new ExplorationEventDef
            {
                Id = "ev_11_echo", Floor = 11, Title = "차원의 잔향", Description = "무간 지옥의 틈새에서 선조들의 메아리가 울립니다.",
                Options = new List<ExplorationEventOptionDef>
                {
                    new ExplorationEventOptionDef { Id = "torch", Label = "불씨 계승 (횃불 +50%)", Effect = ExplorationOptionEffect.RestoreTorch, Value = 50, ResultText = "꺼지지 않는 성화의 불꽃이 밝힙니다." },
                    new ExplorationEventOptionDef { Id = "mana", Label = "차원 공명 (마력 +60%)", Effect = ExplorationOptionEffect.RestoreMpPct, Value = 0.60, ResultText = "파티의 모든 마력이 차오릅니다." }
                }
            }
        };

        public static FloorCatalogEntry GetFloor(int floor)
        {
            int idx = Math.Max(0, Math.Min(Floors.Length - 1, floor - 1));
            return Floors[idx];
        }

        public static string PickSkirmishMonster(int floor, IRandomProvider rng, PrototypeDataBundle? bundle = null)
        {
            var entry = GetFloor(floor);
            var pool = entry.NormalMonsterPool;
            string picked = pool[rng.NextInt(0, pool.Length)];
            if (bundle != null && !bundle.Monsters.ContainsKey(picked))
            {
                return bundle.Monsters.ContainsKey("monster_stalker") ? "monster_stalker" : picked;
            }
            return picked;
        }

        public static PendingBattleEncounter BuildSkirmishEncounter(int floor, IRandomProvider rng, PrototypeDataBundle? bundle = null)
        {
            var entry = GetFloor(floor);
            int count = floor >= 3 ? 3 : 2;
            var ids = new List<string>(count);
            for (int i = 0; i < count; i++)
            {
                ids.Add(PickSkirmishMonster(floor, rng, bundle));
            }
            return new PendingBattleEncounter
            {
                Floor = entry.Floor,
                EncounterTitle = $"{entry.Name} 마물 조우",
                IsBoss = false,
                IsOverchargedBoss = false,
                MonsterIds = ids,
                RewardGold = entry.BaseGoldReward,
                RewardEther = entry.BaseEtherReward,
                RewardWood = 6 + floor * 2,
                RewardStone = 4 + floor * 2
            };
        }

        public static PendingBattleEncounter BuildBossEncounter(int floor, bool overcharged, PrototypeDataBundle? bundle = null)
        {
            var entry = GetFloor(floor);
            var ids = new List<string>();
            for (int i = 0; i < entry.EscortMonsterIds.Length; i++)
            {
                string esc = entry.EscortMonsterIds[i];
                if (bundle == null || bundle.Monsters.ContainsKey(esc))
                    ids.Add(esc);
            }
            string bossId = entry.BossId;
            if (bundle != null && !bundle.Monsters.ContainsKey(bossId))
            {
                bossId = bundle.Monsters.ContainsKey("monster_void_overlord") ? "monster_void_overlord" : bossId;
            }
            ids.Add(bossId);

            double rewardMult = overcharged ? 1.8 : 1.0;
            return new PendingBattleEncounter
            {
                Floor = entry.Floor,
                EncounterTitle = overcharged ? $"{entry.Name} 광폭화 보스전" : $"{entry.Name} 보스전",
                IsBoss = true,
                IsOverchargedBoss = overcharged,
                MonsterIds = ids,
                RewardGold = (int)Math.Round(entry.BaseGoldReward * 2.5 * rewardMult),
                RewardEther = (int)Math.Round(entry.BaseEtherReward * 2.5 * rewardMult),
                RewardWood = 16 + floor * 4,
                RewardStone = 12 + floor * 4
            };
        }

        public static int GetAviciMonsterLevel(int danger)
        {
            int d = Math.Clamp(danger, 1, 10000);
            return Math.Clamp((int)Math.Round(40.0 + ((d - 1.0) / 9999.0) * (499.0 - 40.0)), 40, 499);
        }

        public static CombatUnitState CreateAviciScaledUnit(MonsterDef def, string id, PositionSlot pos, int danger)
        {
            var unit = CombatUnitState.FromMonsterDef(def, id, pos);
            int targetLv = GetAviciMonsterLevel(danger);
            int baseLv = Math.Max(1, def.Level);
            if (targetLv > baseLv)
            {
                double mult = 1.0 + (targetLv - baseLv) * 0.018;
                unit.Level = targetLv;
                unit.MaxHp = Math.Max(1, (int)Math.Round(unit.MaxHp * mult));
                unit.CurrentHp = unit.MaxHp;
                unit.BaseAtk = Math.Max(1, (int)Math.Round(unit.BaseAtk * mult));
                unit.BaseDef = Math.Max(0, (int)Math.Round(unit.BaseDef * (1.0 + (targetLv - baseLv) * 0.01)));
            }
            return unit;
        }

        public static ExplorationEventDef PickFloorEvent(int floor, IRandomProvider rng, PrototypeDataBundle? bundle = null)
        {
            var matching = new List<ExplorationEventDef>(4);
            if (bundle != null && bundle.FloorEvents.Count > 0)
            {
                for (int i = 0; i < bundle.FloorEvents.Count; i++)
                {
                    if (bundle.FloorEvents[i].Floor == floor) matching.Add(bundle.FloorEvents[i]);
                }
            }
            for (int i = 0; i < Events.Length; i++)
            {
                if (Events[i].Floor == floor) matching.Add(Events[i]);
            }
            if (matching.Count == 0) return Events[0];
            return matching[rng.NextInt(0, matching.Count)];
        }
    }
}
