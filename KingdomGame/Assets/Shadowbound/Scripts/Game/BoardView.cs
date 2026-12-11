using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Shadowbound
{
    /// <summary>Tahta, bölüm dekoru, kare vurguları, yerdeki ruhlar ve bağ çizgisi.</summary>
    public class BoardView : MonoBehaviour
    {
        static readonly Color MoveMark = new Color(.72f, .42f, 1f, .85f);
        static readonly Color CutMark = new Color(.86f, .5f, 1f, .95f);
        static readonly Color MarkEdge = new Color(.13f, .03f, .24f, .8f);

        [SerializeField] Material line;
        [Tooltip("Oda prefab'ları, GameConfig'teki oda sırasıyla.")]
        [SerializeField] List<RoomView> rooms = new List<RoomView>();

        readonly List<SpriteRenderer> moveMarks = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> dangerMarks = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> cutMarks = new List<SpriteRenderer>();
        readonly Dictionary<Vector2Int, Transform> souls = new Dictionary<Vector2Int, Transform>();

        readonly List<SpriteRenderer> abyss = new List<SpriteRenderer>();
        RoomView previousRoom;
        LineRenderer bond;
        LineRenderer knightPlan;
        SpriteRenderer knightStep;
        float bondFlash;

        public Transform UnitsRoot { get; private set; }
        public RoomView Room { get; private set; }
        /// <summary>Çıkışın ötesinde bekleyen oda; son odada null.</summary>
        public RoomView NextRoom { get; private set; }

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
            for (int i = 0; i < 9; i++)
            {
                SpriteRenderer layer = ViewUtil.NewSprite("Uçurum karanlığı", transform, ViewUtil.Square, Color.black, -20);
                layer.transform.rotation = Quaternion.Euler(90, 0, 0);
                layer.transform.localScale = Vector3.one * 120;
                abyss.Add(layer);
            }
        }

        /// <summary>Oynanan odadan sonrakine t oranında geçen ışık, sis ve uçurum rengi.</summary>
        public void ApplyMood(Camera view, Light sun, float t = 0)
        {
            Room.ApplyMood(view, sun, NextRoom, t);
            for (int i = 0; i < abyss.Count; i++)
            {
                abyss[i].color = view.backgroundColor.WithAlpha(.2f);
                abyss[i].transform.position = Room.transform.position + Vector3.down * (2f + i * .55f);
            }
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

        /// <summary>Yolu bu odadan başlatır; bir sonraki oda da ileride görünür.</summary>
        public void Open(List<RoomDef> path, int index)
        {
            StopAllCoroutines();
            ClearUnits();
            foreach (RoomView room in new[] { previousRoom, Room, NextRoom })
                if (room != null) Destroy(room.gameObject);
            ViewUtil.Origin = Vector3.zero;
            Room = Instantiate(rooms[index], transform);
            NextRoom = SpawnNext(path, index);
        }

        /// <summary>Sonraki odayı oynanan oda yapar. Geride kalan görünür kalır, ondan önceki silinir.</summary>
        public void Advance(List<RoomDef> path, int index)
        {
            ClearUnits();
            if (previousRoom != null) Destroy(previousRoom.gameObject);
            previousRoom = Room;
            Room = NextRoom;
            ViewUtil.Origin = Room.transform.position;
            NextRoom = SpawnNext(path, index);
        }

        RoomView SpawnNext(List<RoomDef> path, int index)
        {
            if (index + 1 >= path.Count) return null;
            Vector2Int offset = new RoomMap(path[index].map).OffsetTo(new RoomMap(path[index + 1].map));
            return Instantiate(rooms[index + 1], ViewUtil.World(offset), Quaternion.identity, transform);
        }

        void ClearUnits()
        {
            foreach (Transform soul in souls.Values) Destroy(soul.gameObject);
            souls.Clear();
            foreach (Transform unit in UnitsRoot) Destroy(unit.gameObject);
            bond.enabled = false;
            ClearMarks();
        }

        // ---------- Vurgular ----------

        public void ShowMoves(IEnumerable<Vector2Int> tiles, System.Func<Vector2Int, int> cutCount)
        {
            Clear(moveMarks);
            foreach (Vector2Int tile in tiles)
            {
                int cuts = cutCount(tile);
                float size = cuts > 0 ? .8f : .36f;
                Mark(moveMarks, tile, MarkEdge, size + .1f, -7);
                Mark(moveMarks, tile, cuts > 0 ? CutMark : MoveMark, size, -6);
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

        public void ClearMarks()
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
