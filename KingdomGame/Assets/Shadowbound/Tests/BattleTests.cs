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
            config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Shadowbound/Config/GameConfig.asset");
            run = new RunState(config);
        }

        static Vector2Int T(int x, int y) => new Vector2Int(x, y);

        Battle Make(Vector2Int knight, Vector2Int shadow, params (UnitKind, Vector2Int)[] enemies) =>
            new Battle(config, run, RoomMap.Open(8), knight, shadow, enemies, new Random(1));

        [Test]
        public void AlignedShadowCutsEveryoneBetween()
        {
            Battle battle = Make(T(1, 1), T(5, 2), (UnitKind.Skeleton, T(2, 1)), (UnitKind.Spearman, T(3, 1)), (UnitKind.Skeleton, T(7, 7)));
            battle.MoveShadow(T(5, 1));
            Assert.IsNull(battle.EnemyAt(T(2, 1)), "2 canlı iskelet kesikten ölmeli");
            Assert.AreEqual(2, battle.EnemyAt(T(3, 1)).Hp);
            Assert.AreEqual(2, battle.EnemyAt(T(7, 7)).Hp);
            Assert.IsTrue(battle.TurnSpent);
        }

        [Test]
        public void UnalignedShadowDoesNotCut()
        {
            Battle battle = Make(T(1, 1), T(4, 1), (UnitKind.Skeleton, T(2, 1)));
            battle.MoveShadow(T(4, 2));
            Assert.AreEqual(2, battle.Enemies[0].Hp);
        }

        [Test]
        public void ShadowStaysWithinBondAndOffOccupiedTiles()
        {
            Battle battle = Make(T(0, 0), T(3, 0), (UnitKind.Ogre, T(2, 0)));
            List<Vector2Int> moves = battle.LegalShadowMoves();
            Assert.IsFalse(moves.Contains(T(5, 0)), "bağ 4 kare");
            Assert.IsFalse(moves.Contains(T(2, 0)), "düşmanın üstünde durulmaz");
            Assert.IsTrue(moves.Contains(T(1, 0)), "düşmanın içinden geçilir");
        }

        [Test]
        public void PassingOverSoulGivesXp()
        {
            Battle battle = Make(T(1, 1), T(4, 2), (UnitKind.Skeleton, T(3, 1)), (UnitKind.Ogre, T(7, 7)));
            battle.MoveShadow(T(4, 1));
            Assert.AreEqual(1, battle.Souls[T(3, 1)]);
            battle.ResolveWorld();
            battle.MoveShadow(T(3, 1));
            Assert.AreEqual(1, run.Xp);
            Assert.AreEqual(0, battle.Souls.Count);
        }

        [Test]
        public void TelegraphedAttackMissesIfKnightIsPulledAway()
        {
            run.TakeCard(CardId.Recall);
            Battle battle = Make(T(2, 2), T(2, 6), (UnitKind.Ogre, T(2, 1)));
            Assert.AreEqual(IntentType.Attack, battle.Enemies[0].Intent.Type);
            battle.Recall();
            Assert.AreEqual(T(2, 5), battle.Knight.Pos);
            Assert.IsFalse(battle.TurnSpent, "Geri Çağır turu bitirmez");
            battle.Pass();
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
        public void ChainGrantsExtraMoveOnDoubleKill()
        {
            run.TakeCard(CardId.Chain);
            Battle battle = Make(T(1, 1), T(4, 2), (UnitKind.Skeleton, T(2, 1)), (UnitKind.Skeleton, T(3, 1)), (UnitKind.Ogre, T(7, 7)));
            battle.MoveShadow(T(4, 1));
            Assert.IsFalse(battle.TurnSpent);
        }

        [Test]
        public void RoomClearsAndCollectsRemainingSouls()
        {
            Battle battle = Make(T(1, 1), T(4, 2), (UnitKind.Skeleton, T(2, 1)));
            battle.MoveShadow(T(4, 1));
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
            Assert.IsFalse(battle.LegalShadowMoves().Any(t => !map.Walkable(t)));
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
