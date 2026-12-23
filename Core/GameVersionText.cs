namespace DungeonSettlersDelvers.Core;

// What the player reads on a game version Core has not been checked with (GameVersionGate): the dialog in the title and the line
// on Core's page of the Delvers menu.
internal static class GameVersionText
{
    internal const string NoticeKey = "TEXTKEY_DelversCore_GameVersionNotice";

    internal static readonly UniqueCandidateTranslations Notice = new(
        "The Delvers mods have not been checked with this game version yet. Their self check at the start found no problems, so they are active. Your saves are copied before they are first overwritten. If you notice a bug, please report it.",
        "Delvers 모드는 아직 이 게임 버전에서 확인되지 않았습니다. 시작할 때의 자체 검사에서 문제가 없어 활성화되어 있습니다. 저장 파일은 처음 덮어쓰기 전에 복사됩니다. 오류를 발견하면 알려 주세요.",
        "Les mods Delvers n'ont pas encore été vérifiés avec cette version du jeu. Leur autotest au démarrage n'a trouvé aucun problème, ils sont donc actifs. Vos sauvegardes sont copiées avant leur premier remplacement. Si vous remarquez un bug, merci de le signaler.",
        "Die Delvers Mods wurden mit dieser Spielversion noch nicht geprüft. Der Selbsttest beim Start war in Ordnung, deshalb sind sie aktiv. Deine Spielstände werden vor dem ersten Überschreiben kopiert. Fällt dir ein Fehler auf, melde ihn bitte.",
        "Моды Delvers ещё не проверены с этой версией игры. Самопроверка при запуске не нашла проблем, поэтому они активны. Ваши сохранения копируются перед первой перезаписью. Если вы заметите ошибку, пожалуйста, сообщите о ней.",
        "Delvers 模组尚未在此游戏版本中验证。启动时的自检没有发现问题，因此已启用。你的存档在首次被覆盖之前会先复制。如果发现错误，请反馈。",
        "Delvers 模組尚未在此遊戲版本中驗證。啟動時的自檢沒有發現問題，因此已啟用。你的存檔在首次被覆蓋之前會先複製。如果發現錯誤，請回報。",
        "Delvers の MOD はこのゲームバージョンではまだ確認されていません。起動時の自己チェックで問題が見つからなかったため、有効になっています。セーブは最初に上書きされる前にコピーされます。不具合に気づいたら報告してください。",
        "Los mods Delvers aún no se han comprobado con esta versión del juego. Su autocomprobación al iniciar no encontró problemas, así que están activos. Tus partidas se copian antes de sobrescribirse por primera vez. Si notas un error, avísanos.",
        "Os mods Delvers ainda não foram verificados com esta versão do jogo. A autoverificação ao iniciar não encontrou problemas, por isso estão ativos. Seus jogos salvos são copiados antes de serem sobrescritos pela primeira vez. Se notar um erro, avise.");

    internal static readonly UniqueCandidateTranslations MenuLine = new(
        "Not checked with this game version yet. Saves are copied before they are first overwritten.",
        "아직 이 게임 버전에서 확인되지 않았습니다. 저장 파일은 처음 덮어쓰기 전에 복사됩니다.",
        "Pas encore vérifié avec cette version du jeu. Les sauvegardes sont copiées avant leur premier remplacement.",
        "Mit dieser Spielversion noch nicht geprüft. Spielstände werden vor dem ersten Überschreiben kopiert.",
        "Ещё не проверено с этой версией игры. Сохранения копируются перед первой перезаписью.",
        "尚未在此游戏版本中验证。存档在首次被覆盖之前会先复制。",
        "尚未在此遊戲版本中驗證。存檔在首次被覆蓋之前會先複製。",
        "このゲームバージョンではまだ確認されていません。セーブは最初に上書きされる前にコピーされます。",
        "Aún no comprobado con esta versión del juego. Las partidas se copian antes de sobrescribirse por primera vez.",
        "Ainda não verificado com esta versão do jogo. Os jogos salvos são copiados antes de serem sobrescritos pela primeira vez.");

    // The menu line for the check of the languages (CoreTextRows.Sources); the notice is a registered row.
    internal static IEnumerable<(string Key, UniqueCandidateTranslations Text)> All => new[]
    {
        (nameof(GameVersionText) + "." + nameof(MenuLine), MenuLine),
    };
}
