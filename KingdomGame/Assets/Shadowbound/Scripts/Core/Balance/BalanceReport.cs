using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Shadowbound
{
    /// <summary>Çok sayıda bot koşusunu oda ve kart bazında özetler.</summary>
    public class BalanceReport
    {
        public class RoomStats
        {
            public int Index;
            public string Title;
            public int Entered;
            public int Died;
            public float AvgHpBefore;
            public float AvgHpLost;
            public float AvgTurns;
            public float DeathRate => Entered == 0 ? 0 : (float)Died / Entered;
        }

        public class CardStats
        {
            public CardId Id;
            public string Title;
            /// <summary>Kartı en az bir kez alan koşu sayısı.</summary>
            public int Runs;
            public float WinRate;
        }

        public BotSkill Skill { get; }
        public int Runs { get; }
        public int Wins { get; }
        public int TimedOut { get; }
        public float WinRate => Runs == 0 ? 0 : (float)Wins / Runs;
        public float AvgCards { get; }
        public float AvgHpAtEnd { get; }
        public List<RoomStats> Rooms { get; } = new List<RoomStats>();
        public List<CardStats> Cards { get; } = new List<CardStats>();

        public BalanceReport(GameConfig config, BotSkill skill, IReadOnlyList<RunResult> results)
        {
            Skill = skill;
            Runs = results.Count;
            Wins = results.Count(r => r.Won);
            TimedOut = results.Count(r => r.TimedOut);
            AvgCards = Runs == 0 ? 0 : (float)results.Average(r => r.Cards.Count);
            List<RunResult> won = results.Where(r => r.Won).ToList();
            AvgHpAtEnd = won.Count == 0 ? 0 : (float)won.Average(r => r.Rooms[r.Rooms.Count - 1].HpAfter);

            for (int i = 0; i < config.rooms.Count; i++)
            {
                List<RoomResult> entries = results.SelectMany(r => r.Rooms).Where(room => room.Index == i).ToList();
                if (entries.Count == 0) continue;
                Rooms.Add(new RoomStats
                {
                    Index = i,
                    Title = config.rooms[i].title,
                    Entered = entries.Count,
                    Died = entries.Count(room => !room.Cleared),
                    AvgHpBefore = (float)entries.Average(room => room.HpBefore),
                    AvgHpLost = (float)entries.Average(room => room.HpBefore - room.HpAfter),
                    AvgTurns = (float)entries.Average(room => room.Turns)
                });
            }

            foreach (CardDef card in config.cards)
            {
                List<RunResult> taken = results.Where(r => r.Cards.Contains(card.id)).ToList();
                Cards.Add(new CardStats
                {
                    Id = card.id,
                    Title = card.title,
                    Runs = taken.Count,
                    WinRate = taken.Count == 0 ? 0 : (float)taken.Count(r => r.Won) / taken.Count
                });
            }
        }

        public static BalanceReport Run(GameConfig config, BotSkill skill, int runs, int firstSeed = 0,
            Func<int, bool> progress = null)
        {
            var results = new List<RunResult>(runs);
            for (int i = 0; i < runs; i++)
            {
                if (progress != null && !progress(i)) break;
                results.Add(RunSimulator.Simulate(config, skill, firstSeed + i));
            }
            return new BalanceReport(config, skill, results);
        }

        public static string SkillName(BotSkill skill) => skill switch
        {
            BotSkill.Random => "Rastgele",
            BotSkill.Novice => "Acemi",
            _ => "Usta"
        };

        public string ToText()
        {
            var text = new StringBuilder();
            text.AppendLine($"=== {SkillName(Skill)} bot · {Runs} koşu ===");
            text.AppendLine($"Kazanma: %{WinRate * 100:0}   Koşu başına kart: {AvgCards:0.0}   " +
                            $"Kazananların son canı: {AvgHpAtEnd:0.0}" + (TimedOut > 0 ? $"   Takılan koşu: {TimedOut}" : ""));
            text.AppendLine();
            text.AppendLine("Oda                       Giren  Ölüm   Giriş canı  Kaybedilen  Tur");
            foreach (RoomStats room in Rooms)
                text.AppendLine($"{room.Index + 1}. {Fit(room.Title, 22)} {room.Entered,5}  %{room.DeathRate * 100,3:0}   " +
                                $"{room.AvgHpBefore,9:0.0}  {room.AvgHpLost,10:0.0}  {room.AvgTurns,4:0.0}");
            text.AppendLine();
            text.AppendLine($"Kart (alındığında kazanma; genel %{WinRate * 100:0})");
            text.AppendLine("  Uzun koşular daha çok kart toplar: kartları genel orana değil birbirine göre kıyasla.");
            foreach (CardStats card in Cards.OrderByDescending(c => c.WinRate))
                text.AppendLine($"  {Fit(card.Title, 14)} {card.Runs,5} koşu  %{card.WinRate * 100,3:0}");
            return text.ToString();
        }

        static string Fit(string s, int width) => s.Length > width ? s.Substring(0, width - 1) + "…" : s.PadRight(width);
    }
}
