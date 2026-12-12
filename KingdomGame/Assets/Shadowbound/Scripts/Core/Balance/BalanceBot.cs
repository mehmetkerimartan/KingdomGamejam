using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace Shadowbound
{
    // Gerçek oyuncular Acemi ile Usta arasında bir yerdedir.
    public enum BotSkill
    {
        Random,
        Novice,
        Expert
    }

    public class BalanceBot
    {
        struct BotAction
        {
            // -1: turu bitir.
            public int Ability;
            public Vector2Int Tile;
            public bool IsPass => Ability < 0;
        }

        static readonly BotAction Pass = new BotAction { Ability = -1 };

        // Usta bot ilk elemede en iyi çıkan bu kadar hamlenin devamını da dener.
        const int ExpertBranching = 4;

        // Puan ağırlıkları: şövalyenin canı her şeyden önemli, sonra düşmanları eritmek.
        const int LostScore = -1_000_000;
        const int ClearedBonus = 10_000;
        const int KnightHpWeight = 100;
        const int ThreatWeight = 60;
        const int EnemyHpWeight = 12;
        const int EnemyCountWeight = 20;
        const int XpWeight = 4;
        // Şövalye kendi yürümediği için bot onu düşmana yaklaştırmayı da ister.
        const int DistanceWeight = 3;

        readonly Random rng;

        public BotSkill Skill { get; }

        public BalanceBot(BotSkill skill, Random rng)
        {
            Skill = skill;
            this.rng = rng;
        }

        public void PlayMove(Battle battle)
        {
            List<BotAction> options = Options(battle);
            BotAction choice = Skill switch
            {
                BotSkill.Random => options[rng.Next(options.Count)],
                BotSkill.Novice => PickBest(options, a => NoviceScore(battle, a)),
                _ => PickExpert(battle, options)
            };
            Apply(battle, choice);
        }

        // Acemi en çok keseni seçer; adımda kesik yoksa en yakın düşmana yürür.
        static int NoviceScore(Battle battle, BotAction action)
        {
            if (action.IsPass) return -1000;
            int cuts = battle.PreviewUse(action.Ability, action.Tile).Count * 100;
            return battle.Abilities[action.Ability].kind == AbilityKind.Step
                ? cuts - NearestEnemy(battle, action.Tile)
                : cuts;
        }

        static int NearestEnemy(Battle battle, Vector2Int from) =>
            battle.Enemies.Count == 0 ? 0 : battle.Enemies.Min(e => battle.Map.Steps(from, e.Pos));

        public CardId PickCard(List<CardDef> offer) => offer[rng.Next(offer.Count)].id;

        List<BotAction> Options(Battle battle)
        {
            var options = new List<BotAction>();
            for (int i = 0; i < battle.Abilities.Count; i++)
                if (battle.CanUse(i))
                    options.AddRange(battle.Targets(i).Select(t => new BotAction { Ability = i, Tile = t }));
            if (options.Count == 0 || Skill == BotSkill.Expert) options.Add(Pass);
            return options;
        }

        static void Apply(Battle battle, BotAction action)
        {
            if (action.IsPass) battle.Pass();
            else battle.Use(action.Ability, action.Tile);
        }

        BotAction PickExpert(Battle battle, List<BotAction> options)
        {
            // Bütün adaylar aynı zarla denenir ki biri şanslı çağırma yüzünden öne geçmesin.
            int seed = rng.Next();
            // Önce her hamleyi tek başına puanla, sonra en iyi birkaçını turun en iyi devamıyla yeniden puanla.
            var quick = options.ToDictionary(a => a, a => Evaluate(battle, a, seed, followUps: 0));
            var deep = new HashSet<BotAction>(options.Where(a => !a.IsPass)
                .OrderByDescending(a => quick[a]).Take(ExpertBranching));
            return PickBest(options, a => deep.Contains(a) ? Evaluate(battle, a, seed, followUps: 1) : quick[a]);
        }

        int Evaluate(Battle battle, BotAction action, int seed, int followUps)
        {
            Battle copy = battle.Clone(battle.Run.Clone(), new Random(seed));
            Apply(copy, action);
            // Mana kaldıysa tur bitmez: bir sonraki hamlenin en iyisini de hesaba kat.
            if (!copy.Cleared && !copy.TurnSpent)
            {
                if (followUps > 0) return Options(copy).Max(a => Evaluate(copy, a, seed, followUps - 1));
                copy.Pass();
            }
            if (!copy.Cleared) copy.ResolveWorld();
            return Score(copy);
        }

        static int Score(Battle battle)
        {
            if (battle.Lost) return LostScore;
            int score = battle.Knight.Hp * KnightHpWeight + battle.Run.Xp * XpWeight;
            if (battle.Cleared) return score + ClearedBonus;
            score -= NearestEnemy(battle, battle.Knight.Pos) * DistanceWeight;
            foreach (Unit enemy in battle.Enemies)
            {
                score -= enemy.Hp * EnemyHpWeight + EnemyCountWeight;
                bool threatens = (enemy.Intent.Type == IntentType.Attack || enemy.Intent.Type == IntentType.Leap) &&
                                 enemy.Intent.Tiles.Contains(battle.Knight.Pos);
                if (threatens) score -= enemy.Def.damage * ThreatWeight;
            }
            return score;
        }

        BotAction PickBest(List<BotAction> options, System.Func<BotAction, int> score)
        {
            int best = int.MinValue;
            var ties = new List<BotAction>();
            foreach (BotAction option in options)
            {
                int s = score(option);
                if (s > best)
                {
                    best = s;
                    ties.Clear();
                }
                if (s == best) ties.Add(option);
            }
            return ties[rng.Next(ties.Count)];
        }
    }
}
