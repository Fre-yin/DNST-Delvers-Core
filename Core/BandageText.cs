namespace DungeonSettlersDelvers.Core;

internal static class BandageText
{
    internal const string LightItemKey = CoreSaveItems.Prefix + "LightBandage";
    internal const string HeavyItemKey = CoreSaveItems.Prefix + "HeavyBandage";

    internal static string NameKey(string item) => "TEXTKEY_" + item + "_NAME";
    internal static string DescKey(string item) => "TEXTKEY_" + item + "_DESC";
    internal static string FlavorKey(string item) => "TEXTKEY_" + item + "_FLAVOR";
    internal static string ResearchNameKey(string research) => "TEXTKEY_" + research + "_NAME";

    internal static readonly UniqueCandidateTranslations LightName = new(
        "Light Bandage", "가벼운 붕대", "Bandage léger", "Leichter Verband", "Лёгкая повязка",
        "轻型绷带", "輕型繃帶", "簡易包帯", "Venda ligera", "Bandagem leve");

    internal static readonly UniqueCandidateTranslations LightDescription = new(
        "Eases bleeding. Heals 15% of the whole health over 12 seconds.",
        "출혈을 완화합니다. 12초에 걸쳐 전체 체력의 15%를 회복합니다.",
        "Soulage un saignement. Rend 15 % de la vie totale en 12 secondes.",
        "Lindert eine Blutung. Heilt 15 % des ganzen Lebens in 12 Sekunden.",
        "Ослабляет кровотечение. Восстанавливает 15% всего здоровья за 12 секунд.",
        "缓解流血。在 12 秒内恢复全部生命值的 15%。",
        "緩解流血。在 12 秒內恢復全部生命值的 15%。",
        "出血を和らげる。12秒かけて体力全体の15%を回復する。",
        "Alivia una hemorragia. Cura un 15 % de la vida total en 12 segundos.",
        "Alivia um sangramento. Cura 15% da vida total em 12 segundos.");

    internal static readonly UniqueCandidateTranslations LightFlavor = new(
        "Clean strips of linen.", "깨끗한 아마포 조각.", "Des bandes de lin propres.", "Saubere Leinenstreifen.",
        "Чистые полоски льна.", "干净的亚麻布条。", "乾淨的亞麻布條。", "清潔な亜麻布の切れ端。",
        "Tiras limpias de lino.", "Tiras limpas de linho.");

    internal static readonly UniqueCandidateTranslations HeavyName = new(
        "Heavy Bandage", "두꺼운 붕대", "Bandage épais", "Schwerer Verband", "Плотная повязка",
        "厚绷带", "厚繃帶", "厚手の包帯", "Venda gruesa", "Bandagem grossa");

    internal static readonly UniqueCandidateTranslations HeavyDescription = new(
        "Greatly eases bleeding. Heals 25% of the whole health over 12 seconds.",
        "출혈을 크게 완화합니다. 12초에 걸쳐 전체 체력의 25%를 회복합니다.",
        "Soulage fortement un saignement. Rend 25 % de la vie totale en 12 secondes.",
        "Lindert eine Blutung stark. Heilt 25 % des ganzen Lebens in 12 Sekunden.",
        "Сильно ослабляет кровотечение. Восстанавливает 25% всего здоровья за 12 секунд.",
        "大幅缓解流血。在 12 秒内恢复全部生命值的 25%。",
        "大幅緩解流血。在 12 秒內恢復全部生命值的 25%。",
        "出血を大きく和らげる。12秒かけて体力全体の25%を回復する。",
        "Alivia mucho una hemorragia. Cura un 25 % de la vida total en 12 segundos.",
        "Alivia muito um sangramento. Cura 25% da vida total em 12 segundos.");

    internal static readonly UniqueCandidateTranslations HeavyFlavor = new(
        "Layered, tightly woven cloth.", "촘촘하게 짠 여러 겹의 천.", "Plusieurs couches de tissu à trame serrée.",
        "Mehrlagiger, dicht gewebter Stoff.", "Многослойная ткань плотного плетения.", "织得紧密的多层布料。",
        "織得緊密的多層布料。", "目の詰まった布を重ねたもの。", "Tela en capas de tejido apretado.",
        "Tecido em camadas de trama apertada.");

    internal const string HerbalItemKey = CoreSaveItems.Prefix + "HerbalBandage";
    internal const string SalveItemKey = CoreSaveItems.Prefix + "SalveBandage";

    internal static readonly UniqueCandidateTranslations HerbalName = new(
        "Herbal Bandage", "약초 붕대", "Bandage aux herbes", "Kräuterverband", "Травяная повязка",
        "草药绷带", "草藥繃帶", "薬草の包帯", "Venda de hierbas", "Bandagem de ervas");

    internal static readonly UniqueCandidateTranslations HerbalDescription = new(
        "Stops a light or deep bleeding, halves a heavy one and reduces the bleeding stacks. Heals 40% of the whole health over 12 seconds.",
        "가벼운 출혈이나 깊은 출혈을 멈추고, 심한 출혈은 절반으로 줄이며, 출혈 중첩을 줄입니다. 12초에 걸쳐 전체 체력의 40%를 회복합니다.",
        "Arrête un saignement léger ou profond, réduit de moitié un saignement grave et réduit les cumuls de saignement. Rend 40 % de la vie totale en 12 secondes.",
        "Stillt eine leichte oder tiefe Blutung, halbiert eine schwere und verringert die Blutungsstapel. Heilt 40 % des ganzen Lebens in 12 Sekunden.",
        "Останавливает лёгкое или глубокое кровотечение, вдвое уменьшает тяжёлое и уменьшает стаки кровотечения. Восстанавливает 40% всего здоровья за 12 секунд.",
        "止住轻度或深度流血，使重度流血减半，并减少流血层数。在 12 秒内恢复全部生命值的 40%。",
        "止住輕度或深度流血，使重度流血減半，並減少流血層數。在 12 秒內恢復全部生命值的 40%。",
        "軽い出血か深い出血を止め、重い出血を半分にし、出血スタックを減らす。12秒かけて体力全体の40%を回復する。",
        "Detiene una hemorragia leve o profunda, reduce a la mitad una grave y reduce las acumulaciones de sangrado. Cura un 40 % de la vida total en 12 segundos.",
        "Estanca um sangramento leve ou profundo, reduz um grave à metade e reduz os acúmulos de sangramento. Cura 40% da vida total em 12 segundos.");

    internal static readonly UniqueCandidateTranslations HerbalFlavor = new(
        "Laced with wild herbs, it stops blood where plain linen fails.",
        "야생 약초를 섞어, 아마포만으로는 못 막는 피를 멎게 한다.",
        "Imprégné d'herbes sauvages, il arrête le sang là où le lin seul échoue.",
        "Mit Wildkräutern versetzt, stillt er Blut, wo Leinen allein versagt.",
        "С дикими травами она останавливает кровь там, где одного льна мало.",
        "掺入野生草药，能止住单靠亚麻止不住的血。",
        "摻入野生草藥，能止住單靠亞麻止不住的血。",
        "野草を練り込み、亜麻布だけでは止まらぬ血を止める。",
        "Con hierbas silvestres, detiene la sangre donde el lino solo no basta.",
        "Com ervas silvestres, estanca o sangue onde o linho sozinho falha.");

    internal static readonly UniqueCandidateTranslations SalveName = new(
        "Salve Bandage", "연고 붕대", "Bandage à l'onguent", "Salbenverband", "Повязка с мазью",
        "药膏绷带", "藥膏繃帶", "軟膏の包帯", "Venda con ungüento", "Bandagem com unguento");

    internal static readonly UniqueCandidateTranslations SalveDescription = new(
        "Stops bleeding and reduces its stacks. Heals 60% of the whole health over 12 seconds, at least 400.",
        "출혈을 멈추고 출혈 중첩을 줄입니다. 12초에 걸쳐 전체 체력의 60%, 최소 400을 회복합니다.",
        "Arrête un saignement et réduit les cumuls de saignement. Rend 60 % de la vie totale en 12 secondes, au moins 400.",
        "Stillt eine Blutung und verringert die Blutungsstapel. Heilt 60 % des ganzen Lebens in 12 Sekunden, mindestens 400.",
        "Останавливает кровотечение и уменьшает стаки кровотечения. Восстанавливает 60% всего здоровья за 12 секунд, но не меньше 400.",
        "止住流血并减少流血层数。在 12 秒内恢复全部生命值的 60%，至少 400。",
        "止住流血並減少流血層數。在 12 秒內恢復全部生命值的 60%，至少 400。",
        "出血を止め、出血スタックを減らす。12秒かけて体力全体の60%、最低でも400を回復する。",
        "Detiene una hemorragia y reduce las acumulaciones de sangrado. Cura un 60 % de la vida total en 12 segundos, como mínimo 400.",
        "Estanca um sangramento e reduz os acúmulos de sangramento. Cura 60% da vida total em 12 segundos, no mínimo 400.");

    internal static readonly UniqueCandidateTranslations SalveFlavor = new(
        "Thickly spread with salve.", "연고를 두껍게 바른 붕대.", "Généreusement enduit d'onguent.", "Dick mit Salbe bestrichen.",
        "Густо смазана мазью.", "厚厚地涂满药膏。", "厚厚地塗滿藥膏。", "軟膏がたっぷり塗られている。",
        "Untada con abundante ungüento.", "Coberta com bastante unguento.");

    internal const string FirstAidResearchKey = CoreSaveResearch.Prefix + "FirstAid";

    internal static readonly UniqueCandidateTranslations FirstAidName = new(
        "First Aid", "응급처치", "Premiers soins", "Erste Hilfe", "Первая помощь",
        "急救", "急救", "応急処置", "Primeros auxilios", "Primeiros socorros");

    internal const string UseOnOtherKey = "TEXTKEY_DelversCore_UseOnOther";

    internal static readonly UniqueCandidateTranslations UseOnOtherName = new(
        "Use on another character", "다른 캐릭터에게 사용", "Utiliser sur un autre personnage", "Auf andere Figur anwenden",
        "Применить к другому персонажу", "对其他角色使用", "對其他角色使用", "他のキャラクターに使う", "Usar en otro personaje",
        "Usar em outro personagem");

    internal static IEnumerable<(string Name, UniqueCandidateTranslations Text)> All => new[]
    {
        (UseOnOtherKey, UseOnOtherName),
        (NameKey(LightItemKey), LightName), (DescKey(LightItemKey), LightDescription), (FlavorKey(LightItemKey), LightFlavor),
        (NameKey(HeavyItemKey), HeavyName), (DescKey(HeavyItemKey), HeavyDescription), (FlavorKey(HeavyItemKey), HeavyFlavor),
        (NameKey(HerbalItemKey), HerbalName), (DescKey(HerbalItemKey), HerbalDescription), (FlavorKey(HerbalItemKey), HerbalFlavor),
        (NameKey(SalveItemKey), SalveName), (DescKey(SalveItemKey), SalveDescription), (FlavorKey(SalveItemKey), SalveFlavor),
        (ResearchNameKey(FirstAidResearchKey), FirstAidName)
    };
}
