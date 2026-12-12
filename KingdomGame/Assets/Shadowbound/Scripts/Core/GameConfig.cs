using System;
using System.Collections.Generic;
using UnityEngine;

namespace Shadowbound
{
    public enum UnitKind { Knight, Skeleton, Goblin, Wizard, Cleric, Spearman, Ogre, Centaur, Vizier }
    public enum Zone { Gothic, Dungeon }
    // Asset'te sayı olarak saklanır: yeni kart sona eklenir, eskisinin yeri değişmez.
    public enum CardId { SharpBond, LongBond, KnightLeap, Whip, Chain, DeepWell, Execute, BloodBond }

    // Asset'te sayı olarak saklanır; kaldırılan Çek'in 1 numarası boş kalır.
    public enum AbilityKind
    {
        Extend = 0,
        Step = 2
    }

    [Serializable]
    public class AbilityDef
    {
        public AbilityKind kind;
        public string title;
        [Tooltip("{0} yerine gölgenin erişimi yazılır.")]
        [TextArea] public string description;
        public int cost = 1;
        [Tooltip("Uzatmada gölgenin bir hamlede gidebileceği en uzak kare.")] public int reach = 2;
    }

    [Serializable]
    public class UnitDef
    {
        public UnitKind kind;
        public string displayName;
        [TextArea] public string description;
        public int hp = 2;
        public int damage = 1;
        [Tooltip("Saldırı menzili (kare).")] public int range = 1;
        [Tooltip("Elindeki taşı bir kez bu kadar uzağa fırlatır; 0 ise taş atmaz.")] public int throwRange;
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
        [Header("Tur")]
        [Tooltip("Her tur başında dolan mana.")] public int manaPerTurn = 2;
        [Tooltip("Kartlarla artan mana en fazla buraya çıkar; mana barındaki yuva sayısı da budur.")] public int manaCap = 5;
        public List<AbilityDef> abilities = new List<AbilityDef>
        {
            new AbilityDef { kind = AbilityKind.Extend, title = "Uzat", cost = 1, reach = 2,
                description = "Gölgeyi {0} kareye kadar uzat. Bağın değdiği düşmanlar kesilir." },
            new AbilityDef { kind = AbilityKind.Extend, title = "Uzun uzat", cost = 2, reach = 4,
                description = "Gölgeyi {0} kareye kadar uzat. Bağın değdiği düşmanlar kesilir." },
            new AbilityDef { kind = AbilityKind.Step, title = "Adım", cost = 0, reach = 1,
                description = "Şövalyeyi bir kare yürüt, turda bir kez. Bağ gerilir, değdiği düşmanlar kesilir." }
        };

        [Header("Gölge ve bağ")]
        [Tooltip("Gölge şövalyeden en fazla bu kadar uzaklaşır.")] public int bondLength = 4;
        public int cutDamage = 2;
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
