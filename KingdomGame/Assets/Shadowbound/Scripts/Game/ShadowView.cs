using System.Collections;
using UnityEngine;

namespace Shadowbound
{
    /// <summary>
    /// Oyuncu: şövalyenin ayağından yere akan gölge. Ucunda şövalye çiziminin yere yatık siyah silueti
    /// ve parlayan gözleri durur; aradaki karanlık şerit şövalyeye bağlı kalır.
    /// </summary>
    public class ShadowView : MonoBehaviour
    {
        const int StreamPoints = 16;

        Transform body;
        SpriteRenderer ring;
        SpriteRenderer silhouette;
        SpriteRenderer[] eyes;
        // Mor parıltılı kenar ve üstündeki karanlık çekirdek.
        LineRenderer[] stream;
        Material streamMaterial;
        Transform knight;
        Vector3 bodyScale;
        float nextBlink;

        public static ShadowView Create(Sprite knight, Transform parent)
        {
            var view = new GameObject("Gölge (oyuncu)").AddComponent<ShadowView>();
            view.transform.SetParent(parent, false);
            view.Build(knight);
            return view;
        }

        void Build(Sprite knightSprite)
        {
            ring = ViewUtil.NewSprite("Halka", transform, ViewUtil.Disc, ViewUtil.Violet.WithAlpha(.45f), -3);
            ring.transform.localRotation = Quaternion.Euler(90, 0, 0);
            ring.transform.localPosition = Vector3.up * .02f;

            body = new GameObject("Siluet").transform;
            body.SetParent(transform, false);
            // Yere yatık; ekranda yukarı doğru uzansın diye kameranın baktığı yöne çevrili.
            body.localRotation = Quaternion.LookRotation(Vector3.down, Quaternion.Euler(0, ViewUtil.CameraYaw, 0) * Vector3.forward);
            body.localPosition = Quaternion.Euler(0, ViewUtil.CameraYaw, 0) * Vector3.back * .42f + Vector3.up * .03f;
            bodyScale = Vector3.one;

            silhouette = ViewUtil.NewSprite("Çizim", body, knightSprite, new Color(.05f, .02f, .1f, .92f), -2);
            silhouette.transform.localScale = new Vector3(.62f, .72f, 1);
            eyes = new SpriteRenderer[2];
            for (int i = 0; i < 2; i++)
            {
                eyes[i] = ViewUtil.NewSprite("Göz", body, ViewUtil.Disc, new Color(.9f, .8f, 1f), -1);
                eyes[i].transform.localPosition = new Vector3(i == 0 ? -.042f : .034f, .855f, -.01f);
                eyes[i].transform.localScale = new Vector3(.05f, .1f, 1);
            }
            BuildStream();
        }

        /// <summary>Yere yatık, ucundan ucuna akan karanlık şerit.</summary>
        void BuildStream()
        {
            // Sprite malzemesinin kopyası ayrı saydamlık dokusu bekler; yalnızca shader'ını alıyoruz.
            streamMaterial = new Material(ring.sharedMaterial.shader) { mainTexture = StreamTexture() };
            stream = new[]
            {
                NewStream("Gölge parıltısı", -4, 1.5f, ViewUtil.Violet.WithAlpha(.4f), ViewUtil.Violet.WithAlpha(.3f)),
                NewStream("Akan gölge", -3, 1f, new Color(.04f, .01f, .08f, .95f), new Color(.06f, .02f, .12f, .9f))
            };
        }

        LineRenderer NewStream(string label, int order, float width, Color start, Color end)
        {
            var line = new GameObject(label).AddComponent<LineRenderer>();
            line.transform.SetParent(transform.parent, false);
            // Şerit yatay dursun: çizgi kendi Z eksenine bakar, Z yukarı.
            line.transform.rotation = Quaternion.Euler(90, 0, 0);
            line.alignment = LineAlignment.TransformZ;
            line.useWorldSpace = true;
            line.positionCount = StreamPoints;
            line.textureMode = LineTextureMode.Stretch;
            line.numCapVertices = 6;
            line.sortingOrder = order;
            line.widthCurve = new AnimationCurve(new Keyframe(0, .8f), new Keyframe(.45f, .46f), new Keyframe(1, .7f));
            line.widthMultiplier = width;
            line.startColor = start;
            line.endColor = end;
            line.sharedMaterial = streamMaterial;
            line.enabled = false;
            return line;
        }

        static Texture2D StreamTexture()
        {
            const int w = 128, h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float v = (y + .5f) / h * 2 - 1, u = (float)x / w;
                    // Kenarlar yumuşak; boyuna dalgalı damarlar akışı belli eder.
                    float edge = Mathf.Clamp01((1 - Mathf.Abs(v)) * 3f);
                    float vein = .78f + .22f * Mathf.Sin((u * 6 + v * .7f) * Mathf.PI * 2) * Mathf.Sin((u * 2 - v * .4f) * Mathf.PI * 2 + 1.3f);
                    tex.SetPixel(x, y, new Color(1, 1, 1, edge * vein));
                }
            tex.Apply();
            return tex;
        }

        void OnDestroy()
        {
            if (stream != null)
                foreach (LineRenderer line in stream)
                    if (line != null) Destroy(line.gameObject);
            if (streamMaterial != null) Destroy(streamMaterial);
        }

        void Update()
        {
            float pulse = Mathf.Sin(Time.time * 3f);
            ring.transform.localScale = Vector3.one * (.92f + pulse * .04f);
            body.localScale = bodyScale;
            if (Time.time > nextBlink + .12f) nextBlink = Time.time + Random.Range(1.5f, 4f);
            bool closed = Time.time > nextBlink;
            foreach (SpriteRenderer eye in eyes) eye.enabled = !closed && bodyScale.y > .5f;
        }

        void LateUpdate()
        {
            if (knight == null) knight = FindKnight();
            bool show = knight != null && Vector3.ProjectOnPlane(knight.position - transform.position, Vector3.up).magnitude > .35f;
            foreach (LineRenderer line in stream) line.enabled = show;
            if (!show) return;
            Vector3 a = Vector3.ProjectOnPlane(knight.position, Vector3.up) + Vector3.up * .025f;
            Vector3 b = Vector3.ProjectOnPlane(transform.position, Vector3.up) + Vector3.up * .025f;
            Vector3 span = b - a;
            float length = span.magnitude;

            // Hafif kıvrılarak akar; uçlar yerinde kalır.
            Vector3 side = Vector3.Cross(Vector3.up, span / length);
            for (int i = 0; i < StreamPoints; i++)
            {
                float t = i / (StreamPoints - 1f);
                float wave = Mathf.Sin(t * Mathf.PI) * Mathf.Sin(t * 5f - Time.time * 2.4f) * Mathf.Min(length, 3f) * .05f;
                foreach (LineRenderer line in stream) line.SetPosition(i, a + span * t + side * wave);
            }
            streamMaterial.mainTextureScale = new Vector2(Mathf.Max(1, length * .7f), 1);
            streamMaterial.mainTextureOffset = new Vector2(-Time.time * .9f, 0);
        }

        Transform FindKnight()
        {
            if (transform.parent == null) return null;
            foreach (UnitView unit in transform.parent.GetComponentsInChildren<UnitView>())
                if (unit.Unit != null && unit.Unit.Kind == UnitKind.Knight) return unit.transform;
            return null;
        }

        /// <summary>Hedefi belli bir mesafeden izler; hedef yok olunca durur.</summary>
        public IEnumerator Trail(Transform target, float distance)
        {
            while (target != null)
            {
                Vector3 to = Vector3.ProjectOnPlane(target.position, Vector3.up) - transform.position;
                float move = to.magnitude - distance;
                if (move > 0) transform.position += to.normalized * Mathf.Min(move, Time.deltaTime * 12f);
                yield return null;
            }
        }

        /// <summary>Şövalyenin ayağından kareye doğru uzanır.</summary>
        public IEnumerator Slide(Vector2Int to, float duration)
        {
            Vector3 a = transform.position, b = ViewUtil.World(to);
            yield return ViewUtil.Tween(duration, t => transform.position = Vector3.Lerp(a, b, ViewUtil.EaseOut(t)));
        }

        /// <summary>
        /// Tur sonunda şerit boyunca şövalyenin ayağına geri çekilir; silueti yere sinip
        /// şövalyenin dibinde yeniden doğrulur.
        /// </summary>
        public IEnumerator Retract(Vector2Int knightTile, float duration = .3f)
        {
            Vector3 a = transform.position, b = ViewUtil.World(knightTile);
            yield return ViewUtil.Tween(duration, t =>
            {
                float k = t * t;
                transform.position = Vector3.Lerp(a, b, k);
                bodyScale = new Vector3(1f + k * .25f, 1f - k * .75f, 1f);
            });
            yield return ViewUtil.Tween(.18f, t => bodyScale = new Vector3(1.25f - .25f * t, .25f + .75f * ViewUtil.EaseOut(t), 1f));
            bodyScale = Vector3.one;
        }
    }
}
