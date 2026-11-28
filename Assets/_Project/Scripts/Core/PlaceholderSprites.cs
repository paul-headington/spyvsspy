using UnityEngine;

namespace Spy.Core
{
    /// <summary>Runtime-generated greybox sprites so the prototype needs no art assets.</summary>
    public static class PlaceholderSprites
    {
        static Sprite _square, _circle, _ring;

        /// <summary>1×1 world-unit white square.</summary>
        public static Sprite Square => _square ??= CreateSquare();

        /// <summary>1-world-unit-diameter white circle.</summary>
        public static Sprite Circle => _circle ??= CreateCircle(64);

        /// <summary>1-world-unit-diameter white ring (a flat ellipse when scaled), e.g. to mark your own player.</summary>
        public static Sprite Ring => _ring ??= CreateRing(64, 0.2f);

        static Sprite CreateSquare()
        {
            var tex = new Texture2D(4, 4) { filterMode = FilterMode.Point, name = "Square" };
            var px = new Color32[16];
            for (int i = 0; i < px.Length; i++) px[i] = Color.white;
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
        }

        static Sprite CreateRing(int size, float thickness)
        {
            var tex = new Texture2D(size, size) { filterMode = FilterMode.Bilinear, name = "Ring" };
            var px = new Color32[size * size];
            float r = size / 2f, inner = r * (1f - thickness);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float a = Mathf.Clamp01(r - d) * Mathf.Clamp01(d - inner);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        static Sprite CreateCircle(int size)
        {
            var tex = new Texture2D(size, size) { filterMode = FilterMode.Bilinear, name = "Circle" };
            var px = new Color32[size * size];
            float r = size / 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                byte a = (byte)(Mathf.Clamp01(r - d) * 255);
                px[y * size + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
