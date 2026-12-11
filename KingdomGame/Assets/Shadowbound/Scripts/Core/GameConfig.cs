using System;
using System.Collections.Generic;
using UnityEngine;

namespace Shadowbound
{
    public enum UnitKind { Knight, Skeleton, Goblin, Wizard, Cleric, Spearman, Ogre, Centaur, Vizier }
    public enum Zone { Gothic, Dungeon }
    public enum CardId { SharpBond, LongBond, KnightLeap, Whip, Chain, Recall, Execute, BloodBond }

    /// <summary>Bir karakterin sayıları. Denge ayarı GameConfig asset'inden yapılır.</summary>
    [Serializable]
    public class UnitDef
    {
        public UnitKind kind;
        public string displayName;
        [TextArea] public string description;
        public int hp = 2;
        public int damage = 1;
        [Tooltip("Saldırı menzili (kare).")] public int range = 1;
        [Tooltip("Bir turda kaç kare yürür.")] public int steps = 1;
        [Tooltip("Öldüğünde bıraktığı XP.")] public int xp = 1;
    }

    [Serializable]
    public class RoomDef
    {
        public string title;
        public Zone zone;
        [Tooltip("Haritadaki 1, 2, 3... karelerine sırayla yerleşir.")]
        public List<UnitKind> enemies = new List<UnitKind>();
        [Tooltip(". zemin, # engel, _ boşluk, K şövalye, S gölge, 1-9 düşman, ^ veya > çıkış")]
        [TextArea(6, 14)] public string map;
    }

    [Serializable]
    public class CardDef
    {
        public CardId id;
        public string title;
        [TextArea] public string description;
        [Tooltip("Aynı kart en fazla kaç kez alınabilir.")] public int maxStacks = 1;
    }

    [CreateAssetMenu(menuName = "Shadowbound/Game Config")]
    public class GameConfig : ScriptableObject
    {
        [Header("Gölge ve bağ")]
        public int shadowMoveRange = 3;
        public int bondLength = 4;
        public int cutDamage = 2;
        public int recallCooldown = 3;
        public int bloodBondHeal = 4;

        [Header("İlerleme")]
        public int healBetweenRooms = 5;
        public int firstCardXp = 3;
        public int extraXpPerCard = 1;

        public List<UnitDef> units = new List<UnitDef>();
        public List<RoomDef> rooms = new List<RoomDef>();
        public List<CardDef> cards = new List<CardDef>();

        public UnitDef Unit(UnitKind kind) => units.Find(u => u.kind == kind);
        public CardDef Card(CardId id) => cards.Find(c => c.id == id);
    }
}
