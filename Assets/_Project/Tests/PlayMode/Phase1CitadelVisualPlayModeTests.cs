#nullable enable
using System.Collections;
using System.IO;
using LimboTales.Presentation.Citadel;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LimboTales.Tests.PlayMode
{
    [TestFixture]
    public sealed class Phase1CitadelVisualPlayModeTests
    {
        private const string ShotDir = @"C:\Users\phiti\.gemini\antigravity\brain\4cf3612b-dfbb-4add-8b8d-e3427857640d\scratch\phase1_shots";

        [UnityTest]
        public IEnumerator CaptureCitadelPhase1States_540x960()
        {
            Directory.CreateDirectory(ShotDir);
            var asyncLoad = SceneManager.LoadSceneAsync("CitadelScene", LoadSceneMode.Single);
            Assert.That(asyncLoad, Is.Not.Null);
            while (!asyncLoad!.isDone) yield return null;

            // Allow Start() & layout rebuild
            for (int i = 0; i < 6; i++) yield return null;

            var director = Object.FindAnyObjectByType<CitadelDirector>();
            Assert.That(director, Is.Not.Null, "CitadelDirector must exist in CitadelScene");
            Assert.That(director!.BonfireWidget, Is.Not.Null, "CitadelBonfireWidgetUI must auto-mount");
            Assert.That(director.ResourceDrawer, Is.Not.Null, "CitadelResourceDrawerUI must auto-mount");
            Assert.That(director.OfflineTimelapse, Is.Not.Null, "CitadelOfflineTimelapseUI must auto-mount");
            Assert.That(director.ContentHub == null || !director.ContentHub.gameObject.activeSelf, Is.True, "Legacy ContentHub must be retired/hidden");

            // 1. Exterior + 5-stack bonfire widget + diegetic pins + 3-anchor dock
            yield return CaptureFrame("01_citadel_exterior_bonfire.png");

            // 2. 28-Resource Cylinder Drawer (Basic / Farming / Rare tabs)
            director.OpenResourceDrawer(0);
            yield return null;
            yield return null;
            yield return CaptureFrame("02_resource_drawer_28.png");
            director.ResourceDrawer!.Close();

            // 3. 24h Offline Pocket-Watch Timelapse Modal (2 hours = 7200s)
            director.OpenCanonicalOfflineTimelapse(7200);
            for (int i = 0; i < 6; i++) yield return null;
            yield return CaptureFrame("03_offline_timelapse_24h.png");
            director.OfflineTimelapse!.Hide();

            // 4. Facility Stage Modal (Blacksmith)
            director.OpenFacilityImmediate("blacksmith");
            for (int i = 0; i < 6; i++) yield return null;
            yield return CaptureFrame("04_facility_blacksmith_stage.png");
        }

        private static IEnumerator CaptureFrame(string fileName)
        {
            // Avoid WaitForEndOfFrame() which can stall under Unity -batchmode
            yield return null;
            string outPath = Path.Combine(ShotDir, fileName);

            // Render via main camera + ScreenSpaceCamera canvas into exact 540x960 RT for deterministic batchmode output
            var hudCanvasGo = GameObject.Find("CitadelHUDCanvas");
            var canvas = hudCanvasGo != null ? hudCanvasGo.GetComponent<Canvas>() : Object.FindAnyObjectByType<Canvas>();
            var cam = Camera.main;
            RenderMode prevMode = canvas != null ? canvas.renderMode : RenderMode.ScreenSpaceOverlay;
            Camera? prevCam = canvas != null ? canvas.worldCamera : null;
            float prevPlane = canvas != null ? canvas.planeDistance : 10f;
            int prevOrder = canvas != null ? canvas.sortingOrder : 0;
            bool prevOverride = canvas != null && canvas.overrideSorting;

            // Hide legacy world-space diorama sprites while verifying the Hamlet UI Canvas layer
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
                // Two renders ensure ScreenSpaceCamera CanvasScaler resolves 540x960 cleanly on first shot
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
            else
            {
                ScreenCapture.CaptureScreenshot(outPath);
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
