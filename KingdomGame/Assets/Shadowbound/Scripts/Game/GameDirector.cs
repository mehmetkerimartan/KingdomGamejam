using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Random = System.Random;

namespace Shadowbound
{
    public class GameDirector : MonoBehaviour
    {
        [SerializeField] GameConfig config;
        [SerializeField] BoardView board;
        [SerializeField] HudView hud;
        [SerializeField] Sfx sfx;
        [SerializeField] Music music;
        [SerializeField] Camera view;
        [SerializeField] Light sun;

        readonly Dictionary<Unit, UnitView> units = new Dictionary<Unit, UnitView>();
        Random rng;
        RunState run;
        Battle battle;
        ShadowView shadow;
        Fx fx;
        TurnTrack track;
        WallFade walls;
        int hitStreak;
        Quaternion baseView;
        float viewYaw, turnFrom, turnTo, turnTime = -1;
        readonly List<SpriteRenderer> stepMarks = new List<SpriteRenderer>();
        Vector3 cameraHome;
        Vector2Int? hovered, hoveredFigure;
        List<GameEvent> pendingEvents;
        int selectedAbility;
        int pickedCard = -1;
        bool paused, running;

        public Battle Battle => battle;
        public RunState Run => run;
        public int RoomIndex { get; private set; }
        public bool AwaitingMove { get; private set; }
        public bool AwaitingCard { get; private set; }

        void Start()
        {
            hud.Build();
            fx = Fx.Create(view, hud.Font);
            track = TurnTrack.Create(hud.Font);
            walls = WallFade.Create(view);
            baseView = view.transform.rotation;
            hud.PassClicked += RequestPass;
            hud.AbilityClicked += SelectAbility;
            hud.PauseClicked += Pause;
            hud.Clicked += () => sfx.Play(Sound.Click);
            hud.SfxPreview += () => sfx.Play(Sound.Soul);
            hud.SpeedChanged += ApplySpeed;
            ApplySpeed();
            OpenPath(0);
            music.PlayMenu();
            hud.ShowMainMenu(() => StartRun(0));
        }

        public void StartRun(int firstRoom)
        {
            StopAllCoroutines();
            paused = false;
            running = true;
            ApplySpeed();
            hud.CloseMenus();
            hud.CloseOverlay();
            ClearStepMarks();
            hud.HideBanner();
            rng = new Random();
            run = new RunState(config);
            StartCoroutine(PlayRun(firstRoom));
        }

        // Odaların kadrajı prefab'larda; hepsini aynı oranda yaklaştırırız ki kareler büyük görünsün.
        // 1.15'in üstünde büyük odaların kenar kareleri ekrandan taşıyor.
        const float ZoomIn = 1.15f;

        void ApplyMood(float t = 0)
        {
            board.ApplyMood(view, sun, t);
            view.orthographicSize /= ZoomIn;
        }

        void OpenPath(int room)
        {
            board.Open(config.rooms, room);
            ApplyMood();
            view.transform.position = cameraHome = CameraAt(board.Room, room);
            walls.SetRoom(board.Room, new RoomMap(config.rooms[room].map));
        }

        // Odanın kadrajı varsayılan açıya göre; kamera dönünce aynı kadraj tahtanın ortası çevresinde döner.
        Vector3 CameraAt(RoomView room, int index)
        {
            var map = new RoomMap(config.rooms[index].map);
            Vector3 center = room.transform.position + new Vector3((map.Width - 1) / 2f, 0, (map.Height - 1) / 2f);
            Vector3 focus = room.transform.position + room.focus;
            Vector3 look = center + Quaternion.Euler(0, viewYaw, 0) * (focus - center);
            // Alttaki kart eli tahtayı örtmesin: kadraj biraz aşağı kayar, tahta ekranda yukarı çıkar.
            return look - view.transform.forward * 40f - view.transform.up * HandRoom;
        }

        const float HandRoom = .45f;

        // Q/E: kamera tahtanın çevresinde 90 derece döner. Yalnızca oyuncunun sırasında; kamera başka işteyken değil.
        const float TurnDuration = .45f;

        void ReadTurnKeys(Keyboard keys)
        {
            if (turnTime >= 0 || !(AwaitingMove || AwaitingCard) || board.Room == null) return;
            // Q saat yönünde, E tersine.
            int dir = keys.qKey.wasPressedThisFrame ? 1 : keys.eKey.wasPressedThisFrame ? -1 : 0;
            if (dir == 0) return;
            turnFrom = viewYaw;
            turnTo = viewYaw + dir * 90f;
            turnTime = 0;
            sfx.Play(Sound.Move);
        }

        void TurnView()
        {
            if (turnTime < 0) return;
            turnTime += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01(turnTime / TurnDuration));
            SetViewYaw(Mathf.Lerp(turnFrom, turnTo, k));
            if (k < 1f) return;
            turnTime = -1;
            SetViewYaw(Mathf.Repeat(turnTo, 360f));
        }

        void SetViewYaw(float yaw)
        {
            viewYaw = yaw;
            view.transform.rotation = Quaternion.Euler(0, yaw, 0) * baseView;
            ViewUtil.ViewYaw = ViewUtil.CameraYaw + yaw;
            if (board.Room != null) view.transform.position = cameraHome = CameraAt(board.Room, RoomIndex);
        }

        IEnumerator PlayRun(int firstRoom)
        {
            OpenPath(firstRoom);
            for (RoomIndex = firstRoom; RoomIndex < config.rooms.Count; RoomIndex++)
            {
                yield return PlayRoom(config.rooms[RoomIndex]);
                if (battle.Lost)
                {
                    running = false;
                    music.Stop();
                    sfx.Play(Sound.Lose);
                    hud.ShowBattle(false);
            track.Show(false);
                    hud.ShowMessage("Bağ koptu", $"Şövalye {RoomIndex + 1}. odada düştü ve gölgesi de söndü.", "Yeniden başla", () => StartRun(0), "Ana menü", ReturnToMenu);
                    yield break;
                }
                run.Heal(config.healBetweenRooms);
                if (board.NextRoom != null) yield return Travel(new RoomMap(config.rooms[RoomIndex + 1].map));
            }
            running = false;
            music.Stop();
            sfx.Play(Sound.Win);
            hud.ShowBattle(false);
            track.Show(false);
            hud.ShowMessage("Vezir düştü", "Katedral sessiz. Şövalye ve gölgesi hâlâ birbirine bağlı.", "Yeniden oyna", () => StartRun(0), "Ana menü", ReturnToMenu);
        }

        public void Pause()
        {
            if (!running || paused || hud.MenuOpen) return;
            paused = true;
            Time.timeScale = 0;
            hud.ShowPause(Resume, ReturnToMenu);
        }

        public void Resume()
        {
            hud.CloseMenus();
            paused = false;
            ApplySpeed();
        }

        public void ReturnToMenu()
        {
            StopAllCoroutines();
            paused = running = false;
            ApplySpeed();
            AwaitingMove = AwaitingCard = false;
            battle = null;
            run = null;
            shadow = null;
            units.Clear();
            music.Stop();
            ClearStepMarks();
            turnTime = -1;
            if (viewYaw != 0) SetViewYaw(0);
            hud.CloseOverlay();
            hud.HideBanner();
            hud.ShowBattle(false);
            track.Show(false);
            OpenPath(0);
            music.PlayMenu();
            hud.ShowMainMenu(() => StartRun(0));
        }

        void ApplySpeed()
        {
            if (!paused) Time.timeScale = GameSettings.GameSpeed;
        }

        void OnEscape()
        {
            if (!hud.MenuOpen) Pause();
            else if (!hud.Back() && paused) Resume();
        }

        IEnumerator PlayRoom(RoomDef room)
        {
            AwaitingMove = AwaitingCard = false;
            units.Clear();
            fx.SetZone(room.zone);
            music.EnterRoom(room);
            battle = new Battle(config, run, room, rng);
            walls.SetRoom(board.Room, battle.Map);
            AddUnit(battle.Knight);
            float delay = .2f;
            foreach (Unit enemy in battle.Enemies)
            {
                AddUnit(enemy);
                units[enemy].StartCoroutine(units[enemy].Rise(delay));
                delay += .12f;
            }
            shadow = ShadowView.Create(ViewUtil.Pose(UnitKind.Knight, "idle"), board.UnitsRoot);
            shadow.transform.position = ViewUtil.World(battle.Shadow);

            hud.ShowBattle(true);
            track.Show(true);
            track.SetOrder(battle.Knight, battle.Enemies);
            hud.SetRoom($"Oda {RoomIndex + 1}/{config.rooms.Count}  ·  {room.title}");
            hud.SetHint("");
            hud.SetTooltip(null);
            hud.SetPassEnabled(false);
            hud.SetRecall(false, false, 0);
            selectedAbility = 0;
            RefreshHud();
            RefreshIntents();
            yield return hud.Banner(room.title, .8f);

            while (!battle.Cleared && !battle.Lost)
            {
                // Her tur gölgeyle başlar; adım seçili kalmasın.
                selectedAbility = FirstUsable();
                while (!battle.TurnSpent && !battle.Cleared)
                {
                    yield return PlayerMove();
                    yield return OfferCards();
                }
                if (battle.Cleared) break;
                hud.SetHint("Şövalye ve düşmanlar oynuyor");
                yield return PlayWorld(battle.ResolveWorld());
                yield return OfferCards();
            }
            hud.SetHint("");
            if (battle.Lost) yield return new WaitForSeconds(.7f);
            else yield return hud.Banner("Oda temizlendi", .6f);
        }

        IEnumerator Travel(RoomMap next)
        {
            hud.SetPassEnabled(false);
            hud.SetTooltip(null);
            board.ClearMarks();
            ClearStepMarks();
            sfx.Play(Sound.Move);
            yield return board.Room.OpenGate();

            RoomMap map = battle.Map;
            Vector2Int offset = map.OffsetTo(next), exit = map.Exit.Value;
            Vector2Int entry = exit + map.ExitDir * (RoomMap.BridgeLength + 1);
            IEnumerable<Vector2Int> route = map.Path(battle.Knight.Pos, exit)
                .Concat(Enumerable.Range(1, RoomMap.BridgeLength + 1).Select(i => exit + map.ExitDir * i))
                .Concat(next.Path(entry - offset, next.Knight).Select(t => t + offset));
            List<Vector3> steps = route.Select(t => ViewUtil.World(t)).ToList();

            UnitView knight = units[battle.Knight];
            const float stepTime = .15f;
            Vector3 from = cameraHome, to = CameraAt(board.NextRoom, RoomIndex + 1);
            Coroutine trail = StartCoroutine(shadow.Trail(knight.transform, 1f));
            Coroutine walk = StartCoroutine(knight.Walk(steps, stepTime));
            yield return ViewUtil.Tween(steps.Count * stepTime + .2f, t =>
            {
                float k = Mathf.SmoothStep(0, 1, t);
                view.transform.position = cameraHome = Vector3.Lerp(from, to, k);
                ApplyMood(k);
            });
            yield return walk;
            StopCoroutine(trail);
            yield return shadow.Slide(next.Knight + offset, .2f);
            board.Advance(config.rooms, RoomIndex + 1);
        }

        IEnumerator PlayerMove()
        {
            pendingEvents = null;
            if (!battle.CanUse(selectedAbility)) selectedAbility = FirstUsable();
            AwaitingMove = true;
            track.SetOrder(battle.Knight, battle.Enemies);
            ShowAbilityTargets();
            board.ShowKnightPlan(battle.PlanKnight(), battle.Knight.Pos);
            hud.SetPassEnabled(true);
            RefreshAbilities();
            while (pendingEvents == null) yield return null;
            board.ClearPlayerMarks();
            ClearStepMarks();
            hud.SetPassEnabled(false);
            RefreshAbilities();
            yield return PlayEvents(pendingEvents);
        }

        int FirstUsable()
        {
            for (int i = 0; i < battle.Abilities.Count; i++)
                if (battle.CanUse(i)) return i;
            return -1;
        }

        int StepWaiting()
        {
            if (StepSelected) return -1;
            for (int i = 0; i < battle.Abilities.Count; i++)
                if (battle.Abilities[i].kind == AbilityKind.Step && battle.CanUse(i) && battle.Targets(i).Count > 0) return i;
            return -1;
        }

        bool StepSelected => selectedAbility >= 0 && battle.Abilities[selectedAbility].kind == AbilityKind.Step;

        void ShowAbilityTargets()
        {
            board.ShowCutPreview(null, new List<Unit>());
            ClearStepMarks();
            if (selectedAbility < 0 || StepSelected) board.ShowMoves(new List<Vector2Int>(), _ => 0);
            else board.ShowMoves(battle.Targets(selectedAbility), t => battle.PreviewUse(selectedAbility, t).Count);
            if (StepSelected) ShowStepMarks(battle.Targets(selectedAbility));
            string space = StepWaiting() >= 0 ? "Boşluk: şövalyeye geç" : "Boşluk: turu bitir";
            if (StepSelected) track.Highlight(battle.Knight, $"Sıra sende: şövalyeyi bir kare yürüt   ·   {space}");
            else track.Highlight(TurnTrack.ShadowKey, $"Sıra sende: gölgeyi oynat   ·   {space}");
            if (hovered != null) Hover(hovered);
        }

        // Şövalyenin gidebileceği kareler mavi: gölgenin mor karelerinden ayrılsın, sıranın şövalyede olduğu belli olsun.
        static readonly Color StepFill = new Color(.2f, .55f, 1f, .26f);
        static readonly Color StepEdge = new Color(.55f, .85f, 1f, 1f);
        static readonly Color StepCutFill = new Color(.72f, .9f, 1f, .9f);
        static readonly Color StepCutEdge = new Color(.94f, .99f, 1f, 1f);
        static readonly Color StepRim = new Color(.02f, .06f, .14f, .9f);
        const float StepMarkSize = .86f;

        void ShowStepMarks(List<Vector2Int> tiles)
        {
            foreach (Vector2Int tile in tiles)
            {
                bool cuts = battle.PreviewUse(selectedAbility, tile).Count > 0;
                StepMark(tile, ViewUtil.Frame, StepRim, StepMarkSize + .08f, -8);
                StepMark(tile, ViewUtil.Fill, cuts ? StepCutFill : StepFill, StepMarkSize, -7);
                StepMark(tile, ViewUtil.Frame, cuts ? StepCutEdge : StepEdge, StepMarkSize, -6);
            }
        }

        void StepMark(Vector2Int tile, Sprite shape, Color color, float size, int order)
        {
            SpriteRenderer r = ViewUtil.NewSprite("Adım", board.transform, shape, color, order);
            r.transform.SetPositionAndRotation(ViewUtil.World(tile, .008f), Quaternion.Euler(90, 0, 0));
            r.transform.localScale = Vector3.one * size;
            stepMarks.Add(r);
        }

        void ClearStepMarks()
        {
            foreach (SpriteRenderer r in stepMarks)
                if (r != null) Destroy(r.gameObject);
            stepMarks.Clear();
        }

        public void SelectAbility(int index)
        {
            if (!AwaitingMove || index == selectedAbility || !battle.CanUse(index)) return;
            selectedAbility = index;
            sfx.Play(Sound.Click);
            ShowAbilityTargets();
            RefreshAbilities();
        }

        public void RequestMove(Vector2Int tile)
        {
            if (AwaitingMove && selectedAbility >= 0 && battle.Targets(selectedAbility).Contains(tile))
                Commit(battle.Use(selectedAbility, tile));
        }

        // Boşluk önce gölge sırasını bitirip şövalyenin adımına geçer; mana harcanmadan kalabilir. İkinci Boşluk turu bitirir.
        public void RequestPass()
        {
            if (!AwaitingMove) return;
            int step = StepWaiting();
            if (step >= 0)
            {
                SelectAbility(step);
                return;
            }
            battle.Pass();
            Commit(new List<GameEvent>());
        }

        void Commit(List<GameEvent> events)
        {
            AwaitingMove = false;
            pendingEvents = events;
        }

        public void PickCard(int index) => pickedCard = index;

        IEnumerator OfferCards()
        {
            while (run.CardReady && !battle.Lost)
            {
                List<CardDef> offer = run.OfferCards(rng);
                pickedCard = -1;
                AwaitingCard = true;
                sfx.Play(Sound.Card);
                hud.ShowCards(offer, PickCard);
                while (pickedCard < 0 || pickedCard >= offer.Count) yield return null;
                AwaitingCard = false;
                run.TakeCard(offer[pickedCard].id);
                battle.SyncKnightHp();
                units[battle.Knight].SetHp(battle.Knight.Hp);
                hud.CloseOverlay();
                RefreshHud();
            }
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) OnEscape();
            if (hud.MenuOpen) return;
            TurnView();
            ReadKeys();
            if (battle != null) ReadPointer();
        }

        void ReadKeys()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null) return;
            ReadTurnKeys(keys);
            if (AwaitingCard)
            {
                if (keys.digit1Key.wasPressedThisFrame) PickCard(0);
                if (keys.digit2Key.wasPressedThisFrame) PickCard(1);
                if (keys.digit3Key.wasPressedThisFrame) PickCard(2);
            }
            else if (AwaitingMove)
            {
                if (keys.spaceKey.wasPressedThisFrame) RequestPass();
                for (int i = 0; i < battle.Abilities.Count && i < 9; i++)
                    if (keys[Key.Digit1 + i].wasPressedThisFrame) SelectAbility(i);
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Deneme kısayolu: F1-F7 ilgili odadan yeni oyun başlatır.
            for (int i = 0; i < config.rooms.Count && i < 12; i++)
                if (keys[Key.F1 + i].wasPressedThisFrame) StartRun(i);
#endif
        }

        void ReadPointer()
        {
            Pointer pointer = Pointer.current;
            if (pointer == null) return;
            Vector2 screen = pointer.position.ReadValue();
            Vector2Int? tile = TileUnder(screen);
            Vector2Int? figure = tile == null ? null : FigureUnder(screen);
            if (tile != hovered || figure != hoveredFigure)
            {
                hoveredFigure = figure;
                Hover(tile);
            }
            if (tile != null && pointer.press.wasPressedThisFrame) RequestMove(tile.Value);
        }

        public void Hover(Vector2Int? tile)
        {
            hovered = tile;
            // Bilgi kutusu imlecin üstündeki karakteri gösterir; tıklama ise her zaman yerdeki kareye gider.
            Vector2Int? about = hoveredFigure ?? tile;
            Unit unit = about == null ? null : battle.Knight.Pos == about ? battle.Knight : battle.EnemyAt(about.Value);
            hud.SetTooltip(unit);
            if (!AwaitingMove) return;
            bool legal = tile != null && selectedAbility >= 0 && battle.Targets(selectedAbility).Contains(tile.Value);
            if (legal) board.ShowCutPreview(tile, battle.PreviewUse(selectedAbility, tile.Value));
            else board.ShowCutPreview(null, new List<Unit>());
        }

        // Karakterler tıklamayı tutmaz: imlecin altındaki yer karesi seçilir.
        // Kolona ya da kenara tıklanınca yakındaki seçilebilir kareye yapışır.
        Vector2Int? TileUnder(Vector2 screen)
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return null;
            Ray ray = view.ScreenPointToRay(screen);
            if (!new Plane(Vector3.up, ViewUtil.Origin).Raycast(ray, out float distance)) return null;
            Vector3 point = ray.GetPoint(distance);
            Vector2Int tile = ViewUtil.Tile(point);
            if (AwaitingMove && selectedAbility >= 0 && !battle.Targets(selectedAbility).Contains(tile))
            {
                Vector2Int? near = battle.Targets(selectedAbility)
                    .Where(t => Vector3.Distance(ViewUtil.World(t), point) < SnapDistance)
                    .OrderBy(t => Vector3.Distance(ViewUtil.World(t), point)).Cast<Vector2Int?>().FirstOrDefault();
                if (near != null && !battle.Map.Walkable(tile)) return near;
            }
            return battle.Map.Walkable(tile) ? tile : (Vector2Int?)null;
        }

        const float SnapDistance = .9f;
        const float FigureHeight = 1.35f;
        const float FigureHalfWidth = .38f;

        Vector2Int? FigureUnder(Vector2 screen)
        {
            Vector2Int? best = null;
            float bestDepth = float.MaxValue;
            foreach (UnitView figure in units.Values)
            {
                if (figure == null || figure.Unit == null || !figure.Unit.Alive) continue;
                Vector3 feet = view.WorldToScreenPoint(figure.transform.position);
                Vector3 head = view.WorldToScreenPoint(figure.transform.position + Vector3.up * FigureHeight);
                float half = Vector3.Distance(feet, view.WorldToScreenPoint(figure.transform.position + view.transform.right * FigureHalfWidth));
                if (feet.z <= 0 || screen.y < feet.y - half * .5f || screen.y > head.y || Mathf.Abs(screen.x - feet.x) > half) continue;
                if (feet.z >= bestDepth) continue;
                bestDepth = feet.z;
                best = figure.Unit.Pos;
            }
            return best;
        }

        void LateUpdate()
        {
            if (battle == null || shadow == null || !units.TryGetValue(battle.Knight, out UnitView knight) || knight == null) return;
            bool aligned = battle.BondTaut(battle.Shadow);
            board.DrawBond(knight.Chest, shadow.transform.position, aligned);
        }

        // Kamera sırası gelen karaktere kayar ve hafifçe yaklaşır; karakter kamera yerine oturunca oynar.
        const float FocusZoom = 1.1f, FocusPull = .6f, FocusTime = .35f;

        IEnumerator PlayWorld(List<GameEvent> events)
        {
            Vector3 home = cameraHome;
            float size = view.orthographicSize;
            Unit actor = null;
            foreach (GameEvent e in events)
            {
                Unit next = Actor(e);
                if (next != null && next != actor && units.ContainsKey(next))
                {
                    if (actor != null) yield return new WaitForSeconds(.12f);
                    actor = next;
                    track.Highlight(actor, actor == battle.Knight ? "Şövalye saldırıyor" : $"Sıra: {actor.Def.displayName}");
                    yield return MoveCamera(Focus(home, units[actor].transform.position), size / FocusZoom);
                }
                yield return PlayEvent(e);
            }
            if (actor != null)
            {
                yield return new WaitForSeconds(.15f);
                yield return MoveCamera(home, size);
            }
            RefreshHud();
        }

        // Çağırılan iskeletin değil çağıranın sırasıdır.
        Unit Actor(GameEvent e) => e.Type switch
        {
            GameEventType.KnightAttacked or GameEventType.EnemyMoved or GameEventType.EnemyAttacked
                or GameEventType.EnemyLeaped or GameEventType.EnemyHealed => e.Unit,
            GameEventType.EnemySummoned => battle.Enemies.Find(u => u.Kind == UnitKind.Vizier),
            _ => null
        };

        Vector3 Focus(Vector3 home, Vector3 target)
        {
            Vector3 look = home + view.transform.forward * 40f;
            return Vector3.Lerp(look, target, FocusPull) - view.transform.forward * 40f;
        }

        IEnumerator MoveCamera(Vector3 to, float size)
        {
            Vector3 from = cameraHome;
            float fromSize = view.orthographicSize;
            yield return ViewUtil.Tween(FocusTime, t =>
            {
                float k = Mathf.SmoothStep(0, 1, t);
                view.transform.position = cameraHome = Vector3.Lerp(from, to, k);
                view.orthographicSize = Mathf.Lerp(fromSize, size, k);
            });
        }

        IEnumerator PlayEvents(List<GameEvent> events)
        {
            foreach (GameEvent e in events) yield return PlayEvent(e);
            RefreshHud();
        }

        IEnumerator PlayEvent(GameEvent e)
        {
            switch (e.Type)
            {
                case GameEventType.ShadowMoved:
                    sfx.Play(Sound.Move);
                    yield return shadow.Slide(e.To, .2f);
                    break;
                case GameEventType.ShadowDragged:
                    yield return shadow.Slide(e.To, .15f);
                    break;
                case GameEventType.ShadowReturned:
                    sfx.Play(Sound.Move);
                    yield return shadow.Retract(e.To);
                    break;
                case GameEventType.BondCut:
                    // Kesik sesi önden gider; her vurulan kendi darbesini, duraksamasını ve sarsıntısını ayrıca alır.
                    hitStreak = 0;
                    sfx.Play(Sound.Cut);
                    board.FlashBond();
                    fx.Slash(units[battle.Knight].Chest, shadow.transform.position + Vector3.up * .08f);
                    fx.HitStop(.03f);
                    StartCoroutine(Shake(.08f));
                    yield return new WaitForSeconds(.06f);
                    break;
                case GameEventType.KnightMoved:
                    board.HideKnightPlan();
                    sfx.Play(Sound.Step);
                    yield return units[e.Unit].Hop(e.To, .35f, .22f);
                    break;
                case GameEventType.KnightAttacked:
                    board.HideKnightPlan();
                    yield return units[e.Unit].Lunge(ViewUtil.World(e.Target.Pos));
                    sfx.Play(Sound.Hit);
                    break;
                case GameEventType.EnemyMoved:
                    sfx.Play(Sound.Step);
                    yield return units[e.Unit].Hop(e.To, .3f, .18f);
                    break;
                case GameEventType.EnemyAttacked:
                    if (e.Unit.Kind == UnitKind.Wizard)
                    {
                        // Büyücü asasına güç toplar, sonra uzaktan işaretlediği kareleri sırayla patlatır.
                        UnitView wizard = units[e.Unit];
                        fx.WizardCharge(wizard.Chest + Vector3.up * .45f);
                        sfx.Play(Sound.Cast);
                        StartCoroutine(wizard.Lunge(ViewUtil.World(e.Tiles[e.Tiles.Count - 1])));
                        yield return new WaitForSeconds(.32f);
                        foreach (Vector2Int tile in e.Tiles)
                        {
                            bool struck = tile == battle.Knight.Pos;
                            fx.MineBlast(ViewUtil.World(tile), struck);
                            sfx.Play(Sound.Hit, .85f + UnityEngine.Random.Range(-.05f, .05f), struck ? 1f : .7f);
                            StartCoroutine(Shake(struck ? .18f : .08f));
                            if (struck) fx.HitStop(.05f);
                            yield return new WaitForSeconds(.18f);
                        }
                    }
                    else if (e.Unit.Kind == UnitKind.Ogre)
                    {
                        // Sopa kalkar, iner; vurduğu hat boyunca yer sırayla sarsılır.
                        Coroutine slam = StartCoroutine(units[e.Unit].Lunge(ViewUtil.World(e.Tiles[0])));
                        yield return new WaitForSeconds(.46f);
                        sfx.Play(Sound.Hit);
                        StartCoroutine(Shake(.22f));
                        foreach (Vector2Int tile in e.Tiles.OrderBy(t => Battle.Distance(t, e.Unit.Pos)))
                        {
                            fx.Shockwave(ViewUtil.World(tile));
                            yield return new WaitForSeconds(.06f);
                        }
                        yield return slam;
                    }
                    else if (Fx.IsCaster(e.Unit.Kind))
                    {
                        StartCoroutine(units[e.Unit].Lunge(ViewUtil.World(e.Tiles[0])));
                        yield return new WaitForSeconds(.12f);
                        sfx.Play(Sound.Cast);
                        yield return fx.Bolts(e.Unit.Kind, units[e.Unit].Chest, BoltEnds(e.Unit, e.Tiles));
                    }
                    else
                    {
                        // Goblinin taşı uzaktan uçarak gelir; dibindeyken taşı elinde tutup vurur.
                        bool thrown = Battle.Distance(e.Unit.Pos, e.Tiles[0]) > e.Unit.Def.range;
                        yield return units[e.Unit].Lunge(ViewUtil.World(e.Tiles[0]), thrown);
                        if (thrown) fx.RockImpact(ViewUtil.World(e.Tiles[0]));
                    }
                    sfx.Play(Sound.Hit);
                    break;
                case GameEventType.EnemyLeaped:
                    yield return units[e.Unit].Hop(e.To, 1.6f, .38f);
                    fx.Shockwave(ViewUtil.World(e.To));
                    sfx.Play(Sound.Hurt);
                    StartCoroutine(Shake(.2f));
                    break;
                case GameEventType.EnemyHealed:
                    sfx.Play(Sound.Soul);
                    if (units.TryGetValue(e.Target, out UnitView healed))
                    {
                        int amount = e.HpAfter - healed.Hp;
                        fx.Heal(healed.Chest);
                        if (amount > 0) fx.ShowNumber(healed.Chest + Vector3.up * .35f, "+" + amount, ViewUtil.HealGreen);
                        healed.SetHp(e.HpAfter);
                    }
                    yield return new WaitForSeconds(.2f);
                    break;
                case GameEventType.EnemySummoned:
                    sfx.Play(Sound.Die);
                    fx.Summon(ViewUtil.World(e.To));
                    AddUnit(e.Unit);
                    yield return new WaitForSeconds(.15f);
                    break;
                case GameEventType.UnitDamaged:
                {
                    UnitView hit = units[e.Unit];
                    bool knight = e.Unit == battle.Knight;
                    bool kill = !knight && e.HpAfter <= 0;
                    hit.SetHp(e.HpAfter);
                    hit.StartCoroutine(hit.Flinch());
                    fx.WhiteFlash(hit, kill ? .24f : .16f);
                    fx.Damage(hit.Chest, e.Amount, knight, kill);
                    if (knight)
                    {
                        sfx.Play(Sound.Hurt);
                        hud.SetHp(e.HpAfter, run.MaxHp);
                        fx.HitStop(.06f);
                        StartCoroutine(Shake(.16f));
                        yield return new WaitForSeconds(.1f);
                        break;
                    }
                    // Art arda vurulanlarda darbe sesi her seferinde biraz tizleşir.
                    sfx.Play(Sound.Hit, (kill ? .8f : 1f) + .07f * hitStreak, kill ? 1f : .8f);
                    hitStreak++;
                    fx.HitStop(kill ? .1f : .06f);
                    StartCoroutine(Shake(kill ? .16f : .09f));
                    // Sağ kalan yerine dönmeden sıradaki olay başlamaz; yoksa yürüyüşü geri tepmeyle çakışır.
                    IEnumerator knock = Knockback(hit, hit.transform.position - units[battle.Knight].transform.position, kill);
                    if (kill)
                    {
                        StartCoroutine(knock);
                        yield return new WaitForSeconds(.1f);
                    }
                    else yield return knock;
                    break;
                }
                case GameEventType.UnitDied:
                    sfx.Play(Sound.Die);
                    UnitView dead = units[e.Unit];
                    units.Remove(e.Unit);
                    fx.Burst(dead.Chest, dead.transform.position);
                    dead.StopAllCoroutines();
                    dead.StartCoroutine(dead.Melt());
                    board.AddSoul(e.To);
                    board.ShowIntents(battle.Enemies);
                    yield return new WaitForSeconds(.12f);
                    break;
                case GameEventType.SoulAbsorbed:
                    yield return board.FlySoul(e.To, shadow.transform);
                    fx.SoulPop(shadow.transform.position + Vector3.up * .2f);
                    sfx.Play(Sound.Soul);
                    hud.SetXp(run.Xp, run.XpNeeded);
                    break;
                case GameEventType.ExtraMove:
                    hud.SetHint("Zincirleme: +1 gölge enerjisi!");
                    fx.ShowNumber(units[battle.Knight].Chest + Vector3.up * .6f, "+1 enerji", ViewUtil.Violet);
                    yield return new WaitForSeconds(.35f);
                    break;
                case GameEventType.IntentsPlanned:
                    RefreshIntents();
                    break;
            }
        }

        void AddUnit(Unit unit) => units[unit] = UnitView.Create(unit, board.UnitsRoot, hud.Font);

        // Büyü her yönde ışının sonuna kadar gider; şövalyeye değerse orada patlar.
        List<Vector3> BoltEnds(Unit caster, List<Vector2Int> tiles) => tiles
            .GroupBy(t => new Vector2Int(System.Math.Sign(t.x - caster.Pos.x), System.Math.Sign(t.y - caster.Pos.y)))
            .Select(ray => ray.Contains(battle.Knight.Pos) ? battle.Knight.Pos : ray.OrderBy(t => Battle.Distance(t, caster.Pos)).Last())
            .Select(t => ViewUtil.World(t) + Vector3.up * .55f)
            .ToList();

        void RefreshAbilities()
        {
            if (battle == null) return;
            IReadOnlyList<AbilityDef> list = battle.Abilities;
            string[] titles = list.Select(a => a.title).ToArray();
            string[] descriptions = list.Select(a => string.Format(a.description, run.Reach(a))).ToArray();
            int[] costs = list.Select(a => a.cost).ToArray();
            bool[] usable = Enumerable.Range(0, list.Count).Select(i => AwaitingMove && battle.CanUse(i)).ToArray();
            int selected = AwaitingMove ? selectedAbility : -1;
            hud.SetAbilities(titles, descriptions, costs, usable, selected, battle.Mana, battle.MaxMana, list.Select(a => a.kind).ToArray(), run.ManaCap);
            hud.SetHint("");
        }

        void RefreshHud()
        {
            hud.SetHp(battle.Knight.Hp, run.MaxHp);
            hud.SetXp(run.Xp, run.XpNeeded);
            hud.SetCards(config, run);
        }

        void RefreshIntents()
        {
            board.ShowIntents(battle.Enemies);
            foreach (Unit enemy in battle.Enemies) units[enemy].ShowIntent(enemy.Intent.Type);
        }

        // Vurulan kesikten geriye savrulur ve yerine döner; ölürken geri dönmez, eriyerek kaybolur.
        IEnumerator Knockback(UnitView unit, Vector3 away, bool kill)
        {
            away.y = 0;
            if (away.sqrMagnitude < .001f) away = -view.transform.forward;
            Transform body = unit.transform;
            Vector3 start = body.position;
            Vector3 push = away.normalized * (kill ? .32f : .2f);
            yield return ViewUtil.Tween(kill ? .12f : .22f, t =>
            {
                if (body == null) return;
                float k = kill ? ViewUtil.EaseOut(t) : t < .3f ? ViewUtil.EaseOut(t / .3f) : 1f - Mathf.SmoothStep(0, 1, (t - .3f) / .7f);
                body.position = start + push * k;
            });
        }

        IEnumerator Shake(float strength)
        {
            if (!GameSettings.ScreenShake) yield break;
            yield return ViewUtil.Tween(.22f, t =>
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * (strength * (1 - t));
                view.transform.position = cameraHome + view.transform.right * offset.x + view.transform.up * offset.y;
            });
            view.transform.position = cameraHome;
        }
    }
}
