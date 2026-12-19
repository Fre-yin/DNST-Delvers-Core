namespace DungeonSettlersDelvers.Core;

public static partial class DelversCoreRuntime
{
    // Gives the unit a skill the game's way, e.g. SKILL_SummonBubbling to a bandit: a party figure through AddSkillRequested, an
    // enemy as the spawner gives its skills (SkillComponent.AddSkill; AddSkillRequested registers the skill with the party's
    // data and throws KeyNotFound for an enemy). Returns queued, notest or nounit.
    internal static string SummonGiveSkillForTest(string unitGuid, string skillKey)
    {
        if (!LoadedTestCampaign()) return "notest";
        var unit = Guid.TryParse(unitGuid, out var guid) ? CoreGame.FindUnit(guid) : null;
        if (unit == null || string.IsNullOrEmpty(skillKey)) return "nounit";
        if (unit.Faction == FactionType.Player) CoreGame.Enqueue(new AddSkillRequested(CoreGame.CurrentMap, unit.Guid, skillKey).Cast<IEventData>());
        else
        {
            var skills = CoreGame.Component<SkillComponent>(unit.Cast<IEntity>());
            if (skills == null) return "nounit";
            skills.AddSkill(skillKey);
        }
        DelversHost.Info("CORE_TEST_SUMMON_SKILL unit=" + unitGuid + " skill=" + skillKey);
        return "queued";
    }

    internal static string SummonFollowForTest(bool on)
    {
        if (!LoadedTestCampaign()) return "notest";
        CoreSettings.SetSummonsFollowTarget(on);
        return on ? "on" : "off";
    }

    internal static string SummonOwnerTargetForTest(string ownerGuid, string targetGuid)
    {
        if (!LoadedTestCampaign()) return "notest";
        var owner = Guid.TryParse(ownerGuid, out var o) ? CoreGame.FindUnit(o) : null;
        var target = Guid.TryParse(targetGuid, out var t) ? CoreGame.FindUnit(t) : null;
        if (owner == null || target == null) return "unknown";
        CoreTargets.SetForced(owner, CoreGame.Component<CombatInfoComponent>(owner.Cast<IEntity>()), target.Cast<IEntity>());
        return "set";
    }

    internal static string SkillTintCountForTest(string caster)
        => LoadedTestCampaign() ? BanditTintSkill.CountOf(caster).ToString(System.Globalization.CultureInfo.InvariantCulture) : null;

    internal static string SummonLimitForTest(bool on)
    {
        if (!LoadedTestCampaign()) return "notest";
        SummonLimit.On = on;
        DelversHost.Info("CORE_SUMMON_LIMIT test on=" + (on ? "1" : "0"));
        return on ? "on" : "off";
    }

    internal static string SummonTargetsForTest(string ownerGuid)
        => LoadedTestCampaign() && !string.IsNullOrEmpty(ownerGuid) ? SummonProbe.Targets(ownerGuid) : null;

    internal static string SummonStatusForTest(string ownerGuid)
        => LoadedTestCampaign() && !string.IsNullOrEmpty(ownerGuid) ? SummonProbe.Status(ownerGuid) : null;
}
