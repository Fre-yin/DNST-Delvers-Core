namespace DungeonSettlersDelvers.Core;

internal static class LifebloomSlotCooldown
{
    private const int PaintTicks = 6;
    private const int RescanTicks = 30;
    private const int ProbeCap = 10;
    private static int paintTicks;
    private static int rescanTicks = RescanTicks;
    private static int probes;
    private static int failures;
    private static readonly List<SkillSlotUI> slots = new();
    private static readonly HashSet<IntPtr> drawn = new();
    private static readonly Dictionary<Guid, string> logged = new();
    // Slots whose cooldown image Core turned, with the game's direction and shade to give back.
    private static readonly Dictionary<IntPtr, (SkillSlotUI Slot, bool GameClockwise, float GameAlpha)> turned = new();

    internal static void Reset()
    {
        GiveBack(all: true);
        slots.Clear();
        drawn.Clear();
        logged.Clear();
        paintTicks = 0;
        rescanTicks = RescanTicks;
        probes = 0;
    }

    internal static void OnGameTick()
    {
        if (!Lifebloom.Active) return;
        if (++rescanTicks >= RescanTicks)
        {
            rescanTicks = 0;
            Rescan();
        }
        if (slots.Count == 0 || ++paintTicks < PaintTicks) return;
        paintTicks = 0;
        foreach (var slot in slots) Paint(slot);
    }

    internal static bool Selected(Guid unit)
    {
        try
        {
            foreach (var slot in UnityEngine.Object.FindObjectsOfType<SkillSlotUI>())
                if (slot != null && CoreGame.GuidOf(slot._owner?.TryCast<UnitEntity>()) == unit) return true;
        }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_LIFEBLOOM_CD_FAILED: " + ex.Message);
        }
        return false;
    }

    // Right after the game's bar refreshed one slot (QuickSlotUI.RefreshSkillSlotUI).
    internal static void AfterBarRefresh(QuickSlotUI bar, int index)
    {
        var bars = bar?._skillSlots;
        if (!Lifebloom.Active || bars == null || index < 0 || index >= bars.Count) return;
        Paint(bars[index]);
    }

    internal static void AfterGameRefresh(SkillSlotUI slot)
    {
        if (!Lifebloom.Active || slot == null || slot._key != LifebloomRules.SkillKey) return;
        Paint(slot);
    }

    internal static void Probe(SkillSlotUI slot, float cooldown, float duration)
    {
        if (!CoreProbes.OneShot) return;
        if (probes >= ProbeCap || slot == null || cooldown <= 0f || slot._key == LifebloomRules.SkillKey) return;
        try
        {
            probes++;
            DelversHost.Info(LifebloomSlotCooldownRules.ProbeLine(slot._key, cooldown, duration, slot._imgCooldown?.fillAmount ?? -1f,
                slot._imgSkillduration?.fillAmount ?? -1f, slot._imgSkillDurationBar?.fillAmount ?? -1f));
        }
        catch (Exception ex)
        {
            probes = ProbeCap;
            DelversHost.Warning("CORE_LIFEBLOOM_CD_PROBE_FAILED: " + ex.Message);
        }
    }

    private static void Rescan()
    {
        try
        {
            slots.Clear();
            foreach (var slot in UnityEngine.Object.FindObjectsOfType<SkillSlotUI>())
                if (slot != null && slot._key == LifebloomRules.SkillKey && slot._owner != null) slots.Add(slot);
            drawn.RemoveWhere(pointer => !slots.Exists(s => s.Pointer == pointer));
            GiveBack(all: false);
        }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_LIFEBLOOM_CD_FAILED: " + ex.Message);
        }
    }

    private static void Paint(SkillSlotUI slot)
    {
        try
        {
            if (slot == null || slot._key != LifebloomRules.SkillKey) return;
            var unit = slot._owner?.TryCast<UnitEntity>();
            if (unit == null) return;
            Turn(slot);
            var guid = CoreGame.GuidOf(unit);
            var state = Lifebloom.ChargeState(guid, out var now);
            var (mode, fill, seconds) = LifebloomSlotCooldownRules.Show(state.Count, state.NextAt, now, state.Cooldown);
            Shade(slot, mode);
            if (mode == "ours")
            {
                ShowSeconds(slot);
                slot.SetCooldown(seconds);
                if (slot._imgCooldown != null) slot._imgCooldown.fillAmount = fill;
                drawn.Add(slot.Pointer);
            }
            else if (mode == "none" && (drawn.Remove(slot.Pointer) || slot._imgCooldown?.fillAmount > 0f))
            {
                if (slot._imgCooldown != null) slot._imgCooldown.fillAmount = 0f;
                // The game's own way to clear: no text, frame off; the text object stays on for the next countdown.
                slot.SetCooldown(0f);
            }
            else if (mode == "game")
            {
                ShowSeconds(slot);
                if (slot._imgCooldown != null) slot._imgCooldown.fillAmount = fill;
                drawn.Remove(slot.Pointer);
            }
            var line = mode + "|" + state.Count;
            if (!logged.TryGetValue(guid, out var last) || last != line)
            {
                logged[guid] = line;
                DelversHost.Info(LifebloomSlotCooldownRules.ShowLine(guid, state.Count, mode, seconds, slots.Count));
            }
        }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_LIFEBLOOM_CD_FAILED: " + ex.Message);
        }
    }

    // Right after the game set a slot's skill: a slot Core turned that now shows another skill gets the game's direction back.
    internal static void AfterSlotSet(SkillSlotUI slot)
    {
        if (slot == null || slot._key == LifebloomRules.SkillKey || !turned.TryGetValue(slot.Pointer, out var entry)) return;
        Restore(slot.Pointer, entry);
    }

    private static void Turn(SkillSlotUI slot)
    {
        var image = slot._imgCooldown;
        if (image == null || turned.ContainsKey(slot.Pointer)) return;
        var game = image.fillClockwise;
        turned[slot.Pointer] = (slot, game, image.color.a);
        image.fillClockwise = LifebloomSlotCooldownRules.SlotClockwise(game);
    }

    private static void ShowSeconds(SkillSlotUI slot)
    {
        var text = slot._txtCooldown?.gameObject;
        if (text != null && !text.activeSelf) text.SetActive(true);
    }

    private static void Shade(SkillSlotUI slot, string mode)
    {
        var image = slot._imgCooldown;
        if (image == null || !turned.TryGetValue(slot.Pointer, out var entry)) return;
        var color = image.color;
        var alpha = LifebloomSlotCooldownRules.SlotAlpha(mode, entry.GameAlpha);
        if (Math.Abs(color.a - alpha) > 0.001f) image.color = new UnityEngine.Color(color.r, color.g, color.b, alpha);
    }

    private static void GiveBack(bool all)
    {
        foreach (var pointer in turned.Keys.ToList())
        {
            var entry = turned[pointer];
            if (!all && slots.Exists(s => s.Pointer == pointer)) continue;
            Restore(pointer, entry);
        }
    }

    private static void Restore(IntPtr pointer, (SkillSlotUI Slot, bool GameClockwise, float GameAlpha) entry)
    {
        turned.Remove(pointer);
        try
        {
            var image = entry.Slot != null ? entry.Slot._imgCooldown : null;
            if (image != null)
            {
                image.fillClockwise = entry.GameClockwise;
                var color = image.color;
                image.color = new UnityEngine.Color(color.r, color.g, color.b, entry.GameAlpha);
            }
        }
        catch (Exception ex)
        {
            // A slot the game destroyed meanwhile has nothing left to give back.
            if (++failures <= 3) DelversHost.Warning("CORE_LIFEBLOOM_CD_FAILED: " + ex.Message);
        }
    }
}
