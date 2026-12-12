using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace Shadowbound
{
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
        public int Mana { get; private set; }
        public int MaxMana => Run.MaxMana;
        public IReadOnlyList<AbilityDef> Abilities => config.abilities;
        public bool Cleared { get; private set; }
        public bool Lost => Knight.Hp <= 0;
        public bool TurnSpent { get; private set; }
        public bool StepTaken { get; private set; }

        public Battle(GameConfig config, RunState run, RoomDef room, Random rng)
            : this(config, run, new RoomMap(room.map), rng)
        {
            foreach ((UnitKind kind, Vector2Int pos) in room.enemies.Zip(Map.Spawns, (k, p) => (k, p)))
                Enemies.Add(Create(kind, pos));
            PlanIntents();
        }

        // Testler için: her şeyi verilen karelere yerleştirir.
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

        // Denge botu hamleleri asıl oyunu bozmadan bu kopyada dener.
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
            StepTaken = source.StepTaken;
        }

        static Unit CopyUnit(Unit unit, Dictionary<Unit, Unit> map)
        {
            var copy = new Unit
            {
                Id = unit.Id, Kind = unit.Kind, Def = unit.Def, Pos = unit.Pos,
                Hp = unit.Hp, MaxHp = unit.MaxHp, TurnCount = unit.TurnCount, BondMarked = unit.BondMarked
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

        public bool CanUse(int ability) =>
            !TurnSpent && !Cleared && ability >= 0 && ability < config.abilities.Count &&
            Mana >= config.abilities[ability].cost &&
            !(config.abilities[ability].kind == AbilityKind.Step && StepTaken) && Targets(ability).Count > 0;

        public bool AnyUsable => Enumerable.Range(0, config.abilities.Count).Any(CanUse);

        public List<Vector2Int> Targets(int ability)
        {
            AbilityDef def = config.abilities[ability];
            if (def.kind == AbilityKind.Step) return KnightSteps(def.reach);
            return ShadowMoves(Run.Reach(def));
        }

        public List<Unit> PreviewUse(int ability, Vector2Int tile)
        {
            AbilityKind kind = config.abilities[ability].kind;
            if (kind != AbilityKind.Step) return PreviewCut(tile);
            if (Shadow == Knight.Pos) return new List<Unit>();
            Vector2Int from = Knight.Pos;
            Knight.Pos = tile;
            List<Unit> victims = PreviewCut(Shadow);
            Knight.Pos = from;
            return victims;
        }

        public List<GameEvent> Use(int ability, Vector2Int tile)
        {
            if (!CanUse(ability) || !Targets(ability).Contains(tile))
                throw new InvalidOperationException($"Geçersiz seçenek: {ability} → {tile}");
            AbilityDef def = config.abilities[ability];
            Mana -= def.cost;
            List<GameEvent> events = def.kind == AbilityKind.Step ? StepKnight(tile) : MoveShadow(tile);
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

        // Gölge dışarıdaysa bağ boyunu aşan kareye adım atılamaz.
        List<Vector2Int> KnightSteps(int reach)
        {
            var steps = new List<Vector2Int>();
            foreach (Vector2Int dir in AllDirs)
                for (int i = 1; i <= Math.Max(1, reach); i++)
                {
                    Vector2Int tile = Knight.Pos + dir * i;
                    if (!Free(tile)) break;
                    if (Distance(tile, Shadow) <= Run.BondLength && !steps.Contains(tile)) steps.Add(tile);
                }
            return steps;
        }

        // Gölge ayağının dibindeyse şövalyeyle yürür; dışarıdaysa yerinde kalır, bağ gerilir ve değdiği düşmanları keser.
        List<GameEvent> StepKnight(Vector2Int to)
        {
            var events = new List<GameEvent>();
            StepTaken = true;
            Vector2Int from = Knight.Pos;
            bool shadowAtFeet = Shadow == from;
            Knight.Pos = to;
            events.Add(new GameEvent { Type = GameEventType.KnightMoved, Unit = Knight, From = from, To = to });
            if (shadowAtFeet)
            {
                Shadow = to;
                events.Add(new GameEvent { Type = GameEventType.ShadowDragged, From = from, To = to });
                AbsorbSoul(to, events);
            }
            else CutAndChain(events);
            CheckCleared(events);
            if (!Cleared) Provoke(events);
            return events;
        }

        // Şövalye bir düşmanın dibine girerse o düşman yürümeyi ya da beklemeyi bırakıp ona vurmaya hazırlanır;
        // kırmızı kare hemen görünür, şövalye yeniden uzaklaşırsa kaçabilir. Uzaktan büyü yapanlar ve
        // özel saldırısı olanlar kendi düzeninde kalır, iyileştirmeye hazırlanan rahip de iyileştirir.
        void Provoke(List<GameEvent> events)
        {
            bool changed = false;
            foreach (Unit enemy in Enemies)
            {
                if (enemy.Kind is UnitKind.Wizard or UnitKind.Vizier or UnitKind.Centaur) continue;
                if (Distance(enemy.Pos, Knight.Pos) != 1) continue;
                Intent intent = enemy.Intent;
                bool idle = intent.Type is IntentType.Move or IntentType.Wait;
                bool missing = intent.Type == IntentType.Attack && !intent.Tiles.Contains(Knight.Pos);
                if (!idle && !missing) continue;
                if (!CanAttackFrom(enemy, enemy.Pos, out List<Vector2Int> strike)) continue;
                enemy.Intent = new Intent { Type = IntentType.Attack, Tiles = strike };
                changed = true;
            }
            if (changed) events.Add(new GameEvent { Type = GameEventType.IntentsPlanned });
        }

        void TryAddMove(List<Vector2Int> moves, Vector2Int tile)
        {
            if (Free(tile) && Distance(tile, Knight.Pos) <= Run.BondLength && !moves.Contains(tile))
                moves.Add(tile);
        }

        // Oyuncunun hamlesi bağın üstündeki her düşmanı keser, daha önce kesilmiş olsa da.
        public List<Unit> PreviewCut(Vector2Int shadowTile)
        {
            List<Vector2Int> tiles = BondTiles(shadowTile);
            return Enemies.Where(e => tiles.Contains(e.Pos)).ToList();
        }

        // Gölge şövalyeden ayrıysa bağ gergindir; yerde uzandığı için alçak engellerin üstünden de geçer.
        public bool BondTaut(Vector2Int shadowTile) => shadowTile != Knight.Pos;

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
            CutAndChain(events);
            CheckCleared(events);
            return events;
        }

        void CutAndChain(List<GameEvent> events)
        {
            int kills = Cut(events);
            if (!Run.Has(CardId.Chain) || kills < 2 || Enemies.Count == 0) return;
            Mana++;
            events.Add(new GameEvent { Type = GameEventType.ExtraMove, Amount = 1 });
        }

        // Şövalye artık kendi yürümez, oyuncu Adım ile yürütür; yanındaki düşmana yine kendisi vurur.
        public KnightPlan PlanKnight()
        {
            Unit adjacent = Enemies.Where(e => Distance(e.Pos, Knight.Pos) == 1)
                .OrderBy(e => e.Hp).ThenBy(e => e.Id).FirstOrDefault();
            return adjacent != null ? new KnightPlan { AttackTarget = adjacent } : default;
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
                CheckCleared(events);
                if (Cleared) return events;
            }
            ReturnShadow(events);
            Mana = MaxMana;
            PlanIntents();
            events.Add(new GameEvent { Type = GameEventType.IntentsPlanned });
            TurnSpent = false;
            StepTaken = false;
            return events;
        }

        void KnightTurn(List<GameEvent> events)
        {
            KnightPlan plan = PlanKnight();
            if (plan.AttackTarget == null) return;
            events.Add(new GameEvent { Type = GameEventType.KnightAttacked, Unit = Knight, Target = plan.AttackTarget });
            Damage(plan.AttackTarget, Knight.Def.damage, events);
        }

        void ReturnShadow(List<GameEvent> events)
        {
            Vector2Int from = Shadow;
            if (from == Knight.Pos) return;
            List<Vector2Int> path = Between(Knight.Pos, from);
            path.Add(Knight.Pos);
            Shadow = Knight.Pos;
            foreach (Unit enemy in Enemies) enemy.BondMarked = false;
            events.Add(new GameEvent { Type = GameEventType.ShadowReturned, From = from, To = Shadow, Tiles = path });
            foreach (Vector2Int tile in path) AbsorbSoul(tile, events);
        }

        void EnemyTurn(Unit enemy, List<GameEvent> events)
        {
            enemy.TurnCount++;
            Intent intent = enemy.Intent;
            switch (intent.Type)
            {
                case IntentType.Attack:
                    // Uzaktaki hedefe atılan taş bir kez gider; goblin bundan sonra yanına gelip yakından vurur.
                    if (enemy.HasRock && intent.Tiles.Exists(t => Distance(t, enemy.Pos) > enemy.Def.range)) enemy.HasRock = false;
                    events.Add(new GameEvent { Type = GameEventType.EnemyAttacked, Unit = enemy, Tiles = intent.Tiles });
                    HitKnight(enemy, intent.Tiles, events);
                    break;
                case IntentType.Leap:
                    Vector2Int from = enemy.Pos;
                    if (Free(intent.Destination)) enemy.Pos = intent.Destination;
                    events.Add(new GameEvent { Type = GameEventType.EnemyLeaped, Unit = enemy, From = from, To = enemy.Pos, Tiles = intent.Tiles });
                    HitKnight(enemy, intent.Tiles, events);
                    if (!Lost) Cut(events, onlyNew: true);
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

        // Gergin bağa kendi yürüyen düşman da kesilir; bağın üstünde kalan ya da bağ boyunca yürüyen yeniden kesilmez.
        void MoveEnemy(Unit enemy, List<GameEvent> events)
        {
            Vector2Int from = enemy.Pos;
            for (int i = 0; i < enemy.Def.steps && enemy.Alive && !CanAttackFrom(enemy, enemy.Pos, out _); i++)
            {
                enemy.Pos = BestStep(enemy.Pos, t => EnemyTileScore(enemy, t));
                if (!OnBond(enemy.Pos))
                {
                    enemy.BondMarked = false;
                    continue;
                }
                if (enemy.BondMarked) continue;
                events.Add(new GameEvent { Type = GameEventType.EnemyMoved, Unit = enemy, From = from, To = enemy.Pos });
                from = enemy.Pos;
                Cut(events, onlyNew: true);
            }
            if (enemy.Alive && enemy.Pos != from)
                events.Add(new GameEvent { Type = GameEventType.EnemyMoved, Unit = enemy, From = from, To = enemy.Pos });
        }

        bool OnBond(Vector2Int tile) => BondTiles(Shadow).Contains(tile);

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
                return new Intent { Type = IntentType.Attack, Tiles = enemy.Kind == UnitKind.Wizard ? Mines(tiles[0]) : tiles };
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

        // Büyücü uzaktan şövalyenin karesini ve yanındaki iki kareyi işaretler; sırası gelince mayın gibi patlarlar.
        // Şövalye o tur işaretli karelerden çıkarsa kurtulur.
        List<Vector2Int> Mines(Vector2Int center)
        {
            var tiles = AllDirs.Select(d => center + d).Where(Map.Walkable).OrderBy(_ => rng.Next()).Take(2).ToList();
            tiles.Add(center);
            return tiles;
        }

        bool CanAttackFrom(Unit enemy, Vector2Int pos, out List<Vector2Int> tiles)
        {
            tiles = null;
            Vector2Int target = Knight.Pos;
            if (enemy.Kind == UnitKind.Wizard)
            {
                if (Distance(pos, target) > enemy.Def.range) return false;
                tiles = new List<Vector2Int> { target };
                return true;
            }
            int reach = enemy.HasRock ? Math.Max(enemy.Def.range, enemy.Def.throwRange) : enemy.Def.range;
            if (!TryGetLine(pos, target, out Vector2Int dir, out int length) || length > reach || Blocked(pos, target)) return false;
            bool diagonal = dir.x != 0 && dir.y != 0;
            switch (enemy.Kind)
            {
                case UnitKind.Skeleton:
                case UnitKind.Goblin:
                    tiles = new List<Vector2Int> { target };
                    return true;
                case UnitKind.Cleric:
                    if (!diagonal) return false;
                    tiles = Ray(pos, dir, enemy.Def.range);
                    return true;
                case UnitKind.Spearman:
                    if (diagonal) return false;
                    tiles = Ray(pos, dir, enemy.Def.range);
                    return true;
                case UnitKind.Ogre:
                    // Sopayı önüne indirir: baktığı yönde, menzili kadar karelik bir hat.
                    tiles = Ray(pos, dir, enemy.Def.range);
                    return true;
                default:
                    return false;
            }
        }

        int EnemyTileScore(Unit enemy, Vector2Int tile) =>
            CanAttackFrom(enemy, tile, out _) ? -1 : Approach(tile, Knight.Pos);

        // Bağdan çıkanların işareti kalkar. Düşmanın kendi yürüyüşünde (onlyNew) yalnızca bağa yeni giren kesilir,
        // yoksa bağ boyunca yürüyen her adımda yeniden kesilirdi.
        int Cut(List<GameEvent> events, bool onlyNew = false)
        {
            List<Vector2Int> tiles = BondTiles(Shadow);
            foreach (Unit enemy in Enemies)
                if (!tiles.Contains(enemy.Pos)) enemy.BondMarked = false;
            // Şövalyeden gölgeye doğru sıralı: kesik bağ boyunca ilerliyormuş gibi tek tek oynatılır.
            List<Unit> victims = Enemies.Where(e => tiles.Contains(e.Pos) && !(onlyNew && e.BondMarked))
                .OrderBy(e => (e.Pos - Knight.Pos).sqrMagnitude).ToList();
            if (victims.Count == 0) return 0;
            events.Add(new GameEvent { Type = GameEventType.BondCut, From = Knight.Pos, To = Shadow, Amount = victims.Count });
            int kills = 0;
            foreach (Unit victim in victims)
            {
                HitByBond(victim, events);
                victim.BondMarked = true;
                if (!victim.Alive) kills++;
            }
            return kills;
        }

        void HitByBond(Unit victim, List<GameEvent> events)
        {
            int damage = Run.CutDamage;
            if (Run.Has(CardId.Execute) && victim.Hp - damage == 1) damage++;
            Damage(victim, damage, events);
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

        List<Vector2Int> BondTiles(Vector2Int shadowTile)
        {
            if (!BondTaut(shadowTile)) return new List<Vector2Int>();
            // Gölgenin durduğu kare de bağdan sayılır: gölgenin üstüne basan düşman da kesilir.
            List<Vector2Int> tiles = BondLine(Knight.Pos, shadowTile);
            tiles.Add(shadowTile);
            if (Run.Has(CardId.Whip)) tiles.Add(shadowTile + WhipStep(Knight.Pos, shadowTile));
            return tiles;
        }

        // Kırbaç bağı gölgenin ötesine, bağın gittiği yönde bir kare uzatır.
        static Vector2Int WhipStep(Vector2Int knight, Vector2Int shadow)
        {
            if (TryGetLine(knight, shadow, out Vector2Int dir, out _)) return dir;
            Vector2 d = ((Vector2)(shadow - knight)).normalized;
            return new Vector2Int(Mathf.RoundToInt(d.x), Mathf.RoundToInt(d.y));
        }

        // Bağ, şövalyeden gölgeye çekilen çizginin değdiği her kareden geçer; uçlar sayılmaz.
        // Çizginin bir kareye yalnızca köşesinden sürtünmesi değmek sayılmaz, yoksa çapraz bağ yanlardaki kareleri de keserdi.
        const float TouchHalf = .45f;

        static List<Vector2Int> BondLine(Vector2Int a, Vector2Int b)
        {
            var tiles = new List<Vector2Int>();
            for (int x = Math.Min(a.x, b.x); x <= Math.Max(a.x, b.x); x++)
                for (int y = Math.Min(a.y, b.y); y <= Math.Max(a.y, b.y); y++)
                {
                    var t = new Vector2Int(x, y);
                    if (t != a && t != b && Touches(a, b, t)) tiles.Add(t);
                }
            return tiles.OrderBy(t => (t - a).sqrMagnitude).ToList();
        }

        // Doğru parçası karenin içinden geçiyor mu (Liang-Barsky kırpması).
        static bool Touches(Vector2Int a, Vector2Int b, Vector2Int tile)
        {
            float x0 = a.x - tile.x, y0 = a.y - tile.y, dx = b.x - a.x, dy = b.y - a.y;
            float enter = 0f, exit = 1f;
            return Clip(-dx, x0 + TouchHalf) && Clip(dx, TouchHalf - x0) && Clip(-dy, y0 + TouchHalf) && Clip(dy, TouchHalf - y0);

            bool Clip(float p, float q)
            {
                if (p == 0) return q >= 0;
                float r = q / p;
                if (p < 0) enter = Math.Max(enter, r);
                else exit = Math.Min(exit, r);
                return enter <= exit;
            }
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

        // Bağ ve saldırılar boşluğun üstünden geçer, engelden geçemez.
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
            return new Unit { Id = nextId++, Kind = kind, Def = def, Pos = pos, Hp = def.hp, MaxHp = def.hp, HasRock = def.throwRange > 0 };
        }
    }
}
