#nullable enable
using System;
using System.Collections.Generic;
using LimboTales.Core.Citadel;
using LimboTales.Core.Endgame;
using LimboTales.Core.Models;
using LimboTales.Core.Squad;
using LimboTales.Data;
using LimboTales.Presentation.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LimboTales.Presentation.Citadel
{
    /// <summary>
    /// Module 16 Diegetic Dimensional Gate Endgame Board (540x960 safe, opaque backgrounds):
    /// Tab 0 (아레나 3+1): DR=160, banned badge, 7 tiers, Top-10 PvE buff, Honor Shop
    /// Tab 1 (차원 침공): 5 vs 3+1, 9 Tactical Towers (Lv.0-5), 4 Cross-Synergies, 5 Wall Core Modules, 48 Siege Tactics, 6h Peace Shield
    /// Tab 2 (성좌 전쟁): Real faction_war_star_map.jpg, 3 Factions, 10 Nodes, 21 Gates, Bridgehead rule, 500-seal Protection Shard shop
    /// Tab 3 (네메시스): 12.5M HP 3-Part Boss (Head 4M / Body 5M / Tail 3.5M), 15T strike, 3/3 daily + 50E, 6-step milestone track
    /// </summary>
    public sealed class EndgameGateBoardUI : MonoBehaviour
    {
        private static Sprite? _whiteSprite;
        private static Sprite WhiteSprite => _whiteSprite != null ? _whiteSprite : (_whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f)));

        private EconomySimulator? _econ;
        private SquadManager? _squad;
        private CitadelArtCatalog? _catalog;
        private ArenaService? _arena;
        private InvasionService? _invasion;
        private FactionWarService? _factionWar;
        private NemesisRaidService? _nemesis;
        private TMP_FontAsset? _font;
        private Action<string>? _onBanner;
        private Action? _onBossTestRequested;
        private Action? _onClosed;

        private int _activeTab;
        private NemesisPart _selectedPart = NemesisPart.Body;

        private readonly Image[] _tabBgs = new Image[4];
        private readonly GameObject[] _tabPanels = new GameObject[4];

        // Tab 0: Arena
        private TextMeshProUGUI? _arenaHeaderLabel;
        private TextMeshProUGUI? _arenaStatusLabel;

        // Tab 1: Invasion
        private TextMeshProUGUI? _invHeaderLabel;
        private readonly TextMeshProUGUI[] _towerLabels = new TextMeshProUGUI[3];
        private TextMeshProUGUI? _invSynergyLabel;

        // Tab 2: Faction War
        private Image? _starMapImage;
        private TextMeshProUGUI? _fwHeaderLabel;
        private TextMeshProUGUI? _fwNodesLabel;

        // Tab 3: Nemesis
        private TextMeshProUGUI? _nemTotalLabel;
        private readonly Image[] _partFills = new Image[3];
        private readonly TextMeshProUGUI[] _partLabels = new TextMeshProUGUI[3];
        private TextMeshProUGUI? _nemMilestoneLabel;

        public bool IsOpen => gameObject.activeSelf;
        public int ActiveTab => _activeTab;

        public void Initialize(
            EconomySimulator econ,
            SquadManager squad,
            CitadelArtCatalog? catalog,
            ArenaService arena,
            InvasionService invasion,
            FactionWarService factionWar,
            NemesisRaidService nemesis,
            Action<string>? onBanner,
            Action? onBossTestRequested,
            Action? onClosed)
        {
            _econ = econ;
            _squad = squad;
            _catalog = catalog;
            _arena = arena;
            _invasion = invasion;
            _factionWar = factionWar;
            _nemesis = nemesis;
            _onBanner = onBanner;
            _onBossTestRequested = onBossTestRequested;
            _onClosed = onClosed;
            Refresh();
        }

        public static EndgameGateBoardUI BuildRuntimeUI(Transform canvasRoot, TMP_FontAsset? font)
        {
            var go = new GameObject("EndgameGateBoardUI", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvasRoot, false);
            StretchFull(go.GetComponent<RectTransform>());
            go.GetComponent<Image>().color = new Color32(8, 10, 18, 255);
            var ui = go.AddComponent<EndgameGateBoardUI>();
            ui._font = font;
            ui.BuildLayout(go.transform);
            go.SetActive(false);
            return ui;
        }

        private void BuildLayout(Transform root)
        {
            var hdr = MakeBox(root, "Header", 0.02f, 0.905f, 0.98f, 0.985f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.AbyssCorrupt);
            MakeText(hdr.transform, "Title", "차원 게이트 (4대 엔드게임)", 19f, _font, new Color(0.90f, 0.74f, 1f, 1f), TextAlignmentOptions.Left, 0.03f, 0.14f, 0.62f, 0.88f);
            MakeBtn(hdr.transform, "BossTest", "보스전", 14f, _font, new Color32(58, 22, 30, 255), DiegeticDesignTokens.CrimsonDanger, 0.64f, 0.16f, 0.82f, 0.84f, () => { Close(); _onBossTestRequested?.Invoke(); });
            MakeBtn(hdr.transform, "CloseBtn", "닫기", 14f, _font, new Color32(52, 18, 26, 255), DiegeticDesignTokens.CrimsonDanger, 0.84f, 0.16f, 0.97f, 0.84f, Close);

            string[] tabs = { "아레나", "차원 침공", "성좌 전쟁", "네메시스" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                float x0 = 0.02f + i * 0.242f;
                var b = MakeBtn(root, $"Tab_{i}", tabs[i], 15f, _font, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.AbyssCorrupt, x0, 0.842f, x0 + 0.234f, 0.896f, () => { _activeTab = idx; Refresh(); });
                _tabBgs[i] = b.GetComponent<Image>();
            }

            BuildTabArena(root);
            BuildTabInvasion(root);
            BuildTabFactionWar(root);
            BuildTabNemesis(root);
        }

        private void BuildTabArena(Transform root)
        {
            var p = MakeBox(root, "TabArena", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.BrassGold);
            _tabPanels[0] = p;
            _arenaHeaderLabel = MakeText(p.transform, "H", "아레나 3+1 · DR=160 · 금지: EVADE", 17f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center, 0.04f, 0.88f, 0.96f, 0.96f);
            _arenaStatusLabel = MakeText(p.transform, "S", "", 16f, _font, Color.white, TextAlignmentOptions.Center, 0.06f, 0.56f, 0.94f, 0.84f);
            MakeBtn(p.transform, "MatchBtn", "3+1 결투 개시 (인장 40~120)", 16f, _font, new Color32(62, 36, 16, 255), DiegeticDesignTokens.BrassHighlight, 0.14f, 0.36f, 0.86f, 0.48f, () =>
            {
                if (_arena == null || _squad == null) return;
                var res = _arena.SimulateMatch(_squad, new SystemRandomProvider());
                _onBanner?.Invoke(res.Won ? $"승리! +{res.SealsEarned} 인장 (레이팅 {res.NewRating})" : $"패배 (+{res.SealsEarned} 인장)");
                Refresh();
            });
            MakeBtn(p.transform, "ShopBtn", "명예 상점: 인챈트 보급팩 (120 인장)", 15f, _font, new Color32(18, 46, 62, 255), DiegeticDesignTokens.AetherCyan, 0.14f, 0.18f, 0.86f, 0.28f, () =>
            {
                if (_arena == null) return;
                bool ok = _arena.TryBuyHonorItem("pack_enchant");
                _onBanner?.Invoke(ok ? "명예 보급팩 구매 완료!" : "투사의 인장 부족");
                Refresh();
            });
        }

        private void BuildTabInvasion(Transform root)
        {
            var p = MakeBox(root, "TabInvasion", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.AetherCyan);
            _tabPanels[1] = p;
            _invHeaderLabel = MakeText(p.transform, "H", "차원 침공 (5 vs 3+1) · 평화 보호막 6h", 16f, _font, DiegeticDesignTokens.AetherCyan, TextAlignmentOptions.Center, 0.04f, 0.90f, 0.96f, 0.97f);

            string[] cats = { "atk", "def", "util" };
            for (int i = 0; i < 3; i++)
            {
                string cat = cats[i];
                float yTop = 0.85f - i * 0.17f;
                var box = MakeBox(p.transform, $"Cat_{i}", 0.04f, yTop - 0.145f, 0.96f, yTop, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.AetherCyan);
                _towerLabels[i] = MakeText(box.transform, "Lbl", "-", 15f, _font, Color.white, TextAlignmentOptions.Left, 0.04f, 0.10f, 0.72f, 0.90f);
                MakeBtn(box.transform, "Upg", "강화", 15f, _font, new Color32(20, 62, 48, 255), DiegeticDesignTokens.EmeraldSuccess, 0.75f, 0.20f, 0.96f, 0.80f, () =>
                {
                    if (_invasion == null || _econ == null) return;
                    bool ok = _invasion.UpgradeTower($"{cat}_0", _econ);
                    _onBanner?.Invoke(ok ? $"{cat.ToUpperInvariant()} 전술 타워 강화!" : "골드 부족 또는 최대 레벨(5)");
                    Refresh();
                });
            }

            _invSynergyLabel = MakeText(p.transform, "Syn", "", 15f, _font, DiegeticDesignTokens.BrassHighlight, TextAlignmentOptions.Center, 0.05f, 0.12f, 0.95f, 0.34f);
            MakeBtn(p.transform, "ModBtn", "장벽 코어 모듈 전환 (5종)", 15f, _font, new Color32(42, 22, 66, 255), DiegeticDesignTokens.AbyssCorrupt, 0.16f, 0.03f, 0.84f, 0.10f, () =>
            {
                if (_invasion == null) return;
                int idx = Array.IndexOf(InvasionService.WallCoreModules, _invasion.ActiveWallCoreModule);
                _invasion.ActiveWallCoreModule = InvasionService.WallCoreModules[(idx + 1) % InvasionService.WallCoreModules.Length];
                _onBanner?.Invoke($"코어 모듈: {_invasion.ActiveWallCoreModule}");
                Refresh();
            });
        }

        private void BuildTabFactionWar(Transform root)
        {
            var p = MakeBox(root, "TabFaction", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.RelicGold);
            _tabPanels[2] = p;

            // Real faction_war_star_map.jpg backdrop!
            var mapGo = new GameObject("StarMap", typeof(RectTransform), typeof(Image));
            mapGo.transform.SetParent(p.transform, false);
            SetAnchor(mapGo.GetComponent<RectTransform>(), 0.03f, 0.36f, 0.97f, 0.88f);
            _starMapImage = mapGo.GetComponent<Image>();
            _starMapImage.preserveAspect = false;
            _starMapImage.color = new Color(1f, 1f, 1f, 0.85f);

            _fwHeaderLabel = MakeText(p.transform, "H", "성좌 전쟁 (28일 시즌 · 10거점 · 21관문)", 16f, _font, DiegeticDesignTokens.RelicGold, TextAlignmentOptions.Center, 0.04f, 0.90f, 0.96f, 0.97f);
            _fwNodesLabel = MakeText(p.transform, "Nodes", "교두보 법칙: 코어 공격 시 인접 내곽 2곳 점령 필수", 15f, _font, Color.white, TextAlignmentOptions.Center, 0.04f, 0.22f, 0.96f, 0.34f);

            MakeBtn(p.transform, "JoinDawn", "여명회", 14f, _font, new Color32(28, 44, 72, 255), DiegeticDesignTokens.AetherCyan, 0.04f, 0.13f, 0.33f, 0.20f, () => { _factionWar?.TryJoinFaction("pale_dawn", _squad!); Refresh(); });
            MakeBtn(p.transform, "JoinAbyss", "마도학회", 14f, _font, new Color32(48, 20, 68, 255), DiegeticDesignTokens.AbyssCorrupt, 0.355f, 0.13f, 0.645f, 0.20f, () => { _factionWar?.TryJoinFaction("abyss_scholars", _squad!); Refresh(); });
            MakeBtn(p.transform, "JoinIron", "방주연맹", 14f, _font, new Color32(62, 36, 18, 255), DiegeticDesignTokens.BrassHighlight, 0.67f, 0.13f, 0.96f, 0.20f, () => { _factionWar?.TryJoinFaction("iron_ark", _squad!); Refresh(); });

            MakeBtn(p.transform, "ShardBtn", "보호 파편 구매 (500 인장 · 각성 파괴 방지)", 15f, _font, new Color32(20, 62, 42, 255), DiegeticDesignTokens.EmeraldSuccess, 0.08f, 0.03f, 0.92f, 0.11f, () =>
            {
                if (_factionWar == null || _squad == null) return;
                bool ok = _factionWar.TryBuyProtectionShard(_squad);
                _onBanner?.Invoke(ok ? $"각성 보호 파편 획득! ({_squad.AwakeningProtectionShards}/3)" : "성좌 인장 부족 (500 필요)");
                Refresh();
            });
        }

        private void BuildTabNemesis(Transform root)
        {
            var p = MakeBox(root, "TabNemesis", 0.02f, 0.02f, 0.98f, 0.832f, DiegeticDesignTokens.ObsidianFrame, DiegeticDesignTokens.CrimsonDanger);
            _tabPanels[3] = p;
            _nemTotalLabel = MakeText(p.transform, "H", "네메시스 레이드 · 잔여 12,500,000 HP", 17f, _font, DiegeticDesignTokens.CrimsonDanger, TextAlignmentOptions.Center, 0.04f, 0.90f, 0.96f, 0.97f);

            string[] partNames = { "머리 (400만)", "몸통 (500만)", "꼬리 (350만)" };
            for (int i = 0; i < 3; i++)
            {
                var partEnum = (NemesisPart)i;
                float yTop = 0.86f - i * 0.165f;
                var box = MakeBox(p.transform, $"Part_{i}", 0.05f, yTop - 0.14f, 0.95f, yTop, DiegeticDesignTokens.SlateCard, DiegeticDesignTokens.CrimsonDanger);
                var btn = box.AddComponent<Button>();
                btn.onClick.AddListener(() => { _selectedPart = partEnum; Refresh(); });
                _partLabels[i] = MakeText(box.transform, "Lbl", partNames[i], 15f, _font, Color.white, TextAlignmentOptions.Left, 0.04f, 0.50f, 0.96f, 0.92f);
                var barBg = MakeBox(box.transform, "Bg", 0.04f, 0.14f, 0.96f, 0.42f, new Color32(28, 12, 18, 255), DiegeticDesignTokens.BrassGold);
                var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
                fillGo.transform.SetParent(barBg.transform, false);
                StretchFull(fillGo.GetComponent<RectTransform>());
                var fill = fillGo.GetComponent<Image>();
                fill.sprite = WhiteSprite;
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.color = DiegeticDesignTokens.CrimsonDanger;
                _partFills[i] = fill;
            }

            _nemMilestoneLabel = MakeText(p.transform, "Ms", "마일스톤 6단계: 5만~300만 DMG", 15f, _font, DiegeticDesignTokens.RelicGold, TextAlignmentOptions.Center, 0.05f, 0.16f, 0.95f, 0.34f);

            MakeBtn(p.transform, "Strike", "15턴 총공격", 16f, _font, new Color32(72, 18, 28, 255), DiegeticDesignTokens.CrimsonDanger, 0.05f, 0.04f, 0.54f, 0.13f, () =>
            {
                if (_nemesis == null || _squad == null) return;
                long dmg = _nemesis.ExecuteRaidAttempt(_selectedPart, _squad, new SystemRandomProvider());
                _onBanner?.Invoke(dmg > 0 ? $"타격 완료! -{dmg:N0} DMG" : "남은 입장권 없음");
                Refresh();
            });
            MakeBtn(p.transform, "Recharge", "에테르 50 충전 (+3회)", 15f, _font, new Color32(18, 46, 62, 255), DiegeticDesignTokens.AetherCyan, 0.56f, 0.04f, 0.95f, 0.13f, () =>
            {
                if (_nemesis == null || _econ == null) return;
                bool ok = _nemesis.TryRechargeEntries(_econ);
                _onBanner?.Invoke(ok ? "입장권 +3 충전 완료" : "에테르 50 부족");
                Refresh();
            });
        }

        public void Open(int tabIndex = 0)
        {
            _activeTab = Math.Clamp(tabIndex, 0, 3);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
        }

        public void Close()
        {
            if (!gameObject.activeSelf) return;
            gameObject.SetActive(false);
            _onClosed?.Invoke();
        }

        public void Refresh()
        {
            for (int i = 0; i < 4; i++)
            {
                _tabPanels[i].SetActive(i == _activeTab);
                _tabBgs[i].color = i == _activeTab ? new Color32(48, 22, 68, 255) : DiegeticDesignTokens.SlateCard;
            }

            if (_arena != null)
            {
                if (_arenaHeaderLabel != null) _arenaHeaderLabel.text = $"아레나 3+1 · DR={ArenaService.DefenseConstantK} · 금지: {_arena.WeeklyBannedBadge}";
                if (_arenaStatusLabel != null)
                {
                    _arenaStatusLabel.text =
                        $"티어: {ArenaService.GetTierFromRating(_arena.Rating)} ({_arena.Rating}점 · #{_arena.Rank})\n" +
                        $"투사의 인장: {_arena.GladiatorSeals:N0}\n" +
                        $"{(_arena.HasTop10PveBuff ? "Top 10 PVE 버프 활성 (ATK/HP +15%, 식량 -20%)" : "Top 10 진입 시 PVE 버프 해금")}";
                }
            }

            if (_invasion != null)
            {
                if (_invHeaderLabel != null) _invHeaderLabel.text = $"차원 침공 (5 vs 3+1) · 보호막 {Math.Ceiling(_invasion.PeaceShieldSecondsRemaining / 3600.0)}h";
                string[] cats = { "atk", "def", "util" };
                string[] names = { "공격 타워 (3종)", "방어 타워 (3종)", "유틸 타워 (3종)" };
                for (int i = 0; i < 3; i++)
                {
                    int sum = _invasion.GetCategoryLevelSum(cats[i]);
                    _towerLabels[i].text = $"{names[i]} · 합계 Lv.{sum}/15";
                }
                var syns = _invasion.GetActiveCrossSynergies();
                if (_invSynergyLabel != null)
                {
                    _invSynergyLabel.text =
                        $"교차 시너지: {(syns.Count > 0 ? string.Join(", ", syns) : "없음 (Lv.5+ 해금)")}\n" +
                        $"코어 모듈: {_invasion.ActiveWallCoreModule} · 공성 전술 48종 활성";
                }
            }

            if (_factionWar != null)
            {
                if (_starMapImage != null && _catalog?.factionWarStarMapSprite != null)
                {
                    _starMapImage.sprite = _catalog.factionWarStarMapSprite;
                    _starMapImage.color = Color.white;
                }
                if (_fwHeaderLabel != null)
                {
                    string fac = string.IsNullOrEmpty(_factionWar.JoinedFactionId) ? "미가입" : _factionWar.JoinedFactionId;
                    _fwHeaderLabel.text = $"성좌 전쟁 · {fac} · 인장 {_factionWar.FactionSeals} · 관문 {_factionWar.PvEGatesCleared}/21";
                }
                if (_fwNodesLabel != null)
                {
                    bool coreReady = _factionWar.CanAttackNode(FactionWarService.CoreNodeId);
                    _fwNodesLabel.text = $"교두보 법칙: {(coreReady ? "코어 공격 가능!" : "인접 내곽 2곳 점령 필요")} · 토큰 {_factionWar.Tokens}/10 · 행군 1h";
                }
            }

            if (_nemesis != null)
            {
                if (_nemTotalLabel != null)
                {
                    _nemTotalLabel.text = $"네메시스 잔여 {_nemesis.GetRemainingTotalHp():N0} / {NemesisRaidService.TotalMaxHp:N0} · 기회 {_nemesis.EntriesRemaining}/3";
                }
                for (int i = 0; i < 3; i++)
                {
                    var pt = _nemesis.Parts[i];
                    string sel = pt.Part == _selectedPart ? "[타겟] " : "";
                    _partLabels[i].text = $"{sel}{pt.Name} · {pt.CurrentHp:N0} / {pt.MaxHp:N0}";
                    _partFills[i].fillAmount = Mathf.Clamp01((float)((double)pt.CurrentHp / Math.Max(1, pt.MaxHp)));
                }
                if (_nemMilestoneLabel != null)
                {
                    _nemMilestoneLabel.text = $"누적 피해: {_nemesis.CumulativeDamage:N0} DMG · 약탈 휴면(CODE FACT)\n최종 보상: [절대의] 패왕 네메시스 파멸 관 (+7)";
                }
            }
        }

        private static GameObject MakeBox(Transform parent, string name, float x0, float y0, float x1, float y1, Color bg, Color border)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            SetAnchor(go.GetComponent<RectTransform>(), x0, y0, x1, y1);
            go.GetComponent<Image>().color = bg;
            var o = go.AddComponent<Outline>();
            o.effectColor = border;
            o.effectDistance = new Vector2(1.4f, -1.4f);
            return go;
        }

        private static Button MakeBtn(Transform parent, string name, string text, float size, TMP_FontAsset? font, Color bg, Color border, float x0, float y0, float x1, float y1, Action onClick)
        {
            var go = MakeBox(parent, name, x0, y0, x1, y1, bg, border);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick());
            MakeText(go.transform, "Lbl", text, size, font, Color.white, TextAlignmentOptions.Center, 0.04f, 0.04f, 0.96f, 0.96f);
            return btn;
        }

        private static TextMeshProUGUI MakeText(Transform parent, string name, string text, float size, TMP_FontAsset? font, Color color, TextAlignmentOptions align, float x0, float y0, float x1, float y1)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            SetAnchor(go.GetComponent<RectTransform>(), x0, y0, x1, y1);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = Mathf.Max(size, 18f) * 1.15f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 14f;
            tmp.fontSizeMax = Mathf.Max(size, 18f) * 1.25f;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void SetAnchor(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void StretchFull(RectTransform rt) => SetAnchor(rt, 0f, 0f, 1f, 1f);
    }
}
