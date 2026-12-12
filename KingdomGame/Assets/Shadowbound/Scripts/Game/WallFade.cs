using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shadowbound
{
    // Kamera döndükçe tahtanın önünü kapatan uzun parçaları (duvar, sütun, kemer, meşale) geçici olarak saydamlaştırır.
    // Bir parça kameranın tarafındaysa, yerden yüksekse ve ekranda tahtanın üstüne düşüyorsa söner.
    public class WallFade : MonoBehaviour
    {
        const float FadedAlpha = .18f, Speed = 7f, MinHeight = 1.1f, NearSide = .6f;

        class Part
        {
            public Renderer Renderer;
            public Material[] Original;
            public Material[] Faded;
            public float Alpha = 1f;
            public bool Particle;
        }

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        readonly List<Part> parts = new List<Part>();
        readonly Vector3[] corners = new Vector3[8];
        Camera view;
        Vector3 center, low, high;

        public static WallFade Create(Camera view)
        {
            var fade = new GameObject("Duvar saydamlığı").AddComponent<WallFade>();
            fade.view = view;
            return fade;
        }

        public void SetRoom(RoomView room, RoomMap map)
        {
            Clear();
            if (room == null) return;
            Vector3 origin = room.transform.position;
            low = origin + new Vector3(-.5f, 0, -.5f);
            high = origin + new Vector3(map.Width - .5f, 0, map.Height - .5f);
            center = (low + high) / 2f;
            // Komşu odaların (önceki, sonraki) parçaları da tahtanın önünü kapatabilir.
            Transform rooms = room.transform.parent != null ? room.transform.parent : room.transform;
            foreach (RoomView view in rooms.GetComponentsInChildren<RoomView>(true))
                foreach (Renderer r in view.GetComponentsInChildren<Renderer>(true))
                {
                    bool particle = r is ParticleSystemRenderer;
                    if (r is SpriteRenderer || BoundsOf(r, particle).max.y < origin.y + MinHeight) continue;
                    parts.Add(new Part { Renderer = r, Original = r.sharedMaterials, Particle = particle });
                }
        }

        // Boş parçacık sisteminin sınırı geçersizdir; alevi duran yerinden ölçeriz.
        static Bounds BoundsOf(Renderer r, bool particle) =>
            particle ? new Bounds(r.transform.position, Vector3.one * .4f) : r.bounds;

        public void Clear()
        {
            foreach (Part part in parts) Restore(part);
            parts.Clear();
        }

        void LateUpdate()
        {
            if (parts.Count == 0 || view == null) return;
            Rect board = BoardRect();
            Vector3 toCamera = -view.transform.forward;
            toCamera.y = 0;
            toCamera.Normalize();
            float step = Time.unscaledDeltaTime * Speed;
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                Part part = parts[i];
                if (part.Renderer == null) { parts.RemoveAt(i); continue; }
                Bounds b = BoundsOf(part.Renderer, part.Particle);
                Vector3 offset = b.center - center;
                offset.y = 0;
                bool blocks = Vector3.Dot(offset, toCamera) > NearSide && ScreenRect(b).Overlaps(board);
                float target = blocks ? FadedAlpha : 1f;
                if (Mathf.Approximately(part.Alpha, target)) continue;
                part.Alpha = Mathf.MoveTowards(part.Alpha, target, step);
                Apply(part);
            }
        }

        void Apply(Part part)
        {
            if (part.Particle)
            {
                part.Renderer.enabled = part.Alpha > .6f;
                return;
            }
            if (part.Alpha >= 1f)
            {
                Restore(part);
                return;
            }
            if (part.Faded == null)
            {
                part.Faded = new Material[part.Original.Length];
                for (int i = 0; i < part.Original.Length; i++)
                    part.Faded[i] = part.Original[i] != null ? Transparent(part.Original[i]) : null;
                part.Renderer.sharedMaterials = part.Faded;
            }
            for (int i = 0; i < part.Faded.Length; i++)
            {
                Material m = part.Faded[i];
                if (m == null || !m.HasProperty(BaseColor)) continue;
                Color c = part.Original[i].GetColor(BaseColor);
                m.SetColor(BaseColor, c.WithAlpha(c.a * part.Alpha));
                // Işıma saydamlıkla sönmez; yoksa vitray camları parlak bir leke olarak kalır.
                if (m.HasProperty(EmissionColor))
                    m.SetColor(EmissionColor, part.Original[i].GetColor(EmissionColor) * (part.Alpha * part.Alpha));
            }
        }

        static void Restore(Part part)
        {
            if (part.Renderer != null)
            {
                if (part.Particle) part.Renderer.enabled = true;
                else part.Renderer.sharedMaterials = part.Original;
            }
            if (part.Faded != null)
                foreach (Material m in part.Faded)
                    if (m != null) Destroy(m);
            part.Faded = null;
            part.Alpha = 1f;
        }

        // URP Lit malzemenin saydam kopyası; gölgesi düşmeye devam eder.
        static Material Transparent(Material source)
        {
            var m = new Material(source) { name = source.name + " (saydam)" };
            m.SetFloat("_Surface", 1);
            m.SetFloat("_Blend", 0);
            m.SetFloat("_AlphaClip", 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("DepthNormals", false);
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        // Tahtanın ekrandaki alanı: zemin ve karakter boyu yüksekliğindeki köşeler.
        Rect BoardRect()
        {
            int n = 0;
            foreach (float y in new[] { 0f, 1.3f })
            {
                corners[n++] = new Vector3(low.x, low.y + y, low.z);
                corners[n++] = new Vector3(high.x, low.y + y, low.z);
                corners[n++] = new Vector3(low.x, low.y + y, high.z);
                corners[n++] = new Vector3(high.x, low.y + y, high.z);
            }
            return Project();
        }

        Rect ScreenRect(Bounds b)
        {
            Vector3 min = b.min, max = b.max;
            for (int i = 0; i < 8; i++)
                corners[i] = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
            return Project();
        }

        Rect Project()
        {
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (Vector3 corner in corners)
            {
                Vector3 p = view.WorldToScreenPoint(corner);
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
