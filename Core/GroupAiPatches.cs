using HarmonyLib;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using DecidePlayerCombatBehaviour = global::Refactor.Task.DecidePlayerCombatBehaviour;
using TaskBase = global::Refactor.Task.Task_Base;
using TaskSystem = global::Refactor.Tick.TaskSystem;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using DecidePlayerCombatBehaviour = Il2CppRefactor.Task.DecidePlayerCombatBehaviour;
using TaskBase = Il2CppRefactor.Task.Task_Base;
using TaskSystem = Il2CppRefactor.Tick.TaskSystem;
#endif

namespace DungeonSettlersDelvers.Core;

// The game's combat decision of a party member, in two steps: the skill, then its target. With the
// group AI on (GroupAiSettings), Core's choice replaces the game's for party members on auto attack
// (GroupAiGate). Each hook logs once that it fired; failures are logged (capped) and the game's
// choice stays. Arguments bound by name.

// The skill: a member the player steers keeps the game's choice (GroupAiPlayerHand). Then a dodge out of a marked zone. Without an
// enemy nearby the game decides. During the global cooldown only a healer may still place Lifebloom (off the cooldown), and a member
// use the skill that is ready early (EarlySkills).
[HarmonyPatch(typeof(DecidePlayerCombatBehaviour), "DecideSkill")]
internal static class GroupAiDecideSkillPatch
{
    private static bool hookSeen;

    private static void Postfix(DecidePlayerCombatBehaviour __instance, ref ActiveSkill_Base __result)
    {
        if (!hookSeen)
        {
            hookSeen = true;
            DelversHost.Info("CORE_AI_HOOK name=DecideSkill fired=1");
        }
        // A member the player steers comes before everything below.
        try
        {
            if (GroupAiPlayerHand.TakesSkill(__instance, ref __result)) return;
            if (GroupAiFormationRules.CountsAsChoice(GroupAiSettings.Enabled, __instance._skillReader?.HasGlobalCooldown() == true))
                GroupAiStance.NoteDecision(__instance._owner);
        }
        catch (Exception ex)
        {
            GroupAiPolicy.Warn("CORE_AI_PLAYER_HAND_FAILED: " + ex.Message);
            return;
        }
        if (!GroupAiSettings.Enabled)
        {
            try
            {
                if (GroupAiTacRoles.TryDecide(__instance, __instance._owner, ref __result)) return;
            }
            catch (Exception ex) { GroupAiPolicy.Warn("CORE_AI_TAC_ROLES_FAILED: " + ex.Message); }
            try
            {
                var owner = __instance._owner;
                var priority = owner != null && owner.Faction == FactionType.Player ? GroupAiPriority.Pick(__instance, owner) : null;
                if (priority != null)
                {
                    __result = priority;
                    return;
                }
            }
            catch (Exception ex) { GroupAiPolicy.Warn("CORE_AI_PRIORITY_FAILED: " + ex.Message); }
            var advised = false;
            try { advised = TankAdvice.UnderTac(__instance, ref __result); }
            catch (Exception ex) { GroupAiPolicy.Warn("CORE_AI_TANK_ADVICE_FAILED: " + ex.Message); }
            // Lifebloom goes to somebody hurt enough or gives way to the skills after it.
            try { if (!advised) __result = GroupAiBuildings.Castable(__instance, GroupAiPolicy.AutoBloom(__instance, __result)); }
            catch (Exception ex) { GroupAiPolicy.Warn("CORE_LIFEBLOOM_AUTO_FAILED: " + ex.Message); }
            try { if (!advised) GroupAiTacRoles.DropTankSkill(__instance, ref __result); }
            catch (Exception ex) { GroupAiPolicy.Warn("CORE_AI_TAC_ROLE_SKIP_FAILED: " + ex.Message); }
            try { GroupAiPolicy.NoteNativeLifebloom(__instance, __result); }
            catch (Exception ex) { GroupAiPolicy.Warn("CORE_AI_NATIVE_PROBE_FAILED: " + ex.Message); }
            try
            {
                var bloom = GroupAiPolicy.NativeLifebloomOffGcd(__instance);
                if (bloom != null) __result = bloom;
                else if (EarlySkills.Choose(__instance) is { } early) __result = early;
            }
            catch (Exception ex) { GroupAiPolicy.Warn("CORE_LIFEBLOOM_OGCD_FAILED: " + ex.Message); }
            return;
        }
        var watched = false;
        GroupAiEmptyMove.Clear();
        try
        {
            var owner = __instance._owner;
            if (owner == null || owner.Faction != FactionType.Player) return;
            var guid = owner.Guid.ToString();
            if (GroupAiExcluded.Has(guid)) return;
            watched = true;
            if (GroupAiGate.Open(__instance) && GroupAiPolicy.TryDodge(__instance))
            {
                GroupAiPolicy.Forget(guid);
                GroupAiRockWatch.Ended(guid, GroupAiRockLogRules.Dodge);
                GroupAiEmptyMove.Mark(__instance, "dodge");
                return;
            }
            if (GroupAiMoveWatch.Holds(owner, count: true))
            {
                GroupAiPolicy.Forget(guid);
                GroupAiBandageUse.NoteGate(owner, "held");
                GroupAiRockWatch.Ended(guid, GroupAiRockLogRules.Held);
                GroupAiEmptyMove.Mark(__instance, "held");
                return;
            }
            var noEnemy = !GroupAiNearestEnemy.Any(owner, __instance._inMapData);
            if (noEnemy) GroupAiRockWatch.Ended(guid, GroupAiRockLogRules.NoEnemy);
            // The game names only an enemy near the member or in its room. A begun rock is struck on while one fights elsewhere.
            if (noEnemy && GroupAiRocks.GoesOn(owner) && GroupAiBuildings.RockSkill(__instance) is { } onRock)
            {
                GroupAiPolicy.Forget(guid);
                __result = GroupAiPolicy.SecondHealFirst(__instance) ?? onRock;
                return;
            }
            if (noEnemy)
            {
                GroupAiFocus.EndFight(guid);
                GroupAiRocks.Over(guid);
            }
            if (!GroupAiGate.Open(__instance) || noEnemy)
            {
                GroupAiPolicy.Forget(guid);
                GroupAiSeedStay.EndWait(guid);
                GroupAiBandageUse.NoteGate(owner, noEnemy ? "noenemy" : "gate");
                if (!noEnemy) GroupAiRockWatch.Ended(guid, GroupAiRockLogRules.Gate);
                __result = GroupAiLedArea.Choose(__instance, __result);
                return;
            }
            if (__instance._skillReader.HasGlobalCooldown() && Guid.TryParse(guid, out var woundGuid) && Wounds.Stage(woundGuid) >= WoundRules.Stage.Heavy
                && GroupAiBandageUse.TryUse(GroupAiSituation.Build(__instance, withSlots: true)))
            {
                GroupAiPolicy.Forget(guid);
                GroupAiEmptyMove.Mark(__instance, "bandage");
                return;
            }
            if (__instance._skillReader.HasGlobalCooldown())
            {
                GroupAiPolicy.Forget(guid);
                TankAdvice.LookDuringCooldown(__instance);
                GroupAiRockWatch.Ended(guid, GroupAiRockLogRules.Cooldown);
                if (GroupAiRoles.Known(guid) is GroupAiRole role && role != GroupAiRole.Heal)
                {
                    if (GroupAiPolicy.SecondHealFirst(__instance) is { } heal)
                    {
                        __result = heal;
                        return;
                    }
                    if (GroupAiSeedStay.WalksInCooldown(__instance)) return;
                    if (GroupAiRocks.StrikeInCooldown(__instance) is { } atRock)
                    {
                        __result = atRock;
                        return;
                    }
                    if (EarlySkills.Choose(__instance) is { } early)
                    {
                        __result = early;
                        return;
                    }
                    GroupAiBandageUse.NoteGate(owner, "gcd");
                    return;
                }
                var cooling = GroupAiSituation.Build(__instance, withSlots: true);
                var offGcd = GroupAiPolicy.DecideOffGcd(cooling);
                if (offGcd != null)
                {
                    var bloom = CombatDataManager.Instance?.GetActiveSkillData(offGcd.Skill);
                    if (bloom != null) __result = bloom;
                }
                else if (!GroupAiSeedStay.WalksInCooldown(__instance, cooling) && EarlySkills.Choose(__instance) is { } early) __result = early;
                return;
            }
            var situation = GroupAiSituation.Build(__instance, withSlots: true);
            GroupAiChase.MarkRefused(situation);
            GroupAiRockWatch.Ended(guid, GroupAiRockLogRules.First);
            if (GroupAiSeedStay.TryWalk(situation))
            {
                GroupAiPolicy.Forget(guid);
                GroupAiEmptyMove.Mark(__instance, "seed-stay");
                return;
            }
            // With somebody to heal first the step back waits for the choice below (GroupAiHealFirst).
            var ruleBefore = GroupAiPolicy.LastRule(guid);
            GroupAiHealFirst.Begin(guid);
            if (GroupAiStance.TryMove(situation, ruleBefore))
            {
                GroupAiPolicy.Forget(guid);
                GroupAiEmptyMove.Mark(__instance, "stance");
                return;
            }
            GroupAiRocks.Look(situation);
            if (GroupAiBuildings.Goal(owner) == null && GroupAiRangedReach.TryMove(situation))
            {
                GroupAiPolicy.Forget(guid);
                GroupAiEmptyMove.Mark(__instance, "reach");
                return;
            }
            if (GroupAiBandageUse.TryUse(situation))
            {
                GroupAiPolicy.Forget(guid);
                GroupAiEmptyMove.Mark(__instance, "bandage");
                return;
            }
            // A damage dealer at a building strikes it with the basic attack alone, no place and no rule of its own; a tank and a healer go on
            // with their tasks and take the building for their damage (GroupAiPolicy.Damage).
            if (GroupAiBuildings.TakesSkill(situation) is { } strike)
            {
                GroupAiPolicy.Forget(guid);
                __result = GroupAiPolicy.SecondHealFirst(__instance, situation) ?? strike;
                return;
            }
            var first = GroupAiPolicy.RoleFirst(situation, out var gathers);
            if (gathers)
            {
                GroupAiPolicy.Forget(guid);
                GroupAiEmptyMove.Mark(__instance, "role-move");
                return;
            }
            if (first != null)
            {
                if (GroupAiHealFirst.StepsBack(situation, first.Skill, ruleBefore, GroupAiRoles.PlayerOf(guid) == TacticalRole.Support))
                {
                    GroupAiPolicy.Forget(guid);
                    GroupAiEmptyMove.Mark(__instance, "stance");
                    return;
                }
                var skill = CombatDataManager.Instance?.GetActiveSkillData(first.Skill);
                if (skill != null)
                {
                    __result = skill;
                    return;
                }
                GroupAiPolicy.Forget(guid);
            }
            var priority = GroupAiPriority.Pick(__instance, owner, situation.Role == GroupAiRole.Heal && GroupAiStance.AllyInEmergency(situation),
                situation.Role == GroupAiRole.Heal ? situation : null);
            if (GroupAiPolicy.SeedOrdered)
            {
                GroupAiPolicy.Forget(guid);
                GroupAiEmptyMove.Mark(__instance, "seed-cell");
                return;
            }
            if (priority != null)
            {
                if (GroupAiHealFirst.StepsBack(situation, priority.Key, ruleBefore))
                {
                    GroupAiPolicy.Forget(guid);
                    GroupAiEmptyMove.Mark(__instance, "stance");
                    return;
                }
                if (!GroupAiPolicy.PlacePlanned || priority.Key != GroupAiHealerSeedRules.SeedSkill) GroupAiPolicy.Forget(guid);
                __result = priority;
                return;
            }
            GroupAiPriority.MarkOutOfReach(situation);
            var choice = GroupAiPolicy.Decide(situation);
            if (GroupAiPolicy.SeedOrdered)
            {
                GroupAiEmptyMove.Mark(__instance, "seed-cell");
                return;
            }
            var key = choice.Skill.Length > 0 ? choice.Skill : situation.BasicAttack;
            if (GroupAiHealFirst.StepsBack(situation, key, ruleBefore))
            {
                GroupAiPolicy.Forget(guid);
                GroupAiEmptyMove.Mark(__instance, "stance");
                return;
            }
            if (key.Length != 0)
            {
                var skill = CombatDataManager.Instance?.GetActiveSkillData(key);
                if (skill != null) __result = skill;
            }
        }
        catch (Exception ex)
        {
            GroupAiPolicy.Warn("CORE_AI_DECIDE_FAILED: " + ex);
        }
        finally
        {
            if (watched)
            {
                try
                {
                    GroupAiPolicy.NoteShieldUp(__instance, __result);
                }
                catch (Exception ex)
                {
                    GroupAiPolicy.Warn("CORE_AI_SHIELDUP_NOTE_FAILED: " + ex.Message);
                }
            }
        }
    }
}

// The target of the chosen skill: the one Core planned with it, or the game's choice redirected to
// an add next to the boss (GroupAiPolicy.Target).
[HarmonyPatch(typeof(DecidePlayerCombatBehaviour), "DecideTarget")]
internal static class GroupAiDecideTargetPatch
{
    private static bool hookSeen;

    private static void Postfix(DecidePlayerCombatBehaviour __instance, ActiveSkill_Base skill, ref IEntity __result)
    {
        if (!hookSeen)
        {
            hookSeen = true;
            DelversHost.Info("CORE_AI_HOOK name=DecideTarget fired=1");
        }
        var game = __result;
        Choose(__instance, skill, ref __result);
        // Whatever chose above, a skill the member casts on itself is never turned away from it.
        try { if (__result != null && GroupAiRoles.OnItself(skill?.Key) && __result.Guid != __instance._owner?.Guid) __result = game; }
        catch (Exception ex) { GroupAiPolicy.Warn("CORE_AI_SELF_TARGET_FAILED: " + ex.Message); }
        // Nor does a skill that puts up a building go to the cell of another one.
        try { if (GroupAiBuildings.Refuses(skill, __result) && GroupAiBuildings.Turns(__instance._owner)) __result = GroupAiBuildings.Instead(__instance, skill); }
        catch (Exception ex) { GroupAiPolicy.Warn("CORE_AI_BUILDING_ROOM_FAILED: " + ex.Message); }
    }

    private static void Choose(DecidePlayerCombatBehaviour __instance, ActiveSkill_Base skill, ref IEntity __result)
    {
        try
        {
            if (GroupAiPlayerHand.TakesTarget(__instance, skill, ref __result))
            {
                if (skill?.Key == LifebloomRules.SkillKey) return;
                // Just sent to its cell in the fight: it takes an enemy it reaches from there at once.
                if (GroupAiHandPlace.StrikesBeside(__instance._owner) && GroupAiHandPlace.Turns(__instance._owner, __result, skill) is { } beside) __result = beside;
                else if (GroupAiHandPlace.Holds(__instance._owner) && GroupAiFormation.Retarget(__instance._owner, skill, __result, __instance._inMapData) is { } near) __result = near;
                return;
            }
        }
        catch (Exception ex)
        {
            GroupAiPolicy.Warn("CORE_AI_PLAYER_HAND_TARGET_FAILED: " + ex.Message);
            return;
        }
        if (!GroupAiSettings.Enabled)
        {
            try
            {
                var planned = __instance._owner == null ? null : GroupAiPolicy.NativeOffGcdTarget(__instance._owner.Guid.ToString(), skill);
                if (planned != null)
                {
                    __result = planned;
                    return;
                }
            }
            catch (Exception ex) { GroupAiPolicy.Warn("CORE_LIFEBLOOM_OGCD_TARGET_FAILED: " + ex.Message); }
            var byRole = __instance._owner != null && GroupAiPolicy.Plans(__instance._owner.Guid.ToString(), skill);
            try
            {
                var planned = GroupAiTacRoles.Target(__instance, skill, __result);
                if (planned != null) __result = planned;
            }
            catch (Exception ex) { GroupAiPolicy.Warn("CORE_AI_TAC_ROLES_TARGET_FAILED: " + ex.Message); }
            // The building or the enemy the player ordered it at comes last, else the rock it goes for by itself.
            try { if (!GroupAiEmptyMove.Marked(__instance) && (GroupAiBuildings.Ordered(__instance, skill, byRole) ?? GroupAiBuildings.Rock(__instance._owner, skill)) is { } goal) __result = goal; }
            catch (Exception ex) { GroupAiPolicy.Warn("CORE_AI_ROCK_TARGET_FAILED: " + ex.Message); }
            return;
        }
        try
        {
            var owner = __instance._owner;
            if (GroupAiEmptyMove.Marked(__instance)) return;
            if (owner != null && owner.Faction == FactionType.Player && !GroupAiExcluded.Has(owner.Guid.ToString()) && GroupAiGate.Open(__instance))
            {
                var s = GroupAiPolicy.SituationFor(__instance);
                var target = GroupAiPolicy.Target(s, skill, __result);
                // None: the game wanted the healing touch for a summon of somebody else and nobody in reach is hurt. It ends the task then.
                __result = target;
                __result = GroupAiPolicy.FromItsPlace(s, skill, __result, __instance._inMapData);
                // A tank at the attacker it stepped in to strikes that one (GroupAiRoleMoves).
                var own = GroupAiRoleMoves.AtItsFoe(__instance, skill, __result);
                if (own != null) __result = own;
                // Last, so no choice above leads through a running area of the own side.
                var outside = GroupAiZoneLock.RetargetFromOwn(owner, skill, __result, __instance._inMapData);
                if (outside != null) __result = outside;
                // Nor does a skill that carries the member along land in one because of another target.
                if (target != null && GroupAiPolicy.LandsInOwnZone(s, skill?.Key, __result) && !GroupAiPolicy.LandsInOwnZone(s, skill?.Key, target)) __result = target;
                // The building the member strikes comes after all of these: the player's order leads there.
                if (!GroupAiPolicy.KeepsSeed(owner, skill) && GroupAiBuildings.Target(owner, skill) is { } building) __result = building;
                GroupAiFightStart.NoteTarget(owner, __result);
                GroupAiChase.NoteChoice(owner, skill, __result);
            }
        }
        catch (Exception ex)
        {
            GroupAiPolicy.Warn("CORE_AI_TARGET_FAILED: " + ex);
        }
    }
}

// A player's direct order on a party unit: the game's input event calls TaskSystem.DirectOrder. The prefix replaces
// nothing of the game's: it ends Core's own open move order of the unit and notes an attack order for the move step
// (GroupAiChase.NoteOrder). Core's own orders pass here too and are excluded by their task (GroupAiMoveWatch.TakeOwnTask and the
// others). GroupAiStance then keeps the AI and the formation quiet for 3 s. Without both the order is only noted (GroupAiStance.CoreSteers).
// An order of Core that was sent before the player's and comes after it is not passed on: the game would carry it out instead of the
// player's (OwnTasks.Displace).
[HarmonyPatch(typeof(TaskSystem), nameof(TaskSystem.DirectOrder))]
internal static class GroupAiDirectOrderPatch
{
    private static bool hookSeen;

    private static bool Prefix(TaskSystem __instance, IEntity target, TaskBase task)
    {
        if (target == null || task == null) return true;
        try
        {
            var unit = target.TryCast<UnitEntity>();
            if (unit == null || unit.Faction != FactionType.Player) return true;
            var guid = unit.Guid.ToString();
            if (GroupAiMoveWatch.TakeOwnTask(task.Pointer, out var displaced) || GroupAiBandageUse.TakeOwnTask(task.Pointer, out displaced)
                || GroupAiSummonCast.TakeOwnTask(task.Pointer, out displaced))
            {
                if (displaced) GroupAiPolicy.Log($"CORE_AI_ORDER_DISPLACED unit={guid} task={task.GetIl2CppType().Name} tick={CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0}");
                return !displaced;
            }
            if (!hookSeen)
            {
                hookSeen = true;
                DelversHost.Info("CORE_AI_HOOK name=DirectOrder fired=1");
            }
            if (!GroupAiStunnedOrder.NoteTask(__instance, unit, task)) return true;
            GroupAiPlayerOrder.Take(unit, task, GroupAiOrderSource.Take(task.Pointer));
        }
        catch (Exception ex) { GroupAiPolicy.Warn("CORE_AI_ORDER_FAILED: " + ex.Message); }
        return true;
    }
}
