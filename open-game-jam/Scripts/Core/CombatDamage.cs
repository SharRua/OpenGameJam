using Godot;

public enum CombatDamageType
{
    Normal,
    Gun,
    Fire
}

/// <summary>V5.6 damage rules shared by soldiers, towers and future enemy attacks.</summary>
public static class CombatDamage
{
    public const float SecondaryTargetMultiplier = 0.25f;
    public const float DefaultGunArmorPenetration = 0.8f;
    // The current tactical navigation grid uses 64 world pixels per design unit.
    public const float DesignUnitWorldPixels = 64f;

    public static void HitEnemies(SceneTree tree, Enemy primary, float attack,
        float splashRadiusDesignUnits, CombatDamageType type = CombatDamageType.Normal,
        float gunArmorPenetration = DefaultGunArmorPenetration)
    {
        if (tree == null || !GodotObject.IsInstanceValid(primary) || primary.CurrentHealth <= 0)
            return;

        Vector2 center = primary.GlobalPosition;
        primary.TakeAttack(attack, type, gunArmorPenetration: gunArmorPenetration);
        if (splashRadiusDesignUnits <= 0f)
            return;

        float radius = splashRadiusDesignUnits * DesignUnitWorldPixels;
        float radiusSquared = radius * radius;
        foreach (Node candidate in tree.GetNodesInGroup("enemies"))
        {
            if (candidate is not Enemy enemy || enemy == primary ||
                !GodotObject.IsInstanceValid(enemy) || enemy.CurrentHealth <= 0 ||
                enemy.GlobalPosition.DistanceSquaredTo(center) > radiusSquared)
                continue;
            enemy.TakeAttack(attack, type, secondaryTarget: true,
                gunArmorPenetration: gunArmorPenetration);
        }
    }

    public static float Calculate(float attack, int armor, bool isIronArmored,
        CombatDamageType type = CombatDamageType.Normal, bool secondaryTarget = false,
        bool ranged = false, float rangedDamageMultiplier = 1f,
        float gunArmorPenetration = DefaultGunArmorPenetration)
    {
        if (attack <= 0f)
            return 0f;

        float damage;
        if (isIronArmored)
        {
            damage = attack * (type switch
            {
                CombatDamageType.Gun => 0.84f,
                CombatDamageType.Fire => 0.1f,
                _ => 0.2f
            });
        }
        else
        {
            float effectiveArmor = Mathf.Max(0, armor) *
                (type == CombatDamageType.Gun
                    ? 1f - Mathf.Clamp(gunArmorPenetration, 0f, 1f)
                    : 1f);
            damage = Mathf.Max(1f, attack - 3f * effectiveArmor);
        }

        return damage * (secondaryTarget ? SecondaryTargetMultiplier : 1f) *
            (ranged ? Mathf.Max(0f, rangedDamageMultiplier) : 1f);
    }
}
