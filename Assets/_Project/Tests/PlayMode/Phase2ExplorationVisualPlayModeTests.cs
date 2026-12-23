#nullable enable
using System.Collections;
using System.IO;
using LimboTales.Core.Exploration;
using LimboTales.Data;
using LimboTales.Presentation.Citadel;
using LimboTales.Presentation.Exploration;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LimboTales.Tests.PlayMode
{
    [TestFixture]
    public sealed class Phase2ExplorationVisualPlayModeTests
    {
        private const string ShotDir = @"C:\Users\phiti\.gemini\antigravity\brain\4cf3612b-dfbb-4add-8b8d-e3427857640d\scratch\phase2_shots";

        [UnityTest]
        public IEnumerator CapturePhase2ExpeditionAndExploration_540x960()
        {
            Directory.CreateDirectory(ShotDir);

            // 1. CitadelScene -> ExpeditionPrepModalUI open
            var citLoad = SceneManager.LoadSceneAsync("CitadelScene", LoadSceneMode.Single);
            Assert.That(citLoad, Is.Not.Null);
            while (!citLoad!.isDone) yield return null;
            for (int i = 0; i < 6; i++) yield return null;

            var citDir = Object.FindAnyObjectByType<CitadelDirector>();
            Assert.That(citDir, Is.Not.Null);
            Assert.That(citDir!.ExpeditionPrepModal, Is.Not.Null);
            citDir.ExpeditionPrepModal!.Open(11, 3); // Show 11F Avici tier row too!
            yield return null;
            yield return null;
            yield return CaptureCanvas("CitadelHUDCanvas", "01_expedition_prep_diorama.png", hideDiorama: true);

            // 2. ExplorationScene -> Torch 3-flame strip + high danger vignette
            BattleSessionBridge.SelectedExpeditionFloor = 1;
            var expLoad = SceneManager.LoadSceneAsync("ExplorationScene", LoadSceneMode.Single);
            Assert.That(expLoad, Is.Not.Null);
            while (!expLoad!.isDone) yield return null;
            for (int i = 0; i < 6; i++) yield return null;

            var expDir = Object.FindAnyObjectByType<ExplorationDirector>();
            Assert.That(expDir, Is.Not.Null);
            Assert.That(expDir!.DiegeticOverlay, Is.Not.Null);
            expDir.Simulator!.State.TorchTurns = 3;
            expDir.Simulator.State.IsEtherTorchActive = true;
            expDir.Simulator.State.DangerValue = 82;
            expDir.Simulator.State.MaxDanger = 100;
            expDir.Simulator.State.DangerPercent = 82;
            expDir.DiegeticOverlay!.RefreshStatusStrip(expDir.Simulator.State, transportTurnsRemaining: 3);
            yield return null;
            yield return CaptureCanvas(null, "02_exploration_torch_danger.png", hideDiorama: false);

            // 3. Tarot Floor Event
            var sampleEv = new ExplorationEventDef
            {
                Id = "sample_tarot",
                Floor = 1,
                Title = "금빛 보물 석관",
                Options =
                {
                    new ExplorationEventOptionDef { Id = "o1", Label = "열쇠 해금", Effect = ExplorationOptionEffect.GainGold, Value = 180 },
                    new ExplorationEventOptionDef { Id = "o2", Label = "마력 정화", Effect = ExplorationOptionEffect.HealPartyPct, Value = 0.35 },
                    new ExplorationEventOptionDef { Id = "o3", Label = "강제 개봉", Effect = ExplorationOptionEffect.TriggerAmbush }
                }
            };
            expDir.OpenTarotEventPreview(sampleEv);
            yield return null;
            yield return CaptureCanvas(null, "03_tarot_floor_event.png", hideDiorama: false);

            // 4. Grid Bag + 5G/Toad tally + transport chip
            expDir.Simulator.State.Bag.ClaimSquadBattleDrops(new[]
            {
                ("crystal", 2, "수정"), ("void_shard", 1, "공허"), ("silk", 3, "비단"),
                ("coal", 4, "석탄"), ("wood", 5, "목재")
            }, hasGoldenToad: false);
            expDir.OpenBagOverlay();
            yield return null;
            yield return CaptureCanvas(null, "04_bag_transport_camp.png", hideDiorama: false);
        }

        private static IEnumerator CaptureCanvas(string? canvasName, string fileName, bool hideDiorama)
        {
            yield return null;
            string outPath = Path.Combine(ShotDir, fileName);

            Canvas? canvas = null;
            if (!string.IsNullOrEmpty(canvasName))
            {
                var go = GameObject.Find(canvasName);
                if (go != null) canvas = go.GetComponent<Canvas>();
            }
            if (canvas == null)
            {
                foreach (var c in Object.FindObjectsByType<Canvas>())
                {
                    if (c.renderMode == RenderMode.ScreenSpaceOverlay || (canvas == null && c.isRootCanvas))
                        canvas = c;
                }
            }
            var cam = Camera.main;
            RenderMode prevMode = canvas != null ? canvas.renderMode : RenderMode.ScreenSpaceOverlay;
            Camera? prevCam = canvas != null ? canvas.worldCamera : null;
            float prevPlane = canvas != null ? canvas.planeDistance : 10f;
            int prevOrder = canvas != null ? canvas.sortingOrder : 0;
            bool prevOverride = canvas != null && canvas.overrideSorting;

            CitadelDioramaView? diorama = hideDiorama ? Object.FindAnyObjectByType<CitadelDioramaView>() : null;
            bool dWasActive = diorama != null && diorama.gameObject.activeSelf;
            if (diorama != null) diorama.gameObject.SetActive(false);

            CorridorWalker? walker = !hideDiorama ? Object.FindAnyObjectByType<CorridorWalker>() : null;
            bool wWasActive = walker != null && walker.gameObject.activeSelf;
            if (walker != null) walker.gameObject.SetActive(false);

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
            if (walker != null) walker.gameObject.SetActive(wWasActive);
            Assert.That(File.Exists(outPath), Is.True, $"Missing shot: {outPath}");
        }
    }
}
