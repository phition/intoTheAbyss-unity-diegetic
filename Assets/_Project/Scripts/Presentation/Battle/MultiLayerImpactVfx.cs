#nullable enable
using System.Collections;
using System.Collections.Generic;
using LimboTales.Data;
using UnityEngine;

namespace LimboTales.Presentation.Battle
{
    public sealed class MultiLayerImpactVfx : MonoBehaviour
    {
        private static readonly Queue<GameObject> ActiveScorchDecals = new Queue<GameObject>();
        private const int MaxScorchDecals = 10;

        public static void Spawn(
            PrototypeDataAsset? data,
            Vector3 worldPos,
            Color accentColor,
            float scale = 1f,
            bool spawnScorchDecal = true,
            float speedMultiplier = 1f)
        {
            if (data == null) return;
            float clampedSpeed = Mathf.Max(1f, speedMultiplier);

            var root = new GameObject("MultiLayerImpactVfx");
            root.transform.position = worldPos;
            var runner = root.AddComponent<MultiLayerImpactVfx>();
            runner.Play(data, worldPos, accentColor, scale, spawnScorchDecal, clampedSpeed);
        }

        private void Play(
            PrototypeDataAsset data,
            Vector3 worldPos,
            Color accentColor,
            float scale,
            bool spawnScorchDecal,
            float speedMultiplier)
        {
            StartCoroutine(AnimateShockwaveAndShards(data, worldPos, accentColor, scale, speedMultiplier));

            if (spawnScorchDecal && data.vfxScorchDecalSprite != null)
            {
                SpawnFloorScorchDecal(data.vfxScorchDecalSprite, worldPos, accentColor, scale);
            }
        }

        private IEnumerator AnimateShockwaveAndShards(
            PrototypeDataAsset data,
            Vector3 origin,
            Color accentColor,
            float scale,
            float speedMultiplier)
        {
            // Layer 1: Expanding HDR Shockwave Ring
            SpriteRenderer? ringSr = null;
            if (data.vfxShockwaveRingSprite != null)
            {
                var ringGo = new GameObject("ShockwaveRing");
                ringGo.transform.SetParent(transform, false);
                ringGo.transform.localPosition = Vector3.zero;
                ringGo.transform.localScale = Vector3.one * (0.25f * scale);
                ringSr = ringGo.AddComponent<SpriteRenderer>();
                ringSr.sprite = data.vfxShockwaveRingSprite;
                ringSr.sortingLayerName = "VFX";
                ringSr.sortingOrder = 42;
                Color hdrTint = accentColor * 1.45f;
                hdrTint.a = 0.95f;
                ringSr.color = hdrTint;
            }

            // Layer 2: 8 ballistic pixel debris shards with ground bounce
            const int shardCount = 8;
            var shards = new Transform[shardCount];
            var shardRenderers = new SpriteRenderer[shardCount];
            var velocities = new Vector2[shardCount];
            float floorY = -0.55f;

            Sprite? shardSprite = data.vfxPixelShardSprite != null ? data.vfxPixelShardSprite : data.whitePixelSprite;
            for (int i = 0; i < shardCount; i++)
            {
                var sGo = new GameObject($"Shard_{i}");
                sGo.transform.SetParent(transform, false);
                sGo.transform.localPosition = new Vector3(
                    UnityEngine.Random.Range(-0.12f, 0.12f),
                    UnityEngine.Random.Range(-0.08f, 0.12f),
                    0f);
                float shardScale = UnityEngine.Random.Range(0.75f, 1.35f) * Mathf.Clamp(scale, 0.8f, 1.5f);
                sGo.transform.localScale = Vector3.one * shardScale;
                var sr = sGo.AddComponent<SpriteRenderer>();
                sr.sprite = shardSprite;
                sr.sortingLayerName = "VFX";
                sr.sortingOrder = 44;
                Color shardHdr = Color.Lerp(accentColor, Color.white, i % 2 == 0 ? 0.35f : 0.10f) * 1.4f;
                shardHdr.a = 1f;
                sr.color = shardHdr;

                float angle = (i / (float)shardCount) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.25f, 0.25f);
                float speed = UnityEngine.Random.Range(1.8f, 3.8f) * Mathf.Max(0.85f, scale * 0.9f);
                velocities[i] = new Vector2(Mathf.Cos(angle) * speed, Mathf.Abs(Mathf.Sin(angle)) * speed + 1.4f);

                shards[i] = sGo.transform;
                shardRenderers[i] = sr;
            }

            float ringDur = 0.30f / speedMultiplier;
            float shardDur = 0.42f / speedMultiplier;
            float elapsed = 0f;

            while (elapsed < shardDur)
            {
                float dt = Time.deltaTime;
                elapsed += dt;

                if (ringSr != null)
                {
                    float rp = Mathf.Clamp01(elapsed / ringDur);
                    ringSr.gameObject.SetActive(rp < 1f);
                    if (rp < 1f)
                    {
                        float ease = 1f - (1f - rp) * (1f - rp);
                        ringSr.transform.localScale = Vector3.one * Mathf.Lerp(0.25f * scale, 1.90f * scale, ease);
                        Color rc = ringSr.color;
                        rc.a = (1f - rp) * 0.95f;
                        ringSr.color = rc;
                    }
                }

                float sp = Mathf.Clamp01(elapsed / shardDur);
                for (int i = 0; i < shardCount; i++)
                {
                    velocities[i].y -= 9.5f * dt * speedMultiplier;
                    Vector3 lp = shards[i].localPosition + (Vector3)(velocities[i] * (dt * speedMultiplier));
                    if (lp.y < floorY)
                    {
                        lp.y = floorY;
                        velocities[i].y = Mathf.Abs(velocities[i].y) * 0.42f;
                        velocities[i].x *= 0.65f;
                    }
                    shards[i].localPosition = lp;
                    shards[i].Rotate(0f, 0f, 360f * dt * (i % 2 == 0 ? 1f : -1f));
                    Color sc = shardRenderers[i].color;
                    sc.a = 1f - (sp * sp);
                    shardRenderers[i].color = sc;
                }

                yield return null;
            }

            Destroy(gameObject);
        }

        private static void SpawnFloorScorchDecal(Sprite scorchSprite, Vector3 impactPos, Color accentColor, float scale)
        {
            while (ActiveScorchDecals.Count > 0 && ActiveScorchDecals.Peek() == null)
            {
                ActiveScorchDecals.Dequeue();
            }
            while (ActiveScorchDecals.Count >= MaxScorchDecals)
            {
                var oldest = ActiveScorchDecals.Dequeue();
                if (oldest != null) Destroy(oldest);
            }

            var decalGo = new GameObject("FloorScorchDecal");
            decalGo.transform.position = new Vector3(impactPos.x, impactPos.y - 0.52f, 0f);
            decalGo.transform.localScale = Vector3.one * Mathf.Clamp(scale, 0.85f, 1.55f);
            var sr = decalGo.AddComponent<SpriteRenderer>();
            sr.sprite = scorchSprite;
            sr.sortingLayerName = "StageFloor";
            sr.sortingOrder = 6;
            sr.color = Color.Lerp(new Color(0.22f, 0.16f, 0.24f, 0.85f), new Color(accentColor.r, accentColor.g, accentColor.b, 0.85f), 0.30f);

            var fader = decalGo.AddComponent<ScorchDecalFade>();
            fader.BeginFade(sr, 5.5f);
            ActiveScorchDecals.Enqueue(decalGo);
        }

        private sealed class ScorchDecalFade : MonoBehaviour
        {
            public void BeginFade(SpriteRenderer sr, float lifetime)
            {
                StartCoroutine(FadeCoroutine(sr, lifetime));
            }

            private IEnumerator FadeCoroutine(SpriteRenderer sr, float lifetime)
            {
                float hold = lifetime * 0.55f;
                yield return new WaitForSeconds(hold);
                float fadeDur = lifetime - hold;
                float elapsed = 0f;
                Color startCol = sr.color;
                while (elapsed < fadeDur)
                {
                    elapsed += Time.deltaTime;
                    float u = Mathf.Clamp01(elapsed / fadeDur);
                    sr.color = new Color(startCol.r, startCol.g, startCol.b, startCol.a * (1f - u));
                    yield return null;
                }
                Destroy(gameObject);
            }
        }
    }
}
