using System.Collections;
using UnityEngine;

namespace Shadowbound
{
    // Oyuncu, şövalyenin yere düşen gölgesidir. Eli ayağı yok: ayaklarından çıkan, uca doğru
    // genişleyen, ucu yuvarlak tek parça bir karanlık ve başında iki göz. Gittiği kareye kadar
    // uzar, yay gibi esneyerek toplanır. Bu nesnenin konumu gölgenin başıdır; kurallar onu taşır.
    public class ShadowView : MonoBehaviour
    {
        const int Segments = 24;
        const int CapSegments = 10;
        const float RootWidth = .3f;
        const float HeadWidth = .5f;
        // Kenarın yumuşayan payı: gölge bu genişlikte koyudan saydama söner.
        const float Rim = .34f;
        // Yumuşama gövdenin bu kadar içinden başlar: dışarıdan bakınca keskin bir hat kalmaz.
        const float Inset = .14f;
        const float RestLength = .95f;
        const float Spring = 90f;
        const float Damping = 11f;
        static readonly Color Core = new Color(.01f, .01f, .015f, .96f);
        // Kenar katmanı gövdenin renginden başlayıp dışa doğru söner: çizgi gibi keskin kenar kalmaz.
        static readonly Color Halo = new Color(.01f, .01f, .015f, .96f);

        Mesh coreMesh, rimMesh;
        Material material;
        Transform body;
        Transform eyes;
        SpriteRenderer[] eyeDots;
        Transform knight;
        Vector3 head;
        Vector3 headVelocity;
        float nextBlink;
        // Tur sonu dönüşünde 1: gölge saldırmıyor, yorgun ve sönük toplanıyor.
        float limp;
        readonly Vector3[] spine = new Vector3[Segments + 1];

        public static ShadowView Create(Sprite knight, Transform parent)
        {
            var view = new GameObject("Gölge (oyuncu)").AddComponent<ShadowView>();
            view.transform.SetParent(parent, false);
            view.Build();
            return view;
        }

        void Build()
        {
            eyes = new GameObject("Gözler").transform;
            eyes.SetParent(transform.parent, false);
            eyeDots = new SpriteRenderer[2];
            for (int i = 0; i < 2; i++)
            {
                eyeDots[i] = ViewUtil.NewSprite("Göz", eyes, ViewUtil.Disc, new Color(.9f, .82f, 1f), -2);
                eyeDots[i].transform.localPosition = new Vector3(i == 0 ? -.08f : .08f, 0, 0);
                eyeDots[i].transform.localScale = new Vector3(.065f, .12f, 1);
            }

            // Gölge sahnede ayrı durur: başı nereye giderse gitsin kökü şövalyenin ayağındadır.
            body = new GameObject("Yerdeki gölge").transform;
            body.SetParent(transform.parent, false);
            // Sprite shader'ı tahtadaki öteki işaretlerle aynı sırada çizilsin diye kullanılıyor.
            material = new Material(eyeDots[0].sharedMaterial.shader) { mainTexture = Texture2D.whiteTexture };
            rimMesh = NewLayer("Kenar", -5);
            coreMesh = NewLayer("Gölge", -4);
            head = transform.position;
        }

        Mesh NewLayer(string label, int order)
        {
            var go = new GameObject(label);
            go.transform.SetParent(body, false);
            var mesh = new Mesh { name = label };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.sortingOrder = order;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return mesh;
        }

        void OnDestroy()
        {
            if (body != null) Destroy(body.gameObject);
            if (eyes != null) Destroy(eyes.gameObject);
            if (material != null) Destroy(material);
            if (coreMesh != null) Destroy(coreMesh);
            if (rimMesh != null) Destroy(rimMesh);
        }

        void LateUpdate()
        {
            if (knight == null) knight = FindKnight();
            bool visible = knight != null;
            body.gameObject.SetActive(visible);
            eyes.gameObject.SetActive(visible);
            if (!visible) return;

            Vector3 feet = Ground(knight.position);
            Vector3 target = Ground(transform.position);
            // Şövalyenin karesindeyken sıradan bir gölge gibi ekranda sağ alta düşer.
            if ((target - feet).magnitude < .35f)
                target = feet + Quaternion.Euler(0, ViewUtil.CameraYaw, 0) * new Vector3(1f, 0, -.7f).normalized * RestLength;

            // Baş hedefe yayla bağlı: hızlı gidince biraz fazla uzar, sonra geri toplanır.
            float dt = Mathf.Min(Time.deltaTime, .05f);
            headVelocity += ((target - head) * Spring * (1f - .6f * limp) - headVelocity * Damping) * dt;
            head += headVelocity * dt;

            Vector3 span = Ground(head) - feet;
            float length = Mathf.Max(span.magnitude, .3f);
            Vector3 dir = span.magnitude > .01f ? span / span.magnitude : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            // Uzadıkça biraz incelir; hareket ederken şişer, gövde boyunca dalga gezer.
            float thin = Mathf.Clamp(1.2f / Mathf.Sqrt(length), .85f, 1.15f)
                * (1f + Mathf.Clamp(headVelocity.magnitude * .015f, 0, .15f) * (1f - limp)) * Mathf.Lerp(1f, .68f, limp);
            float sway = Mathf.Min(length, 3f) * .06f * (1f - .75f * limp);
            for (int i = 0; i <= Segments; i++)
            {
                float t = i / (float)Segments;
                float wave = Mathf.Sin(t * Mathf.PI) * Mathf.Sin(t * 4f - Time.time * 2.6f) * sway;
                spine[i] = feet + dir * (length * t) + side * wave + Vector3.up * .02f;
            }
            Shape(coreMesh, side, thin, -Inset, Core.WithAlpha(Core.a * Mathf.Lerp(1f, .55f, limp)));
            Feather(rimMesh, side, thin, Rim, Halo.WithAlpha(Halo.a * Mathf.Lerp(1f, .55f, limp)));

            // Gözler başın üstünde, kameraya dönük.
            Vector3 eyeAt = spine[Segments] + Vector3.up * .06f;
            eyes.SetPositionAndRotation(eyeAt, Quaternion.Euler(ViewUtil.CameraPitch, ViewUtil.ViewYaw, 0));
            if (Time.time > nextBlink + .12f) nextBlink = Time.time + Random.Range(1.5f, 4f);
            bool closed = Time.time > nextBlink;
            foreach (SpriteRenderer eye in eyeDots)
            {
                eye.enabled = !closed;
                // Dönerken gözler yarı kapalı ve sönük.
                eye.transform.localScale = new Vector3(.065f, Mathf.Lerp(.12f, .025f, limp), 1);
                eye.color = new Color(.9f, .82f, 1f, Mathf.Lerp(1f, .5f, limp));
            }

        }

        // Omurga boyunca genişleyen bir şerit ve başta yarım daire. grow: kenar katmanının taşma payı.
        void Shape(Mesh mesh, Vector3 side, float thin, float grow, Color color)
        {
            int count = (Segments + 1) * 2 + CapSegments + 1;
            var verts = new Vector3[count];
            var colors = new Color[count];
            var tris = new int[Segments * 6 + (CapSegments + 1) * 3];
            float half = 0;
            for (int i = 0; i <= Segments; i++)
            {
                float t = i / (float)Segments;
                // Kökte ayağın altında ince başlar, başa doğru dolgunlaşır.
                half = Mathf.Lerp(RootWidth, HeadWidth, Mathf.SmoothStep(0, 1, Mathf.Pow(t, .7f))) * thin + grow;
                verts[i * 2] = spine[i] - side * half;
                verts[i * 2 + 1] = spine[i] + side * half;
                if (i == Segments) break;
                int k = i * 6, v = i * 2;
                tris[k] = v; tris[k + 1] = v + 2; tris[k + 2] = v + 1;
                tris[k + 3] = v + 1; tris[k + 4] = v + 2; tris[k + 5] = v + 3;
            }
            // Baş: son kesitin ortasından dönen yarım daire.
            Vector3 end = spine[Segments], forward = Vector3.Cross(side, Vector3.up);
            int center = (Segments + 1) * 2, left = Segments * 2;
            verts[center] = end;
            for (int j = 1; j <= CapSegments; j++)
            {
                float a = Mathf.PI * j / (CapSegments + 1);
                verts[center + j] = end + (-side * Mathf.Cos(a) + forward * Mathf.Sin(a)) * half;
            }
            for (int j = 0; j <= CapSegments; j++)
            {
                int k = Segments * 6 + j * 3;
                tris[k] = center;
                tris[k + 1] = j == 0 ? left : center + j;
                tris[k + 2] = j == CapSegments ? left + 1 : center + j + 1;
            }
            for (int i = 0; i < count; i++) colors[i] = color;
            mesh.Clear();
            mesh.vertices = verts;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
        }

        // Gövdenin kenarından dışa doğru sönen şerit: iki yan ve baştaki yarım daire boyunca.
        // İç kenar gövdenin rengini taşır, dış kenarın saydamlığı sıfırdır.
        void Feather(Mesh mesh, Vector3 side, float thin, float width, Color color)
        {
            int ring = (Segments + 1) * 2 + CapSegments;
            var inner = new Vector3[ring];
            var outward = new Vector3[ring];
            float half = 0;
            // Sol kenar kökten başa, baştaki yarım daire, sağ kenar baştan köke: tek bir çevre.
            for (int i = 0; i <= Segments; i++)
            {
                float t = i / (float)Segments;
                half = Mathf.Max(Mathf.Lerp(RootWidth, HeadWidth, Mathf.SmoothStep(0, 1, Mathf.Pow(t, .7f))) * thin - Inset, .02f);
                inner[i] = spine[i] - side * half;
                outward[i] = -side;
                inner[ring - 1 - i] = spine[i] + side * half;
                outward[ring - 1 - i] = side;
            }
            Vector3 end = spine[Segments], forward = Vector3.Cross(side, Vector3.up);
            for (int j = 1; j <= CapSegments; j++)
            {
                float a = Mathf.PI * j / (CapSegments + 1);
                Vector3 d = -side * Mathf.Cos(a) + forward * Mathf.Sin(a);
                inner[Segments + j] = end + d * half;
                outward[Segments + j] = d;
            }
            var verts = new Vector3[ring * 2];
            var colors = new Color[ring * 2];
            var tris = new int[(ring - 1) * 6];
            Color clear = color.WithAlpha(0);
            for (int i = 0; i < ring; i++)
            {
                verts[i * 2] = inner[i];
                verts[i * 2 + 1] = inner[i] + outward[i] * width;
                colors[i * 2] = color;
                colors[i * 2 + 1] = clear;
                if (i == ring - 1) break;
                int k = i * 6, v = i * 2;
                tris[k] = v; tris[k + 1] = v + 2; tris[k + 2] = v + 1;
                tris[k + 3] = v + 1; tris[k + 4] = v + 2; tris[k + 5] = v + 3;
            }
            mesh.Clear();
            mesh.vertices = verts;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
        }

        static Vector3 Ground(Vector3 p) => new Vector3(p.x, 0, p.z);

        Transform FindKnight()
        {
            if (transform.parent == null) return null;
            foreach (UnitView unit in transform.parent.GetComponentsInChildren<UnitView>())
                if (unit.Unit != null && unit.Unit.Kind == UnitKind.Knight) return unit.transform;
            return null;
        }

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

        public IEnumerator Slide(Vector2Int to, float duration)
        {
            Vector3 a = transform.position, b = ViewUtil.World(to);
            yield return ViewUtil.Tween(duration, t => transform.position = Vector3.Lerp(a, b, ViewUtil.EaseOut(t)));
        }

        // Tur sonunda çağrılır. Dönüş kesmez, o yüzden saldırıya benzemesin: gölge incelir, solar,
        // gözleri kapanır ve şövalyenin ayağına yavaşça sürünür; yerine varınca yeniden canlanır.
        public IEnumerator Retract(Vector2Int knightTile, float duration = .75f)
        {
            Vector3 a = transform.position, b = ViewUtil.World(knightTile);
            yield return ViewUtil.Tween(duration, t =>
            {
                limp = Mathf.Max(limp, Mathf.Clamp01(t * 5f));
                transform.position = Vector3.Lerp(a, b, Mathf.SmoothStep(0, 1, t));
            });
            StartCoroutine(Wake());
        }

        IEnumerator Wake()
        {
            yield return new WaitForSeconds(.2f);
            yield return ViewUtil.Tween(.4f, t => limp = 1f - t);
        }
    }
}
