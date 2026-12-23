#nullable enable
using System.Collections;
using System.IO;
using LimboTales.Presentation.Battle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LimboTales.Tests.PlayMode
{
    [TestFixture]
    public sealed class Phase3BattleVisualPlayModeTests
    {
        private const string ShotDir = @"C:\Users\phiti\.gemini\antigravity\brain\4cf3612b-dfbb-4add-8b8d-e3427857640d\scratch\phase3_shots";

        [UnityTest]
        public IEnumerator CapturePhase3BattleStates_540x960()
        {
            Directory.CreateDirectory(ShotDir);

            var load = SceneManager.LoadSceneAsync("BattlePrototype", LoadSceneMode.Single);
            Assert.That(load, Is.Not.Null);
            while (!load!.isDone) yield return null;
            for (int i = 0; i < 6; i++) yield return null;

            var dir = Object.FindAnyObjectByType<BattleDirector>();
            Assert.That(dir, Is.Not.Null);
            Assert.That(dir!.DiegeticOverlay, Is.Not.Null);

            // Switch to manual so captures remain deterministic
            if (dir.AutoBattleEnabled) dir.ToggleAutoBattle();
            yield return null;

            // 1. Normal tactical combat + enemy front/back + weapon trait + floor MP/K + flee + combo preview
            dir.ForceComboPreviewForTest();
            yield return null;
            yield return CaptureBattleCanvas("01_battle_tactical_combo.png");

            // 2. 5-slot FIFO Fever ready + weekly RPS + enemy 6-combo danger pill
            dir.ForceFeverFullPreviewForTest();
            yield return null;
            yield return CaptureBattleCanvas("02_battle_fever_fifo_rps.png");

            // 3. Boss charging BREAK crystal bar + Overcharge purple frame + locked flee
            dir.ForceBossChargingPreviewForTest(overcharged: true);
            Assert.That(dir.DiegeticOverlay!.IsBossBreakVisible, Is.True);
            Assert.That(dir.DiegeticOverlay.IsFleeLocked, Is.True);
            yield return null;
            yield return CaptureBattleCanvas("03_battle_boss_break_overcharge.png");

            // 4. Death's Door crimson heartbeat vignette + 3-flame pips
            dir.ForceDeathsDoorPreviewForTest(countdown: 3);
            Assert.That(dir.DiegeticOverlay.IsDeathsDoorVisible, Is.True);
            yield return null;
            yield return CaptureBattleCanvas("04_battle_deaths_door_vignette.png");
        }

        private static IEnumerator CaptureBattleCanvas(string fileName)
        {
            yield return null;
            string outPath = Path.Combine(ShotDir, fileName);

            Canvas? canvas = null;
            var go = GameObject.Find("BattleHUDCanvas");
            if (go != null) canvas = go.GetComponent<Canvas>();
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
            int prevLayerId = canvas != null ? canvas.sortingLayerID : 0;
            bool prevOverride = canvas != null && canvas.overrideSorting;

            if (canvas != null && cam != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 5f;
                canvas.overrideSorting = true;
                canvas.sortingLayerName = "WorldUI";
                canvas.sortingOrder = 32000;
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
                canvas.sortingLayerID = prevLayerId;
                canvas.sortingOrder = prevOrder;
            }
        }
    }
}
