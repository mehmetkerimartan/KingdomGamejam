using UnityEditor;
using UnityEngine;

namespace Shadowbound.Tests
{
    // Denge asset'te değişse de kural testleri bozulmaz; asset'e hiçbir şey yazılmaz.
    static class TestConfig
    {
        public static GameConfig Load()
        {
            var config = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Shadowbound/Config/GameConfig.asset"));
            config.manaPerTurn = 2;
            config.bondLength = 4;
            config.cutDamage = 2;
            Ability(config, 0, AbilityKind.Extend, 1, 2);
            Ability(config, 1, AbilityKind.Extend, 2, 4);
            Ability(config, 2, AbilityKind.Step, 0, 1);
            Unit(config, UnitKind.Knight, 14, 1);
            Unit(config, UnitKind.Skeleton, 2, 1);
            Unit(config, UnitKind.Spearman, 4, 1);
            Unit(config, UnitKind.Ogre, 5, 2);
            // Kural testleri ogreyi yürüyen hedef olarak kullanır; sopa menzili kendi testinde açılır.
            config.Unit(UnitKind.Ogre).range = 1;
            return config;
        }

        static void Ability(GameConfig config, int index, AbilityKind kind, int cost, int reach)
        {
            if (config.abilities.Count == index) config.abilities.Add(new AbilityDef());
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
