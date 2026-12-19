using DungeonSettlersDelvers.Core;
using static TestKit;

internal static class SourceRulesSection
{
    internal static void Run()
    {
        TableRules();
        NullableLambdaProbe();
        ItemAmountsNeverNull();
        NativeListIndexerProbe();
        HarmonyBindsByName();
        VfxEntriesHaveOneCaller();
        GlobalCooldownWarningIgnoresCap();
        DiagnosticSwitchRatchet();
    }

    static void GlobalCooldownWarningIgnoresCap()
    {
        SourceFile banditFile = null;
        foreach (var file in SourceTree.Current.Files(SourceFolders.Core))
            if (file.Name == "GroupAiBandits.cs") banditFile = file;
        if (banditFile == null) return;
        var start = banditFile.Code.IndexOf("static void NoteGlobalCooldown(", StringComparison.Ordinal);
        var end = start < 0 ? -1 : banditFile.Code.IndexOf("\n    }", start, StringComparison.Ordinal);
        var body = start < 0 || end < 0 ? "" : banditFile.Code.Substring(start, end - start);
        Check(body.Length > 0 && body.Contains("DelversHost.Warning(", StringComparison.Ordinal) && !body.Contains(" Warn(", StringComparison.Ordinal),
            "bandits: the global cooldown warning goes to the host log directly, past the shared warning cap");
    }

    static void VfxEntriesHaveOneCaller()
    {
        var files = SourceTree.Current.Files(SourceFolders.Core);
        if (files.Count == 0) return;
        var callers = new List<string>();
        foreach (var file in files)
        {
            AddCallers(callers, file, "WoundBodyArt.SeeView(");
            AddCallers(callers, file, "BanditTint.OnVfx(");
        }
        Check(callers.Count == 2 && callers.Contains("WoundBodyArt.SeeView( in CoreVfxPatches.cs") && callers.Contains("BanditTint.OnVfx( in CoreVfxPatches.cs"),
            "VFX entries: WoundBodyArt.SeeView and BanditTint.OnVfx each have one caller, CoreVfxPatches");
    }

    static void AddCallers(List<string> callers, SourceFile file, string call)
    {
        for (var at = file.Code.IndexOf(call, StringComparison.Ordinal); at >= 0; at = file.Code.IndexOf(call, at + call.Length, StringComparison.Ordinal))
            callers.Add(call + " in " + file.Name);
    }

    static void TableRules() => SourceRuleChecks.Run(Check, CoreCondition);

    static bool CoreCondition(SourceRule rule) => rule.Id switch
    {
        "stripped-unity" => BanditBossBarRules.ColourText(1f, 0.5f, 0f, 1f) == "FF8000FF",
        "notice-key" => SourceTree.Current.Context.RegisteredNoticeRows.Contains("(ReviveText.BurialNoticeKey,", StringComparison.Ordinal),
        _ => true
    };

    static void NativeListIndexerProbe()
    {
        const string param = "void Put(Il2CppSystem.Collections.Generic.List<FormationOrder> orders, FormationOrder order)\n{\n";
        Check(SourceRuleReader.HitCount("native-list", param + "    orders[0] = order;\n}\n") == 1
                && SourceRuleReader.HitCount("native-list", param + "    orders[i] = new FormationOrder { Unit = unit, Target = cell };\n}\n") == 1
                && SourceRuleReader.HitCount("native-list", "using Orders = Il2CppSystem.Collections.Generic.List<FormationOrder>;\nvoid Put(Orders list, FormationOrder o)\n{\n    list[1] = o;\n}\n") == 1
                && SourceRuleReader.HitCount("native-list", param + "    var game = orders[i].Target;\n    if (orders[0] == order) return;\n}\n") == 0
                && SourceRuleReader.HitCount("native-list", "var plain = new Il2CppSystem.Collections.Generic.List<int>();\nplain[0] = 1;\n") == 0
                && SourceRuleReader.HitCount("native-list", param + "    move._TargetPosition_k__BackingField = new Vector2Int(cell.X, cell.Y);\n}\n") == 0,
            "native lists of IL2CPP structs: an indexer write is a hit, a read, a plain list and the task's own target are not");
    }

    static void NullableLambdaProbe()
    {
        Check(SourceRuleReader.HitCount("nullable-lambda", "=> rows.SelectMany(row => Problems(row.Key));") == 1
                && SourceRuleReader.HitCount("nullable-lambda", "var d = items.ToDictionary(item => item.Key);") == 1
                && SourceRuleReader.HitCount("nullable-lambda", "Regex.Replace(text, pattern, match => match.Value);") == 1
                && SourceRuleReader.HitCount("nullable-lambda", "var e = new MatchEvaluator(Keep);") == 1
                && SourceRuleReader.HitCount("nullable-lambda", "var any = list.Any(item => item != null);") == 0
                && SourceRuleReader.HitCount("nullable-lambda", "hits.RemoveAll(hit => hit.At > now);") == 0
                && SourceRuleReader.HitCount("nullable-lambda", "foreach (var (key, text) in rows) Use(key, text);") == 0,
            "trap: the lambda rule finds SelectMany, ToDictionary and a MatchEvaluator, and leaves other lambdas and loops alone");
    }

    static void ItemAmountsNeverNull()
    {
        var calls = new[] { ".EndCarry(", ".CarryDownItem(", ".CarryUpItem(", ".DropItemFromInventory(", ".DropItemFromEquipment(", ".PickUpFromInventory(" };
        var bad = new List<string>();
        foreach (var file in SourceTree.Current.Files(SourceFolders.Core))
            foreach (var line in file.Code.Split('\n'))
                foreach (var call in calls)
                    if (line.Contains(call, StringComparison.Ordinal) && line.TrimEnd().EndsWith(", null);", StringComparison.Ordinal))
                        bad.Add(file.Name + ": " + line.Trim());
        Check(bad.Count == 0, "trap: the game's item processor never gets null for its amount" + (bad.Count > 0 ? ": " + string.Join(" | ", bad) : ""));
    }

    static void HarmonyBindsByName()
    {
        Check(SourceRuleReader.IndexBoundArguments("private static void Postfix(ActiveSkill_Base __1, Vector2Int __2, ref ICombatTargetSelector __result)").Count == 2
                && SourceRuleReader.IndexBoundArguments("private static bool Prefix(GameResourceLoader __instance, string key, ref Sprite __result)\n"
                    + "private static Exception Finalizer(Exception __exception)").Count == 0,
            "the argument rule finds index-bound patch parameters and accepts __instance, __result and named ones");
    }

    static void DiagnosticSwitchRatchet()
    {
        var rule = SourceRules.ById("diagnostic-switch");
        var two = rule with { AllowedHits = 2 };
        Check(rule.AllowedHits >= 0 && SourceRuleChecks.Within(two, 2) && !SourceRuleChecks.Within(two, 3) && SourceRuleChecks.Within(two, 0)
                && SourceRuleChecks.Within(rule with { AllowedHits = 0 }, 0) && !SourceRuleChecks.Within(rule with { AllowedHits = 0 }, 1),
            "diagnostic switch rule: the allowed hits are green, one more is red, and no allowed hits takes none");
        Check(SourceRuleChecks.HitsText(two, new List<SourceHit>()) == "0 of 2 allowed"
                && SourceRuleChecks.HitsText(rule with { AllowedHits = 0 }, new List<SourceHit>()) == "",
            "diagnostic switch rule: a run prints the count against the allowed number");
        Check(SourceRuleReader.HitCount("diagnostic-switch", "internal const bool Diagnostic = true;\nprivate const bool HudDiagnostic = false;") == 2
                && SourceRuleReader.HitCount("diagnostic-switch", "internal const bool DiagnosticsX = true;\ninternal static bool Diagnostic => true;\nconst int Diagnostic = 1;") == 0
                && SourceRuleReader.HitCount("diagnostic-switch", "// internal const bool Diagnostic = true;\nvar t = \"const bool Diagnostic\";") == 0,
            "diagnostic switch rule: finds const bool Diagnostic and HudDiagnostic, leaves other names, other kinds and comments alone");
    }
}
