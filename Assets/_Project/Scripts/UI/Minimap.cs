using System.Collections.Generic;
using Game.Track;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Миникарта: схема трассы и точки машин.
    /// </summary>
    public class Minimap : MonoBehaviour
    {
        private const int Resolution = 256;
        private const int Padding = 12;
        private const int LineRadius = 2;

        private TrackPath _track;
        private RectTransform _rect;
        private readonly List<RectTransform> _dots = new List<RectTransform>();
        private Bounds _bounds;
        private float _scale;

        public void Initialize(TrackPath track, RectTransform rect)
        {
            _track = track;
            _rect = rect;
            var image = rect.gameObject.AddComponent<RawImage>();
            if (image == null) return;
            image.texture = BuildTexture(track);
            image.raycastTarget = false;
        }

        public void AddDot(Color color, float size)
        {
            var go = new GameObject("Dot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var dot = (RectTransform)go.transform;
            dot.SetParent(_rect, false);
            dot.sizeDelta = new Vector2(size, size);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            _dots.Add(dot);
        }

        public void SetDotPosition(int index, Vector3 worldPosition)
        {
            if (index < 0 || index >= _dots.Count) return;
            Vector2 uv = ToUv(worldPosition);
            float size = _rect.rect.width;
            _dots[index].anchoredPosition = new Vector2((uv.x - 0.5f) * size, (uv.y - 0.5f) * size);
        }

        private Vector2 ToUv(Vector3 world)
        {
            Vector2 uv = new Vector2(world.x - _bounds.min.x, world.z - _bounds.min.z) * _scale;
            uv += new Vector2(Padding, Padding);
            return new Vector2(uv.x / Resolution, uv.y / Resolution);
        }

        private Texture2D BuildTexture(TrackPath track)
        {
            _bounds = new Bounds(track.GetPoint(0), Vector3.zero);
            for (int i = 0; i < track.Count; i += 4) _bounds.Encapsulate(track.GetPoint(i));

            float extent = Mathf.Max(_bounds.size.x, _bounds.size.z);
            _scale = (Resolution - 2f * Padding) / Mathf.Max(1f, extent);

            var texture = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[Resolution * Resolution];
            var clear = new Color32(0, 0, 0, 0);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = clear;

            var line = new Color32(235, 235, 235, 255);
            for (int i = 0; i < track.Count; i++)
            {
                Vector2 uv = ToUv(track.GetPoint(i));
                int cx = Mathf.RoundToInt(uv.x * Resolution);
                int cy = Mathf.RoundToInt(uv.y * Resolution);
                for (int dy = -LineRadius; dy <= LineRadius; dy++)
                {
                    for (int dx = -LineRadius; dx <= LineRadius; dx++)
                    {
                        int x = cx + dx;
                        int y = cy + dy;
                        if (x < 0 || y < 0 || x >= Resolution || y >= Resolution) continue;
                        pixels[y * Resolution + x] = line;
                    }
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }
    }
}
