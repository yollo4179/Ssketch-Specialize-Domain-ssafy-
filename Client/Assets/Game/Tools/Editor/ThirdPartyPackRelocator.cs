using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Asset Store 기본 경로(Assets/ 최상위)로 임포트된 팩을 Assets/ThirdParty/ 아래로 옮긴다.
/// raw 파일 이동이 아니라 AssetDatabase.MoveAsset을 써야 GUID가 유지되어 참조가 안 깨진다
/// (Docs/THIRD_PARTY_ASSETS.md).
/// </summary>
public static class ThirdPartyPackRelocator
{
    /// <summary>옮길 대상. 목적지 폴더가 이미 있으면 MoveAsset이 실패하므로, 이미
    /// ThirdParty에 같은 이름 폴더가 있는 Synty는 서브팩 단위로 나눠서 옮긴다.</summary>
    private static readonly (string From, string To)[] Moves =
    {
        ("Assets/Synty/PolygonAncientEmpire",
            "Assets/ThirdParty/Synty/PolygonAncientEmpire"),
        ("Assets/Synty/PolygonNature",
            "Assets/ThirdParty/Synty/PolygonNature"),
        ("Assets/Synty/PolygonNatureBiomes/PNB_Tropical_Jungle",
            "Assets/ThirdParty/Synty/PolygonNatureBiomes/PNB_Tropical_Jungle"),
        ("Assets/Synty/PolygonParticleFX",
            "Assets/ThirdParty/Synty/PolygonParticleFX"),
        ("Assets/ithappy",
            "Assets/ThirdParty/ithappy"),
        ("Assets/Town Music Pack Volume 2",
            "Assets/ThirdParty/Town Music Pack Volume 2"),

        // 2026-09-07 추가분. asset_store는 벤더 폴더가 아니라 key_lock 팩 하나를 감싼
        // 껍데기라, 껍데기를 빼고 팩 자체를 옮긴다.
        ("Assets/GameInputControllerIconsFree",
            "Assets/ThirdParty/GameInputControllerIconsFree"),
        ("Assets/Kevin Iglesias",
            "Assets/ThirdParty/Kevin Iglesias"),
        ("Assets/Raise Creation",
            "Assets/ThirdParty/Raise Creation"),
        ("Assets/YummyGames",
            "Assets/ThirdParty/YummyGames"),
        ("Assets/asset_store/key_lock",
            "Assets/ThirdParty/key_lock"),

        // 2026-09-17 추가분. 음악 팩 하나(wav 505개, 5.1GB)가 최상위로 풀려 있었다.
        ("Assets/Ultimate Game Music Collection",
            "Assets/ThirdParty/Ultimate Game Music Collection"),
    };

    /// <summary>이동이 끝나면 비어서 남는 폴더들. 안이 비었을 때만 지운다.</summary>
    private static readonly string[] LeftoverFolders =
    {
        "Assets/Synty/PolygonNatureBiomes",
        "Assets/Synty",
        "Assets/asset_store",
    };

    [MenuItem("Tools/Third Party/1. 이동 계획 검사 (Dry Run)")]
    public static void DryRun()
    {
        Run(dryRun: true);
    }

    [MenuItem("Tools/Third Party/2. ThirdParty 아래로 이동 실행")]
    public static void Relocate()
    {
        if (!EditorUtility.DisplayDialog(
                "서드파티 팩 이동",
                $"{Moves.Length}개 폴더를 Assets/ThirdParty/ 아래로 옮깁니다.\n" +
                "AssetDatabase.MoveAsset이라 GUID는 유지됩니다.\n\n계속할까요?",
                "이동", "취소"))
        {
            return;
        }

        Run(dryRun: false);
    }

    private static void Run(bool dryRun)
    {
        var log = new List<string>();
        int moved = 0, skipped = 0, failed = 0;

        try
        {
            if (!dryRun)
            {
                AssetDatabase.StartAssetEditing();
            }

            foreach (var (from, to) in Moves)
            {
                if (!AssetDatabase.IsValidFolder(from))
                {
                    // 이미 옮겼거나 임포트 안 된 팩. 다시 돌려도 안전하도록 그냥 건너뛴다.
                    log.Add($"SKIP  {from}  (원본 폴더 없음)");
                    skipped++;
                    continue;
                }

                if (AssetDatabase.IsValidFolder(to))
                {
                    log.Add($"FAIL  {from}  ->  {to}  (목적지가 이미 존재)");
                    failed++;
                    continue;
                }

                if (!dryRun)
                {
                    EnsureParentFolder(to);
                }

                string error = dryRun
                    ? AssetDatabase.ValidateMoveAsset(from, to)
                    : AssetDatabase.MoveAsset(from, to);

                // Dry run에서는 부모 폴더를 아직 안 만들었으므로, 그 이유로 난 실패는 무시한다.
                bool parentMissing = dryRun && !AssetDatabase.IsValidFolder(ParentOf(to));

                if (!string.IsNullOrEmpty(error) && !parentMissing)
                {
                    log.Add($"FAIL  {from}  ->  {to}\n      {error}");
                    failed++;
                }
                else
                {
                    log.Add($"OK    {from}  ->  {to}");
                    moved++;
                }
            }
        }
        finally
        {
            if (!dryRun)
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.Refresh();
            }
        }

        if (!dryRun)
        {
            foreach (string folder in LeftoverFolders)
            {
                if (!AssetDatabase.IsValidFolder(folder))
                {
                    continue;
                }

                bool empty = !AssetDatabase.FindAssets(string.Empty, new[] { folder }).Any();
                if (empty && AssetDatabase.DeleteAsset(folder))
                {
                    log.Add($"CLEAN 빈 폴더 삭제: {folder}");
                }
                else
                {
                    log.Add($"KEEP  {folder} (비어있지 않음 — 남은 내용 확인 필요)");
                }
            }

            AssetDatabase.Refresh();
        }

        string header = dryRun ? "[ThirdParty 이동 · Dry Run]" : "[ThirdParty 이동 · 실행됨]";
        string summary = $"{header} 성공 {moved} / 건너뜀 {skipped} / 실패 {failed}";
        string body = summary + "\n" + string.Join("\n", log);

        if (failed > 0)
        {
            LogPrinter.LogError(body);
        }
        else
        {
            LogPrinter.Log(LogTag.ThirdPartyPackRelocator, body);
        }
    }

    private static void EnsureParentFolder(string assetPath)
    {
        string parent = ParentOf(assetPath);
        if (string.IsNullOrEmpty(parent) || AssetDatabase.IsValidFolder(parent))
        {
            return;
        }

        EnsureParentFolder(parent);
        AssetDatabase.CreateFolder(ParentOf(parent), parent.Substring(parent.LastIndexOf('/') + 1));
    }

    private static string ParentOf(string assetPath)
    {
        int slash = assetPath.LastIndexOf('/');
        return slash < 0 ? string.Empty : assetPath.Substring(0, slash);
    }
}
