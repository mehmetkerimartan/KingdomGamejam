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
        public const int Size = 8;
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
        public Unit Knight { get; }
        public Vector2Int Shadow { get; private set; }
        public List<Unit> Enemies { get; } = new List<Unit>();
        public Dictionary<Vector2Int, int> Souls { get; } = new Dictionary<Vector2Int, int>();
        public int RecallCooldown { get; private set; }
        public bool Cleared { get; private set; }
        public bool Lost => Knight.Hp <= 0;
        /// <summary>Gölge hamlesini yaptı mı; true ise sıra şövalye ve düşmanlarda.</summary>
        public bool TurnSpent { get; private set; }

        public Battle(GameConfig config, RunState run, IEnumerable<UnitKind> enemies, Random rng)
        {
            this.config = config;
            this.rng = rng;
            Run = run;
            Knight = Create(UnitKind.Knight, new Vector2Int(3, 1));
            Knight.Hp = run.Hp;
            Knight.MaxHp = run.MaxHp;
            Shadow = new Vector2Int(3, 0);
            foreach (UnitKind kind in enemies)
                Enemies.Add(Create(kind, kind == UnitKind.Vizier ? new Vector2Int(4, 6) : RandomSpawnTile()));
            PlanIntents();
        }

        /// <summary>Testler için: düşmanları verilen karelere yerleştirir.</summary>
        public Battle(GameConfig config, RunState run, Vector2Int knight, Vector2Int shadow,
            IEnumerable<(UnitKind kind, Vector2Int pos)> enemies, Random rng)
            : this(config, run, Array.Empty<UnitKind>(), rng)
        {
            Knight.Pos = knight;
            Shadow = shadow;
            foreach ((UnitKind kind, Vector2Int pos) in enemies) Enemies.Add(Create(kind, pos));
            PlanIntents();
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
            nextId = source.nextId;
            var map = new Dictionary<Unit, Unit>();
            Knight = CopyUnit(source.Knight, map);
            foreach (Unit enemy in source.Enemies) Enemies.Add(CopyUnit(enemy, map));
            foreach (KeyValuePair<Unit, Unit> pair in map) pair.Value.Intent = CopyIntent(pair.Key.Intent, map);
            Shadow = source.Shadow;
            foreach (KeyValuePair<Vector2Int, int> soul in source.Souls) Souls[soul.Key] = soul.Value;
            RecallCooldown = source.RecallCooldown;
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

        public List<Vector2Int> LegalShadowMoves()
        {
            var moves = new List<Vector2Int>();
            foreach (Vector2Int dir in AllDirs)
                for (int i = 1; i <= Run.MoveRange; i++)
                    TryAddMove(moves, Shadow + dir * i);
            if (Run.Has(CardId.KnightLeap))
                foreach (Vector2Int leap in Leaps)
                    TryAddMove(moves, Shadow + leap);
            return moves;
        }

        void TryAddMove(List<Vector2Int> moves, Vector2Int tile)
        {
            if (Inside(tile) && !Occupied(tile) && Distance(tile, Knight.Pos) <= Run.BondLength && !moves.Contains(tile))
                moves.Add(tile);
        }

        /// <summary>Gölge bu kareye giderse kimler kesilir.</summary>
        public List<Unit> PreviewCut(Vector2Int shadowTile)
        {
            List<Vector2Int> tiles = BondTiles(shadowTile);
            return Enemies.Where(e => tiles.Contains(e.Pos)).ToList();
        }

        public bool IsAligned(Vector2Int shadowTile) =>
            shadowTile != Knight.Pos && TryGetLine(Knight.Pos, shadowTile, out _, out _);

        public List<GameEvent> MoveShadow(Vector2Int to)
        {
            if (TurnSpent || !LegalShadowMoves().Contains(to)) throw new InvalidOperationException($"Geçersiz gölge hamlesi: {to}");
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

            int kills = Cut(to, events);
            bool extraMove = Run.Has(CardId.Chain) && kills >= 2 && Enemies.Count > 0;
            if (extraMove) events.Add(new GameEvent { Type = GameEventType.ExtraMove });
            else TurnSpent = true;
            CheckCleared(events);
            return events;
        }

        public void Pass() => TurnSpent = true;

        public bool CanRecall =>
            Run.Has(CardId.Recall) && RecallCooldown == 0 && !TurnSpent &&
            Distance(Knight.Pos, Shadow) >= 2 && IsAligned(Shadow);

        /// <summary>Şövalyeyi bağ boyunca gölgenin yanına çeker, yoldakileri keser. Turu bitirmez.</summary>
        public List<GameEvent> Recall()
        {
            if (!CanRecall) throw new InvalidOperationException("Geri Çağır şu an kullanılamaz.");
            var events = new List<GameEvent>();
            RecallCooldown = config.recallCooldown;
            List<Vector2Int> line = Between(Knight.Pos, Shadow);
            Cut(Shadow, events);
            Vector2Int from = Knight.Pos;
            for (int i = line.Count - 1; i >= 0; i--)
            {
                if (Occupied(line[i])) continue;
                Knight.Pos = line[i];
                break;
            }
            events.Add(new GameEvent { Type = GameEventType.KnightRecalled, Unit = Knight, From = from, To = Knight.Pos });
            CheckCleared(events);
            return events;
        }

        // ---------- Şövalye ve düşman turu ----------

        public KnightPlan PlanKnight()
        {
            Unit adjacent = Enemies.Where(e => Distance(e.Pos, Knight.Pos) == 1)
                .OrderBy(e => e.Hp).ThenBy(e => e.Id).FirstOrDefault();
            if (adjacent != null) return new KnightPlan { AttackTarget = adjacent };

            Unit nearest = Enemies.OrderBy(e => Distance(e.Pos, Knight.Pos))
                .ThenBy(e => Manhattan(e.Pos, Knight.Pos)).ThenBy(e => e.Id).FirstOrDefault();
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
            if (RecallCooldown > 0) RecallCooldown--;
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

        void DragShadow(List<GameEvent> events)
        {
            Vector2Int from = Shadow;
            while (Distance(Shadow, Knight.Pos) > Run.BondLength)
                Shadow += new Vector2Int(Math.Sign(Knight.Pos.x - Shadow.x), Math.Sign(Knight.Pos.y - Shadow.y));
            if (Shadow == from) return;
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
                    if (!Occupied(intent.Destination)) enemy.Pos = intent.Destination;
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
                        if (Occupied(tile)) continue;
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
                if (!Inside(tile) || Occupied(tile)) continue;
                int score = Manhattan(tile, Knight.Pos);
                if (score >= bestScore) continue;
                best = tile;
                bestScore = score;
            }
            var tiles = new List<Vector2Int> { best };
            tiles.AddRange(Straight.Select(d => best + d).Where(Inside));
            return new Intent { Type = IntentType.Leap, Destination = best, Tiles = tiles };
        }

        Intent PlanVizier(Unit enemy)
        {
            int phase = enemy.TurnCount % 3;
            if (phase == 2)
            {
                if (Enemies.Count - 1 < MaxVizierMinions)
                {
                    List<Vector2Int> spots = AllTiles()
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
            if (!TryGetLine(pos, target, out Vector2Int dir, out int length) || length > enemy.Def.range) return false;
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
                        : new[] { pos + dir, pos + dir + side, pos + dir - side }).Where(Inside).ToList();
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

        static List<Vector2Int> Ray(Vector2Int from, Vector2Int dir, int length)
        {
            var tiles = new List<Vector2Int>();
            for (int i = 1; i <= length && Inside(from + dir * i); i++) tiles.Add(from + dir * i);
            return tiles;
        }

        Vector2Int BestStep(Vector2Int from, Func<Vector2Int, int> score)
        {
            Vector2Int best = from;
            int bestScore = score(from);
            foreach (Vector2Int dir in AllDirs)
            {
                Vector2Int tile = from + dir;
                if (!Inside(tile) || Occupied(tile)) continue;
                int s = score(tile);
                if (s >= bestScore) continue;
                best = tile;
                bestScore = s;
            }
            return best;
        }

        static int Approach(Vector2Int a, Vector2Int b) => Distance(a, b) * 20 + Manhattan(a, b);
        public static int Distance(Vector2Int a, Vector2Int b) => Math.Max(Math.Abs(a.x - b.x), Math.Abs(a.y - b.y));
        static int Manhattan(Vector2Int a, Vector2Int b) => Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y);
        public static bool Inside(Vector2Int t) => t.x >= 0 && t.y >= 0 && t.x < Size && t.y < Size;
        public bool Occupied(Vector2Int t) => Knight.Pos == t || Enemies.Any(e => e.Pos == t);
        public Unit EnemyAt(Vector2Int t) => Enemies.Find(e => e.Pos == t);

        static IEnumerable<Vector2Int> AllTiles()
        {
            for (int x = 0; x < Size; x++)
                for (int y = 0; y < Size; y++)
                    yield return new Vector2Int(x, y);
        }

        Vector2Int RandomSpawnTile()
        {
            List<Vector2Int> free = AllTiles().Where(t => t.y >= 4 && !Occupied(t)).ToList();
            return free[rng.Next(free.Count)];
        }

        Unit Create(UnitKind kind, Vector2Int pos)
        {
            UnitDef def = config.Unit(kind);
            return new Unit { Id = nextId++, Kind = kind, Def = def, Pos = pos, Hp = def.hp, MaxHp = def.hp };
        }
    }
}
