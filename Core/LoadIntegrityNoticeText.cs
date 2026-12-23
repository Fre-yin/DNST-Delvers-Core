namespace DungeonSettlersDelvers.Core;

internal static class LoadIntegrityNoticeText
{
    internal const string SaveBlockedKey = "TEXTKEY_DelversCore_SaveBlocked";
    internal const string SaveBlockedShortKey = "TEXTKEY_DelversCore_SaveBlockedShort";
    internal const string OtherFormatKey = "TEXTKEY_DelversCore_SaveOtherFormat";
    internal const string OtherFormatShortKey = "TEXTKEY_DelversCore_SaveOtherFormatShort";

    internal static readonly UniqueCandidateTranslations SaveBlocked = new(
        "Delvers Core: Saving is blocked. A load in this session could not be completed because mod data was missing or a mod was incompatible. Progress is not being saved; your save file remains unchanged. Quit the game, check your mods, and restart it.",
        "Delvers Core: 저장이 차단되었습니다. 모드 데이터가 누락되었거나 호환되지 않는 모드가 있어 이번 세션에서 불러오기가 정상적으로 완료되지 않았습니다. 진행 상황은 저장되지 않으며 저장 파일은 변경되지 않습니다. 게임을 종료하고 모드를 확인한 뒤 다시 시작하세요.",
        "Delvers Core : la sauvegarde est bloquée. Un chargement effectué pendant cette session n’a pas pu aboutir parce que des données de mod manquaient ou qu’un mod était incompatible. La progression n’est pas sauvegardée ; votre fichier de sauvegarde reste inchangé. Quittez le jeu, vérifiez vos mods et relancez le jeu.",
        "Delvers Core: Das Speichern ist gesperrt. Ein Ladevorgang in dieser Sitzung konnte nicht abgeschlossen werden, weil Daten eines Mods fehlten oder ein Mod inkompatibel war. Dein Fortschritt wird nicht gespeichert; deine Speicherdatei bleibt unverändert. Beende das Spiel, überprüfe deine Mods und starte es neu.",
        "Delvers Core: сохранение заблокировано. Во время этой сессии загрузка завершилась не полностью, потому что отсутствовали данные мода или мод был несовместим. Прогресс не сохраняется, а файл сохранения остаётся без изменений. Выйдите из игры, проверьте моды и перезапустите игру.",
        "Delvers Core：当前无法存档。本次游戏中，由于缺少模组数据或模组不兼容，读档未能正常完成。当前进度不会保存，存档文件保持不变。请退出游戏，检查模组后重新启动。",
        "Delvers Core：目前無法存檔。本次遊戲中，由於缺少模組資料或模組不相容，讀檔未能正常完成。目前進度不會儲存，原有存檔將維持不變。請退出遊戲，檢查模組後重新啟動。",
        "Delvers Core：セーブできません。このセッションでは、MODデータの欠落または互換性のないMODが原因で、ロードが正常に完了しませんでした。進行状況は保存されず、セーブファイルも変更されません。ゲームを終了し、MODを確認してから再起動してください。",
        "Delvers Core: el guardado está bloqueado. Durante esta sesión, una carga no pudo completarse porque faltaban datos de un mod o había un mod incompatible. El progreso no se guarda; tu archivo de guardado permanece intacto. Sal del juego, revisa tus mods y reinícialo.",
        "Delvers Core: o salvamento está bloqueado. Nesta sessão, um carregamento não pôde ser concluído porque faltavam dados de um mod ou havia um mod incompatível. O progresso não está sendo salvo; seu arquivo de salvamento permanece inalterado. Saia do jogo, verifique seus mods e reinicie o jogo.");

    internal static readonly UniqueCandidateTranslations SaveBlockedShort = new(
        "Delvers Core: Saving blocked due to a mod error while loading. Please restart the game.",
        "Delvers Core: 모드 불러오기 문제로 저장이 차단되었습니다. 게임을 다시 시작하세요.",
        "Delvers Core : sauvegarde bloquée après un problème de mod au chargement. Relancez le jeu.",
        "Delvers Core: Speichern gesperrt, Fehler eines Mods beim Laden. Spiel neu starten.",
        "Delvers Core: сохранение заблокировано. Проблема с модом при загрузке. Перезапустите игру.",
        "Delvers Core：读档时出现模组问题，当前无法存档。请重新启动游戏。",
        "Delvers Core：讀檔時發生模組問題，目前無法存檔。請重新啟動遊戲。",
        "Delvers Core：ロード中にMODの問題が発生したため、セーブできません。ゲームを再起動してください。",
        "Delvers Core: guardado bloqueado por un problema con un mod al cargar. Reinicia el juego.",
        "Delvers Core: salvamento bloqueado por um problema de mod ao carregar. Reinicie o jogo.");

    // The game stores saves in a form this Core does not know (SaveFormatException): a restart does not help there.
    internal static readonly UniqueCandidateTranslations OtherFormat = new(
        "Delvers Core: This game version stores saves in a different way. Saving is off so that nothing gets lost. Your save file stays unchanged. Please wait for the next Core update.",
        "Delvers Core: 이 게임 버전은 저장 파일을 다른 방식으로 저장합니다. 아무것도 잃지 않도록 저장이 꺼져 있습니다. 저장 파일은 변경되지 않습니다. 다음 Core 업데이트를 기다려 주세요.",
        "Delvers Core : cette version du jeu enregistre les sauvegardes autrement. La sauvegarde est désactivée pour que rien ne soit perdu. Votre fichier reste inchangé. Merci d'attendre la prochaine mise à jour de Core.",
        "Delvers Core: Diese Spielversion speichert Spielstände anders. Damit nichts verloren geht, ist das Speichern aus. Dein Spielstand bleibt unverändert. Warte bitte auf das nächste Core Update.",
        "Delvers Core: эта версия игры хранит сохранения иначе. Сохранение отключено, чтобы ничего не потерялось. Ваш файл сохранения остаётся без изменений. Пожалуйста, дождитесь следующего обновления Core.",
        "Delvers Core：此游戏版本以不同的方式保存存档。为避免丢失内容，存档功能已关闭。你的存档文件保持不变。请等待下一次 Core 更新。",
        "Delvers Core：此遊戲版本以不同的方式儲存存檔。為避免遺失內容，存檔功能已關閉。你的存檔維持不變。請等待下一次 Core 更新。",
        "Delvers Core：このゲームバージョンはセーブの形式が異なります。何も失われないように、セーブは無効になっています。セーブファイルは変更されません。次の Core の更新をお待ちください。",
        "Delvers Core: esta versión del juego guarda las partidas de otra forma. El guardado está desactivado para que no se pierda nada. Tu archivo queda intacto. Espera a la próxima actualización de Core.",
        "Delvers Core: esta versão do jogo salva de outra forma. O salvamento está desativado para que nada se perca. Seu arquivo permanece inalterado. Aguarde a próxima atualização do Core.");

    internal static readonly UniqueCandidateTranslations OtherFormatShort = new(
        "Delvers Core: Saving is off, this game version stores saves differently. Please wait for the Core update.",
        "Delvers Core: 이 게임 버전은 저장 방식이 달라 저장이 꺼져 있습니다. Core 업데이트를 기다려 주세요.",
        "Delvers Core : sauvegarde désactivée, cette version du jeu enregistre autrement. Attendez la mise à jour de Core.",
        "Delvers Core: Speichern ist aus, diese Spielversion speichert anders. Bitte auf das Core Update warten.",
        "Delvers Core: сохранение отключено, эта версия игры сохраняет иначе. Дождитесь обновления Core.",
        "Delvers Core：此游戏版本的存档方式不同，存档功能已关闭。请等待 Core 更新。",
        "Delvers Core：此遊戲版本的存檔方式不同，存檔功能已關閉。請等待 Core 更新。",
        "Delvers Core：このゲームバージョンはセーブ形式が異なるため、セーブは無効です。Core の更新をお待ちください。",
        "Delvers Core: guardado desactivado, esta versión guarda de otra forma. Espera la actualización de Core.",
        "Delvers Core: salvamento desativado, esta versão salva de outra forma. Aguarde a atualização do Core.");

    internal static IEnumerable<(string Key, UniqueCandidateTranslations Text)> All => new[]
    {
        (SaveBlockedKey, SaveBlocked),
        (SaveBlockedShortKey, SaveBlockedShort),
        (OtherFormatKey, OtherFormat),
        (OtherFormatShortKey, OtherFormatShort)
    };
}
