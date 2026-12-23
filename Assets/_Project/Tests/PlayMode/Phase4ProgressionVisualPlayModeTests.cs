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
    public sealed class Phase4ProgressionVisualPlayModeTests
    {
        private const string ShotDir = @"C:\Users\phiti\.gemini\antigravity\brain\4cf3612b-dfbb-4add-8b8d-e3427857640d\scratch\phase4_shots";

        [UnityTest]
        public IEnumerator CapturePhase4Workbenches_540x960()
        {
            Directory.CreateDirectory(ShotDir);

            var load = SceneManager.LoadSceneAsync("CitadelScene", LoadSceneMode.Single);
            Assert.That(load, Is.Not.Null);
            while (!load!.isDone) yield return null;
            for (int i = 0; i < 6; i++) yield return null;

            var dir = Object.FindAnyObjectByType<CitadelDirector>();
            Assert.That(dir, Is.Not.Null);
            Assert.That(dir!.ForgeWorkbench, Is.Not.Null);
            Assert.That(dir.AlchemyWorkbench, Is.Not.Null);
            Assert.That(dir.HeroConstellationUI, Is.Not.Null);

            // 1. Forge Workbench — Enhance & Awaken tab (+3/+7/+10 keyholes, 3-color bar, 0/3 shards)
            dir.ForgeWorkbench!.Open(1);
            yield return null;
            yield return CaptureCanvas("01_forge_enhance_awaken.png");
            dir.ForgeWorkbench.Close();

            // 2. Alchemy Workbench — 44-recipe crafting tab
            dir.AlchemyWorkbench!.Open(1);
            yield return null;
            yield return CaptureCanvas("02_alchemy_44recipes.png");
            dir.AlchemyWorkbench.Close();

            // 3. Hero Detail — 36-class constellation tree + A vs B diff + 6-stat diamond
            dir.HeroConstellationUI!.Open(2);
            yield return null;
            yield return CaptureCanvas("03_hero_36class_constellation.png");

            // 4. Hero Detail — Bond Triangle (0..150 honest else-if)
            dir.HeroConstellationUI.Open(3);
            yield return null;
            yield return CaptureCanvas("04_hero_bond_triangle.png");
            dir.HeroConstellationUI.Close();
        }

        private static IEnumerator CaptureCanvas(string fileName)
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
        }
    }
}
