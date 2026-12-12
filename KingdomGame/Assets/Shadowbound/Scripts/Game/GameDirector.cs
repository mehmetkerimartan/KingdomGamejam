using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Random = System.Random;

namespace Shadowbound
{
    /// <summary>Oyun akışı: girdiyi alır, kuralları çalıştırır, dönen olayları sırayla oynatır.</summary>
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
        Vector3 cameraHome;
        Vector2Int? hovered;
        List<GameEvent> pendingEvents;
        int pickedCard = -1;
        bool paused, running;

        public Battle Battle => battle;
        public RunState Run => run;
        public int RoomIndex { get; private set; }
        /// <summary>Oyuncunun hamlesi bekleniyor mu.</summary>
        public bool AwaitingMove { get; private set; }
        public bool AwaitingCard { get; private set; }

        void Start()
        {
            hud.Build();
            fx = Fx.Create(view, hud.Font);
            hud.PassClicked += RequestPass;
            hud.RecallClicked += RequestRecall;
            hud.PauseClicked += Pause;
            hud.Clicked += () => sfx.Play(Sound.Click);
            hud.SfxPreview += () => sfx.Play(Sound.Soul);
            hud.SpeedChanged += ApplySpeed;
            ApplySpeed();
            OpenPath(0);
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
            hud.HideBanner();
            rng = new Random();
            run = new RunState(config);
            StartCoroutine(PlayRun(firstRoom));
        }

        void OpenPath(int room)
        {
            board.Open(config.rooms, room);
            board.ApplyMood(view, sun);
            view.transform.position = cameraHome = CameraAt(board.Room);
        }

        Vector3 CameraAt(RoomView room) => room.transform.position + room.focus - view.transform.forward * 40f;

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
            hud.ShowMessage("Vezir düştü", "Katedral sessiz. Şövalye ve gölgesi hâlâ birbirine bağlı.", "Yeniden oyna", () => StartRun(0), "Ana menü", ReturnToMenu);
        }

        // ---------- Menüler ----------

        /// <summary>Koşu sürerken duraklatma menüsünü açar ve zamanı dondurur.</summary>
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

        /// <summary>Koşuyu bırakır, tahtayı ilk odaya sıfırlar ve ana menüyü açar.</summary>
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
            hud.CloseOverlay();
            hud.HideBanner();
            hud.ShowBattle(false);
            OpenPath(0);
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
            hud.SetRoom($"Oda {RoomIndex + 1}/{config.rooms.Count}  ·  {room.title}");
            hud.SetHint("");
            hud.SetTooltip(null);
            hud.SetPassEnabled(false);
            hud.SetRecall(run.Has(CardId.Recall), false, 0);
            RefreshHud();
            RefreshIntents();
            yield return hud.Banner(room.title, .8f);

            while (!battle.Cleared && !battle.Lost)
            {
                while (!battle.TurnSpent && !battle.Cleared)
                {
                    yield return PlayerMove();
                    yield return OfferCards();
                }
                if (battle.Cleared) break;
                hud.SetHint("Şövalye ve düşmanlar oynuyor");
                yield return PlayEvents(battle.ResolveWorld());
                yield return OfferCards();
            }
            hud.SetHint("");
            if (battle.Lost) yield return new WaitForSeconds(.7f);
            else yield return hud.Banner("Oda temizlendi", .6f);
        }

        /// <summary>Kapı açılır; şövalye köprüden geçer, gölgesi ve kamera onu izler.</summary>
        IEnumerator Travel(RoomMap next)
        {
            hud.SetPassEnabled(false);
            hud.SetTooltip(null);
            board.ClearMarks();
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
            Vector3 from = cameraHome, to = CameraAt(board.NextRoom);
            Coroutine trail = StartCoroutine(shadow.Trail(knight.transform, 1f));
            Coroutine walk = StartCoroutine(knight.Walk(steps, stepTime));
            yield return ViewUtil.Tween(steps.Count * stepTime + .2f, t =>
            {
                float k = Mathf.SmoothStep(0, 1, t);
                view.transform.position = cameraHome = Vector3.Lerp(from, to, k);
                board.ApplyMood(view, sun, k);
            });
            yield return walk;
            StopCoroutine(trail);
            yield return shadow.Slide(next.Shadow + offset, .2f);
            board.Advance(config.rooms, RoomIndex + 1);
        }

        // ---------- Oyuncu girdisi ----------

        IEnumerator PlayerMove()
        {
            pendingEvents = null;
            hovered = null;
            board.ShowMoves(battle.LegalShadowMoves(), t => battle.PreviewCut(t).Count);
            board.ShowKnightPlan(battle.PlanKnight(), battle.Knight.Pos);
            hud.SetRecall(run.Has(CardId.Recall), battle.CanRecall, battle.RecallCooldown);
            hud.SetPassEnabled(true);
            hud.SetHint(RoomIndex == 0
                ? "Mor bir kareye tıkla. Parlak mor kareler düşman keser.\nKırmızı karelere düşman vuracak. Mavi nokta şövalyenin gideceği yer."
                : "");
            AwaitingMove = true;
            while (pendingEvents == null) yield return null;
            board.ClearPlayerMarks();
            hud.SetPassEnabled(false);
            hud.SetRecall(run.Has(CardId.Recall), false, battle.RecallCooldown);
            yield return PlayEvents(pendingEvents);
        }

        public void RequestMove(Vector2Int tile)
        {
            if (AwaitingMove && battle.LegalShadowMoves().Contains(tile)) Commit(battle.MoveShadow(tile));
        }

        public void RequestPass()
        {
            if (!AwaitingMove) return;
            battle.Pass();
            Commit(new List<GameEvent>());
        }

        public void RequestRecall()
        {
            if (AwaitingMove && battle.CanRecall) Commit(battle.Recall());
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
            ReadKeys();
            if (battle != null) ReadPointer();
        }

        void ReadKeys()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null) return;
            if (AwaitingCard)
            {
                if (keys.digit1Key.wasPressedThisFrame) PickCard(0);
                if (keys.digit2Key.wasPressedThisFrame) PickCard(1);
                if (keys.digit3Key.wasPressedThisFrame) PickCard(2);
            }
            else if (AwaitingMove)
            {
                if (keys.spaceKey.wasPressedThisFrame) RequestPass();
                else if (keys.rKey.wasPressedThisFrame) RequestRecall();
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
            Vector2Int? tile = TileUnder(pointer.position.ReadValue());
            if (tile != hovered) Hover(tile);
            if (tile != null && pointer.press.wasPressedThisFrame) RequestMove(tile.Value);
        }

        public void Hover(Vector2Int? tile)
        {
            hovered = tile;
            Unit unit = tile == null ? null : battle.Knight.Pos == tile ? battle.Knight : battle.EnemyAt(tile.Value);
            hud.SetTooltip(unit);
            if (!AwaitingMove) return;
            bool legal = tile != null && battle.LegalShadowMoves().Contains(tile.Value);
            if (legal) board.ShowCutPreview(tile, battle.PreviewCut(tile.Value));
            else board.ShowCutPreview(null, new List<Unit>());
        }

        Vector2Int? TileUnder(Vector2 screen)
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return null;
            Ray ray = view.ScreenPointToRay(screen);
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance)) return null;
            Vector2Int tile = ViewUtil.Tile(ray.GetPoint(distance));
            return battle.Map.Walkable(tile) ? tile : (Vector2Int?)null;
        }

        void LateUpdate()
        {
            if (battle == null || shadow == null || !units.TryGetValue(battle.Knight, out UnitView knight) || knight == null) return;
            bool aligned = battle.IsAligned(battle.Shadow);
            board.DrawBond(knight.Chest, shadow.transform.position, aligned);
            fx.BondFlow(knight.Chest, shadow.transform.position + Vector3.up * .08f, aligned && AwaitingMove);
        }

        // ---------- Olayları oynatma ----------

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
                case GameEventType.BondCut:
                    sfx.Play(Sound.Cut);
                    board.FlashBond();
                    fx.Slash(units[battle.Knight].Chest, shadow.transform.position + Vector3.up * .08f);
                    fx.HitStop(.05f + .02f * e.Amount);
                    StartCoroutine(Shake(.1f + .05f * e.Amount));
                    yield return new WaitForSeconds(.08f);
                    break;
                case GameEventType.KnightMoved:
                    board.HideKnightPlan();
                    sfx.Play(Sound.Step);
                    yield return units[e.Unit].Hop(e.To, .35f, .22f);
                    break;
                case GameEventType.KnightRecalled:
                    board.HideKnightPlan();
                    sfx.Play(Sound.Move);
                    fx.Trail(units[e.Unit].Chest, ViewUtil.World(e.To) + Vector3.up * .55f);
                    yield return units[e.Unit].Hop(e.To, .1f, .16f);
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
                    yield return units[e.Unit].Lunge(ViewUtil.World(e.Tiles[0]));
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
                    units[e.Unit].SetHp(e.HpAfter);
                    units[e.Unit].StartCoroutine(units[e.Unit].Flinch());
                    fx.Damage(units[e.Unit].Chest, e.Amount, e.Unit == battle.Knight);
                    if (e.Unit == battle.Knight)
                    {
                        sfx.Play(Sound.Hurt);
                        hud.SetHp(e.HpAfter, run.MaxHp);
                        StartCoroutine(Shake(.14f));
                    }
                    yield return new WaitForSeconds(.1f);
                    break;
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
                    hud.SetHint("Zincirleme: bir hamle daha!");
                    yield return new WaitForSeconds(.35f);
                    break;
                case GameEventType.IntentsPlanned:
                    RefreshIntents();
                    break;
            }
        }

        void AddUnit(Unit unit) => units[unit] = UnitView.Create(unit, board.UnitsRoot, hud.Font);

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
