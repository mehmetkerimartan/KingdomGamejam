using System;
using System.Collections.Generic;

namespace Shadowbound
{
    /// <summary>Odalar arasında taşınan ilerleme: can, XP ve alınan kartlar.</summary>
    public class RunState
    {
        readonly GameConfig config;
        readonly Dictionary<CardId, int> stacks = new Dictionary<CardId, int>();

        public int Hp { get; set; }
        public int MaxHp { get; }
        public int Xp { get; private set; }
        public int CardsTaken { get; private set; }

        public RunState(GameConfig config)
        {
            this.config = config;
            MaxHp = config.Unit(UnitKind.Knight).hp;
            Hp = MaxHp;
        }

        /// <summary>Denge botu için: bağımsız kopya.</summary>
        public RunState Clone()
        {
            var copy = new RunState(config) { Hp = Hp, Xp = Xp, CardsTaken = CardsTaken };
            foreach (KeyValuePair<CardId, int> stack in stacks) copy.stacks[stack.Key] = stack.Value;
            return copy;
        }

        public int XpNeeded => config.firstCardXp + config.extraXpPerCard * CardsTaken;
        public bool CardReady => Xp >= XpNeeded && AvailableCards().Count > 0;

        public int CutDamage => config.cutDamage + Stacks(CardId.SharpBond);
        /// <summary>Uzatma seçeneğinde gölgenin gidebileceği en uzak kare; Uzun Bağ her seçeneği uzatır.</summary>
        public int Reach(AbilityDef ability) => ability.reach + Stacks(CardId.LongBond);
        public int BondLength => config.bondLength + Stacks(CardId.LongBond);
        public int MaxMana => config.manaPerTurn + Stacks(CardId.DeepWell);

        public int Stacks(CardId id) => stacks.TryGetValue(id, out int n) ? n : 0;
        public bool Has(CardId id) => Stacks(id) > 0;

        public void AddXp(int amount) => Xp += amount;
        public void Heal(int amount) => Hp = Math.Min(MaxHp, Hp + amount);

        public List<CardDef> OfferCards(Random rng, int count = 3)
        {
            List<CardDef> pool = AvailableCards();
            var offer = new List<CardDef>();
            while (offer.Count < count && pool.Count > 0)
            {
                int i = rng.Next(pool.Count);
                offer.Add(pool[i]);
                pool.RemoveAt(i);
            }
            return offer;
        }

        public void TakeCard(CardId id)
        {
            Xp = Math.Max(0, Xp - XpNeeded);
            CardsTaken++;
            stacks[id] = Stacks(id) + 1;
            if (id == CardId.BloodBond) Heal(config.bloodBondHeal);
        }

        List<CardDef> AvailableCards() => config.cards.FindAll(c => Stacks(c.id) < c.maxStacks);
    }
}
