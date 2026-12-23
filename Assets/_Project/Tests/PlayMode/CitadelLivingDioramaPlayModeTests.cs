#nullable enable
using System.Collections;
using System.IO;
using LimboTales.Presentation.Citadel;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LimboTales.Tests.PlayMode
{
    [TestFixture]
    public sealed class CitadelLivingDioramaPlayModeTests
    {
        private const string ShotDir = @"C:\Users\phiti\.gemini\antigravity\brain\4cf3612b-dfbb-4add-8b8d-e3427857640d\scratch\diorama_shots";

        [UnityTest]
        public IEnumerator LivingDiorama_MorphsRuinsBuiltGrand_AndSupportsDirectBuildingTap()
        {
            Directory.CreateDirectory(ShotDir);
            var asyncLoad = SceneManager.LoadSceneAsync("CitadelScene", LoadSceneMode.Single);
            Assert.That(asyncLoad, Is.Not.Null);
            while (!asyncLoad!.isDone) yield return null;

            for (int i = 0; i < 6; i++) yield return null;

            var director = Object.FindAnyObjectByType<CitadelDirector>();
            var viewport = Object.FindAnyObjectByType<CitadelHamletViewport>();
            Assert.That(director, Is.Not.Null);
            Assert.That(viewport, Is.Not.Null);
            Assert.That(viewport!.IsLivingDioramaMode, Is.True, "Viewport must run in Living Diorama mode");
            Assert.That(viewport.FxOverlay, Is.Not.Null, "CitadelDioramaFxOverlay must auto-mount in Living Diorama mode");

            // Verify all 12 buildings use silhouette polygon hit-testing with excluded sky corners
            string[] allKeys =
            {
                "codex", "quests", "barracks", "sanctuary",
                "blacksmith", "alchemy", "infirmary",
                "tavern", "market", "cemetery",
                "production", "bonfire"
            };
            string[] skyCornerKeys = { "codex", "quests", "sanctuary", "alchemy", "infirmary", "bonfire" };
            foreach (var key in allKeys)
            {
                var pin = GameObject.Find($"HotspotPin_{key}");
                Assert.That(pin, Is.Not.Null, $"Missing HotspotPin_{key}");
                var poly = pin!.GetComponentInChildren<DioramaPolygonHitTestImage>(true);
                Assert.That(poly, Is.Not.Null, $"Missing DioramaPolygonHitTestImage on {key}");
                Assert.That(poly!.normalizedPolygon.Length, Is.GreaterThanOrEqualTo(6), $"Polygon too coarse on {key}");
                Assert.That(poly.ContainsNormalizedPoint(new Vector2(0.50f, 0.45f)), Is.True, $"Core must hit on {key}");
                Assert.That(poly.ContainsNormalizedPoint(new Vector2(0.50f, poly.nameplateHitRect.center.y)), Is.True, $"Nameplate must hit on {key}");
            }
            foreach (var key in skyCornerKeys)
            {
                var poly = GameObject.Find($"HotspotPin_{key}")!.GetComponentInChildren<DioramaPolygonHitTestImage>(true);
                Assert.That(poly!.ContainsNormalizedPoint(new Vector2(0.01f, 0.99f)), Is.False, $"Empty sky corner must fall through on {key}");
            }

            var econ = director!.Economy!;
            var squad = director.Squad!;

            // 1. EARLY / RUINS (Lv.0 locked, bonfire extinguished)
            SetBuildingState(econ, "blacksmith", unlocked: false, level: 0, maxLevel: 0, paused: false);
            SetBuildingState(econ, "alchemy", unlocked: false, level: 0, maxLevel: 0, paused: false);
            SetBuildingState(econ, "infirmary", unlocked: false, level: 0, maxLevel: 0, paused: false);
            SetBuildingState(econ, "sanctuary", unlocked: false, level: 0, maxLevel: 0, paused: false);
            SetBuildingState(econ, "tavern", unlocked: false, level: 0, maxLevel: 0, paused: false);
            SetBuildingState(econ, "market", unlocked: false, level: 0, maxLevel: 0, paused: false);
            econ.ApplySavedState(
                econ.Resources.Gold, econ.Resources.Wood, econ.Resources.Stone, econ.Resources.Iron, econ.Resources.Ether,
                bonfireActive: false, bonfireStacks: 0, savedBuildings: System.Array.Empty<LimboTales.Core.Persistence.SavedBuildingEntry>());
            econ.BonfireWarmthSecondsRemaining = 0.0;
            viewport.RefreshWorldState(econ, squad, director.Quests, director.Codex, director.Infirmary, false);
            viewport.SnapLivingVisuals();
            int ruinsEmitters = viewport.FxOverlay!.ActiveEmitterCount;
            int ruinsParticles = viewport.FxOverlay.ActiveParticleCount;
            yield return CaptureFrame("01_citadel_early_ruins.png");

            // 2. MID / BUILT (Lv.1-3 unlocked, bonfire lit)
            SetBuildingState(econ, "blacksmith", unlocked: true, level: 2, maxLevel: 2, paused: false);
            SetBuildingState(econ, "alchemy", unlocked: true, level: 2, maxLevel: 2, paused: false);
            SetBuildingState(econ, "infirmary", unlocked: true, level: 1, maxLevel: 1, paused: false);
            SetBuildingState(econ, "sanctuary", unlocked: true, level: 1, maxLevel: 1, paused: false);
            SetBuildingState(econ, "tavern", unlocked: true, level: 2, maxLevel: 2, paused: false);
            SetBuildingState(econ, "market", unlocked: true, level: 1, maxLevel: 1, paused: false);
            econ.ApplySavedState(
                econ.Resources.Gold, econ.Resources.Wood, econ.Resources.Stone, econ.Resources.Iron, econ.Resources.Ether,
                bonfireActive: true, bonfireStacks: 5, savedBuildings: System.Array.Empty<LimboTales.Core.Persistence.SavedBuildingEntry>());
            econ.BonfireWarmthSecondsRemaining = 300.0;
            viewport.RefreshWorldState(econ, squad, director.Quests, director.Codex, director.Infirmary, true);
            viewport.SnapLivingVisuals();
            int builtEmitters = viewport.FxOverlay.ActiveEmitterCount;
            int builtParticles = viewport.FxOverlay.ActiveParticleCount;
            Assert.That(builtEmitters, Is.GreaterThan(ruinsEmitters), "Built Citadel must activate more ambient FX emitters than Ruins");
            Assert.That(builtParticles, Is.GreaterThan(ruinsParticles), "Built Citadel must emit more ambient particles than Ruins");
            yield return CaptureFrame("02_citadel_mid_built.png");

            // 3. LATE / GRAND (Lv.5+ gilded upgrades + paused blacksmith + arrears alchemy)
            SetBuildingState(econ, "blacksmith", unlocked: true, level: 5, maxLevel: 5, paused: true);
            SetBuildingState(econ, "alchemy", unlocked: true, level: 4, maxLevel: 6, paused: false);
            SetBuildingState(econ, "infirmary", unlocked: true, level: 5, maxLevel: 5, paused: false);
            SetBuildingState(econ, "sanctuary", unlocked: true, level: 6, maxLevel: 6, paused: false);
            SetBuildingState(econ, "tavern", unlocked: true, level: 5, maxLevel: 5, paused: false);
            SetBuildingState(econ, "market", unlocked: true, level: 5, maxLevel: 5, paused: false);
            SetBuildingState(econ, "lumberCamp", unlocked: true, level: 5, maxLevel: 5, paused: false);
            SetBuildingState(econ, "bonfire", unlocked: true, level: 6, maxLevel: 6, paused: false);
            econ.ApplySavedState(
                econ.Resources.Gold, econ.Resources.Wood, econ.Resources.Stone, econ.Resources.Iron, econ.Resources.Ether,
                bonfireActive: true, bonfireStacks: 5, savedBuildings: System.Array.Empty<LimboTales.Core.Persistence.SavedBuildingEntry>());
            econ.BonfireWarmthSecondsRemaining = 300.0;
            viewport.RefreshWorldState(econ, squad, director.Quests, director.Codex, director.Infirmary, true);
            viewport.SnapLivingVisuals();
            Assert.That(viewport.FxOverlay.ActiveParticleCount, Is.GreaterThan(0), "Grand Citadel must render live ambient FX particles");
            yield return CaptureFrame("03_citadel_late_grand.png");

            // Verify upgrade burst emits golden sparks cleanly
            int beforeBurst = viewport.FxOverlay.ActiveParticleCount;
            viewport.FxOverlay.SpawnUpgradeBurst("blacksmith");
            Assert.That(viewport.FxOverlay.ActiveParticleCount, Is.GreaterThan(beforeBurst), "Upgrade burst must spawn particles");

            // 4. Direct building tap test: clicking blacksmith hotspot button triggers zoom/open flow
            var bsRoot = GameObject.Find("HotspotPin_blacksmith");
            Assert.That(bsRoot, Is.Not.Null);
            var bsBtn = bsRoot!.GetComponentInChildren<Button>(true);
            Assert.That(bsBtn, Is.Not.Null);
            bsBtn!.onClick.Invoke();
            yield return null;
            Assert.That(viewport.IsZoomed, Is.True, "Tapping blacksmith illustration must zoom into building");
        }

        private static void SetBuildingState(LimboTales.Core.Citadel.EconomySimulator econ, string id, bool unlocked, int level, int maxLevel, bool paused)
        {
            var b = econ.FindBuilding(id);
            if (b == null) return;
            b.Unlocked = unlocked;
            b.Level = level;
            b.MaxLevel = maxLevel;
            b.IsPaused = paused;
        }

        private static IEnumerator CaptureFrame(string fileName)
        {
            yield return null;
            string outPath = Path.Combine(ShotDir, fileName);

            var hudCanvasGo = GameObject.Find("CitadelHUDCanvas");
            var canvas = hudCanvasGo != null ? hudCanvasGo.GetComponent<Canvas>() : Object.FindAnyObjectByType<Canvas>();
            var cam = Camera.main;
            RenderMode prevMode = canvas != null ? canvas.renderMode : RenderMode.ScreenSpaceOverlay;
            Camera? prevCam = canvas != null ? canvas.worldCamera : null;
            float prevPlane = canvas != null ? canvas.planeDistance : 10f;
            int prevOrder = canvas != null ? canvas.sortingOrder : 0;
            bool prevOverride = canvas != null && canvas.overrideSorting;

            var diorama = Object.FindAnyObjectByType<CitadelDioramaView>();
            bool dioramaWasActive = diorama != null && diorama.gameObject.activeSelf;
            if (diorama != null) diorama.gameObject.SetActive(false);

            if (canvas != null && cam != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 5f;
                canvas.overrideSorting = true;
                canvas.sortingOrder = 1000;
                Canvas.ForceUpdateCanvases();
            }

            if (cam != null)
            {
                var rt = new RenderTexture(540, 960, 24, RenderTextureFormat.ARGB32);
                var prevTarget = cam.targetTexture;
                var prevActive = RenderTexture.active;
                cam.targetTexture = rt;
                if (canvas != null) Canvas.ForceUpdateCanvases();
                cam.Render();
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(540, 960, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 540, 960), 0, 0);
                tex.Apply();
                File.WriteAllBytes(outPath, tex.EncodeToPNG());
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                Object.Destroy(tex);
                rt.Release();
                Object.Destroy(rt);
            }

            if (canvas != null)
            {
                canvas.renderMode = prevMode;
                canvas.worldCamera = prevCam;
                canvas.planeDistance = prevPlane;
                canvas.overrideSorting = prevOverride;
                canvas.sortingOrder = prevOrder;
            }
            if (diorama != null) diorama.gameObject.SetActive(dioramaWasActive);
            Assert.That(File.Exists(outPath), Is.True, $"Screenshot missing: {outPath}");
        }
    }
}
