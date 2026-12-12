using UnityEngine;

namespace Shadowbound
{
    // Odanın dışını karartan perde. Kameranın hemen önüne serilir ama kenarları
    // yerdeki tahtanın kenarına oturur: tahta açık kalır, dışarısı yumuşakça kararır.
    public class RoomDarkness
    {
        static readonly float[] Offsets = { .35f, 1.3f, 2.6f, 4.2f, 90f };
        static readonly float[] Alphas = { 0f, .56f, .85f, .95f, .95f };
        static readonly Color Tint = new Color(.01f, .008f, .02f);
        const int CornerSteps = 6;
        const int RingSize = 4 * (CornerSteps + 1);

        readonly Mesh mesh = new Mesh();
        readonly Vector3[] points = new Vector3[Offsets.Length * RingSize];
        readonly MeshRenderer renderer;
        readonly Color[] colors = new Color[Offsets.Length * RingSize];
        float strength = -1f;

        public RoomDarkness(Transform parent, Shader shader)
        {
            var go = new GameObject("Oda dışı karanlığı");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = new Material(shader) { mainTexture = Texture2D.whiteTexture };
            renderer.sortingOrder = 1000;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            mesh.MarkDynamic();

            var triangles = new int[(Offsets.Length - 1) * RingSize * 6];
            int t = 0;
            for (int ring = 0; ring < Offsets.Length; ring++)
                for (int i = 0; i < RingSize; i++)
                {
                    if (ring == Offsets.Length - 1) continue;
                    int a = ring * RingSize + i, b = ring * RingSize + (i + 1) % RingSize;
                    int c = a + RingSize, d = b + RingSize;
                    triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                    triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
                }
            mesh.vertices = points;
            mesh.triangles = triangles;
            SetStrength(1f);
        }

        void SetStrength(float value)
        {
            if (Mathf.Approximately(value, strength)) return;
            strength = value;
            for (int ring = 0; ring < Offsets.Length; ring++)
                for (int i = 0; i < RingSize; i++)
                    colors[ring * RingSize + i] = Tint.WithAlpha(Alphas[ring] * value);
            mesh.colors = colors;
        }

        // board: tahtanın yerdeki dikdörtgeni (x, z), height: zeminin yüksekliği.
        public void Place(Camera view, Rect board, float height, float strength = 1f)
        {
            SetStrength(strength);
            renderer.enabled = strength > 0f;
            Transform cam = view.transform;
            Vector3 forward = cam.forward;
            float depth = view.nearClipPlane + .05f;
            for (int ring = 0; ring < Offsets.Length; ring++)
                for (int corner = 0; corner < 4; corner++)
                {
                    float cx = corner == 0 || corner == 3 ? board.xMax : board.xMin;
                    float cz = corner < 2 ? board.yMax : board.yMin;
                    for (int s = 0; s <= CornerSteps; s++)
                    {
                        float angle = (corner + s / (float)CornerSteps) * Mathf.PI * .5f;
                        var ground = new Vector3(cx + Mathf.Cos(angle) * Offsets[ring], height, cz + Mathf.Sin(angle) * Offsets[ring]);
                        points[ring * RingSize + corner * (CornerSteps + 1) + s] =
                            ground + forward * (depth - Vector3.Dot(ground - cam.position, forward));
                    }
                }
            mesh.vertices = points;
            mesh.RecalculateBounds();
        }

        public void Hide() => renderer.enabled = false;
    }
}
