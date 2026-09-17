using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class InGameMenuImportRepair
{
    private const string InstallerPath =
        "Assets/Game/UI/InGame/Resources/UI_InGameMenuInstaller.prefab";

    static InGameMenuImportRepair()
    {
        EditorApplication.delayCall += RepairIfMissing;
    }

    private static void RepairIfMissing()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (Resources.Load<GameObject>("UI_InGameMenuInstaller") == null)
            Repair();
    }

    [MenuItem("Tools/UI/Repair In Game Menu Imports")]
    public static void Repair()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            LogPrinter.LogWarning("Play Mode를 종료한 뒤 인게임 메뉴를 다시 임포트해 주세요.");
            return;
        }
        const ImportAssetOptions options =
            ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport;
        AssetDatabase.ImportAsset("Assets/Game/UI/InGame", options);
        AssetDatabase.ImportAsset("Assets/Game/UI/InGame/Resources", options);
        AssetDatabase.ImportAsset("Assets/Game/UI/Prefabs/UI_InGameMenu.prefab", options);
        AssetDatabase.ImportAsset(InstallerPath, options);
        GameObject installer = Resources.Load<GameObject>("UI_InGameMenuInstaller");
        if (installer == null)
        {
            LogPrinter.LogError("인게임 메뉴 Resources 로드 실패. 프리팹 임포트 오류를 Console에서 확인해 주세요: " + InstallerPath);
            return;
        }
        LogPrinter.Log(LogTag.InGameMenu, "[InGameMenu] 설치 프리팹 Resources 로드 확인 완료.", installer);
    }
}
