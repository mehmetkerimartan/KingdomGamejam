using System.Collections.Generic;
using UnityEngine;

namespace Shadowbound
{
    public enum IntentType { Wait, Move, Attack, Heal, Leap, Summon }

    /// <summary>Düşmanın bir sonraki turda yapacağı, oyuncuya önceden gösterilen hamle.</summary>
    public class Intent
    {
        public IntentType Type;
        public List<Vector2Int> Tiles = new List<Vector2Int>();
        public Vector2Int Destination;
        public Unit Target;
    }

    public class Unit
    {
        public int Id;
        public UnitKind Kind;
        public UnitDef Def;
        public Vector2Int Pos;
        public int Hp;
        public int MaxHp;
        public int TurnCount;
        public Intent Intent = new Intent();
        public bool Alive => Hp > 0;
    }

    public enum GameEventType
    {
        ShadowMoved, ShadowDragged, BondCut, KnightMoved, KnightAttacked, KnightRecalled,
        EnemyMoved, EnemyAttacked, EnemyLeaped, EnemyHealed, EnemySummoned,
        UnitDamaged, UnitDied, SoulAbsorbed, ExtraMove, IntentsPlanned, RoomCleared, KnightDied,
        /// <summary>Tur sonunda gölge şövalyenin ayağına geri çekildi.</summary>
        ShadowReturned
    }

    /// <summary>Kuralların ürettiği olay; görüntü tarafı bunları sırayla oynatır.</summary>
    public class GameEvent
    {
        public GameEventType Type;
        public Unit Unit;
        public Unit Target;
        public Vector2Int From;
        public Vector2Int To;
        public int Amount;
        public int HpAfter;
        public List<Vector2Int> Tiles;
    }

    public struct KnightPlan
    {
        public Unit AttackTarget;
        public Vector2Int StepTo;
        public bool Moves;
    }
}
