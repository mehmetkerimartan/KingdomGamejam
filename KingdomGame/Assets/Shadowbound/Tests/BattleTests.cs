using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace Shadowbound.Tests
{
    public class BattleTests
    {
        GameConfig config;
        RunState run;

        [SetUp]
        public void SetUp()
        {
            config = TestConfig.Load();
            run = new RunState(config);
        }

        static Vector2Int T(int x, int y) => new Vector2Int(x, y);

        Battle Make(Vector2Int knight, Vector2Int shadow, params (UnitKind, Vector2Int)[] enemies) =>
            new Battle(config, run, RoomMap.Open(8), knight, shadow, enemies, new Random(1));

        // Seçenekler: 0 kısa uzat (1 mana, 2 kare), 1 çek (1 mana), 2 uzun uzat (2 mana, 4 kare).
        const int Short = 0, Pull = 1, Long = 2;

        [Test]
        public void TurnStartsWithShadowAtKnightsFeetAndFullMana()
        {
            var battle = new Battle(config, run, config.rooms[0], new Random(1));
            Assert.AreEqual(battle.Knight.Pos, battle.Shadow);
            Assert.AreEqual(config.manaPerTurn, battle.Mana);
            Assert.IsFalse(battle.CanUse(Pull), "gölge ayaktayken çekilecek yer yok");
        }

        [Test]
        public void AlignedShadowCutsEveryoneBetween()
        {
            Battle battle = Make(T(1, 1), T(1, 1), (UnitKind.Skeleton, T(2, 1)), (UnitKind.Spearman, T(3, 1)), (UnitKind.Skeleton, T(7, 7)));
            battle.Use(Long, T(5, 1));
            Assert.IsNull(battle.EnemyAt(T(2, 1)), "2 canlı iskelet kesikten ölmeli");
            Assert.AreEqual(2, battle.EnemyAt(T(3, 1)).Hp);
            Assert.AreEqual(2, battle.EnemyAt(T(7, 7)).Hp);
            Assert.AreEqual(0, battle.Mana);
            Assert.IsTrue(battle.TurnSpent, "mana bitince tur kendiliğinden biter");
        }

        [Test]
        public void UnalignedShadowDoesNotCutAndTurnGoesOn()
        {
            Battle battle = Make(T(1, 1), T(1, 3), (UnitKind.Skeleton, T(2, 1)), (UnitKind.Ogre, T(7, 7)));
            battle.Use(Short, T(2, 3));
            Assert.AreEqual(2, battle.EnemyAt(T(2, 1)).Hp);
            Assert.AreEqual(1, battle.Mana);
            Assert.IsFalse(battle.TurnSpent);
        }

        [Test]
        public void ExtendReachesOnlyAsFarAsTheOptionAndTheBond()
        {
            Battle battle = Make(T(0, 0), T(0, 0), (UnitKind.Ogre, T(2, 0)));
            Assert.IsTrue(battle.Targets(Short).Contains(T(1, 0)), "düşmanın içinden geçilir");
            Assert.IsFalse(battle.Targets(Short).Contains(T(3, 0)), "kısa uzatma 2 kare");
            Assert.IsFalse(battle.Targets(Long).Contains(T(2, 0)), "düşmanın üstünde durulmaz");
            Assert.IsTrue(battle.Targets(Long).Contains(T(4, 0)));

            battle = Make(T(0, 0), T(3, 0));
            Assert.IsFalse(battle.Targets(Short).Contains(T(5, 0)), "bağ 4 kare");
        }

        [Test]
        public void LongBondExtendsEveryOption()
        {
            run.TakeCard(CardId.LongBond);
            Battle battle = Make(T(0, 0), T(0, 0), (UnitKind.Ogre, T(7, 7)));
            Assert.IsTrue(battle.Targets(Short).Contains(T(3, 0)));
            Assert.IsTrue(battle.Targets(Long).Contains(T(5, 0)));
        }

        [Test]
        public void PassingOverSoulGivesXp()
        {
            Battle battle = Make(T(1, 1), T(1, 1), (UnitKind.Ogre, T(7, 7)));
            battle.Souls[T(2, 2)] = 1;
            battle.Use(Short, T(3, 3));
            Assert.AreEqual(1, run.Xp);
            Assert.AreEqual(0, battle.Souls.Count);
        }

        [Test]
        public void ShadowReturnsAtTurnEndAndCollectsSoulsOnTheWay()
        {
            Battle battle = Make(T(1, 1), T(1, 1), (UnitKind.Ogre, T(0, 0)));
            battle.Use(Short, T(1, 3));
            battle.Souls[T(1, 2)] = 1;
            battle.Pass();
            List<GameEvent> events = battle.ResolveWorld();
            Assert.AreEqual(T(1, 1), battle.Knight.Pos, "şövalye bitişikteki devle dövüşür, yerinden kıpırdamaz");
            Assert.AreEqual(battle.Knight.Pos, battle.Shadow);
            Assert.IsTrue(events.Any(e => e.Type == GameEventType.ShadowReturned));
            Assert.AreEqual(1, run.Xp);
            Assert.AreEqual(battle.MaxMana, battle.Mana);
            Assert.IsFalse(battle.TurnSpent);
        }

        [Test]
        public void PullDragsKnightToShadowAndCutsOnTheWay()
        {
            Battle battle = Make(T(1, 1), T(4, 1), (UnitKind.Skeleton, T(3, 1)), (UnitKind.Ogre, T(7, 7)));
            CollectionAssert.AreEqual(new[] { T(4, 1) }, battle.Targets(Pull));
            battle.Use(Pull, T(4, 1));
            Assert.AreEqual(T(4, 1), battle.Knight.Pos);
            Assert.IsNull(battle.EnemyAt(T(3, 1)));
            Assert.AreEqual(1, battle.Mana);
        }

        [Test]
        public void PullWithReachStopsPartWay()
        {
            config.abilities[Pull].reach = 2;
            Battle battle = Make(T(0, 0), T(4, 0), (UnitKind.Ogre, T(7, 7)));
            battle.Use(Pull, T(4, 0));
            Assert.AreEqual(T(2, 0), battle.Knight.Pos);
        }

        [Test]
        public void TelegraphedAttackMissesIfKnightIsPulledAway()
        {
            Battle battle = Make(T(2, 2), T(2, 2), (UnitKind.Ogre, T(2, 1)));
            Assert.AreEqual(IntentType.Attack, battle.Enemies[0].Intent.Type);
            battle.Use(Short, T(2, 4));
            battle.Use(Pull, T(2, 4));
            Assert.AreEqual(T(2, 4), battle.Knight.Pos);
            Assert.IsTrue(battle.TurnSpent);
            battle.ResolveWorld();
            Assert.AreEqual(run.MaxHp, battle.Knight.Hp);
        }

        [Test]
        public void KnightActsAloneAndTakesTelegraphedHit()
        {
            Battle battle = Make(T(2, 2), T(0, 0), (UnitKind.Spearman, T(2, 3)));
            battle.Pass();
            battle.ResolveWorld();
            Assert.AreEqual(3, battle.Enemies[0].Hp);
            Assert.AreEqual(run.MaxHp - 1, battle.Knight.Hp);
        }

        [Test]
        public void ChainRefundsManaOnDoubleKill()
        {
            run.TakeCard(CardId.Chain);
            Battle battle = Make(T(1, 1), T(1, 1), (UnitKind.Skeleton, T(2, 1)), (UnitKind.Skeleton, T(3, 1)), (UnitKind.Ogre, T(7, 7)));
            battle.Use(Long, T(4, 1));
            Assert.AreEqual(1, battle.Mana);
            Assert.IsFalse(battle.TurnSpent);
        }

        [Test]
        public void DeepWellAddsManaEveryTurn()
        {
            run.TakeCard(CardId.DeepWell);
            Battle battle = Make(T(1, 1), T(1, 1), (UnitKind.Ogre, T(7, 7)));
            Assert.AreEqual(config.manaPerTurn + 1, battle.Mana);
        }

        [Test]
        public void RoomClearsAndCollectsRemainingSouls()
        {
            Battle battle = Make(T(1, 1), T(1, 1), (UnitKind.Skeleton, T(2, 1)));
            battle.Use(Short, T(3, 1));
            Assert.IsTrue(battle.Cleared);
            Assert.AreEqual(1, run.Xp);
        }

        [Test]
        public void WallBlocksBondButGapDoesNot()
        {
            var map = new RoomMap("......\n......\n.#....\n.._...");
            var battle = new Battle(config, run, map, T(0, 1), T(5, 2), new[] { (UnitKind.Ogre, T(2, 1)) }, new Random(1));
            Assert.IsEmpty(battle.PreviewCut(T(3, 1)), "engel bağı keser");
            battle = new Battle(config, run, map, T(0, 0), T(5, 2), new[] { (UnitKind.Ogre, T(3, 0)) }, new Random(1));
            Assert.AreEqual(1, battle.PreviewCut(T(4, 0)).Count, "bağ boşluğun üstünden geçer");
            Assert.IsFalse(battle.Targets(Long).Any(t => !map.Walkable(t)));
        }

        [Test]
        public void EveryRoomIsConnectedAndMatchesItsEnemies()
        {
            for (int i = 0; i < config.rooms.Count; i++)
            {
                RoomDef room = config.rooms[i];
                var map = new RoomMap(room.map);
                Assert.AreEqual(room.enemies.Count, map.Spawns.Count(), $"{room.title}: düşman sayısı");
                foreach (Vector2Int tile in map.Floor()) Assert.Less(map.Steps(tile, map.Knight), 100, $"{room.title}: {tile} kopuk");
                if (i == config.rooms.Count - 1) continue;
                Assert.IsNotNull(map.Exit, $"{room.title}: çıkış yok");
                var next = new RoomMap(config.rooms[i + 1].map);
                Vector2Int entry = map.Exit.Value + map.ExitDir * (RoomMap.BridgeLength + 1) - map.OffsetTo(next);
                Assert.IsTrue(next.Walkable(entry), $"{room.title}: köprü boşluğa çıkıyor");
            }
        }
    }
}
