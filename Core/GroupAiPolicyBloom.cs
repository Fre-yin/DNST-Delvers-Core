#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using DecidePlayerCombatBehaviour = global::Refactor.Task.DecidePlayerCombatBehaviour;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using DecidePlayerCombatBehaviour = Il2CppRefactor.Task.DecidePlayerCombatBehaviour;
#endif

namespace DungeonSettlersDelvers.Core;

// GroupAiPolicy, Lifebloom on automatic where the game chooses the skills (GroupAiBloomRules). The game's rule for a hurt member knows only
// its own healing touch: Lifebloom went to the nearest summon, hurt or not, and never to the party. The player's click never passes here.
internal static partial class GroupAiPolicy
{
    private static readonly Dictionary<string, string> bloomSkips = new(StringComparer.Ordinal);

    internal static bool GameChooses(UnitEntity unit)
        => unit != null && unit.Faction == FactionType.Player && Lifebloom.Active && !GroupAiExcluded.Has(unit.Guid.ToString())
            && (!GroupAiSettings.Enabled || GroupAiPlayerHand.Steers(unit));

    // The game's choice with Lifebloom at its place on the bar: taken with its target planned when somebody is hurt enough, else left out, so
    // the skills after it get their turn.
    internal static ActiveSkill_Base AutoBloom(DecidePlayerCombatBehaviour decide, ActiveSkill_Base choice)
    {
        var owner = decide?._owner;
        if (choice == null || !GameChooses(owner) || decide._skillReader == null || decide._skillReader.HasGlobalCooldown()) return choice;
        var guid = owner.Guid.ToString();
        var bar = decide._quickSlotViewer?.GetAll(owner.Guid);
        if (bar == null) return choice;
        var slots = new List<string>();
        for (var i = 0; i < bar.Length; i++) slots.Add(bar[i]);
        var taken = choice.Key == LifebloomRules.SkillKey;
        if (!taken && !GroupAiBloomRules.ComesBefore(slots, LifebloomRules.SkillKey, choice.Key)) return choice;
        if (!taken && !GameTakesBloom(decide, owner)) return choice;
        if (PlanBloom(decide, place: false))
        {
            bloomSkips.Remove(guid);
            return taken ? choice : CombatDataManager.Instance?.GetActiveSkillData(LifebloomRules.SkillKey) ?? choice;
        }
        if (!taken) return choice;
        var instead = GroupAiLedArea.NextFree(decide, slots, LifebloomRules.SkillKey) ?? CombatDataManager.Instance?.GetActiveSkillData(decide._skillReader.GetBasicAttackSkill());
        if (instead == null) return choice;
        if (!bloomSkips.TryGetValue(guid, out var last) || last != instead.Key)
        {
            bloomSkips[guid] = instead.Key;
            Log(GroupAiBloomRules.SkipLine(guid, instead.Key, Lifebloom.ChargesOf(CoreGame.GuidOf(owner)), Tick()));
        }
        return instead;
    }

    // The game's own questions for Lifebloom's slot, all but the one for a unit in reach.
    private static bool GameTakesBloom(DecidePlayerCombatBehaviour decide, UnitEntity owner)
        => CoreGame.Component<EntityInfoComponent>(owner.Cast<IEntity>())?.IsBehaviourOption(BehaviourOption.AutoAttack) == true
            && GroupAiSituation.NativeStateOf(decide, owner, LifebloomRules.SkillKey) == "free"
            && GroupAiRoles.Sheet(LifebloomRules.SkillKey) is { } data && !decide.IsEnergyCondition(data);

    // True with the target planned for the target step (NativeOffGcdTarget). Only somebody in the exact range counts: no step for it.
    internal static bool PlanBloom(DecidePlayerCombatBehaviour decide, bool place)
    {
        var s = GroupAiSituation.Build(decide, withSlots: false);
        var range = GroupAiChase.SkillRange(s.Owner, LifebloomRules.SkillKey);
        var figures = new List<GroupAiSituation.Figure>();
        var marks = new List<GroupAiBloomRules.Mark>();
        foreach (var figure in Party(s)) Add(figure, false);
        foreach (var summon in DelversSummons.SummonsOf(s.Guid))
            if (summon?.TryCast<UnitEntity>() is { IsDead: false } unit) Add(GroupAiSituation.FigureOf(s.InMap, unit, s.Self.Position), true);
        var charges = Lifebloom.ChargesOf(CoreGame.GuidOf(s.Owner));
        var emergency = false;
        var pick = place ? GroupAiBloomRules.Place(marks, charges) : GroupAiBloomRules.Auto(marks, charges, TankHealer(s), out emergency);
        if (pick < 0) return false;
        var target = figures[pick];
        var rule = place ? "place-lifebloom" : emergency ? "auto-emergency-lifebloom" : "auto-lifebloom";
        Lifebloom.BuffOn(CoreGame.GuidOf(target.Unit), out var stacks, out var secondsLeft);
        lifeblooms++;
        Log(GroupAiRules.LifebloomLine(s.Guid, target.Guid, stacks, secondsLeft, charges, rule));
        pending[s.Guid] = NewChoice(LifebloomRules.SkillKey, target.Unit.Cast<IEntity>(), rule);
        return true;

        void Add(GroupAiSituation.Figure figure, bool summon)
        {
            if (figure.Guid != s.Guid && !GroupAiRules.InRangeExact(figure.Distance, range)) return;
            figures.Add(figure);
            marks.Add(new GroupAiBloomRules.Mark
            {
                Share = figure.Share,
                Low = summon ? figure.Share : GroupAiLow.Share(figure.Unit, figure.Share, LowLine.Emergency),
                Self = figure.Guid == s.Guid,
                Lying = !summon && GroupAiFormation.Lying(figure.Unit),
                Summon = summon,
                Full = FullStacks(figure),
                Tank = !summon && GroupAiRoles.ChosenOf(figure.Guid) == TacticalRole.Tank,
                Critical = !summon && IsCritical(figure)
            });
        }
    }

    // All of Lifebloom's stacks with time left: one more would add nothing.
    private static bool FullStacks(GroupAiSituation.Figure figure)
        => Lifebloom.BuffOn(CoreGame.GuidOf(figure.Unit), out var stacks, out var secondsLeft)
            && stacks >= LifebloomRules.MaxStacks && secondsLeft > LifebloomRules.RefreshBurstBelow;
}
