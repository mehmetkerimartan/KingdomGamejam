using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace Shadowbound
{
    /// <summary>
    /// Tek bir odanın sıra tabanlı kuralları. Sahne, animasyon veya girdi bilmez;
    /// her hamle bir olay listesi döndürür.
    /// </summary>
    public class Battle
    {
        const int MaxVizierMinions = 4;

        static readonly Vector2Int[] Straight =
            { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0) };
        static readonly Vector2Int[] Diagonal =
            { new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1), new Vector2Int(-1, 1) };
        static readonly Vector2Int[] AllDirs = Straight.Concat(Diagonal).ToArray();
        static readonly Vector2Int[] Leaps =
        {
            new Vector2Int(1, 2), new Vector2Int(2, 1), new Vector2Int(2, -1), new Vector2Int(1, -2),
            new Vector2Int(-1, -2), new Vector2Int(-2, -1), new Vector2Int(-2, 1), new Vector2Int(-1, 2)
        };

        readonly GameConfig config;
        readonly Random rng;
        int nextId = 1;

        public RunState Run { get; }
        public RoomMap Map { get; }
        public Unit Knight { get; }
        public Vector2Int Shadow { get; private set; }
        public List<Unit> Enemies { get; } = new List<Unit>();
        public Dictionary<Vector2Int, int> Souls { get; } = new Dictionary<Vector2Int, int>();
        /// <summary>Bu tur kalan mana; seçenekler bundan düşer, tur sonunda dolar.</summary>
        public int Mana { get; private set; }
        public int MaxMana => Run.MaxMana;
        public IReadOnlyList<AbilityDef> Abilities => config.abilities;
        public bool Cleared { get; private set; }
        public bool Lost => Knight.Hp <= 0;
        /// <summary>Oyuncu turunu bitirdi mi; true ise sıra şövalye ve düşmanlarda.</summary>
        public bool TurnSpent { get; private set; }

        public Battle(GameConfig config, RunState run, RoomDef room, Random rng)
            : this(config, run, new RoomMap(room.map), rng)
        {
            foreach ((UnitKind kind, Vector2Int pos) in room.enemies.Zip(Map.Spawns, (k, p) => (k, p)))
                Enemies.Add(Create(kind, pos));
            PlanIntents();
        }

        /// <summary>Testler için: her şeyi verilen karelere yerleştirir.</summary>
        public Battle(GameConfig config, RunState run, RoomMap map, Vector2Int knight, Vector2Int shadow,
            IEnumerable<(UnitKind kind, Vector2Int pos)> enemies, Random rng)
            : this(config, run, map, rng)
        {
            Knight.Pos = knight;
            Shadow = shadow;
            foreach ((UnitKind kind, Vector2Int pos) in enemies) Enemies.Add(Create(kind, pos));
            PlanIntents();
        }

        Battle(GameConfig config, RunState run, RoomMap map, Random rng)
        {
            this.config = config;
            this.rng = rng;
            Run = run;
            Map = map;
            Knight = Create(UnitKind.Knight, map.Knight);
            Knight.Hp = run.Hp;
            Knight.MaxHp = run.MaxHp;
            // Gölge şövalyenin kendi gölgesidir: her tur onun ayağından başlar.
            Shadow = Knight.Pos;
            Mana = run.MaxMana;
        }

        /// <summary>
        /// Denge botu için: odanın bağımsız kopyası. Kopya verilen koşu durumunu ve zarı kullanır,
        /// böylece bir hamle asıl oyunu bozmadan denenebilir.
        /// </summary>
        public Battle Clone(RunState run, Random rng) => new Battle(this, run, rng);

        Battle(Battle source, RunState run, Random rng)
        {
            config = source.config;
            this.rng = rng;
            Run = run;
            Map = source.Map;
            nextId = source.nextId;
            var map = new Dictionary<Unit, Unit>();
            Knight = CopyUnit(source.Knight, map);
            foreach (Unit enemy in source.Enemies) Enemies.Add(CopyUnit(enemy, map));
            foreach (KeyValuePair<Unit, Unit> pair in map) pair.Value.Intent = CopyIntent(pair.Key.Intent, map);
            Shadow = source.Shadow;
            foreach (KeyValuePair<Vector2Int, int> soul in source.Souls) Souls[soul.Key] = soul.Value;
            Mana = source.Mana;
            Cleared = source.Cleared;
            TurnSpent = source.TurnSpent;
        }

        static Unit CopyUnit(Unit unit, Dictionary<Unit, Unit> map)
        {
            var copy = new Unit
            {
                Id = unit.Id, Kind = unit.Kind, Def = unit.Def, Pos = unit.Pos,
                Hp = unit.Hp, MaxHp = unit.MaxHp, TurnCount = unit.TurnCount
            };
            map[unit] = copy;
            return copy;
        }

        // Hedef ölmüşse kopyada yoktur; ölü asıl birim kalır, EnemyTurn onu zaten atlar.
        static Intent CopyIntent(Intent intent, Dictionary<Unit, Unit> map) => new Intent
        {
            Type = intent.Type,
            Tiles = new List<Vector2Int>(intent.Tiles),
            Destination = intent.Destination,
            Target = intent.Target != null && map.TryGetValue(intent.Target, out Unit target) ? target : intent.Target
        };

        // ---------- Oyuncu hamleleri ----------

        /// <summary>Seçenek şu an kullanılabilir mi: manası yetiyor ve tıklanacak bir kare var.</summary>
        public bool CanUse(int ability) =>
            !TurnSpent && !Cleared && ability >= 0 && ability < config.abilities.Count &&
            Mana >= config.abilities[ability].cost && Targets(ability).Count > 0;

        public bool AnyUsable => Enumerable.Range(0, config.abilities.Count).Any(CanUse);

        /// <summary>Seçenekle tıklanabilecek kareler: uzatmada gölgenin gideceği, çekmede şövalyenin varacağı kare.</summary>
        public List<Vector2Int> Targets(int ability)
        {
            AbilityDef def = config.abilities[ability];
            if (def.kind == AbilityKind.Pull)
                return PullLanding(def.reach) != null ? new List<Vector2Int> { Shadow } : new List<Vector2Int>();
            return ShadowMoves(Run.Reach(def));
        }

        /// <summary>Seçenek bu kareyle kullanılırsa kimler kesilir.</summary>
        public List<Unit> PreviewUse(int ability, Vector2Int tile) =>
            PreviewCut(config.abilities[ability].kind == AbilityKind.Pull ? Shadow : tile);

        /// <summary>Seçeneği kullanır ve manasını düşer. Yapılacak bir şey kalmayınca tur kendiliğinden biter.</summary>
        public List<GameEvent> Use(int ability, Vector2Int tile)
        {
            if (!CanUse(ability) || !Targets(ability).Contains(tile))
                throw new InvalidOperationException($"Geçersiz seçenek: {ability} → {tile}");
            AbilityDef def = config.abilities[ability];
            Mana -= def.cost;
            List<GameEvent> events = def.kind == AbilityKind.Pull ? Pull(def.reach) : MoveShadow(tile);
            if (!Cleared && !AnyUsable) TurnSpent = true;
            return events;
        }

        public void Pass() => TurnSpent = true;

        List<Vector2Int> ShadowMoves(int reach)
        {
            var moves = new List<Vector2Int>();
            foreach (Vector2Int dir in AllDirs)
                for (int i = 1; i <= reach; i++)
                    TryAddMove(moves, Shadow + dir * i);
            if (Run.Has(CardId.KnightLeap))
                foreach (Vector2Int leap in Leaps)
                    TryAddMove(moves, Shadow + leap);
            return moves;
        }

        void TryAddMove(List<Vector2Int> moves, Vector2Int tile)
        {
            if (Free(tile) && Distance(tile, Knight.Pos) <= Run.BondLength && !moves.Contains(tile))
                moves.Add(tile);
        }

        /// <summary>Gölge bu kareye giderse kimler kesilir.</summary>
        public List<Unit> PreviewCut(Vector2Int shadowTile)
        {
            List<Vector2Int> tiles = BondTiles(shadowTile);
            return Enemies.Where(e => tiles.Contains(e.Pos)).ToList();
        }

        public bool IsAligned(Vector2Int shadowTile) =>
            TryGetLine(Knight.Pos, shadowTile, out _, out _) && !Blocked(Knight.Pos, shadowTile);

        List<GameEvent> MoveShadow(Vector2Int to)
        {
            var events = new List<GameEvent>();
            Vector2Int from = Shadow;
            var path = new List<Vector2Int> { to };
            if (TryGetLine(from, to, out Vector2Int dir, out int length))
            {
                path.Clear();
                for (int i = 1; i <= length; i++) path.Add(from + dir * i);
            }
            Shadow = to;
            events.Add(new GameEvent { Type = GameEventType.ShadowMoved, From = from, To = to, Tiles = path });
            foreach (Vector2Int tile in path) AbsorbSoul(tile, events);
            CutAndChain(to, events);
            CheckCleared(events);
            return events;
        }

        /// <summary>
        /// Şövalye gölgeden ayrı ve onunla hizadaysa çekilebilir. Gölgeye doğru en fazla reach kare
        /// (0: gölgeye kadar) gider ve bu yoldaki en uzak boş kareye varır; boş kare yoksa çekilemez.
        /// </summary>
        public Vector2Int? PullLanding(int reach)
        {
            if (Shadow == Knight.Pos || !IsAligned(Shadow)) return null;
            TryGetLine(Knight.Pos, Shadow, out Vector2Int dir, out int length);
            int steps = reach > 0 ? Math.Min(reach, length) : length;
            for (int k = steps; k >= 1; k--)
                if (Free(Knight.Pos + dir * k)) return Knight.Pos + dir * k;
            return null;
        }

        /// <summary>Bağ boyunca keser, sonra şövalyeyi gölgeye doğru çeker.</summary>
        List<GameEvent> Pull(int reach)
        {
            var events = new List<GameEvent>();
            CutAndChain(Shadow, events);
            Vector2Int? landing = PullLanding(reach);
            if (landing != null)
            {
                Vector2Int from = Knight.Pos;
                Knight.Pos = landing.Value;
                events.Add(new GameEvent { Type = GameEventType.KnightRecalled, Unit = Knight, From = from, To = Knight.Pos });
            }
            CheckCleared(events);
            return events;
        }

        /// <summary>Kesik atar; Zincirleme kartıyla tek kesikte iki ölüm bir mana geri verir.</summary>
        void CutAndChain(Vector2Int shadowTile, List<GameEvent> events)
        {
            int kills = Cut(shadowTile, events);
            if (!Run.Has(CardId.Chain) || kills < 2 || Enemies.Count == 0) return;
            Mana++;
            events.Add(new GameEvent { Type = GameEventType.ExtraMove, Amount = 1 });
        }

        // ---------- Şövalye ve düşman turu ----------

        public KnightPlan PlanKnight()
        {
            Unit adjacent = Enemies.Where(e => Distance(e.Pos, Knight.Pos) == 1)
                .OrderBy(e => e.Hp).ThenBy(e => e.Id).FirstOrDefault();
            if (adjacent != null) return new KnightPlan { AttackTarget = adjacent };

            Unit nearest = Enemies.OrderBy(e => Approach(Knight.Pos, e.Pos))
                .ThenBy(e => e.Id).FirstOrDefault();
            if (nearest == null) return default;
            Vector2Int step = BestStep(Knight.Pos, t => Approach(t, nearest.Pos));
            return new KnightPlan { StepTo = step, Moves = step != Knight.Pos };
        }

        public List<GameEvent> ResolveWorld()
        {
            var events = new List<GameEvent>();
            KnightTurn(events);
            CheckCleared(events);
            if (Cleared) return events;

            foreach (Unit enemy in Enemies.ToList())
            {
                if (enemy.Alive) EnemyTurn(enemy, events);
                if (Lost)
                {
                    events.Add(new GameEvent { Type = GameEventType.KnightDied, Unit = Knight });
                    return events;
                }
            }
            ReturnShadow(events);
            Mana = MaxMana;
            PlanIntents();
            events.Add(new GameEvent { Type = GameEventType.IntentsPlanned });
            TurnSpent = false;
            return events;
        }

        void KnightTurn(List<GameEvent> events)
        {
            KnightPlan plan = PlanKnight();
            if (plan.AttackTarget != null)
            {
                events.Add(new GameEvent { Type = GameEventType.KnightAttacked, Unit = Knight, Target = plan.AttackTarget });
                Damage(plan.AttackTarget, Knight.Def.damage, events);
            }
            else if (plan.Moves)
            {
                Vector2Int from = Knight.Pos;
                Knight.Pos = plan.StepTo;
                events.Add(new GameEvent { Type = GameEventType.KnightMoved, Unit = Knight, From = from, To = plan.StepTo });
                DragShadow(events);
            }
        }

        /// <summary>Tur sonu: gölge şövalyenin ayağına geri çekilir, yolundaki ruhları da toplar.</summary>
        void ReturnShadow(List<GameEvent> events)
        {
            Vector2Int from = Shadow;
            if (from == Knight.Pos) return;
            List<Vector2Int> path = Between(Knight.Pos, from);
            path.Add(Knight.Pos);
            Shadow = Knight.Pos;
            events.Add(new GameEvent { Type = GameEventType.ShadowReturned, From = from, To = Shadow, Tiles = path });
            foreach (Vector2Int tile in path) AbsorbSoul(tile, events);
        }

        void DragShadow(List<GameEvent> events)
        {
            Vector2Int from = Shadow;
            if (Distance(Shadow, Knight.Pos) <= Run.BondLength) return;
            Shadow = Map.Floor().Where(t => t != Knight.Pos && Distance(t, Knight.Pos) <= Run.BondLength)
                .OrderBy(t => Distance(t, from)).ThenBy(t => Manhattan(t, from)).First();
            events.Add(new GameEvent { Type = GameEventType.ShadowDragged, From = from, To = Shadow });
            AbsorbSoul(Shadow, events);
        }

        void EnemyTurn(Unit enemy, List<GameEvent> events)
        {
            enemy.TurnCount++;
            Intent intent = enemy.Intent;
            switch (intent.Type)
            {
                case IntentType.Attack:
                    events.Add(new GameEvent { Type = GameEventType.EnemyAttacked, Unit = enemy, Tiles = intent.Tiles });
                    HitKnight(enemy, intent.Tiles, events);
                    break;
                case IntentType.Leap:
                    Vector2Int from = enemy.Pos;
                    if (Free(intent.Destination)) enemy.Pos = intent.Destination;
                    events.Add(new GameEvent { Type = GameEventType.EnemyLeaped, Unit = enemy, From = from, To = enemy.Pos, Tiles = intent.Tiles });
                    HitKnight(enemy, intent.Tiles, events);
                    break;
                case IntentType.Heal:
                    if (!intent.Target.Alive) break;
                    intent.Target.Hp = Math.Min(intent.Target.MaxHp, intent.Target.Hp + 2);
                    events.Add(new GameEvent { Type = GameEventType.EnemyHealed, Unit = enemy, Target = intent.Target, HpAfter = intent.Target.Hp });
                    break;
                case IntentType.Summon:
                    foreach (Vector2Int tile in intent.Tiles)
                    {
                        if (!Free(tile)) continue;
                        Unit minion = Create(UnitKind.Skeleton, tile);
                        Enemies.Add(minion);
                        events.Add(new GameEvent { Type = GameEventType.EnemySummoned, Unit = minion, To = tile });
                    }
                    break;
                case IntentType.Move:
                    MoveEnemy(enemy, events);
                    break;
            }
        }

        void MoveEnemy(Unit enemy, List<GameEvent> events)
        {
            Vector2Int from = enemy.Pos;
            for (int i = 0; i < enemy.Def.steps && !CanAttackFrom(enemy, enemy.Pos, out _); i++)
                enemy.Pos = BestStep(enemy.Pos, t => EnemyTileScore(enemy, t));
            if (enemy.Pos != from)
                events.Add(new GameEvent { Type = GameEventType.EnemyMoved, Unit = enemy, From = from, To = enemy.Pos });
        }

        // ---------- Düşman niyetleri ----------

        void PlanIntents()
        {
            foreach (Unit enemy in Enemies) enemy.Intent = PlanIntent(enemy);
        }

        Intent PlanIntent(Unit enemy)
        {
            switch (enemy.Kind)
            {
                case UnitKind.Centaur: return PlanCentaur(enemy);
                case UnitKind.Vizier: return PlanVizier(enemy);
                case UnitKind.Cleric:
                    Unit wounded = Enemies.Where(e => e != enemy && e.Hp < e.MaxHp && Distance(e.Pos, enemy.Pos) <= enemy.Def.range)
                        .OrderBy(e => e.Hp).ThenBy(e => e.Id).FirstOrDefault();
                    if (wounded != null) return new Intent { Type = IntentType.Heal, Target = wounded };
                    break;
            }
            if (CanAttackFrom(enemy, enemy.Pos, out List<Vector2Int> tiles))
                return new Intent { Type = IntentType.Attack, Tiles = tiles };
            if (enemy.Kind == UnitKind.Ogre && enemy.TurnCount % 2 == 1)
                return new Intent { Type = IntentType.Wait };
            return new Intent { Type = IntentType.Move };
        }

        Intent PlanCentaur(Unit enemy)
        {
            if (enemy.TurnCount % 2 == 1) return new Intent { Type = IntentType.Wait };
            Vector2Int best = enemy.Pos;
            int bestScore = int.MaxValue;
            foreach (Vector2Int leap in Leaps)
            {
                Vector2Int tile = enemy.Pos + leap;
                if (!Free(tile)) continue;
                int score = Approach(tile, Knight.Pos);
                if (score >= bestScore) continue;
                best = tile;
                bestScore = score;
            }
            var tiles = new List<Vector2Int> { best };
            tiles.AddRange(Straight.Select(d => best + d).Where(Map.Walkable));
            return new Intent { Type = IntentType.Leap, Destination = best, Tiles = tiles };
        }

        Intent PlanVizier(Unit enemy)
        {
            int phase = enemy.TurnCount % 3;
            if (phase == 2)
            {
                if (Enemies.Count - 1 < MaxVizierMinions)
                {
                    List<Vector2Int> spots = Map.Floor()
                        .Where(t => !Occupied(t) && Distance(t, enemy.Pos) <= 2 && Distance(t, Knight.Pos) >= 2)
                        .OrderBy(_ => rng.Next()).Take(2).ToList();
                    if (spots.Count > 0) return new Intent { Type = IntentType.Summon, Tiles = spots };
                }
                return new Intent { Type = IntentType.Wait };
            }
            var tiles = new List<Vector2Int>();
            foreach (Vector2Int dir in phase == 0 ? Straight : Diagonal) tiles.AddRange(Ray(enemy.Pos, dir, enemy.Def.range));
            return new Intent { Type = IntentType.Attack, Tiles = tiles };
        }

        bool CanAttackFrom(Unit enemy, Vector2Int pos, out List<Vector2Int> tiles)
        {
            tiles = null;
            Vector2Int target = Knight.Pos;
            if (!TryGetLine(pos, target, out Vector2Int dir, out int length) || length > enemy.Def.range || Blocked(pos, target)) return false;
            bool diagonal = dir.x != 0 && dir.y != 0;
            switch (enemy.Kind)
            {
                case UnitKind.Skeleton:
                case UnitKind.Goblin:
                    tiles = new List<Vector2Int> { target };
                    return true;
                case UnitKind.Wizard:
                case UnitKind.Cleric:
                    if (!diagonal) return false;
                    tiles = Ray(pos, dir, enemy.Def.range);
                    return true;
                case UnitKind.Spearman:
                    if (diagonal) return false;
                    tiles = Ray(pos, dir, enemy.Def.range);
                    return true;
                case UnitKind.Ogre:
                    var side = new Vector2Int(dir.y, dir.x);
                    tiles = (diagonal
                        ? new[] { pos + dir, pos + new Vector2Int(dir.x, 0), pos + new Vector2Int(0, dir.y) }
                        : new[] { pos + dir, pos + dir + side, pos + dir - side }).Where(Map.Walkable).ToList();
                    return true;
                default:
                    return false;
            }
        }

        int EnemyTileScore(Unit enemy, Vector2Int tile) =>
            CanAttackFrom(enemy, tile, out _) ? -1 : Approach(tile, Knight.Pos);

        // ---------- Hasar, ruh, oda sonu ----------

        int Cut(Vector2Int shadowTile, List<GameEvent> events)
        {
            List<Unit> victims = PreviewCut(shadowTile);
            if (victims.Count == 0) return 0;
            events.Add(new GameEvent { Type = GameEventType.BondCut, From = Knight.Pos, To = shadowTile, Amount = victims.Count });
            int kills = 0;
            foreach (Unit victim in victims)
            {
                int damage = Run.CutDamage;
                if (Run.Has(CardId.Execute) && victim.Hp - damage == 1) damage++;
                Damage(victim, damage, events);
                if (!victim.Alive) kills++;
            }
            return kills;
        }

        void Damage(Unit enemy, int amount, List<GameEvent> events)
        {
            enemy.Hp = Math.Max(0, enemy.Hp - amount);
            events.Add(new GameEvent { Type = GameEventType.UnitDamaged, Unit = enemy, Amount = amount, HpAfter = enemy.Hp });
            if (enemy.Alive) return;
            Enemies.Remove(enemy);
            Souls.TryGetValue(enemy.Pos, out int existing);
            Souls[enemy.Pos] = existing + enemy.Def.xp;
            events.Add(new GameEvent { Type = GameEventType.UnitDied, Unit = enemy, To = enemy.Pos });
        }

        void HitKnight(Unit enemy, List<Vector2Int> tiles, List<GameEvent> events)
        {
            if (!tiles.Contains(Knight.Pos)) return;
            Knight.Hp = Math.Max(0, Knight.Hp - enemy.Def.damage);
            Run.Hp = Knight.Hp;
            events.Add(new GameEvent { Type = GameEventType.UnitDamaged, Unit = Knight, Amount = enemy.Def.damage, HpAfter = Knight.Hp });
        }

        /// <summary>Kan Bağı kartı gibi koşu seviyesindeki iyileşmeyi savaştaki şövalyeye yansıtır.</summary>
        public void SyncKnightHp() => Knight.Hp = Run.Hp;

        void AbsorbSoul(Vector2Int tile, List<GameEvent> events)
        {
            if (!Souls.TryGetValue(tile, out int xp)) return;
            Souls.Remove(tile);
            Run.AddXp(xp);
            events.Add(new GameEvent { Type = GameEventType.SoulAbsorbed, To = tile, Amount = xp });
        }

        void CheckCleared(List<GameEvent> events)
        {
            if (Cleared || Enemies.Count > 0) return;
            Cleared = true;
            foreach (Vector2Int tile in Souls.Keys.ToList()) AbsorbSoul(tile, events);
            events.Add(new GameEvent { Type = GameEventType.RoomCleared });
        }

        // ---------- Tahta yardımcıları ----------

        List<Vector2Int> BondTiles(Vector2Int shadowTile)
        {
            if (Blocked(Knight.Pos, shadowTile)) return new List<Vector2Int>();
            List<Vector2Int> tiles = Between(Knight.Pos, shadowTile);
            if (Run.Has(CardId.Whip) && shadowTile != Knight.Pos && TryGetLine(Knight.Pos, shadowTile, out Vector2Int dir, out _))
                tiles.Add(shadowTile + dir);
            return tiles;
        }

        static List<Vector2Int> Between(Vector2Int a, Vector2Int b)
        {
            var tiles = new List<Vector2Int>();
            if (!TryGetLine(a, b, out Vector2Int dir, out int length)) return tiles;
            for (int i = 1; i < length; i++) tiles.Add(a + dir * i);
            return tiles;
        }

        static bool TryGetLine(Vector2Int a, Vector2Int b, out Vector2Int dir, out int length)
        {
            Vector2Int d = b - a;
            length = Math.Max(Math.Abs(d.x), Math.Abs(d.y));
            dir = new Vector2Int(Math.Sign(d.x), Math.Sign(d.y));
            return length > 0 && (d.x == 0 || d.y == 0 || Math.Abs(d.x) == Math.Abs(d.y));
        }

        /// <summary>Bağ ve saldırılar boşluğun üstünden geçer, engelden geçemez.</summary>
        bool Blocked(Vector2Int a, Vector2Int b) => Between(a, b).Any(Map.IsWall);

        List<Vector2Int> Ray(Vector2Int from, Vector2Int dir, int length)
        {
            var tiles = new List<Vector2Int>();
            for (int i = 1; i <= length && !Map.IsWall(from + dir * i); i++)
                if (Map.Walkable(from + dir * i)) tiles.Add(from + dir * i);
            return tiles;
        }

        Vector2Int BestStep(Vector2Int from, Func<Vector2Int, int> score)
        {
            Vector2Int best = from;
            int bestScore = score(from);
            foreach (Vector2Int dir in AllDirs)
            {
                Vector2Int tile = from + dir;
                if (!Free(tile)) continue;
                int s = score(tile);
                if (s >= bestScore) continue;
                best = tile;
                bestScore = s;
            }
            return best;
        }

        int Approach(Vector2Int a, Vector2Int b) => Map.Steps(a, b) * 20 + Manhattan(a, b);
        public static int Distance(Vector2Int a, Vector2Int b) => Math.Max(Math.Abs(a.x - b.x), Math.Abs(a.y - b.y));
        static int Manhattan(Vector2Int a, Vector2Int b) => Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y);
        bool Free(Vector2Int t) => Map.Walkable(t) && !Occupied(t);
        public bool Occupied(Vector2Int t) => Knight.Pos == t || Enemies.Any(e => e.Pos == t);
        public Unit EnemyAt(Vector2Int t) => Enemies.Find(e => e.Pos == t);

        Unit Create(UnitKind kind, Vector2Int pos)
        {
            UnitDef def = config.Unit(kind);
            return new Unit { Id = nextId++, Kind = kind, Def = def, Pos = pos, Hp = def.hp, MaxHp = def.hp };
        }
    }
}
