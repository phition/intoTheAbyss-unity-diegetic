#nullable enable
using System;
using System.Collections.Generic;

namespace LimboTales.Core.Onboarding
{
    public sealed class OnboardingStepDef
    {
        public int Index { get; set; }
        public string TargetKey { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Punchline { get; set; } = string.Empty; // Strictly <= 60 chars
    }

    public sealed class FacilityAdvisorGuideDef
    {
        public string FacilityId { get; set; } = string.Empty;
        public string AdvisorName { get; set; } = string.Empty;
        public string Punchline { get; set; } = string.Empty; // Strictly <= 60 chars
    }

    /// <summary>
    /// Phase 6 lightweight diegetic onboarding state machine:
    /// 24 core steps + 13 facility first-visit advisors, every line strictly <= 60 chars.
    /// </summary>
    public sealed class OnboardingManager
    {
        public const int MaxPunchlineChars = 60;

        public IReadOnlyList<OnboardingStepDef> CoreSteps { get; }
        public IReadOnlyList<FacilityAdvisorGuideDef> FacilityAdvisors { get; }
        public int CurrentStepIndex { get; private set; }
        public bool IsCoreCompleted { get; private set; }
        public HashSet<string> SeenFacilityIds { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public OnboardingManager()
        {
            CoreSteps = new[]
            {
                Step(0, "bonfire", "성화 점화", "장작을 쌓아 성화를 밝히면 성채 온기와 생산이 살아납니다."),
                Step(1, "wood_hotspot", "무료 벌목", "성채 외곽 통나무를 눌러 목재 1~3개를 즉시 채집하세요."),
                Step(2, "resource_header", "28자원 창고", "상단 자원 바를 눌러 기본·파밍·희귀 창고를 확인하세요."),
                Step(3, "butchery", "생체 정제소", "가장 먼저 정제소를 세워 원정 식량을 확보하세요."),
                Step(4, "cabin", "생존자 안식처", "안식처로 최대 영웅 수와 회복 기반을 넓히세요."),
                Step(5, "lumberCamp", "영목 벌채소", "성화 연료와 건축 목재를 자동 생산합니다."),
                Step(6, "quarry", "광맥 시추소", "석재와 철광석을 꾸준히 채굴해 시설을 증축하세요."),
                Step(7, "storage", "중앙 병참고", "Lv.3 달성 시 모든 시설 Lv.4+ 마일스톤이 열립니다."),
                Step(8, "upkeep", "유지비 주의", "Lv.4+ 시설은 유지비 연체 시 Lv.3까지 강등됩니다."),
                Step(9, "expedition_btn", "심연 강하", "하단 출격 버튼으로 3인 진형과 보급품을 준비하세요."),
                Step(10, "formation", "전중후 진형", "어그로 5:3:1! 탱커를 전열에 두면 피격이 10% 줄어듭니다."),
                Step(11, "torch", "횃불의 역설", "횃불은 조우를 줄이지만 위험도를 2~4배 가속합니다."),
                Step(12, "camp", "야영과 만담", "3걸음마다 야영으로 회복하고 유대 만담을 보세요."),
                Step(13, "bag_5g", "배낭 환전", "전투 드롭 5번째 자원부터 개당 5G로 자동 환전됩니다."),
                Step(14, "combo_glow", "16종 콤보", "금빛으로 빛나는 스킬을 눌러 상태이상을 기폭하세요."),
                Step(15, "fever_rail", "5슬롯 피버", "5개 배지가 차면 궁극기로 12종 시너지를 터뜨리세요."),
                Step(16, "boss_break", "보스 브레이크", "차징 중 BREAK 바를 깨면 그로기(+50%)에 빠집니다."),
                Step(17, "deaths_door", "사경과 유품", "사경 3턴 내 구출하세요. 생환 시 유대가 30% 하락합니다."),
                Step(18, "tavern", "주점 영입", "주점에서 N/V/H/E 영웅을 영입하고 7특성을 확인하세요."),
                Step(19, "blacksmith", "대장간 강화", "+3/+7/+10 열쇠홈과 보호 파편(0/3)을 꼭 챙기세요."),
                Step(20, "alchemy", "연금 공방", "44레시피 조합과 2/6/6 3단 서고를 활용하세요."),
                Step(21, "sanctuary", "36클래스 전직", "별자리 트리에서 A/B 스탯과 +30% 특화를 고르세요."),
                Step(22, "cemetery", "묘지와 가호", "선조를 공양하면 가호와 유품 +10% 공명이 켜집니다."),
                Step(23, "arenaGate", "차원 게이트", "아레나·침공·성좌 전쟁·네메시스 레이드에 도전하세요.")
            };

            FacilityAdvisors = new[]
            {
                Adv("bonfire", "불꽃지기", "5스택(75목재)으로 300초 온기! +5목재로 연장하세요."),
                Adv("butchery", "정제사", "식량을 안정 공급해 야영과 병동 회복을 유지합니다."),
                Adv("storage", "병참관", "Lv.3은 전체 Lv.4+의 열쇠! 골드 한도도 50만으로 확장됩니다."),
                Adv("cabin", "관리인", "영웅 수용량 증가! 예비 파티를 키워 전멸에 대비하세요."),
                Adv("lumberCamp", "벌목장", "목재 자동 수급! 성화가 꺼지지 않게 관리하세요."),
                Adv("quarry", "시추장", "철과 석재를 캐서 중반 Lv.4+ 증축 재료를 모으세요."),
                Adv("tavern", "주점장", "갱신 비용은 체증됩니다. 7특성의 패널티도 확인하세요."),
                Adv("blacksmith", "대장장이", "+3~+5도 하락 확률 존재! 각성 전 파편 3개를 확인하세요."),
                Adv("infirmary", "치유사", "입원 영웅은 출격 불가! Lv.4부터 MP도 회복됩니다."),
                Adv("alchemy", "연금술사", "스킬 강화 시 위력 +12%, MP +25% 상승에 주의하세요."),
                Adv("market", "암상인", "품절 시 10분 리스탁! Lv.8부터 구매-10%/판매+15%입니다."),
                Adv("sanctuary", "대사제", "6계열 36클래스! T3 만마도서는 적성 페널티가 없습니다."),
                Adv("arenaGate", "수문장", "성좌 전쟁 교두보 2곳을 잡아야 중앙 코어를 칠 수 있습니다.")
            };
        }

        public OnboardingStepDef? GetCurrentStep() => (!IsCoreCompleted && CurrentStepIndex < CoreSteps.Count) ? CoreSteps[CurrentStepIndex] : null;

        public void AdvanceStep()
        {
            if (IsCoreCompleted) return;
            CurrentStepIndex++;
            if (CurrentStepIndex >= CoreSteps.Count)
            {
                CurrentStepIndex = CoreSteps.Count;
                IsCoreCompleted = true;
            }
        }

        public void SkipAll()
        {
            CurrentStepIndex = CoreSteps.Count;
            IsCoreCompleted = true;
        }

        public FacilityAdvisorGuideDef? GetUnseenAdvisor(string facilityId)
        {
            if (string.IsNullOrEmpty(facilityId) || SeenFacilityIds.Contains(facilityId)) return null;
            for (int i = 0; i < FacilityAdvisors.Count; i++)
            {
                if (string.Equals(FacilityAdvisors[i].FacilityId, facilityId, StringComparison.OrdinalIgnoreCase))
                {
                    return FacilityAdvisors[i];
                }
            }
            return null;
        }

        public void MarkAdvisorSeen(string facilityId)
        {
            if (!string.IsNullOrEmpty(facilityId)) SeenFacilityIds.Add(facilityId);
        }

        private static OnboardingStepDef Step(int idx, string key, string title, string punchline) =>
            new OnboardingStepDef { Index = idx, TargetKey = key, Title = title, Punchline = punchline };

        private static FacilityAdvisorGuideDef Adv(string id, string name, string punchline) =>
            new FacilityAdvisorGuideDef { FacilityId = id, AdvisorName = name, Punchline = punchline };
    }
}
