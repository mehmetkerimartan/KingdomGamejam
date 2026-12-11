using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace Shadowbound.Tests
{
    public class BalanceBotTests
    {
        GameConfig config;

        [SetUp]
        public void SetUp() => config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Shadowbound/Config/GameConfig.asset");

        static Vector2Int T(int x, int y) => new Vector2Int(x, y);

        [Test]
        public void CloneDoesNotTouchOriginal()
        {
            var run = new RunState(config);
            var battle = new Battle(config, run, RoomMap.Open(8), T(1, 1), T(4, 2),
                new[] { (UnitKind.Skeleton, T(2, 1)), (UnitKind.Ogre, T(6, 6)) }, new Random(1));
            RunState runCopy = run.Clone();
            Battle copy = battle.Clone(runCopy, new Random(1));

            copy.MoveShadow(T(4, 1));
            copy.ResolveWorld();

            Assert.AreEqual(T(4, 2), battle.Shadow);
            Assert.AreEqual(2, battle.Enemies.Count);
            Assert.AreEqual(2, battle.Enemies[0].Hp);
            Assert.AreEqual(T(1, 1), battle.Knight.Pos);
            Assert.AreEqual(0, run.Xp);
            Assert.IsFalse(battle.TurnSpent);
            Assert.AreEqual(1, copy.Enemies.Count, "kopyada iskelet kesilmiş olmalı");
        }

        [Test]
        public void ExpertTakesTheObviousKill()
        {
            var run = new RunState(config);
            var battle = new Battle(config, run, RoomMap.Open(8), T(1, 1), T(4, 2),
                new[] { (UnitKind.Skeleton, T(2, 1)), (UnitKind.Skeleton, T(1, 2)), (UnitKind.Ogre, T(7, 7)) }, new Random(1));
            new BalanceBot(BotSkill.Expert, new Random(1)).PlayMove(battle);
            Assert.AreEqual(1, battle.Enemies.Count(e => e.Kind == UnitKind.Skeleton), "bitişikteki iskeletlerden biri kesilmeli");
        }

        [Test]
        public void SameSeedGivesSameRun()
        {
            RunResult a = RunSimulator.Simulate(config, BotSkill.Expert, 7);
            RunResult b = RunSimulator.Simulate(config, BotSkill.Expert, 7);
            Assert.AreEqual(a.Won, b.Won);
            CollectionAssert.AreEqual(a.Rooms.Select(r => (r.HpAfter, r.Turns)).ToList(), b.Rooms.Select(r => (r.HpAfter, r.Turns)).ToList());
            CollectionAssert.AreEqual(a.Cards, b.Cards);
        }

        [Test]
        public void RunsAlwaysFinish([Values] BotSkill skill)
        {
            for (int seed = 0; seed < 20; seed++)
            {
                RunResult result = RunSimulator.Simulate(config, skill, seed);
                Assert.IsFalse(result.TimedOut, $"{skill} bot {result.LastRoom + 1}. odada takıldı (tohum {seed})");
            }
        }

        [Test]
        public void ExpertGetsFurtherThanRandom()
        {
            float Depth(BotSkill skill) => (float)Enumerable.Range(0, 30)
                .Select(seed => RunSimulator.Simulate(config, skill, seed))
                .Average(r => r.Won ? config.rooms.Count : r.LastRoom);
            Assert.Greater(Depth(BotSkill.Expert), Depth(BotSkill.Random));
        }

        /// <summary>Denge ölçümü; ayrıntılı rapor için Shadowbound > Denge botu.</summary>
        [Test]
        public void BalanceReportLogs()
        {
            BalanceReport report = BalanceReport.Run(config, BotSkill.Novice, 100);
            Assert.AreEqual(100, report.Runs);
            Debug.Log(report.ToText());
        }
    }
}
