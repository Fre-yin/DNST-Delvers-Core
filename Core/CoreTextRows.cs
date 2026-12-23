namespace DungeonSettlersDelvers.Core;

internal static class CoreTextRows
{
    internal static readonly (string Key, UniqueCandidateTranslations Text)[] Registered =
        RegisteredWith(EnemyAbilityText.All, FirstHintText.All);

    internal static (string Key, UniqueCandidateTranslations Text)[] RegisteredWith(
        IEnumerable<(string Name, UniqueCandidateTranslations Text)> enemyAbilities,
        IEnumerable<(string Name, UniqueCandidateTranslations Text)> firstHints)
    {
        var rows = new List<(string Key, UniqueCandidateTranslations Text)>(RowsBeforeEnemyAbilities());
        foreach (var (key, text) in enemyAbilities) rows.Add((key, text));
        foreach (var (key, text) in firstHints) rows.Add((key, text));
        foreach (var (key, text) in GuideTopicText.All) rows.Add((key, text));
        rows.AddRange(BanditComboCallText.TextRows());
        rows.AddRange(RowsAfterFirstHints());
        return rows.ToArray();
    }

    private static (string Key, UniqueCandidateTranslations Text)[] RowsBeforeEnemyAbilities() => new[]
    {
        (UniqueCandidateLocalizationText.NativeLockConflictKey,
            UniqueCandidateLocalizationText.LockConflictFallback),
        (LoadIntegrityNoticeText.SaveBlockedKey, LoadIntegrityNoticeText.SaveBlocked),
        (LoadIntegrityNoticeText.SaveBlockedShortKey, LoadIntegrityNoticeText.SaveBlockedShort),
        (LoadIntegrityNoticeText.OtherFormatKey, LoadIntegrityNoticeText.OtherFormat),
        (LoadIntegrityNoticeText.OtherFormatShortKey, LoadIntegrityNoticeText.OtherFormatShort),
        (ApocalypseText.TitleKey, ApocalypseText.TitleColoured),
        (ApocalypseText.CombatDescriptionKey, ApocalypseText.CombatDescription),
        (ApocalypseText.ManagementDescriptionKey, ApocalypseText.ManagementDescription),
        (ReviveText.SicknessNameKey, ReviveText.SicknessName),
        (ReviveText.SicknessDescKey, ReviveText.SicknessDescription),
        (ReviveText.PanicNameKey, ReviveText.PanicName),
        (ReviveText.PanicDescKey, ReviveText.PanicDescription),
        (ReviveText.ScrollNameKey, ReviveText.ScrollName),
        (ReviveText.ScrollDescKey, ReviveText.ScrollDescription),
        (ReviveText.ScrollFlavorKey, ReviveText.ScrollFlavor),
        (WoundText.NameKey(WoundText.LightKey), WoundText.LightName),
        (WoundText.DescKey(WoundText.LightKey), WoundText.LightDescription),
        (WoundText.NameKey(WoundText.DeepKey), WoundText.DeepName),
        (WoundText.DescKey(WoundText.DeepKey), WoundText.DeepDescription),
        (WoundText.NameKey(WoundText.HeavyKey), WoundText.HeavyName),
        (WoundText.DescKey(WoundText.HeavyKey), WoundText.HeavyDescription),
        (WoundText.NameKey(WoundText.FatalKey), WoundText.FatalName),
        (WoundText.DescKey(WoundText.FatalKey), WoundText.FatalDescription),
        (BandageText.NameKey(BandageText.LightItemKey), BandageText.LightName),
        (BandageText.DescKey(BandageText.LightItemKey), BandageText.LightDescription),
        (BandageText.FlavorKey(BandageText.LightItemKey), BandageText.LightFlavor),
        (BandageText.NameKey(BandageText.HeavyItemKey), BandageText.HeavyName),
        (BandageText.DescKey(BandageText.HeavyItemKey), BandageText.HeavyDescription),
        (BandageText.FlavorKey(BandageText.HeavyItemKey), BandageText.HeavyFlavor),
        (BandageText.NameKey(BandageText.HerbalItemKey), BandageText.HerbalName),
        (BandageText.DescKey(BandageText.HerbalItemKey), BandageText.HerbalDescription),
        (BandageText.FlavorKey(BandageText.HerbalItemKey), BandageText.HerbalFlavor),
        (BandageText.NameKey(BandageText.SalveItemKey), BandageText.SalveName),
        (BandageText.DescKey(BandageText.SalveItemKey), BandageText.SalveDescription),
        (BandageText.FlavorKey(BandageText.SalveItemKey), BandageText.SalveFlavor),
        (BandageText.ResearchNameKey(BandageText.FirstAidResearchKey), BandageText.FirstAidName),
        (BandageText.UseOnOtherKey, BandageText.UseOnOtherName),
        (LifebloomBookRules.NameKey, LifebloomBookRules.Name),
        (LifebloomBookRules.DescKey, LifebloomBookRules.Description),
        (LifebloomBookRules.FlavorKey, LifebloomBookRules.Flavor),
        (LifebloomBookRules.LearnedNoticeKey, LifebloomBookRules.LearnedNotice),
        (BandageText.NameKey(BossItemRules.GreatSwordKey), BossItemText.GreatSwordName),
        (WoundText.NameKey(BossItemRules.EffectKey(BossItemRules.GreatSwordKey)), BossItemText.GreatSwordEffectName),
        (WoundText.DescKey(BossItemRules.EffectKey(BossItemRules.GreatSwordKey)), BossItemText.GreatSwordDescription),
        (BandageText.FlavorKey(BossItemRules.GreatSwordKey), BossItemText.GreatSwordFlavor),
        (BandageText.NameKey(BossItemRules.ShieldKey), BossItemText.ShieldName),
        (WoundText.NameKey(BossItemRules.EffectKey(BossItemRules.ShieldKey)), BossItemText.ShieldEffectName),
        (WoundText.DescKey(BossItemRules.EffectKey(BossItemRules.ShieldKey)), BossItemText.ShieldDescription),
        (BandageText.FlavorKey(BossItemRules.ShieldKey), BossItemText.ShieldFlavor),
        (BandageText.NameKey(BossItemRules.BowKey), BossItemText.BowName),
        (WoundText.NameKey(BossItemRules.EffectKey(BossItemRules.BowKey)), BossItemText.BowEffectName),
        (WoundText.DescKey(BossItemRules.EffectKey(BossItemRules.BowKey)), BossItemText.BowDescription),
        (BandageText.FlavorKey(BossItemRules.BowKey), BossItemText.BowFlavor),
        (BandageText.NameKey(BossItemRules.StaffKey), BossItemText.StaffName),
        (WoundText.NameKey(BossItemRules.EffectKey(BossItemRules.StaffKey)), BossItemText.StaffEffectName),
        (WoundText.DescKey(BossItemRules.EffectKey(BossItemRules.StaffKey)), BossItemText.StaffDescription),
        (BandageText.FlavorKey(BossItemRules.StaffKey), BossItemText.StaffFlavor),
        (BanditSerratedRules.NameKey, BanditSerratedRules.Name),
        (BanditSerratedRules.DescKey, BanditSerratedRules.Description),
        (GroupAiText.NoticeKey, GroupAiText.Notice),
        (ReviveText.BurialNoticeKey, ReviveText.BurialNotice),
        (SteamGuardText.NoticeKey, SteamGuardText.Notice),
        // The notice on a game version Core has not been checked with (GameVersionGate).
        (GameVersionText.NoticeKey, GameVersionText.Notice)
    };

    private static (string Key, UniqueCandidateTranslations Text)[] RowsAfterFirstHints() => new[]
    {
        (CoreUnitRules.NameKey(CoreUnitRules.Prefix + "ForestBanditBlade"), CoreUnitRules.BladeName),
        (CoreUnitRules.NameKey(CoreUnitRules.Prefix + "ForestBanditGuard"), CoreUnitRules.GuardName),
        (CoreUnitRules.NameKey(CoreUnitRules.Prefix + "ForestBanditArcher"), CoreUnitRules.ArcherName),
        (CoreUnitRules.NameKey(CoreUnitRules.Prefix + "ForestBanditHealer"), CoreUnitRules.HealerName),
        (CoreUnitRules.DescKey(CoreUnitRules.Prefix + "ForestBanditBlade"), CoreUnitRules.BladeDescription),
        (CoreUnitRules.DescKey(CoreUnitRules.Prefix + "ForestBanditGuard"), CoreUnitRules.GuardDescription),
        (CoreUnitRules.DescKey(CoreUnitRules.Prefix + "ForestBanditArcher"), CoreUnitRules.ArcherDescription),
        (CoreUnitRules.DescKey(CoreUnitRules.Prefix + "ForestBanditHealer"), CoreUnitRules.HealerDescription),
    }.Concat(WeakBanditRules.TextRows()).Concat(new[]
    {
        (BanditBossBarRules.NameKey, BanditBossBarRules.Name),
        (LifebloomRules.SkillNameKey, LifebloomRules.Name),
        (LifebloomRules.SkillDescKey, LifebloomRules.SkillDescription),
        (LifebloomRules.EffectNameKey, LifebloomRules.Name),
        (LifebloomRules.EffectDescKey, LifebloomRules.EffectDescription),
        (CorpseText.UndressKey, CorpseText.Undress),
        (CorpseText.UndressFirstKey, CorpseText.UndressFirst),
        (CorpseText.LeaveWarningKey, CorpseText.LeaveWarning),
        (WoundText.NameKey(TacticalRoleBonusRules.TankKey), TacticalFormationText.RoleTank),
        (WoundText.DescKey(TacticalRoleBonusRules.TankKey), TacticalFormationText.RoleBonus),
        (WoundText.NameKey(TacticalRoleBonusRules.DamageKey), TacticalFormationText.RoleDamage),
        (WoundText.DescKey(TacticalRoleBonusRules.DamageKey), TacticalFormationText.RoleBonus),
        (WoundText.NameKey(TacticalRoleBonusRules.SupportKey), TacticalFormationText.RoleSupport),
        (WoundText.DescKey(TacticalRoleBonusRules.SupportKey), TacticalFormationText.RoleBonusSupport),
        (TacticalFormationText.NameKey, TacticalFormationText.Name),
        (TacticalFormationText.DescKey, TacticalFormationText.Description),
        (TacticalFormationText.TempoNameKey, TacticalFormationText.Tempo),
        (TacticalFormationText.TempoDescKey, TacticalFormationText.TempoDescription)
    }).ToArray();

    internal static IEnumerable<(string Key, UniqueCandidateTranslations Text)> Sources => DelversMenuText.All
        .Concat(QolText.All).Concat(ApocalypseText.All).Concat(ReviveText.All).Concat(WoundText.All).Concat(BandageText.All)
        .Concat(LifebloomBookRules.All).Concat(BanditSerratedRules.All).Concat(GroupAiText.All)
        .Concat(LoadIntegrityNoticeText.All).Concat(EnemyAbilityText.All).Concat(FirstHintText.All)
        .Concat(FirstHintMenuTexts).Concat(TacticalFormationText.All).Concat(BossItemWords).Concat(SteamGuardText.All).Concat(GameVersionText.All);

    private static IEnumerable<(string Key, UniqueCandidateTranslations Text)> BossItemWords => new[]
    {
        (nameof(BossItemText) + "." + nameof(BossItemText.Special), BossItemText.Special)
    };

    private static IEnumerable<(string Key, UniqueCandidateTranslations Text)> FirstHintMenuTexts => new[]
    {
        (nameof(FirstHintText) + "." + nameof(FirstHintText.MenuSection), FirstHintText.MenuSection),
        (nameof(FirstHintText) + "." + nameof(FirstHintText.MenuToggle), FirstHintText.MenuToggle),
        (nameof(FirstHintText) + "." + nameof(FirstHintText.MenuHint), FirstHintText.MenuHint)
    };

    internal static IEnumerable<(string Key, UniqueCandidateTranslations Text)> Checked => Registered.Concat(Sources);
}

internal static class CoreTextRules
{
    internal const int LanguageCount = 10;

    private static readonly char[] DashCharacters = { '‐', '‑', '‒', '–', '—', '―', '−' };

    private static readonly char[] HyphenOnly = { '-' };

    // Written as loops, without lambdas: a lambda over the rows (SelectMany, tuple parameter) needs NullableAttribute, which the
    // IL2CPP reference set lacks (CS0656).
    internal static IEnumerable<string> Problems(IEnumerable<(string Key, UniqueCandidateTranslations Text)> rows)
    {
        foreach (var (key, text) in rows)
            foreach (var problem in Problems(key, text.AllLanguages)) yield return problem;
    }

    internal static IEnumerable<string> Problems(string key, IReadOnlyList<string> languages)
    {
        if (languages.Count != LanguageCount) yield return "Core text without ten languages: " + key;
        if (AnyEmpty(languages)) yield return "Core text with an empty language: " + key;
        if (AnyContainingAny(languages, DashCharacters)) yield return "Core text with a dash: " + key;
    }

    internal static readonly string[] LanguageNames = { "en", "ko", "fr", "de", "ru", "zh-Hans", "zh-Hant", "ja", "es", "pt-BR" };

    internal static IEnumerable<string> UntranslatedProblems(IEnumerable<(string Key, UniqueCandidateTranslations Text)> rows)
    {
        foreach (var (key, text) in rows)
            foreach (var problem in UntranslatedProblems(key, text.AllLanguages)) yield return problem;
    }

    internal static IEnumerable<string> UntranslatedProblems(string key, IReadOnlyList<string> languages)
    {
        if (languages.Count != LanguageCount) yield break;
        var english = languages[0];
        for (var i = 1; i < languages.Count; i++)
            if (languages[i] == english && !SameAsEnglish(english, LanguageNames[i]))
                yield return "Core text in English for " + LanguageNames[i] + ": " + key;
    }

    private static readonly Dictionary<string, string[]> SameWords = new(StringComparer.Ordinal)
    {
        ["Apocalypse"] = new[] { "fr" },
        ["Archer"] = new[] { "fr" },
        ["Formation"] = new[] { "fr", "de" },
        ["Mods"] = new[] { "fr", "de", "es", "pt-BR" },
        ["Neutral"] = new[] { "de", "es" },
        ["Roles"] = new[] { "es" },
        ["Silence"] = new[] { "fr" },
        ["Support"] = new[] { "de" },
        ["Tank"] = new[] { "fr", "de" },
        ["Serrated Blade"] = new[] { "ko", "fr", "de", "ru", "zh-Hans", "zh-Hant", "ja", "es", "pt-BR" },
    };

    private static readonly System.Text.RegularExpressions.Regex Tags = new("<[^>]+>");

    private static bool SameAsEnglish(string english, string language)
    {
        if (string.IsNullOrWhiteSpace(english) || !ContainsLetter(english)) return true;
        return SameWords.TryGetValue(Tags.Replace(english, ""), out var languages) && Array.IndexOf(languages, language) >= 0;
    }

    private static bool ContainsLetter(string text)
    {
        foreach (var c in text)
            if (char.IsLetter(c)) return true;
        return false;
    }

    internal static IEnumerable<string> HyphenProblems(IEnumerable<(string Key, UniqueCandidateTranslations Text)> rows)
    {
        foreach (var (key, text) in rows)
            foreach (var problem in HyphenProblems(key, text.AllLanguages)) yield return problem;
    }

    internal static IEnumerable<string> HyphenProblems(string key, IReadOnlyList<string> languages)
    {
        if (AnyContainingAny(languages, HyphenOnly)) yield return "Core text with a hyphen: " + key;
    }

    private static bool AnyEmpty(IReadOnlyList<string> languages)
    {
        foreach (var language in languages)
            if (string.IsNullOrWhiteSpace(language)) return true;
        return false;
    }

    private static bool AnyContainingAny(IReadOnlyList<string> languages, char[] characters)
    {
        foreach (var language in languages)
            if (language != null && language.IndexOfAny(characters) >= 0) return true;
        return false;
    }
}
