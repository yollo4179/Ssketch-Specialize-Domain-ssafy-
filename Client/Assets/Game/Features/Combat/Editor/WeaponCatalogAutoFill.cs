using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// <see cref="WeaponCatalog"/>의 이펙트 참조를 Epic Toon FX 프리팹으로 채웁니다.
///
/// 이 팩은 <c>Muzzleflash / Missiles / Explosions</c> 세 폴더가 <b>같은 원소 이름</b>으로
/// 짝지어져 있습니다(예: Frost → FrostMuzzle / Frost / FrostExplosion). 그래서
/// <see cref="WeaponDefinition.FxFamily"/>에 원소 이름만 적어두면 셋을 한 번에 찾을 수 있고,
/// 사람이 프리팹 1,302개에서 손으로 고르지 않아도 됩니다.
///
/// 원본 팩은 gitignore 대상이라 팀원 저장소에는 없을 수 있습니다. 그래서 이 도구는
/// <b>찾지 못한 항목을 조용히 넘기지 않고 정확히 보고합니다</b> — 이펙트가 비어 있어도
/// 무기 동작 자체는 돌아가야 하기 때문입니다.
/// </summary>
public static class WeaponCatalogAutoFill
{
    /// <summary>팩이 임포트될 수 있는 자리들입니다. 임포트 기본 경로(Assets 최상위)와
    /// 프로젝트 규칙 경로(ThirdParty 아래) 둘 다 봅니다.</summary>
    private static readonly string[] SearchRoots =
    {
        "Assets/Epic Toon FX/Prefabs/Combat",
        "Assets/ThirdParty/Epic Toon FX/Prefabs/Combat",
        "Assets/ThirdPartyUsed/Epic Toon FX/Prefabs/Combat",
    };

    [MenuItem("Game/Combat/무기 카탈로그 - 기본 20종으로 채우기")]
    public static void ResetRoster()
    {
        WeaponCatalog catalog = FindCatalog();
        if (catalog == null) return;

        Undo.RecordObject(catalog, "무기 카탈로그 기본값");
        catalog.ResetToDefaultRoster();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        LogPrinter.Log(LogTag.무기, $"[무기] 기본 로스터 {catalog.Count}종을 넣었습니다. " +
                  "이어서 \"이펙트 자동 연결\"을 실행하세요.");
    }

    [MenuItem("Game/Combat/무기 카탈로그 - 이펙트 자동 연결")]
    public static void FillEffects()
    {
        WeaponCatalog catalog = FindCatalog();
        if (catalog == null) return;

        string root = FindPackRoot();
        if (root == null)
        {
            LogPrinter.LogWarning(
                "[무기] Epic Toon FX를 찾지 못했습니다. 아래 중 한 곳에 임포트해야 합니다:\n  "
                + string.Join("\n  ", SearchRoots)
                + "\n이펙트 없이도 무기 동작은 돌아갑니다.");
            return;
        }

        Dictionary<string, string> muzzles = IndexPrefabs(root + "/Muzzleflash");
        Dictionary<string, string> missiles = IndexPrefabs(root + "/Missiles");
        Dictionary<string, string> explosions = IndexPrefabs(root + "/Explosions");

        Undo.RecordObject(catalog, "무기 이펙트 연결");

        int filled = 0;
        List<string> missing = new List<string>();

        foreach (WeaponDefinition weapon in catalog.Weapons)
        {
            if (weapon == null || string.IsNullOrWhiteSpace(weapon.FxFamily)) continue;

            string family = weapon.FxFamily.Trim();

            // 팩의 이름 규칙이 한 가지가 아닙니다. 대부분은 "{원소}Muzzle" + 색상
            // (LightningMuzzleBlue)인데, 일부는 종류를 앞에 붙입니다
            // (MuzzleFireballSoftBlue). 그래서 두 순서를 모두 후보로 넣고,
            // 색상 접미사는 접두사 매칭으로 흡수합니다.
            GameObject muzzle = Load(muzzles, family + "Muzzle", "Muzzle" + family, family);
            GameObject missile = Load(missiles, family + "Missile", "Missile" + family, family);
            GameObject impact = Load(explosions,
                family + "Explosion", "Explosion" + family, family);

            if (muzzle != null) weapon.MuzzleEffect = muzzle;
            if (missile != null) weapon.ProjectileEffect = missile;
            if (impact != null) weapon.ImpactEffect = impact;

            if (muzzle == null && missile == null && impact == null)
            {
                missing.Add($"{weapon.DisplayName}({family})");
            }
            else
            {
                filled++;
            }
        }

        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();

        LogPrinter.Log(LogTag.무기, $"[무기] {filled}/{catalog.Count}종에 이펙트를 연결했습니다. 경로: {root}");
        if (missing.Count > 0)
        {
            LogPrinter.LogWarning("[무기] 이펙트를 못 찾은 항목 — FxFamily 철자를 확인하세요: "
                             + string.Join(", ", missing));
        }
    }

    // ------------------------------------------------------------------ 도구

    private static WeaponCatalog FindCatalog()
    {
        string[] guids = AssetDatabase.FindAssets("t:WeaponCatalog");
        if (guids.Length == 0)
        {
            LogPrinter.LogError("[무기] WeaponCatalog 에셋이 없습니다. "
                           + "Create > Game > Combat > Weapon Catalog로 먼저 만드세요.");
            return null;
        }

        if (guids.Length > 1)
        {
            LogPrinter.LogWarning($"[무기] WeaponCatalog가 {guids.Length}개입니다. 첫 번째를 씁니다.");
        }

        return AssetDatabase.LoadAssetAtPath<WeaponCatalog>(
            AssetDatabase.GUIDToAssetPath(guids[0]));
    }

    private static string FindPackRoot()
    {
        foreach (string root in SearchRoots)
        {
            if (Directory.Exists(root)) return root;
        }

        return null;
    }

    /// <summary>폴더 아래 모든 프리팹을 "이름(소문자) → 경로"로 색인합니다. 팩이 원소별
    /// 하위 폴더로 나뉘어 있어 경로를 하나씩 조립하는 것보다 훑는 편이 확실합니다.</summary>
    private static Dictionary<string, string> IndexPrefabs(string folder)
    {
        Dictionary<string, string> index = new Dictionary<string, string>();
        if (!Directory.Exists(folder)) return index;

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if (!index.ContainsKey(name)) index.Add(name, path);
        }

        return index;
    }

    /// <summary>
    /// 후보 이름을 순서대로 찾습니다. 정확히 같은 이름이 우선이고, 없으면 <b>그 이름으로
    /// 시작하는</b> 프리팹 중 가장 짧은 것을 씁니다 — 팩이 같은 이펙트를 색상별로 여러 개
    /// 두기 때문입니다(LightningMissile / LightningMissileBlue / ...Pink). 가장 짧은 것이
    /// 색상 접미사 없는 기본형이고, 없으면 이름순으로 항상 같은 것이 뽑혀 실행마다 결과가
    /// 달라지지 않습니다.
    /// </summary>
    private static GameObject Load(Dictionary<string, string> index, params string[] candidates)
    {
        foreach (string candidate in candidates)
        {
            string key = candidate.ToLowerInvariant();

            if (index.TryGetValue(key, out string exact))
            {
                return AssetDatabase.LoadAssetAtPath<GameObject>(exact);
            }

            string best = null;
            foreach (KeyValuePair<string, string> entry in index)
            {
                if (!entry.Key.StartsWith(key)) continue;

                if (best == null
                    || entry.Key.Length < best.Length
                    || (entry.Key.Length == best.Length
                        && string.CompareOrdinal(entry.Key, best) < 0))
                {
                    best = entry.Key;
                }
            }

            if (best != null)
            {
                return AssetDatabase.LoadAssetAtPath<GameObject>(index[best]);
            }
        }

        return null;
    }
}
