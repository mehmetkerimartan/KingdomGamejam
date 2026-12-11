using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Shadowbound
{
    /// <summary>Tahta, bölüm dekoru, kare vurguları, yerdeki ruhlar ve bağ çizgisi.</summary>
    public class BoardView : MonoBehaviour
    {
        static readonly Color MoveMark = new Color(.8f, .62f, 1f, .5f);
        static readonly Color CutMark = new Color(.78f, .4f, 1f, .95f);

        [SerializeField] Material surface;
        [SerializeField] Material glow;
        [SerializeField] Material line;
        [SerializeField] Light sun;
        [Tooltip("Dungeon odalarının hazır sahneleri, oda sırasıyla. Oda sayısından azsa sonuncusu tekrarlanır.")]
        [SerializeField] List<GameObject> dungeonRooms = new List<GameObject>();
        [Tooltip("Gotik odaların hazır sahneleri, oda sırasıyla.")]
        [SerializeField] List<GameObject> gothicRooms = new List<GameObject>();

        readonly List<SpriteRenderer> moveMarks = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> dangerMarks = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> cutMarks = new List<SpriteRenderer>();
        readonly Dictionary<Vector2Int, Transform> souls = new Dictionary<Vector2Int, Transform>();
        readonly List<Material> ownedMaterials = new List<Material>();

        Transform scenery;
        LineRenderer bond;
        LineRenderer knightPlan;
        SpriteRenderer knightStep;
        float bondFlash;

        public Transform UnitsRoot { get; private set; }

        void Awake()
        {
            UnitsRoot = new GameObject("Karakterler").transform;
            UnitsRoot.SetParent(transform, false);
            bond = NewLine("Bağ", 5);
            knightPlan = NewLine("Şövalyenin planı", -1);
            knightStep = ViewUtil.NewSprite("Şövalyenin adımı", transform, ViewUtil.Disc, new Color(.45f, .85f, 1f, .75f), -5);
            knightStep.transform.rotation = Quaternion.Euler(90, 0, 0);
            knightStep.transform.localScale = Vector3.one * .34f;
            HideKnightPlan();
        }

        LineRenderer NewLine(string label, int order)
        {
            var l = new GameObject(label).AddComponent<LineRenderer>();
            l.transform.SetParent(transform, false);
            l.sharedMaterial = line;
            l.positionCount = 2;
            l.numCapVertices = 4;
            l.sortingOrder = order;
            l.enabled = false;
            return l;
        }

        // ---------- Oda kurulumu ----------

        /// <param name="index">Odanın kendi bölümü içindeki sırası.</param>
        public void BuildRoom(Zone zone, int index)
        {
            StopAllCoroutines();
            if (scenery != null) Destroy(scenery.gameObject);
            foreach (Material m in ownedMaterials) Destroy(m);
            ownedMaterials.Clear();
            foreach (Transform soul in souls.Values) Destroy(soul.gameObject);
            souls.Clear();
            foreach (Transform unit in UnitsRoot) Destroy(unit.gameObject);
            bond.enabled = false;
            ClearMarks();

            scenery = new GameObject("Dekor").transform;
            scenery.SetParent(transform, false);
            bool gothic = zone == Zone.Gothic;
            Camera.main.backgroundColor = gothic ? new Color(.07f, .05f, .11f) : new Color(.06f, .055f, .05f);
            sun.color = gothic ? new Color(.82f, .8f, 1f) : new Color(1f, .84f, .68f);

            List<GameObject> rooms = gothic ? gothicRooms : dungeonRooms;
            if (rooms.Count > 0) Instantiate(rooms[Mathf.Min(index, rooms.Count - 1)], scenery);
            else BuildGreybox(gothic);
        }

        // ---------- Hazır sahnesi olmayan bölümün gri kutusu ----------

        void BuildGreybox(bool gothic)
        {
            Material light = Owned(surface, gothic ? new Color(.74f, .70f, .66f) : new Color(.50f, .47f, .43f));
            Material dark = Owned(surface, gothic ? new Color(.23f, .19f, .31f) : new Color(.30f, .30f, .28f));
            Material wall = Owned(surface, gothic ? new Color(.25f, .20f, .33f) : new Color(.25f, .22f, .20f));
            Material flame = Owned(glow, gothic ? new Color(1.6f, 1.3f, .6f) : new Color(2.2f, .8f, .2f));

            for (int x = 0; x < Battle.Size; x++)
                for (int y = 0; y < Battle.Size; y++)
                    Block(PrimitiveType.Cube, ViewUtil.World(new Vector2Int(x, y), -.15f), new Vector3(.97f, .3f, .97f), (x + y) % 2 == 0 ? dark : light);
            Block(PrimitiveType.Cube, new Vector3(0, -.5f, 0), new Vector3(8.7f, .5f, 8.7f), wall);

            if (gothic) BuildCathedral(wall, light, flame);
            else BuildDungeon(wall, dark, flame);
        }

        // Dekor yalnızca arkadaki iki kenarda; öndeki kareleri kapatmaz.
        void BuildCathedral(Material wall, Material trim, Material flame)
        {
            for (int i = 0; i < 5; i++)
            {
                float p = -4f + i * 2f;
                foreach (Vector3 pos in new[] { new Vector3(p, 0, 4.75f), new Vector3(4.75f, 0, p) })
                {
                    Block(PrimitiveType.Cylinder, pos + Vector3.up * .75f, new Vector3(.42f, .95f, .42f), wall);
                    Block(PrimitiveType.Cube, pos + Vector3.up * 1.75f, new Vector3(.6f, .12f, .6f), trim);
                    if (i % 2 != 0) continue;
                    Block(PrimitiveType.Cylinder, pos + Vector3.up * 1.95f, new Vector3(.14f, .15f, .14f), trim);
                    Block(PrimitiveType.Sphere, pos + Vector3.up * 2.2f, new Vector3(.12f, .2f, .12f), flame);
                }
            }
        }

        void BuildDungeon(Material wall, Material trim, Material flame)
        {
            var rng = new System.Random(11);
            for (int i = 0; i < 9; i++)
            {
                float p = -4f + i;
                foreach (Vector3 pos in new[] { new Vector3(p, 0, 4.75f), new Vector3(4.75f, 0, p) })
                {
                    float h = .6f + (float)rng.NextDouble() * .9f;
                    Block(PrimitiveType.Cube, pos + Vector3.up * (h / 2 - .2f), new Vector3(.92f, h, .6f + .3f * (i % 2)), i % 2 == 0 ? wall : trim);
                    if (i % 4 == 1) Block(PrimitiveType.Sphere, pos + Vector3.up * (h + .05f), new Vector3(.24f, .34f, .24f), flame);
                }
            }
        }

        void Block(PrimitiveType type, Vector3 pos, Vector3 size, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(scenery, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        Material Owned(Material source, Color color)
        {
            var m = new Material(source) { color = color };
            ownedMaterials.Add(m);
            return m;
        }

        // ---------- Vurgular ----------

        public void ShowMoves(IEnumerable<Vector2Int> tiles, System.Func<Vector2Int, int> cutCount)
        {
            Clear(moveMarks);
            foreach (Vector2Int tile in tiles)
            {
                int cuts = cutCount(tile);
                Mark(moveMarks, tile, cuts > 0 ? CutMark : MoveMark, cuts > 0 ? .84f : .46f, -6);
            }
        }

        public void ShowIntents(IEnumerable<Unit> enemies)
        {
            Clear(dangerMarks);
            foreach (Unit enemy in enemies)
            {
                if (enemy.Intent.Type is IntentType.Attack or IntentType.Leap)
                    foreach (Vector2Int tile in enemy.Intent.Tiles) Mark(dangerMarks, tile, ViewUtil.Danger.WithAlpha(.5f), .94f, -8);
                else if (enemy.Intent.Type == IntentType.Summon)
                    foreach (Vector2Int tile in enemy.Intent.Tiles) Mark(dangerMarks, tile, ViewUtil.Gold.WithAlpha(.5f), .6f, -8);
            }
        }

        public void ShowCutPreview(Vector2Int? shadowTile, IEnumerable<Unit> victims)
        {
            Clear(cutMarks);
            if (shadowTile == null) return;
            Mark(cutMarks, shadowTile.Value, Color.white.WithAlpha(.75f), .9f, -5);
            foreach (Unit victim in victims) Mark(cutMarks, victim.Pos, ViewUtil.Gold.WithAlpha(.9f), .94f, -5);
        }

        public void ShowKnightPlan(KnightPlan plan, Vector2Int knight)
        {
            knightPlan.enabled = plan.AttackTarget != null || plan.Moves;
            knightStep.enabled = plan.AttackTarget == null && plan.Moves;
            if (!knightPlan.enabled) return;
            knightStep.transform.position = ViewUtil.World(plan.StepTo, .01f);
            Vector2Int to = plan.AttackTarget != null ? plan.AttackTarget.Pos : plan.StepTo;
            Color color = plan.AttackTarget != null ? new Color(1f, .9f, .7f) : new Color(.55f, .85f, 1f);
            knightPlan.startColor = color.WithAlpha(.9f);
            knightPlan.endColor = color.WithAlpha(.9f);
            knightPlan.startWidth = .2f;
            knightPlan.endWidth = .04f;
            knightPlan.SetPosition(0, ViewUtil.World(knight, .06f));
            knightPlan.SetPosition(1, ViewUtil.World(to, .06f));
        }

        public void HideKnightPlan() => knightPlan.enabled = knightStep.enabled = false;

        void ClearMarks()
        {
            Clear(moveMarks);
            Clear(dangerMarks);
            Clear(cutMarks);
            HideKnightPlan();
        }

        public void ClearPlayerMarks()
        {
            Clear(moveMarks);
            Clear(cutMarks);
        }

        void Mark(List<SpriteRenderer> list, Vector2Int tile, Color color, float size, int order)
        {
            SpriteRenderer r = ViewUtil.NewSprite("Vurgu", transform, ViewUtil.Square, color, order);
            r.transform.SetPositionAndRotation(ViewUtil.World(tile, .008f), Quaternion.Euler(90, 0, 0));
            r.transform.localScale = Vector3.one * size;
            list.Add(r);
        }

        static void Clear(List<SpriteRenderer> list)
        {
            foreach (SpriteRenderer r in list) Destroy(r.gameObject);
            list.Clear();
        }

        // ---------- Ruhlar ve bağ ----------

        public void AddSoul(Vector2Int tile)
        {
            if (souls.ContainsKey(tile)) return;
            Transform soul = new GameObject("Ruh").transform;
            soul.SetParent(transform, false);
            soul.position = ViewUtil.World(tile, .03f);
            soul.rotation = Quaternion.LookRotation(Vector3.down, Quaternion.Euler(0, ViewUtil.CameraYaw, 0) * Vector3.forward);
            ViewUtil.NewSprite("Parıltı", soul, ViewUtil.Disc, ViewUtil.Violet.WithAlpha(.9f), -4).transform.localScale = new Vector3(.6f, .6f, 1);
            ViewUtil.NewSprite("Leke", soul, ViewUtil.Disc, new Color(.05f, .02f, .1f), -3).transform.localScale = new Vector3(.5f, .5f, 1);
            souls[tile] = soul;
        }

        public IEnumerator FlySoul(Vector2Int tile, Transform target)
        {
            if (!souls.TryGetValue(tile, out Transform soul)) yield break;
            souls.Remove(tile);
            Vector3 a = soul.position;
            yield return ViewUtil.Tween(.28f, t =>
            {
                soul.position = Vector3.Lerp(a, target.position, t * t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * .8f);
                soul.localScale = Vector3.one * (1 - t * .7f);
            });
            Destroy(soul.gameObject);
        }

        /// <summary>Bağı her karede şövalye ile gölge arasına gerer; hizadayken parlar.</summary>
        public void DrawBond(Vector3 knight, Vector3 shadow, bool aligned)
        {
            bond.enabled = true;
            bondFlash = Mathf.MoveTowards(bondFlash, 0, Time.deltaTime * 4f);
            Color calm = aligned ? ViewUtil.Violet : ViewUtil.Violet.WithAlpha(.45f);
            Color c = Color.Lerp(calm, Color.white, bondFlash);
            bond.startColor = bond.endColor = c;
            bond.startWidth = bond.endWidth = (aligned ? .07f : .035f) + bondFlash * .3f;
            bond.SetPosition(0, knight);
            bond.SetPosition(1, shadow + Vector3.up * .08f);
        }

        public void FlashBond() => bondFlash = 1f;
    }
}
