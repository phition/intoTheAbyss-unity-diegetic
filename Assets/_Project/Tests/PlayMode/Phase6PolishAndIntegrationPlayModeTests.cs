#nullable enable
using System.Collections;
using System.IO;
using LimboTales.Presentation.Battle;
using LimboTales.Presentation.Citadel;
using LimboTales.Presentation.Common;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LimboTales.Tests.PlayMode
{
    [TestFixture]
    public sealed class Phase6PolishAndIntegrationPlayModeTests
    {
        private const string ShotDir = @"C:\Users\phiti\.gemini\antigravity\brain\4cf3612b-dfbb-4add-8b8d-e3427857640d\scratch\phase6_shots";

        [UnityTest]
        public IEnumerator Haptics_AudioDucking_UiPolish_And13FacilityAdvisors_WorkEndToEnd()
        {
            Directory.CreateDirectory(ShotDir);

            // 1. HapticFeedbackService tests
            bool prevHaptics = HapticFeedbackService.IsEnabled;
            HapticFeedbackService.SetEnabled(true);
            HapticFeedbackService.ResetStatsForTest();
            Assert.That(HapticFeedbackService.Trigger(HapticStyle.Light, bypassCooldown: true), Is.True);
            Assert.That(HapticFeedbackService.Trigger(HapticStyle.Medium, bypassCooldown: false), Is.False, "Cooldown must suppress back-to-back haptics");
            Assert.That(HapticFeedbackService.Trigger(HapticStyle.Heavy, bypassCooldown: true), Is.True);
            Assert.That(HapticFeedbackService.Trigger(HapticStyle.Warning, bypassCooldown: true), Is.True);
            Assert.That(HapticFeedbackService.Trigger(HapticStyle.Success, bypassCooldown: true), Is.True);
            Assert.That(HapticFeedbackService.TriggerCount, Is.EqualTo(4));
            Assert.That(HapticFeedbackService.LastTriggeredStyle, Is.EqualTo(HapticStyle.Success));

            HapticFeedbackService.SetEnabled(false);
            Assert.That(HapticFeedbackService.Trigger(HapticStyle.Heavy, bypassCooldown: true), Is.False, "Disabled haptics must not fire");
            HapticFeedbackService.SetEnabled(prevHaptics);

            // 2. Load CitadelScene & verify runtime polish integration
            var load = SceneManager.LoadSceneAsync("CitadelScene", LoadSceneMode.Single);
            Assert.That(load, Is.Not.Null);
            while (!load!.isDone) yield return null;
            for (int i = 0; i < 6; i++) yield return null;

            var dir = Object.FindAnyObjectByType<CitadelDirector>();
            Assert.That(dir, Is.Not.Null);

            // Audio ducking & semantic UI SFX
            var audio = Object.FindAnyObjectByType<BattleAudioPlayer>();
            if (audio != null)
            {
                audio.SetBgmDucking(true);
                Assert.That(audio.IsBgmDucked, Is.True);
                audio.PlayUiSfx("confirm", 0.5f);
                audio.PlayUiSfx("forge", 0.5f);
                audio.PlayUiSfx("magic", 0.5f);
                audio.SetBgmDucking(false);
                Assert.That(audio.IsBgmDucked, Is.False);
            }

            // Runtime workbenches must have UiPanelPopTween + UiButtonJuice
            GameObject?[] workbenches =
            {
                dir!.ForgeWorkbench?.gameObject,
                dir.AlchemyWorkbench?.gameObject,
                dir.HeroConstellationUI?.gameObject,
                dir.UtilityWorkbench?.gameObject,
                dir.QuestsCodexBoard?.gameObject,
                dir.EndgameGateBoard?.gameObject,
                dir.ExpeditionPrepModal?.gameObject
            };
            foreach (var wb in workbenches)
            {
                Assert.That(wb, Is.Not.Null, "Expected runtime workbench to be mounted");
                Assert.That(wb!.GetComponent<UiPanelPopTween>(), Is.Not.Null, $"Missing UiPanelPopTween on {wb.name}");
                var buttons = wb.GetComponentsInChildren<Button>(true);
                Assert.That(buttons.Length, Is.GreaterThan(0), $"Expected buttons on {wb.name}");
                Assert.That(buttons[0].GetComponent<UiButtonJuice>(), Is.Not.Null, $"Missing UiButtonJuice on {wb.name}");
            }

            // 3. All 13 Facility Advisors reachable cleanly via CitadelDirector.ShowFacilityAdvisor
            Assert.That(dir.ShowFacilityAdvisor("nonexistent_xyz"), Is.False);
            string[] advisorKeys =
            {
                "bonfire", "butchery", "storage", "cabin", "lumberCamp", "quarry",
                "tavern", "blacksmith", "infirmary", "alchemy", "market", "sanctuary", "arenaGate"
            };
            int shownCount = 0;
            foreach (var k in advisorKeys)
            {
                Assert.That(dir.ShowFacilityAdvisor(k), Is.True, $"Missing facility advisor for '{k}'");
                shownCount++;
                Assert.That(dir.OnboardingOverlay!.PunchlineText.Length, Is.LessThanOrEqualTo(60));
            }
            Assert.That(shownCount, Is.EqualTo(13), "All 13 canonical facility advisors must be reachable");

            // Verify dynamic spotlight reticle alignment to Living Diorama building bounds
            Assert.That(dir.ShowFacilityAdvisor("bonfire"), Is.True);
            var bfRect = dir.OnboardingOverlay!.CurrentSpotlightAnchorRect;
            Assert.That(bfRect.xMin, Is.GreaterThanOrEqualTo(0.55f), $"Bonfire reticle should sit on right side, got {bfRect}");

            // Capture blacksmith advisor overlay over Living Citadel Diorama
            Assert.That(dir.ShowFacilityAdvisor("blacksmith"), Is.True);
            var bsRect = dir.OnboardingOverlay.CurrentSpotlightAnchorRect;
            Assert.That(bsRect.xMin, Is.LessThanOrEqualTo(0.05f), $"Blacksmith reticle should start near left edge, got {bsRect}");
            Assert.That(bsRect.xMax, Is.LessThanOrEqualTo(0.40f), $"Blacksmith reticle should stay in left column, got {bsRect}");
            yield return null;
            yield return null;
            yield return CaptureFrame("02_facility_advisor_overlay.png");
            dir.OnboardingOverlay.Hide();
        }

        private static IEnumerator CaptureFrame(string fileName)
        {
            yield return null;
            string outPath = Path.Combine(ShotDir, fileName);

            var go = GameObject.Find("CitadelHUDCanvas");
            var canvas = go != null ? go.GetComponent<Canvas>() : Object.FindAnyObjectByType<Canvas>();
            var cam = Camera.main;
            RenderMode prevMode = canvas != null ? canvas.renderMode : RenderMode.ScreenSpaceOverlay;
            Camera? prevCam = canvas != null ? canvas.worldCamera : null;
            float prevPlane = canvas != null ? canvas.planeDistance : 10f;
            int prevOrder = canvas != null ? canvas.sortingOrder : 0;
            bool prevOverride = canvas != null && canvas.overrideSorting;

            var diorama = Object.FindAnyObjectByType<CitadelDioramaView>();
            bool dWasActive = diorama != null && diorama.gameObject.activeSelf;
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
            if (diorama != null) diorama.gameObject.SetActive(dWasActive);
            Assert.That(File.Exists(outPath), Is.True, $"Screenshot missing: {outPath}");
        }
    }
}
