using System.Collections.Generic;
using Random = System.Random;

namespace Shadowbound
{
    public class RoomResult
    {
        public int Index;
        public bool Cleared;
        public int HpBefore;
        public int HpAfter;
        public int Turns;
    }

    public class RunResult
    {
        public int Seed;
        public bool Won;
        /// <summary>Oda tur sınırını aştı; bot sıkıştı ya da düşmana ulaşılamadı.</summary>
        public bool TimedOut;
        public readonly List<RoomResult> Rooms = new List<RoomResult>();
        public readonly List<CardId> Cards = new List<CardId>();
        public int LastRoom => Rooms.Count == 0 ? -1 : Rooms[Rooms.Count - 1].Index;
    }

    /// <summary>Bir koşuyu ekransız baştan sona oynatır. Akış GameDirector ile aynıdır.</summary>
    public static class RunSimulator
    {
        public const int MaxTurnsPerRoom = 200;

        public static RunResult Simulate(GameConfig config, BotSkill skill, int seed, int firstRoom = 0)
        {
            var result = new RunResult { Seed = seed };
            var rng = new Random(seed);
            var bot = new BalanceBot(skill, new Random(seed ^ 0x5eed));
            var run = new RunState(config);

            for (int index = firstRoom; index < config.rooms.Count; index++)
            {
                var room = new RoomResult { Index = index, HpBefore = run.Hp };
                result.Rooms.Add(room);
                var battle = new Battle(config, run, config.rooms[index].enemies, rng);

                while (!battle.Cleared && !battle.Lost && room.Turns < MaxTurnsPerRoom)
                {
                    room.Turns++;
                    while (!battle.TurnSpent && !battle.Cleared)
                    {
                        bot.PlayMove(battle);
                        TakeCards(run, battle, bot, rng, result);
                    }
                    if (battle.Cleared) break;
                    battle.ResolveWorld();
                    TakeCards(run, battle, bot, rng, result);
                }

                room.HpAfter = run.Hp;
                room.Cleared = battle.Cleared;
                if (!battle.Cleared)
                {
                    result.TimedOut = !battle.Lost;
                    return result;
                }
                run.Heal(config.healBetweenRooms);
            }
            result.Won = true;
            return result;
        }

        static void TakeCards(RunState run, Battle battle, BalanceBot bot, Random rng, RunResult result)
        {
            while (run.CardReady && !battle.Lost)
            {
                CardId card = bot.PickCard(run.OfferCards(rng));
                run.TakeCard(card);
                battle.SyncKnightHp();
                result.Cards.Add(card);
            }
        }
    }
}
