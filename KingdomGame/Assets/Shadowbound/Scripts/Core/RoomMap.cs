using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Shadowbound
{
    /// <summary>
    /// Odanın şekli. Metinden okunur, en üst satır en arkadaki sıradır:
    /// '.' zemin, '#' engel, '_' boşluk, 'K' şövalye, 'S' gölge,
    /// '1'-'9' düşman listesindeki sırayla düşmanlar, '^' arka duvardaki çıkış, '>' sağdaki çıkış.
    /// </summary>
    public class RoomMap
    {
        /// <summary>İki odayı bağlayan köprünün uzunluğu.</summary>
        public const int BridgeLength = 5;
        const int Unreachable = 1000;

        readonly string[] rows;
        readonly Dictionary<Vector2Int, int[,]> stepFields = new Dictionary<Vector2Int, int[,]>();
        readonly SortedDictionary<char, Vector2Int> spawns = new SortedDictionary<char, Vector2Int>();

        public int Width { get; }
        public int Height { get; }
        public Vector2Int Knight { get; }
        public Vector2Int Shadow { get; }
        public Vector2Int? Exit { get; }
        public Vector2Int ExitDir { get; }
        public IEnumerable<Vector2Int> Spawns => spawns.Values;

        public RoomMap(string text)
        {
            rows = text.Split('\n').Select(r => r.Trim()).Where(r => r.Length > 0).Reverse().ToArray();
            Height = rows.Length;
            Width = rows.Max(r => r.Length);
            foreach (Vector2Int tile in AllTiles())
            {
                char c = At(tile);
                if (c == 'K') Knight = tile;
                else if (c == 'S') Shadow = tile;
                else if (c >= '1' && c <= '9') spawns[c] = tile;
                else if (c == '^' || c == '>')
                {
                    Exit = tile;
                    ExitDir = c == '^' ? Vector2Int.up : Vector2Int.right;
                }
            }
        }

        /// <summary>Engelsiz kare oda; testler bunu kullanır.</summary>
        public static RoomMap Open(int size)
        {
            var lines = Enumerable.Repeat(new string('.', size), size).ToArray();
            return new RoomMap(string.Join("\n", lines));
        }

        char At(Vector2Int t) =>
            t.y < 0 || t.y >= Height || t.x < 0 || t.x >= rows[t.y].Length ? '_' : rows[t.y][t.x];

        public bool IsWall(Vector2Int t) => At(t) == '#';
        public bool IsGap(Vector2Int t) => At(t) == '_';
        public bool Walkable(Vector2Int t) => !IsWall(t) && !IsGap(t);

        public IEnumerable<Vector2Int> AllTiles()
        {
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                    yield return new Vector2Int(x, y);
        }

        public IEnumerable<Vector2Int> Floor() => AllTiles().Where(Walkable);

        /// <summary>Engellerin çevresinden dolaşarak kaç adım sürer.</summary>
        public int Steps(Vector2Int from, Vector2Int to)
        {
            if (!Walkable(from) || !Walkable(to)) return Unreachable;
            if (!stepFields.TryGetValue(to, out int[,] field)) stepFields[to] = field = StepField(to);
            return field[from.x, from.y];
        }

        int[,] StepField(Vector2Int target)
        {
            var field = new int[Width, Height];
            foreach (Vector2Int t in AllTiles()) field[t.x, t.y] = Unreachable;
            field[target.x, target.y] = 0;
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(target);
            while (queue.Count > 0)
            {
                Vector2Int tile = queue.Dequeue();
                foreach (Vector2Int next in Around(tile))
                {
                    if (!Walkable(next) || field[next.x, next.y] != Unreachable) continue;
                    field[next.x, next.y] = field[tile.x, tile.y] + 1;
                    queue.Enqueue(next);
                }
            }
            return field;
        }

        /// <summary>Başlangıç hariç, hedef dahil en kısa yol.</summary>
        public List<Vector2Int> Path(Vector2Int from, Vector2Int to)
        {
            var path = new List<Vector2Int>();
            while (from != to && Steps(from, to) < Unreachable)
            {
                from = Around(from).Where(Walkable).OrderBy(t => Steps(t, to)).ThenBy(t => (t - to).sqrMagnitude).First();
                path.Add(from);
            }
            return path;
        }

        static IEnumerable<Vector2Int> Around(Vector2Int t)
        {
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                    if (x != 0 || y != 0) yield return new Vector2Int(t.x + x, t.y + y);
        }

        /// <summary>Bu odanın çıkışı diğerinin girişine denk gelsin diye araya konacak mesafe.</summary>
        public Vector2Int OffsetTo(RoomMap next)
        {
            if (Exit == null) throw new InvalidOperationException("Son odanın çıkışı yok.");
            Vector2Int door = Exit.Value + ExitDir * (BridgeLength + 1);
            Vector2Int entry = ExitDir == Vector2Int.up ? new Vector2Int(next.Knight.x, 0) : new Vector2Int(0, next.Knight.y);
            return door - entry;
        }
    }
}
