using System.Globalization;
using UnityEngine;

namespace DungeonSettlersDelvers.Core;

internal static partial class GroupAiBandits
{
    internal const int KiteDistance = 3;

    internal const float SelfHealShare = 0.6f;

    private static double healBelow = GroupAiRules.HealerHealBelowDefault;

    internal const string LifebloomSkill = BanditKitKeys.Lifebloom;
    internal const double LifebloomRefreshBelow = 3.0;
    internal const int LifebloomMaxStacks = 3;

    private static bool LifebloomUseful(Figure target)
    {
        try
        {
            if (!Lifebloom.BuffOn(CoreGame.GuidOf(target.Unit), out var stacks, out var secondsLeft)) return true;
            return stacks < LifebloomMaxStacks || secondsLeft <= LifebloomRefreshBelow;
        }
        catch (Exception)
        {
            return true;
        }
    }

    private static Figure LowestOnLine(Situation s, LowLine line, out float share)
    {
        Figure lowest = null;
        share = float.MaxValue;
        var best = float.MaxValue;
        var meleeFirst = TraitsOf(s).HealsMeleeFirst;
        foreach (var ally in s.Allies)
        {
            var other = GroupAiLow.Share(ally.Unit, ally.Share, line);
            var biased = CoreSettings.BanditsVary ? other + BanditTraitRules.TieBias(meleeFirst, KitOf(ally.Unit) is Kit.Blade or Kit.Guard) : other;
            if (biased >= best) continue;
            lowest = ally;
            share = other;
            best = biased;
        }
        var self = GroupAiLow.Share(s.Self.Unit, s.Self.Share, line);
        if (lowest != null && self >= share) return lowest;
        share = self;
        return s.Self;
    }

    private static int KiteOf(Situation s) => KiteDistance + TraitsOf(s).KiteDelta;

    private static Choice Healer(Situation s)
    {
        var test = TestSeed(s);
        if (test != null) return test;
        var arrival = HealAtPathEnd(s);
        if (arrival != null) return arrival;
        var formation = Formation(s);
        if (formation != null) return formation;
        var closest = s.ClosestHostile;
        var near = closest != null && GroupAiRules.HealerKitesFirst(closest.Distance, KiteOf(s));
        var first = near ? Kite(s) : Prebloom(s);
        var chosen = first ?? (near ? Prebloom(s) : Kite(s));
        if (chosen != null)
        {
            Lifebloom.BuffOn(CoreGame.GuidOf(s.Self.Unit), out var stacks, out _);
            Log(GroupAiRules.HealerOrderLine(s.Guid, near, closest?.Distance ?? -1, s.HealerAttacker != null, chosen.Rule, stacks, Tick()));
            return chosen;
        }
        var lowest = LowestOnLine(s, LowLine.Emergency, out var lowestShare);
        var burst = HealerSeedUpgrade(s, burstOnly: true);
        if (burst != null) return burst;
        if (lowestShare < EmergencyShare)
        {
            var emergency = SingleAlly(s, LifebloomSkill, lowest, "healer-emergency-lifebloom", withRange: true, exact: true);
            if (emergency != null) return emergency;
        }
        if (GroupAiRules.HealerHeals(lowest.Share, healBelow))
        {
            var heal = SingleAlly(s, LifebloomSkill, lowest, "healer-lifebloom", withRange: true, exact: true);
            if (heal != null) return heal;
            var touch = lowest == s.Self ? null : SingleAlly(s, WeakBanditKitKeys.HealingTouch, lowest, "healer-touch", withRange: true, exact: true);
            if (touch != null) return touch;
        }
        var seedUpgrade = HealerSeedUpgrade(s);
        if (seedUpgrade != null) return seedUpgrade;
        var seed = HealerSeed(s);
        if (seed != null) return seed;
        var path = HealPathMove(s, lowest, closest);
        if (path != null) return path;
        if (s.FinishReason != null && s.Downed != null && s.FinishReason != "always")
        {
            var allyBelow = GroupAiRules.HealerHeals(lowest.Share, healBelow);
            var mayFinish = GroupAiRules.HealerMayFinish(s.FinishReason == "all-down", false, allyBelow, SupportMove(s, closest, execute: false) != null);
            if (!mayFinish)
            {
                s.Hostiles.RemoveAll(s.Downed.Contains);
                closest = s.ClosestHostile;
            }
        }
        if (closest != null && closest.Distance <= 1) return Guarded(s, closest);
        var basic = SafeBasic(s, closest);
        if (basic != null) return basic;
        var support = SupportMove(s, closest, execute: true);
        if (support != null) return support;
        if (closest != null && (s.HealerAttacker != null || closest.Distance <= KiteDistance)) return Guarded(s, closest);
        return Hold();
    }

    private static Choice SafeBasic(Situation s, Figure closest)
    {
        if (closest == null || !GroupAiRules.HealerBasicSafe(closest.Distance)) return null;
        var range = s.Find(s.BasicAttack)?.Data?.Range ?? 5;
        var ordered = new List<(string Guid, int Distance)>();
        if (s.Taunter != null)
            ordered.Add((s.Taunter.Guid, s.Taunter.Distance));
        else
        {
            if (s.HealerAttacker != null) ordered.Add((s.HealerAttacker.Guid, s.HealerAttacker.Distance));
            var focus = s.Focus != null ? s.Hostiles.Find(h => h.Guid == s.Focus.Guid.ToString()) : null;
            if (focus != null) ordered.Add((focus.Guid, focus.Distance));
            ordered.Add((closest.Guid, closest.Distance));
        }
        var pick = GroupAiRules.HealerBasicPick(ordered, (int)range);
        var target = pick != null ? s.Hostiles.Find(h => h.Guid == pick) : null;
        if (target == null) return null;
        return NewChoice("", target.Unit.Cast<IEntity>(), "healer-basic-safe");
    }

    private static Choice Guarded(Situation s, Figure closest)
    {
        var taunted = s.Taunter != null;
        if (closest != null && closest.Distance <= 1)
        {
            var escape = !taunted && !GroupAiMoveWatch.IsHeld(s.Unit) && GroupAiReachRules.KiteAllowed(s.Hostiles.Count - DownedAmongHostiles(s)) ? KiteTile(s, closest) : null;
            var action = GroupAiRules.GuardedAction(taunted, taunted && closest.Guid == s.Taunter.Guid, escape.HasValue);
            if (action == "run" && GroupAiBanditMoves.TryOrder(s.Unit, escape.Value, "kite", s.InMap))
            {
                kiteSince[s.Guid] = GameClock.Now;
                return NewChoice("", null, "healer-escape");
            }
            if (action == "run") action = "basic";
            if (action == "basic")
            {
                return NewChoice("", closest.Unit.Cast<IEntity>(), "healer-guarded");
            }
        }
        var bloom = s.Find(LifebloomSkill);
        if (bloom != null && bloom.Free && s.Self.Share < SelfHealShare && LifebloomUseful(s.Self))
        {
            return NewChoice(bloom.Key, s.Self.Unit.Cast<IEntity>(), "healer-guarded-bloom");
        }
        return Hold();
    }

    private static Choice Hold() => NewChoice("", null, GroupAiRules.HoldRule);

    private static Choice Prebloom(Situation s)
    {
        if (!ProtectHealer || s.HealerAttacker == null) return null;
        if (!GroupAiRules.HealerHeals(s.Self.Share, healBelow)) return null;
        if (!GroupAiRules.SelfBloomAllowed(s.ClosestHostile?.Distance ?? int.MaxValue, KiteDistance)) return null;
        var bloom = s.Find(LifebloomSkill);
        if (bloom == null || !bloom.Free) return null;
        Lifebloom.BuffOn(CoreGame.GuidOf(s.Self.Unit), out var stacks, out _);
        if (!GroupAiRules.PrebloomAllowed(stacks)) return null;
        return NewChoice(bloom.Key, s.Self.Unit.Cast<IEntity>(), "healer-prebloom");
    }

    private static Choice SingleAlly(Situation s, string key, Figure ally, string rule, bool withRange, bool exact = false)
    {
        var slot = s.Find(key);
        if (slot == null || slot.Data == null || !slot.Free || ally == null) return null;
        if (withRange && (exact ? ally.Distance > slot.Data.Range : !GroupAiRules.InRange(ally.Distance, slot.Data.Range))) return null;
        if (key == LifebloomSkill && !LifebloomUseful(ally)) return null;
        Log(string.Format(CultureInfo.InvariantCulture, "CORE_AI_BANDIT_HEAL unit={0} skill={1} target={2} share={3:0.00} rule={4}",
            s.Guid, GroupAiRules.Short(key), ally.Guid == s.Guid ? "self" : ally.Guid, ally.Share, rule));
        return NewChoice(key, ally.Unit.Cast<IEntity>(), rule);
    }
}
