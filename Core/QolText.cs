namespace DungeonSettlersDelvers.Core;

internal static class QolText
{
    internal const string ShieldBandKey = "qol.shield-band";
    internal const string TacticalKey = "qol.tactical";
    internal const string SummonFollowKey = "qol.summons-follow-target";

    internal static readonly UniqueCandidateTranslations Section = new(
        "Quality of life", "편의 기능", "Confort", "Komfort", "Удобство", "便利功能", "便利功能", "快適機能", "Comodidad", "Conforto");

    internal static readonly UniqueCandidateTranslations ShieldBand = new(
        "Shield band", "보호막 띠", "Bande de bouclier", "Schildband", "Полоса щита", "护盾条", "護盾條", "シールドバー", "Barra de escudo",
        "Barra de escudo");

    internal static readonly UniqueCandidateTranslations Tactical = new(
        "Tactical formation", "전술 대형", "Formation tactique", "Taktische Formation", "Тактический строй", "战术队形", "戰術隊形",
        "戦術隊形", "Formación táctica", "Formação tática");

    // The formation's key (TacticalFormationKeyChoice): its row, the button while it waits, and a key the game binds ({0}).
    internal static readonly UniqueCandidateTranslations Key = new(
        "Formation key", "대형 단축키", "Touche de formation", "Taste der Formation", "Клавиша строя", "队形按键", "隊形按鍵", "隊形のキー",
        "Tecla de formación", "Tecla da formação");

    internal static readonly UniqueCandidateTranslations KeyWaiting = new(
        "Press a key", "키를 누르세요", "Appuyez sur une touche", "Taste drücken", "Нажмите клавишу", "按下一个键", "按下一個鍵",
        "キーを押してください", "Pulsa una tecla", "Pressione uma tecla");

    internal static readonly UniqueCandidateTranslations KeyTaken = new(
        "{0}: used by the game", "{0}: 게임에서 사용 중", "{0} : prise par le jeu", "{0}: vom Spiel belegt", "{0}: занята игрой",
        "{0}：游戏已占用", "{0}：遊戲已佔用", "{0}：ゲームで使用中", "{0}: la usa el juego", "{0}: usada pelo jogo");

    internal static readonly UniqueCandidateTranslations SummonFollow = new(
        "Bubblelings attack the water mage's target", "버블링이 물 마법사의 대상을 공격", "Les Bubblelings attaquent la cible du mage de l'eau",
        "Blubberlinge greifen das Ziel des Wassermagiers an", "Бабблелинги атакуют цель водного мага", "泡泡灵攻击水魔法师的目标",
        "泡泡靈攻擊水系魔法師的目標", "バブリングが水魔法使いの標的を攻撃", "Los Burbujines atacan al objetivo del mago de agua",
        "Os Bubblelings atacam o alvo do mago de água");

    internal static IEnumerable<(string Key, UniqueCandidateTranslations Text)> All => new[]
    {
        ("qol.section", Section), ("qol.shield-band.name", ShieldBand), ("qol.tactical.name", Tactical), ("qol.tactical-key.name", Key),
        ("qol.tactical-key.waiting", KeyWaiting), ("qol.tactical-key.taken", KeyTaken), ("qol.summons-follow-target.name", SummonFollow)
    };
}
