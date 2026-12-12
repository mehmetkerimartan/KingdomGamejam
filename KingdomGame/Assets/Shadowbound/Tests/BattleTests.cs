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

        // Seçenekler: 0 kısa uzat (1 mana, 2 kare), 1 uzun uzat (2 mana, 4 kare), 2 adım (bedava, turda bir).
        const int Short = 0, Long = 1, Step = 2;

        [Test]
        public void TurnStartsWithShadowAtKnightsFeetAndFullMana()
        {
            var battle = new Battle(config, run, config.rooms[0], new Random(1));
            Assert.AreEqual(battle.Knight.Pos, battle.Shadow);
            Assert.AreEqual(config.manaPerTurn, battle.Mana);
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
            Assert.IsFalse(battle.TurnSpent, "mana bitti ama adım hakkı duruyor");
            battle.Use(Step, T(1, 2));
            Assert.IsTrue(battle.TurnSpent, "mana da adım da bitince tur kendiliğinden biter");
        }

        [Test]
        public void SlantedBondCutsWhatItTouches()
        {
            Battle battle = Make(T(1, 1), T(2, 2), (UnitKind.Skeleton, T(2, 1)), (UnitKind.Ogre, T(7, 7)));
            CollectionAssert.AreEqual(new[] { battle.EnemyAt(T(2, 1)) }, battle.PreviewUse(Long, T(4, 2)));
            battle.Use(Long, T(4, 2));
            Assert.IsNull(battle.EnemyAt(T(2, 1)), "hizada olmasa da bağ değdiğini keser");
        }

        [Test]
        public void DiagonalBondDoesNotCutTilesItOnlyGrazesAtTheCorner()
        {
            Battle battle = Make(T(1, 1), T(1, 1), (UnitKind.Skeleton, T(2, 1)), (UnitKind.Skeleton, T(1, 2)), (UnitKind.Ogre, T(7, 7)));
            CollectionAssert.IsEmpty(battle.PreviewUse(Long, T(4, 4)));
        }

        [Test]
        public void BondThatMissesEveryoneDoesNotCutAndTurnGoesOn()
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
        public void TelegraphedAttackMissesIfKnightStepsAway()
        {
            Battle battle = Make(T(2, 2), T(2, 2), (UnitKind.Ogre, T(2, 1)));
            Assert.AreEqual(IntentType.Attack, battle.Enemies[0].Intent.Type);
            battle.Use(Step, T(2, 3));
            Assert.AreEqual(T(2, 3), battle.Knight.Pos);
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
        public void KnightNoLongerWalksOnHisOwn()
        {
            Battle battle = Make(T(1, 1), T(1, 1), (UnitKind.Ogre, T(6, 6)));
            battle.Pass();
            battle.ResolveWorld();
            Assert.AreEqual(T(1, 1), battle.Knight.Pos);
            Assert.IsNull(battle.PlanKnight().AttackTarget);
        }

        [Test]
        public void StepMovesKnightOneTileOncePerTurnForFree()
        {
            Battle battle = Make(T(3, 3), T(3, 3), (UnitKind.Ogre, T(7, 7)));
            Assert.AreEqual(8, battle.Targets(Step).Count);
            Assert.IsFalse(battle.Targets(Step).Contains(T(3, 5)), "adım tek kare");
            battle.Use(Step, T(4, 4));
            Assert.AreEqual(T(4, 4), battle.Knight.Pos);
            Assert.AreEqual(T(4, 4), battle.Shadow, "ayaktaki gölge şövalyeyle yürür");
            Assert.AreEqual(config.manaPerTurn, battle.Mana);
            Assert.IsFalse(battle.CanUse(Step), "turda bir adım");
            battle.Pass();
            battle.ResolveWorld();
            Assert.IsTrue(battle.CanUse(Step), "yeni turda adım hakkı geri gelir");
        }

        [Test]
        public void SteppingNextToAnEnemyProvokesItsAttack()
        {
            Battle battle = Make(T(1, 1), T(1, 1), (UnitKind.Ogre, T(3, 1)), (UnitKind.Ogre, T(7, 7)));
            Unit ogre = battle.EnemyAt(T(3, 1));
            Assert.AreEqual(IntentType.Move, ogre.Intent.Type);
            List<GameEvent> events = battle.Use(Step, T(2, 1));
            Assert.AreEqual(IntentType.Attack, ogre.Intent.Type, "dibine giren şövalyeye vurmaya hazırlanır");
            CollectionAssert.Contains(ogre.Intent.Tiles, T(2, 1));
            Assert.IsTrue(events.Exists(e => e.Type == GameEventType.IntentsPlanned), "kırmızı kare hemen görünür");
            int before = battle.Knight.Hp;
            battle.Pass();
            battle.ResolveWorld();
            Assert.AreEqual(before - ogre.Def.damage, battle.Knight.Hp);
        }

        [Test]
        public void GoblinThrowsItsRockOnceFromAfarThenFightsUpClose()
        {
            Battle battle = Make(T(1, 1), T(1, 1), (UnitKind.Goblin, T(4, 1)), (UnitKind.Ogre, T(7, 7)));
            Unit goblin = battle.EnemyAt(T(4, 1));
            Assert.AreEqual(IntentType.Attack, goblin.Intent.Type, "3 kare uzaktan taş atmaya hazırlanır");
            CollectionAssert.AreEqual(new[] { T(1, 1) }, goblin.Intent.Tiles);
            int before = battle.Knight.Hp;
            battle.Pass();
            battle.ResolveWorld();
            Assert.AreEqual(before - goblin.Def.damage, battle.Knight.Hp, "taş şövalyeye çarpar");
            Assert.IsFalse(goblin.HasRock);
            Assert.AreEqual(IntentType.Move, goblin.Intent.Type, "taşı kalmayınca yanına koşar");
            battle.Pass();
            battle.ResolveWorld();
            Assert.AreEqual(1, Battle.Distance(goblin.Pos, battle.Knight.Pos), "dibine gelir");
            Assert.AreEqual(IntentType.Attack, goblin.Intent.Type, "yakından vurmaya hazırlanır");
        }

        [Test]
        public void SteppingAwayFromAnEnemyStillDodgesItsAttack()
        {
            Battle battle = Make(T(2, 1), T(2, 1), (UnitKind.Ogre, T(3, 1)), (UnitKind.Ogre, T(7, 7)));
            Assert.AreEqual(IntentType.Attack, battle.EnemyAt(T(3, 1)).Intent.Type);
            int before = battle.Knight.Hp;
            battle.Use(Step, T(1, 1));
            battle.Pass();
            battle.ResolveWorld();
            Assert.AreEqual(before, battle.Knight.Hp);
        }

        [Test]
        public void StepIntoLineWithShadowCutsBetween()
        {
            Battle battle = Make(T(1, 2), T(3, 1), (UnitKind.Skeleton, T(2, 1)), (UnitKind.Ogre, T(7, 7)));
            CollectionAssert.AreEqual(new[] { battle.EnemyAt(T(2, 1)) }, battle.PreviewUse(Step, T(1, 1)));
            battle.Use(Step, T(1, 1));
            Assert.IsNull(battle.EnemyAt(T(2, 1)), "şövalye yürüyünce gerilen bağ keser");
            Assert.AreEqual(T(3, 1), battle.Shadow, "dışarıdaki gölge yerinde kalır");
        }

        [Test]
        public void EnemyWalkingOntoAlignedBondIsCut()
        {
            Battle battle = Make(T(1, 1), T(1, 6), (UnitKind.Ogre, T(2, 4)), (UnitKind.Ogre, T(7, 7)));
            Unit walker = battle.EnemyAt(T(2, 4));
            battle.Pass();
            List<GameEvent> events = battle.ResolveWorld();
            Assert.AreEqual(T(1, 3), walker.Pos);
            Assert.AreEqual(walker.MaxHp - run.CutDamage, walker.Hp, "hizadaki bağa yürüyen kesilir");
            Assert.AreEqual(1, events.Count(e => e.Type == GameEventType.BondCut));
        }

        [Test]
        public void EnemyWalkingOntoSlantedBondIsCut()
        {
            Battle battle = Make(T(1, 1), T(3, 6), (UnitKind.Ogre, T(3, 4)), (UnitKind.Ogre, T(7, 7)));
            Unit walker = battle.EnemyAt(T(3, 4));
            battle.Pass();
            battle.ResolveWorld();
            Assert.AreEqual(T(2, 3), walker.Pos);
            Assert.AreEqual(walker.MaxHp - run.CutDamage, walker.Hp, "eğik bağa yürüyen de kesilir");
        }

        [Test]
        public void EnemyWalkingBesideTheBondIsNotCut()
        {
            Battle battle = Make(T(1, 1), T(1, 6), (UnitKind.Ogre, T(3, 4)), (UnitKind.Ogre, T(7, 7)));
            Unit walker = battle.EnemyAt(T(3, 4));
            battle.Pass();
            battle.ResolveWorld();
            Assert.AreEqual(T(2, 3), walker.Pos);
            Assert.AreEqual(walker.MaxHp, walker.Hp, "bağın yanından geçen kesilmez");
        }

        [Test]
        public void EnemyAlreadyCutIsNotCutAgainWhileWalkingAlongTheBond()
        {
            Battle battle = Make(T(1, 1), T(1, 1), (UnitKind.Ogre, T(1, 4)), (UnitKind.Ogre, T(7, 7)));
            Unit walker = battle.EnemyAt(T(1, 4));
            battle.Use(Long, T(1, 5));
            Assert.AreEqual(walker.MaxHp - run.CutDamage, walker.Hp);
            battle.Pass();
            battle.ResolveWorld();
            Assert.AreEqual(T(1, 3), walker.Pos);
            Assert.AreEqual(walker.MaxHp - run.CutDamage, walker.Hp, "bağdan çıkmadan yeniden kesilmez");
        }

        [Test]
        public void EveryPlayerMoveCutsEnemiesOnTheBondEvenIfCutBefore()
        {
            Battle battle = Make(T(1, 1), T(1, 1), (UnitKind.Ogre, T(2, 1)), (UnitKind.Ogre, T(7, 7)));
            Unit ogre = battle.EnemyAt(T(2, 1));
            int cut = run.CutDamage;
            battle.Use(Short, T(3, 1));
            Assert.AreEqual(ogre.MaxHp - cut, ogre.Hp, "ilk değişte kesilir");
            CollectionAssert.AreEqual(new[] { ogre }, battle.PreviewUse(Step, T(0, 1)));
            battle.Use(Step, T(0, 1));
            Assert.AreEqual(ogre.MaxHp - 2 * cut, ogre.Hp, "şövalye yürüyünce arada kalan yine kesilir");
        }

        [Test]
        public void EnemyWalkingOntoTheShadowIsCut()
        {
            Battle battle = Make(T(1, 1), T(1, 4), (UnitKind.Ogre, T(2, 5)), (UnitKind.Ogre, T(7, 7)));
            Unit walker = battle.EnemyAt(T(2, 5));
            battle.Pass();
            battle.ResolveWorld();
            Assert.AreEqual(T(1, 4), walker.Pos);
            Assert.AreEqual(walker.MaxHp - run.CutDamage, walker.Hp, "gölgenin üstüne basan kesilir");
        }

        [Test]
        public void OgreSmashesEveryTileInALineAhead()
        {
            config.Unit(UnitKind.Ogre).range = 3;
            Battle battle = Make(T(1, 1), T(1, 1), (UnitKind.Ogre, T(1, 4)));
            Intent intent = battle.Enemies[0].Intent;
            Assert.AreEqual(IntentType.Attack, intent.Type);
            CollectionAssert.AreEquivalent(new[] { T(1, 3), T(1, 2), T(1, 1) }, intent.Tiles);
            battle.Pass();
            battle.ResolveWorld();
            Assert.AreEqual(run.MaxHp - 2, battle.Knight.Hp);
        }

        [Test]
        public void WizardMinesTheKnightFromAfarAndCanBeDodged()
        {
            Battle battle = Make(T(2, 2), T(2, 2), (UnitKind.Wizard, T(7, 7)));
            Intent intent = battle.Enemies[0].Intent;
            Assert.AreEqual(IntentType.Attack, intent.Type, "5 kare uzaktan bile büyü yapar");
            Assert.AreEqual(3, intent.Tiles.Count);
            Assert.Contains(T(2, 2), intent.Tiles);
            Assert.IsTrue(intent.Tiles.All(t => Battle.Distance(t, T(2, 2)) <= 1));
            Vector2Int safe = battle.Targets(Step).First(t => !intent.Tiles.Contains(t));
            battle.Use(Step, safe);
            battle.Pass();
            battle.ResolveWorld();
            Assert.AreEqual(run.MaxHp, battle.Knight.Hp, "işaretli karelerden çıkan kurtulur");
        }

        [Test]
        public void StepCannotStretchTheBondPastItsLength()
        {
            Battle battle = Make(T(4, 4), T(4, 4), (UnitKind.Ogre, T(5, 5)));
            battle.Use(Long, T(0, 4));
            Assert.IsFalse(battle.Targets(Step).Contains(T(5, 4)));
            Assert.IsTrue(battle.Targets(Step).Contains(T(3, 4)));
            Assert.IsFalse(battle.Targets(Step).Contains(T(5, 5)), "düşmanın üstüne basılmaz");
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
        public void BondPassesOverWallsAndGaps()
        {
            var map = new RoomMap("......\n......\n.#....\n.._...");
            var battle = new Battle(config, run, map, T(0, 1), T(5, 2), new[] { (UnitKind.Ogre, T(2, 1)) }, new Random(1));
            Assert.AreEqual(1, battle.PreviewCut(T(3, 1)).Count, "bağ alçak engelin üstünden geçer");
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
