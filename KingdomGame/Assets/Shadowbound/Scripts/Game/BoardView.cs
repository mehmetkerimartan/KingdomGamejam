using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Shadowbound
{
    public class BoardView : MonoBehaviour
    {
        // İpucu ve nasıl oynanır yazıları bu renklere dayanıyor: mor gidilir, parlak mor keser, kırmızı tehlike.
        static readonly Color MoveFill = new Color(.5f, .28f, 1f, .24f);
        static readonly Color MoveEdge = new Color(.8f, .62f, 1f, 1f);
        static readonly Color CutFill = new Color(.93f, .8f, 1f, .92f);
        static readonly Color CutEdge = new Color(1f, .96f, 1f, 1f);
        static readonly Color MarkEdge = new Color(.07f, .02f, .14f, .9f);
        const float MarkSize = .86f;

        [SerializeField] Material line;
        [Tooltip("Oda prefab'ları, GameConfig'teki oda sırasıyla.")]
        [SerializeField] List<RoomView> rooms = new List<RoomView>();

        readonly List<SpriteRenderer> moveMarks = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> dangerMarks = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> cutMarks = new List<SpriteRenderer>();
        readonly List<(SpriteRenderer mark, Color color, float scale)> pulsing = new List<(SpriteRenderer, Color, float)>();
        readonly Dictionary<Vector2Int, Transform> souls = new Dictionary<Vector2Int, Transform>();

        readonly List<SpriteRenderer> abyss = new List<SpriteRenderer>();
        RoomView previousRoom;
        LineRenderer knightPlan;
        SpriteRenderer knightStep;
        RoomDarkness darkness;
        Atmosphere atmosphere;
        CameraControl cameraControl;
        RoomMap roomMap, nextMap;
        Camera view;
        float moodT;

        public Transform UnitsRoot { get; private set; }
        public RoomView Room { get; private set; }
        public RoomView NextRoom { get; private set; }

        void Awake()
        {
            UnitsRoot = new GameObject("Karakterler").transform;
            UnitsRoot.SetParent(transform, false);
            knightPlan = NewLine("Şövalyenin planı", -1);
            knightStep = ViewUtil.NewSprite("Şövalyenin adımı", transform, ViewUtil.Disc, new Color(.45f, .85f, 1f, .75f), -5);
            knightStep.transform.rotation = Quaternion.Euler(90, 0, 0);
            knightStep.transform.localScale = Vector3.one * .34f;
            HideKnightPlan();
            darkness = new RoomDarkness(transform, knightStep.sharedMaterial.shader);
            atmosphere = Atmosphere.Create(transform);
            for (int i = 0; i < 9; i++)
            {
                SpriteRenderer layer = ViewUtil.NewSprite("Uçurum karanlığı", transform, ViewUtil.Square, Color.black, -20);
                layer.transform.rotation = Quaternion.Euler(90, 0, 0);
                layer.transform.localScale = Vector3.one * 120;
                abyss.Add(layer);
            }
        }

        public void ApplyMood(Camera view, Light sun, float t = 0)
        {
            Room.ApplyMood(view, sun, NextRoom, t);
            this.view = view;
            moodT = t;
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

        public void Open(List<RoomDef> path, int index)
        {
            StopAllCoroutines();
            ClearUnits();
            foreach (RoomView room in new[] { previousRoom, Room, NextRoom })
                if (room != null) Destroy(room.gameObject);
            ViewUtil.Origin = Vector3.zero;
            Room = Instantiate(rooms[index], transform);
            roomMap = new RoomMap(path[index].map);
            NextRoom = SpawnNext(path, index);
        }

        public void Advance(List<RoomDef> path, int index)
        {
            ClearUnits();
            if (previousRoom != null) Destroy(previousRoom.gameObject);
            previousRoom = Room;
            Room = NextRoom;
            ViewUtil.Origin = Room.transform.position;
            roomMap = nextMap;
            moodT = 0;
            NextRoom = SpawnNext(path, index);
        }

        RoomView SpawnNext(List<RoomDef> path, int index)
        {
            nextMap = index + 1 < path.Count ? new RoomMap(path[index + 1].map) : null;
            if (nextMap == null) return null;
            Vector2Int offset = roomMap.OffsetTo(nextMap);
            return Instantiate(rooms[index + 1], ViewUtil.World(offset), Quaternion.identity, transform);
        }

        void LateUpdate()
        {
            if (view == null || Room == null) { darkness.Hide(); return; }
            Rect area = Area(Room, roomMap);
            float height = Room.transform.position.y;
            float strength = Room.outsideDark;
            if (NextRoom != null && moodT > 0)
            {
                Rect next = Area(NextRoom, nextMap);
                area = Rect.MinMaxRect(Mathf.Lerp(area.xMin, next.xMin, moodT), Mathf.Lerp(area.yMin, next.yMin, moodT),
                    Mathf.Lerp(area.xMax, next.xMax, moodT), Mathf.Lerp(area.yMax, next.yMax, moodT));
                height = Mathf.Lerp(height, NextRoom.transform.position.y, moodT);
                strength = Mathf.Lerp(strength, NextRoom.outsideDark, moodT);
            }
            darkness.Place(view, area, height, strength);
            atmosphere.Place(area, height);
            // Oyuncu tekerlekle yakınlaştırır, sağ tuşla kaydırır; kamera sahnede sonradan hazır olabilir.
            if (cameraControl == null && Camera.main != null) cameraControl = CameraControl.Attach(Camera.main, this);
        }

        static Rect Area(RoomView room, RoomMap map)
        {
            Vector3 o = room.transform.position;
            return new Rect(o.x - .5f, o.z - .5f, map.Width, map.Height);
        }

        void ClearUnits()
        {
            foreach (Transform soul in souls.Values) Destroy(soul.gameObject);
            souls.Clear();
            foreach (Transform unit in UnitsRoot) Destroy(unit.gameObject);
            ClearMarks();
        }

        public void ShowMoves(IEnumerable<Vector2Int> tiles, System.Func<Vector2Int, int> cutCount)
        {
            Clear(moveMarks);
            foreach (Vector2Int tile in tiles)
            {
                bool cuts = cutCount(tile) > 0;
                Mark(moveMarks, tile, ViewUtil.Frame, MarkEdge, MarkSize + .08f, -8);
                Mark(moveMarks, tile, ViewUtil.Fill, cuts ? CutFill : MoveFill, MarkSize, -7, cuts);
                Mark(moveMarks, tile, ViewUtil.Frame, cuts ? CutEdge : MoveEdge, MarkSize, -6);
            }
        }

        public void ShowIntents(IEnumerable<Unit> enemies)
        {
            Clear(dangerMarks);
            foreach (Unit enemy in enemies)
            {
                Color color = enemy.Intent.Type is IntentType.Attack or IntentType.Leap ? ViewUtil.Danger
                    : enemy.Intent.Type == IntentType.Summon ? ViewUtil.Gold : Color.clear;
                if (color.a == 0) continue;
                foreach (Vector2Int tile in enemy.Intent.Tiles)
                {
                    Mark(dangerMarks, tile, ViewUtil.Hatch, color.WithAlpha(.6f), .96f, -11);
                    Mark(dangerMarks, tile, ViewUtil.Frame, color, .96f, -10);
                }
            }
        }

        public void ShowCutPreview(Vector2Int? shadowTile, IEnumerable<Unit> victims)
        {
            Clear(cutMarks);
            if (shadowTile == null) return;
            Mark(cutMarks, shadowTile.Value, ViewUtil.Fill, Color.white.WithAlpha(.45f), .94f, -5, true);
            Mark(cutMarks, shadowTile.Value, ViewUtil.Frame, Color.white, 1f, -4, true);
            foreach (Unit victim in victims)
            {
                Mark(cutMarks, victim.Pos, ViewUtil.Fill, ViewUtil.Gold.WithAlpha(.5f), .94f, -5);
                Mark(cutMarks, victim.Pos, ViewUtil.Frame, ViewUtil.Gold, 1f, -4, true);
            }
        }

        void Update()
        {
            float beat = .5f + .5f * Mathf.Sin(Time.time * 5f);
            for (int i = pulsing.Count - 1; i >= 0; i--)
            {
                var (mark, color, scale) = pulsing[i];
                if (mark == null) { pulsing.RemoveAt(i); continue; }
                mark.color = color.WithAlpha(color.a * (.7f + .3f * beat));
                mark.transform.localScale = Vector3.one * scale * (1f + .04f * beat);
            }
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

        void Mark(List<SpriteRenderer> list, Vector2Int tile, Sprite shape, Color color, float size, int order, bool pulse = false)
        {
            SpriteRenderer r = ViewUtil.NewSprite("Vurgu", transform, shape, color, order);
            r.transform.SetPositionAndRotation(ViewUtil.World(tile, .008f), Quaternion.Euler(90, 0, 0));
            r.transform.localScale = Vector3.one * size;
            list.Add(r);
            if (pulse) pulsing.Add((r, color, size));
        }

        static void Clear(List<SpriteRenderer> list)
        {
            foreach (SpriteRenderer r in list) Destroy(r.gameObject);
            list.Clear();
        }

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

        // Bağı artık yerdeki gölgenin kendisi gösteriyor; ayrı çizgi çizilmiyor.
        // GameDirector bu iki metodu çağırdığı için duruyorlar.
        public void DrawBond(Vector3 knight, Vector3 shadow, bool aligned) { }

        public void FlashBond() { }
    }
}
