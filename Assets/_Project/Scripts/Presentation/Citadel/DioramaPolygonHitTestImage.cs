#nullable enable
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LimboTales.Presentation.Citadel
{
    /// <summary>
    /// Transparent architectural silhouette raycast image so empty corner sky/stairs
    /// fall through cleanly instead of stealing neighbor taps, while the nameplate
    /// ribbon always remains clickable.
    /// </summary>
    public sealed class DioramaPolygonHitTestImage : Image
    {
        public Vector2[] normalizedPolygon = Array.Empty<Vector2>();
        public Rect nameplateHitRect = new Rect(0.08f, 0.00f, 0.84f, 0.14f);

        public override bool IsRaycastLocationValid(Vector2 screenPoint, Camera? eventCamera)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out var localPoint))
                return false;

            var r = rectTransform.rect;
            if (r.width <= 0.001f || r.height <= 0.001f)
                return false;

            float u = (localPoint.x - r.xMin) / r.width;
            float v = (localPoint.y - r.yMin) / r.height;
            return ContainsNormalizedPoint(new Vector2(u, v));
        }

        public bool ContainsNormalizedPoint(Vector2 uv)
        {
            if (nameplateHitRect.Contains(uv))
                return true;

            if (normalizedPolygon == null || normalizedPolygon.Length < 3)
                return uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f;

            return IsPointInPolygon(uv, normalizedPolygon);
        }

        private static bool IsPointInPolygon(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            int count = poly.Length;
            for (int i = 0, j = count - 1; i < count; j = i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[j];
                bool intersect = ((a.y > p.y) != (b.y > p.y)) &&
                                 (p.x < (b.x - a.x) * (p.y - a.y) / ((b.y - a.y) + 1e-6f) + a.x);
                if (intersect) inside = !inside;
            }
            return inside;
        }

        /// <summary>
        /// Hand-tuned bottom-left normalized silhouettes (0..1) matching the 756x1344 master Citadel artwork.
        /// Empty upper-left / upper-right sky corners are intentionally excluded.
        /// </summary>
        public static Vector2[] GetSilhouetteForKey(string key)
        {
            return (key ?? string.Empty).ToLowerInvariant() switch
            {
                // Domed astral observatory with left annex & telescope tip
                "codex" => new[]
                {
                    new Vector2(0.08f, 0.14f), new Vector2(0.92f, 0.14f), new Vector2(0.92f, 0.56f),
                    new Vector2(0.76f, 0.88f), new Vector2(0.50f, 0.94f), new Vector2(0.28f, 0.84f),
                    new Vector2(0.20f, 0.52f), new Vector2(0.08f, 0.44f)
                },
                // Tall watchtower spire + crimson banner + side turrets
                "quests" => new[]
                {
                    new Vector2(0.10f, 0.14f), new Vector2(0.90f, 0.14f), new Vector2(0.94f, 0.50f),
                    new Vector2(0.74f, 0.58f), new Vector2(0.74f, 0.92f), new Vector2(0.42f, 0.92f),
                    new Vector2(0.38f, 0.56f), new Vector2(0.10f, 0.48f)
                },
                // Fortified knight barracks with crenellated corner towers
                "barracks" => new[]
                {
                    new Vector2(0.06f, 0.16f), new Vector2(0.94f, 0.16f), new Vector2(0.94f, 0.78f),
                    new Vector2(0.68f, 0.84f), new Vector2(0.42f, 0.84f), new Vector2(0.06f, 0.78f)
                },
                // Arched gothic soul obelisk shrine with pointed spire
                "sanctuary" => new[]
                {
                    new Vector2(0.12f, 0.14f), new Vector2(0.88f, 0.14f), new Vector2(0.90f, 0.56f),
                    new Vector2(0.70f, 0.82f), new Vector2(0.50f, 0.96f), new Vector2(0.30f, 0.82f),
                    new Vector2(0.10f, 0.56f)
                },
                // Stone forge with tall left chimney + right anvil awning
                "blacksmith" => new[]
                {
                    new Vector2(0.06f, 0.14f), new Vector2(0.94f, 0.14f), new Vector2(0.94f, 0.56f),
                    new Vector2(0.66f, 0.66f), new Vector2(0.44f, 0.86f), new Vector2(0.22f, 0.86f),
                    new Vector2(0.16f, 0.58f), new Vector2(0.06f, 0.50f)
                },
                // Glass-domed alchemical conservatory with side pipes
                "alchemy" => new[]
                {
                    new Vector2(0.10f, 0.14f), new Vector2(0.90f, 0.14f), new Vector2(0.92f, 0.56f),
                    new Vector2(0.76f, 0.82f), new Vector2(0.50f, 0.94f), new Vector2(0.24f, 0.82f),
                    new Vector2(0.08f, 0.56f)
                },
                // Pointed gabled gothic abbey infirmary
                "infirmary" => new[]
                {
                    new Vector2(0.10f, 0.14f), new Vector2(0.94f, 0.14f), new Vector2(0.94f, 0.62f),
                    new Vector2(0.56f, 0.86f), new Vector2(0.38f, 0.94f), new Vector2(0.14f, 0.66f)
                },
                // Timber-and-stone gothic tavern inn with steep roof
                "tavern" => new[]
                {
                    new Vector2(0.06f, 0.14f), new Vector2(0.92f, 0.14f), new Vector2(0.94f, 0.58f),
                    new Vector2(0.66f, 0.88f), new Vector2(0.36f, 0.90f), new Vector2(0.08f, 0.56f)
                },
                // Shadowed midnight black-market bazaar archway
                "market" => new[]
                {
                    new Vector2(0.10f, 0.14f), new Vector2(0.90f, 0.14f), new Vector2(0.90f, 0.66f),
                    new Vector2(0.70f, 0.86f), new Vector2(0.30f, 0.86f), new Vector2(0.10f, 0.66f)
                },
                // Iron-gated ancestral cemetery crypts
                "cemetery" => new[]
                {
                    new Vector2(0.06f, 0.18f), new Vector2(0.96f, 0.18f), new Vector2(0.96f, 0.72f),
                    new Vector2(0.74f, 0.88f), new Vector2(0.48f, 0.76f), new Vector2(0.22f, 0.78f),
                    new Vector2(0.06f, 0.54f)
                },
                // Sawmill shed, logs & wooden quarry crane
                "production" => new[]
                {
                    new Vector2(0.04f, 0.24f), new Vector2(0.92f, 0.24f), new Vector2(0.92f, 0.64f),
                    new Vector2(0.74f, 0.84f), new Vector2(0.46f, 0.82f), new Vector2(0.18f, 0.76f),
                    new Vector2(0.04f, 0.52f)
                },
                // Circular stone ark bonfire & rising sacred flame
                "bonfire" => new[]
                {
                    new Vector2(0.10f, 0.24f), new Vector2(0.90f, 0.24f), new Vector2(0.92f, 0.52f),
                    new Vector2(0.72f, 0.70f), new Vector2(0.56f, 0.94f), new Vector2(0.38f, 0.70f),
                    new Vector2(0.12f, 0.50f)
                },
                _ => new[]
                {
                    new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.05f),
                    new Vector2(0.95f, 0.95f), new Vector2(0.05f, 0.95f)
                }
            };
        }
    }

    /// <summary>
    /// Subtle hover/focus glow relay mounted on each building's polygon hitbox.
    /// </summary>
    public sealed class DioramaBuildingHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private Action<string, bool>? _onHoverChanged;
        private string _key = string.Empty;

        public void Bind(string key, Action<string, bool> onHoverChanged)
        {
            _key = key;
            _onHoverChanged = onHoverChanged;
        }

        public void OnPointerEnter(PointerEventData eventData) => _onHoverChanged?.Invoke(_key, true);
        public void OnPointerExit(PointerEventData eventData) => _onHoverChanged?.Invoke(_key, false);
    }
}
