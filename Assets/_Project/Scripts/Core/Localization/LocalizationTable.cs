#nullable enable
using System;
using System.Collections.Generic;

namespace LimboTales.Core.Localization
{
    public enum AppLanguage
    {
        Ko = 0,
        En = 1,
        Ja = 2
    }

    public static class LocalizationTable
    {
        private static readonly Dictionary<string, (string Ko, string En, string Ja)> Entries =
            new Dictionary<string, (string, string, string)>(StringComparer.Ordinal)
        {
            ["res_wood"] = ("목재", "Wood", "木材"),
            ["res_stone"] = ("석재", "Stone", "石材"),
            ["res_iron"] = ("철", "Iron", "鉄"),
            ["res_gold"] = ("골드", "Gold", "ゴールド"),
            ["res_ether"] = ("에테르", "Ether", "エーテル"),
            ["bonfire_lv"] = ("성화", "Fire", "聖火"),
            ["bonfire_off"] = ("성화 꺼짐", "Fire Off", "消灯"),

            ["cta_launch"] = ("심연 탐험 출정", "Launch Expedition", "深淵へ出撃"),
            ["cta_collect"] = ("생산 수거", "Collect Loot", "生産回収"),
            ["floor_label"] = ("심연", "Abyss", "深淵"),
            ["preset_0"] = ("경량 (0G)", "Light (0G)", "軽量 (0G)"),
            ["preset_1"] = ("균형 (120G)", "Standard (120G)", "標準 (120G)"),
            ["preset_2"] = ("만전 (280G)", "Heavy (280G)", "完全 (280G)"),

            ["dist_prod"] = ("생산 지구", "Production", "生産区"),
            ["dist_mil"] = ("군사 지구", "Military", "軍事区"),
            ["dist_outer"] = ("외곽 지구", "Outer Ark", "外郭区"),
            ["btn_upgrade"] = ("증축하기", "Upgrade", "増築"),
            ["btn_build"] = ("건설하기", "Construct", "建設"),
            ["btn_kindle"] = ("성화 점화 (-10목재)", "Kindle (-10W)", "点火 (-10木)"),

            ["nav_citadel"] = ("성채", "Citadel", "城塞"),
            ["nav_squad"] = ("용병", "Squad", "傭兵"),
            ["nav_equip"] = ("장비", "Gear", "装備"),
            ["nav_gate"] = ("관문(전투)", "Gate(Fight)", "関門(戦闘)"),
            ["nav_grimoire"] = ("비전·영혼", "Grimoire", "秘伝・霊"),

            ["tab_form"] = ("파티 편성", "Formation", "編成"),
            ["tab_equip"] = ("장비 장착", "Equipment", "装備"),
            ["tab_promo"] = ("클래스 전직", "Promote", "転職"),
            ["tab_grimoire"] = ("비전·영혼", "Grimoire", "秘伝"),
            ["btn_close"] = ("닫기", "Close", "閉じる"),
            ["btn_auto_equip"] = ("최적 자동장착", "Auto Equip", "自動装備"),
            ["btn_salvage"] = ("저등급 분해", "Salvage Low", "一括分解"),

            ["receipt_title"] = ("오프라인 거점 정산 영수증", "Offline Citadel Settlement", "オフライン拠点精算"),
            ["receipt_claim"] = ("정산 수령하기", "Claim All Loot", "報酬を受け取る"),
            ["receipt_warmth_on"] = ("성화 온기 버프 적용: 생산 효율 +15%", "Bonfire Warmth Active: +15% Output", "聖火バフ適用: 生産効率 +15%"),
            ["receipt_warmth_off"] = ("성화 꺼짐: 기본 효율 100%", "Bonfire Extinguished: 100% Output", "聖火消灯: 基本効率 100%"),
            ["receipt_elapsed"] = ("누적 정산 시간", "Accumulated Time", "累積精算時間")
        };

        public static IReadOnlyCollection<string> AllKeys => Entries.Keys;

        public static AppLanguage Next(AppLanguage lang) => lang switch
        {
            AppLanguage.Ko => AppLanguage.En,
            AppLanguage.En => AppLanguage.Ja,
            _ => AppLanguage.Ko
        };

        public static string GetCode(AppLanguage lang) => lang switch
        {
            AppLanguage.En => "EN",
            AppLanguage.Ja => "JA",
            _ => "KO"
        };

        public static AppLanguage ParseCode(string? code)
        {
            if (string.Equals(code, "EN", StringComparison.OrdinalIgnoreCase)) return AppLanguage.En;
            if (string.Equals(code, "JA", StringComparison.OrdinalIgnoreCase)) return AppLanguage.Ja;
            return AppLanguage.Ko;
        }

        public static string Get(string key, AppLanguage lang)
        {
            if (!Entries.TryGetValue(key, out var tuple)) return key;
            return lang switch
            {
                AppLanguage.En => tuple.En,
                AppLanguage.Ja => tuple.Ja,
                _ => tuple.Ko
            };
        }
    }
}
