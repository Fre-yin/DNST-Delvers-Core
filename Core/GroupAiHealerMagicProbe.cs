namespace DungeonSettlersDelvers.Core;

internal static class GroupAiHealerMagicProbe
{
    internal static void Reset()
    {
        magicProbed = false;
    }

    private static bool magicProbed;

    internal static void Run(UnitEntity unit)
    {
        if (!CoreProbes.OneShot) return;
        if (magicProbed || unit == null) return;
        magicProbed = true;
        try
        {
            var level = (int)CoreGame.CombatLevel();
            var key = GroupAiHealerSeedRules.MonsterDifficultyKey(level);
            float? magicAdjust = null, physicalAdjust = null;
            var adjust = key != null ? CombatDataManager.Instance?.GetAffecterData(key)?.GetAdjustStats() : null;
            if (adjust != null)
            {
                if (adjust.ContainsKey(StatType.MagicAttackPowerPerModifier)) magicAdjust = adjust[StatType.MagicAttackPowerPerModifier];
                if (adjust.ContainsKey(StatType.PhysicalAttackPowerPerModifier)) physicalAdjust = adjust[StatType.PhysicalAttackPowerPerModifier];
            }
            var carries = key != null && (CoreGame.Affecters(unit)?.Has(key) ?? false);
            var row = DataSheetManager.Instance?.GetUnitData(unit.Key)?.MagicAttackPower ?? -1f;
            var actual = CoreGame.Stat(unit, StatType.MagicAttackPower);
            DelversHost.Info(GroupAiHealerSeedRules.MagicProbeLine(unit.Guid.ToString(), level, key, carries, magicAdjust, physicalAdjust, row, actual, CoreGame.Stat(unit, StatType.MagicAttackPowerPerModifier)));
            foreach (var other in GroupAiHealerSeedRules.MonsterDifficultyKeys)
            {
                var stats = CombatDataManager.Instance?.GetAffecterData(other)?.GetAdjustStats();
                float? m = null, p = null;
                if (stats != null && stats.ContainsKey(StatType.MagicAttackPowerPerModifier)) m = stats[StatType.MagicAttackPowerPerModifier];
                if (stats != null && stats.ContainsKey(StatType.PhysicalAttackPowerPerModifier)) p = stats[StatType.PhysicalAttackPowerPerModifier];
                DelversHost.Info(GroupAiHealerSeedRules.MagicAffecterLine(other, stats != null, m, p));
            }
        }
        catch (Exception ex) { DelversHost.Warning("CORE_UNIT_MAGIC_PROBE_FAILED: " + ex.Message); }
    }
}
