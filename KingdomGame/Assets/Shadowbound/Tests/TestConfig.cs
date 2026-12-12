using UnityEditor;
using UnityEngine;

namespace Shadowbound.Tests
{
    /// <summary>
    /// Kural testleri için GameConfig: asset'in bellekteki kopyası, testlerin dayandığı sayılar sabit.
    /// Denge ayarı asset'te değişse de kural testleri bozulmaz; asset'e hiçbir şey yazılmaz.
    /// </summary>
    static class TestConfig
    {
        public static GameConfig Load()
        {
            var config = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Shadowbound/Config/GameConfig.asset"));
            config.manaPerTurn = 2;
            config.bondLength = 4;
            config.cutDamage = 2;
            Ability(config, 0, AbilityKind.Extend, 1, 2);
            Ability(config, 1, AbilityKind.Pull, 1, 0);
            Ability(config, 2, AbilityKind.Extend, 2, 4);
            Unit(config, UnitKind.Knight, 14, 1);
            Unit(config, UnitKind.Skeleton, 2, 1);
            Unit(config, UnitKind.Spearman, 4, 1);
            Unit(config, UnitKind.Ogre, 5, 2);
            return config;
        }

        static void Ability(GameConfig config, int index, AbilityKind kind, int cost, int reach)
        {
            AbilityDef ability = config.abilities[index];
            ability.kind = kind;
            ability.cost = cost;
            ability.reach = reach;
        }

        static void Unit(GameConfig config, UnitKind kind, int hp, int damage)
        {
            UnitDef unit = config.units.Find(u => u.kind == kind);
            unit.hp = hp;
            unit.damage = damage;
        }
    }
}
