using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 벤더 집 메쉬(polyperfect Low Poly Ultimate Pack)에 통째로 붙어 있는 문짝을 별도 메쉬로
/// 떼어내고, 오두막 프리팹을 "몸통 + 경첩 + 문짝" 구조로 세운다.
///
/// 팩 원본은 문이 벽에 박힌 단일 메쉬라 회전시킬 수가 없다. 그래서 삼각형 단위로 갈라
/// 메쉬 두 개(<c>*_Body</c>, <c>*_DoorLeaf</c>)를 만들어 저장한다 — 만들어진 메쉬는
/// 벤더 에셋에서 파생된 것이므로 원본과 같은 <c>ThirdPartyUsed/</c> 아래에 둔다.
///
/// 처음엔 House_Medieval_Small 한 종만 있었고 문 판정 수치가 상수였다. 집을 더하면서
/// 집마다 다른 것을 <see cref="Variant"/> 표로 빼냈다 — 팩 폴더, 문이 놓인 면과 평면
/// 좌표, 문짝 사각형, 문짝에 딸려 가는 손잡이·유리 재질, 쌍문 여부, 바닥 유무.
///
/// 새 집을 더할 때 재야 하는 것: 축 방향 삼각형을 재질·평면 좌표별로 묶어 보면 문짝은
/// "벽보다 살짝 안쪽 평면에, 폭 0.8~2.0 × 높이 1.8~2.1 짜리 묶음"으로 드러난다. 그 평면
/// 좌표와 사각형을 적고, 같은 사각형 안에서 평면 앞쪽으로 튀어나온 손잡이 재질을
/// <see cref="Variant.ExtraMaterials"/>에 넣는다. 분리 결과 bbox 는 콘솔에 찍힌다.
/// </summary>
public static class HouseDoorSplitter
{
    private const string UsedRoot = "Assets/ThirdPartyUsed/polyperfect/Low Poly Ultimate Pack/_M";
    private const string CottageFolder = "Assets/Game/Features/Drawing/Prefabs";

    /// <summary>문짝 판정 허용치. 문 평면 좌표에서 안쪽으로 이만큼 벗어난 삼각형은 벽으로 본다.</summary>
    private const float DoorPlaneTolerance = 0.03f;

    /// <summary>실내 바닥에 쓰는 재질. 벤더 팔레트의 밝은 나무색이다.</summary>
    private const string FloorMaterialName = "M_14_Brown_lightest";

    /// <summary>문이 놓인 면. 벤더 메쉬 로컬 좌표 기준이다.</summary>
    private enum DoorFace { PlusZ, MinusX }

    /// <summary>집 한 종을 만드는 데 필요한 것 전부.</summary>
    private sealed class Variant
    {
        public string Stem;          // 벤더 프리팹·메쉬 이름 (House_Medieval_Small)
        public string CottageName;   // 만들 프리팹 이름 (PF_Cottage)
        public string PackFolder;    // Prefabs_M/Meshes_M 아래 팩 폴더 (Medieval_M, Buildings_M)
        public DoorFace Face;        // 문이 놓인 면
        public float DoorPlane;      // 그 면의 좌표 (z 또는 x)

        /// <summary>문 평면에서 바깥쪽으로 이만큼까지는 문짝으로 본다. 손잡이가 평면
        /// 앞으로 튀어나온 집은 손잡이 두께만큼 잡되, 그 앞의 벽 판까지 닿으면 안 된다.</summary>
        public float DoorDepth = DoorPlaneTolerance;

        /// <summary>문짝 재질. 바깥을 보는 삼각형만 가져간다 — 문틀 안쪽 면까지 가져가면 문틀이 뜯긴다.</summary>
        public string DoorMaterial = "M_11_Brown_Medium";

        /// <summary>문짝 사각형 안에 있으면 방향과 무관하게 문짝에 딸려 가는 재질(손잡이·유리).</summary>
        public string[] ExtraMaterials = new string[0];

        /// <summary>문 평면 위 문짝 사각형. 가로는 +Z 면이면 x, -X 면이면 z 다.</summary>
        public float LateralMin = -0.56f;
        public float LateralMax = 0.56f;
        public float YMin = 0f;
        public float YMax = 2.0f;

        /// <summary>2 면 가로 중앙에서 갈라 양쪽 경첩으로 여는 쌍문이다.</summary>
        public int Leaves = 1;

        /// <summary>true 면 들어갈 수 있는 집으로 만든다 — 벽 안쪽 면, 실내 조명을
        /// 더하고 문 뒤 가림판과 출입을 막던 상자 콜라이더를 뺀다.</summary>
        public bool Enterable;

        /// <summary>벤더 메쉬에 바닥이 이미 있으면 바닥판을 만들지 않는다.</summary>
        public bool HasFloor;

        /// <summary>Small 은 예전 수치(앞벽 z=-2.2 가 되도록 +Z 로 1.05m)를 그대로 쓴다.
        /// null 이면 몸통 바운즈 중심을 원점에 맞춘다.</summary>
        public Vector3? FixedMeshOffset;

        public string PrefabFolder => $"{UsedRoot}/Prefabs_M/{PackFolder}";
        public string MeshFolder => $"{UsedRoot}/Meshes_M/{PackFolder}";
    }

    private static readonly Variant[] Variants =
    {
        // 기존 PF_Cottage. 다른 씬(마이월드 등)이 아직 쓰므로 그대로 둔다.
        new Variant
        {
            Stem = "House_Medieval_Small", CottageName = "PF_Cottage", PackFolder = "Medieval_M",
            Face = DoorFace.PlusZ, DoorPlane = 2.88f,
            Enterable = false, FixedMeshOffset = new Vector3(0f, 0f, 1.05f),
        },

        // 통나무 오두막 2종. 기둥 위에 올라앉은 구조라 바닥(y≈1.0~1.2)과 계단이 메쉬에
        // 이미 있고, 문은 벽 판보다 0.1m 안쪽 평면에 있다.
        new Variant
        {
            Stem = "Building_Cabin_Small", CottageName = "PF_CottageCabin_Small", PackFolder = "Buildings_M",
            Face = DoorFace.PlusZ, DoorPlane = 1.15f, DoorDepth = 0.07f,
            ExtraMaterials = new[] { "M_09_Brown_Darkest" },  // 손잡이 (z 1.15~1.21)
            LateralMin = 0.30f, LateralMax = 1.12f, YMin = 1.0f, YMax = 3.0f,
            Enterable = true, HasFloor = true,
        },
        new Variant
        {
            Stem = "Building_Cabin_Big", CottageName = "PF_CottageCabin_Big", PackFolder = "Buildings_M",
            Face = DoorFace.PlusZ, DoorPlane = 3.70f, DoorDepth = 0.08f,
            ExtraMaterials = new[] { "M_09_Brown_Darkest", "M_64_Glass" },  // 손잡이 (z 3.70~3.77), 문 유리
            LateralMin = -1.02f, LateralMax = 1.02f, YMin = 1.2f, YMax = 3.5f,
            Leaves = 2, Enterable = true, HasFloor = true,
        },
    };

    [MenuItem("Tools/Third Party/6. 오두막 문 분리 + PF_Cottage 재구성")]
    private static void SplitAll()
    {
        foreach (Variant variant in Variants)
        {
            Split(variant);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    /// <summary>테스트·자동화가 이름으로 한 종만 다시 만들 때 쓴다.</summary>
    public static void Rebuild(string cottageName)
    {
        foreach (Variant variant in Variants)
        {
            if (variant.CottageName == cottageName)
            {
                Split(variant);
                AssetDatabase.SaveAssets();
                return;
            }
        }

        LogPrinter.LogError($"[HouseDoor] 모르는 오두막입니다: {cottageName}");
    }

    private static void Split(Variant variant)
    {
        string sourcePath = $"{variant.PrefabFolder}/{variant.Stem}.prefab";
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
        if (source == null)
        {
            LogPrinter.LogError($"[HouseDoor] 원본 프리팹이 없습니다: {sourcePath}");
            return;
        }

        MeshFilter sourceFilter = source.GetComponentInChildren<MeshFilter>(true);
        Mesh sourceMesh = sourceFilter.sharedMesh;
        Material[] materials = sourceFilter.GetComponent<Renderer>().sharedMaterials;

        int doorSubMesh = FindSubMesh(materials, variant.DoorMaterial);
        if (doorSubMesh < 0)
        {
            LogPrinter.LogError($"[HouseDoor] {variant.Stem}: 문짝 재질({variant.DoorMaterial})이 없습니다.");
            return;
        }

        var extraSubMeshes = new HashSet<int>();
        foreach (string extra in variant.ExtraMaterials)
        {
            int sub = FindSubMesh(materials, extra);
            if (sub >= 0)
            {
                extraSubMeshes.Add(sub);
            }
        }

        Vector3[] vertices = sourceMesh.vertices;
        int subCount = sourceMesh.subMeshCount;
        var bodyIndices = NewIndexLists(subCount);
        var leafIndices = new List<int>[variant.Leaves][];
        var leafMin = new Vector3[variant.Leaves];
        var leafMax = new Vector3[variant.Leaves];
        var leafTriangles = new int[variant.Leaves];
        for (int leaf = 0; leaf < variant.Leaves; leaf++)
        {
            leafIndices[leaf] = NewIndexLists(subCount);
            leafMin[leaf] = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            leafMax[leaf] = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        }

        for (int sub = 0; sub < subCount; sub++)
        {
            bool doorSub = sub == doorSubMesh;
            bool extraSub = extraSubMeshes.Contains(sub);

            int[] triangles = sourceMesh.GetTriangles(sub);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]];
                Vector3 b = vertices[triangles[i + 1]];
                Vector3 c = vertices[triangles[i + 2]];

                int leaf = (doorSub || extraSub)
                    ? DoorLeafIndex(variant, a, b, c, requireOutwardNormal: doorSub && !extraSub)
                    : -1;
                List<int> target = leaf >= 0 ? leafIndices[leaf][sub] : bodyIndices[sub];
                target.Add(triangles[i]);
                target.Add(triangles[i + 1]);
                target.Add(triangles[i + 2]);

                if (leaf < 0)
                {
                    continue;
                }

                leafTriangles[leaf]++;
                leafMin[leaf] = Vector3.Min(leafMin[leaf], Vector3.Min(a, Vector3.Min(b, c)));
                leafMax[leaf] = Vector3.Max(leafMax[leaf], Vector3.Max(a, Vector3.Max(b, c)));
            }
        }

        for (int leaf = 0; leaf < variant.Leaves; leaf++)
        {
            if (leafTriangles[leaf] == 0)
            {
                LogPrinter.LogError($"[HouseDoor] {variant.Stem}: 문짝 {leaf} 삼각형을 찾지 못했습니다. 판정 수치를 확인하세요.");
                return;
            }
        }

        // 들어갈 수 있는 집은 벽 안쪽 면이 있어야 한다. 한 겹짜리 벽은 안에서 보면
        // 컬링돼 사라지고 바깥 풍경이 그대로 비친다.
        Mesh bodyMesh = BuildMesh(sourceMesh, bodyIndices, addBackFaces: variant.Enterable);
        bodyMesh.name = variant.Stem + "_Body";
        string bodyPath = $"{variant.MeshFolder}/{variant.Stem}_Body.asset";
        SaveMesh(bodyMesh, bodyPath);

        // 문짝은 앞면만 있는 단면이다. 열면 뒷면이 보이므로 뒤집은 면을 더해 준다.
        var doorPaths = new string[variant.Leaves];
        var report = new System.Text.StringBuilder();
        for (int leaf = 0; leaf < variant.Leaves; leaf++)
        {
            string suffix = leaf == 0 ? "_DoorLeaf" : $"_DoorLeaf{leaf + 1}";
            Mesh doorMesh = BuildMesh(sourceMesh, leafIndices[leaf], addBackFaces: true);
            doorMesh.name = variant.Stem + suffix;
            doorPaths[leaf] = $"{variant.MeshFolder}/{variant.Stem}{suffix}.asset";
            SaveMesh(doorMesh, doorPaths[leaf]);
            report.Append($"문짝{leaf} {leafTriangles[leaf]}삼각형 (bbox {leafMin[leaf]:F2} ~ {leafMax[leaf]:F2})\n");
        }

        RebuildCottage(variant, sourceMesh.bounds, materials, leafMin, leafMax, bodyPath, doorPaths);

        LogPrinter.Log(LogTag.HouseDoor,
            $"[HouseDoor] {variant.Stem}: {report}{bodyPath}\n{string.Join("\n", doorPaths)}\n" +
            $"{CottageFolder}/{variant.CottageName}.prefab 재구성 완료");
    }

    private static List<int>[] NewIndexLists(int count)
    {
        var lists = new List<int>[count];
        for (int i = 0; i < count; i++)
        {
            lists[i] = new List<int>();
        }
        return lists;
    }

    private static int FindSubMesh(Material[] materials, string nameFragment)
    {
        for (int i = 0; i < materials.Length; i++)
        {
            if (materials[i] != null && materials[i].name.Contains(nameFragment))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>삼각형이 문짝이면 몇 번째 문짝인지(0부터), 아니면 -1.</summary>
    private static int DoorLeafIndex(Variant variant, Vector3 a, Vector3 b, Vector3 c, bool requireOutwardNormal)
    {
        Vector3 center = (a + b + c) / 3f;
        Vector3 normal = Vector3.Cross(b - a, c - a).normalized;

        // "바깥 = +" 가 되도록 좌표를 맞춘다. -X 면은 바깥이 -x 쪽이라 부호를 뒤집는다.
        float planeCoord, planeBase, lateral, outward;
        if (variant.Face == DoorFace.PlusZ)
        {
            planeCoord = center.z;
            planeBase = variant.DoorPlane;
            lateral = center.x;
            outward = normal.z;
        }
        else
        {
            planeCoord = -center.x;
            planeBase = -variant.DoorPlane;
            lateral = center.z;
            outward = -normal.x;
        }

        float offset = planeCoord - planeBase;
        if (offset < -DoorPlaneTolerance || offset > variant.DoorDepth)
        {
            return -1;
        }

        if (lateral < variant.LateralMin || lateral > variant.LateralMax
            || center.y < variant.YMin || center.y > variant.YMax)
        {
            return -1;
        }

        if (requireOutwardNormal && outward < 0.9f)
        {
            return -1;
        }

        if (variant.Leaves <= 1)
        {
            return 0;
        }

        float split = (variant.LateralMin + variant.LateralMax) * 0.5f;
        return lateral < split ? 0 : 1;
    }

    private static Mesh BuildMesh(Mesh source, List<int>[] perSubMesh, bool addBackFaces)
    {
        var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };

        // 정점 배열은 원본을 그대로 쓴다. 쓰이지 않는 정점이 남지만 인덱스를 다시
        // 매기다 실수하는 것보다 안전하고 용량도 무시할 수준이다.
        mesh.vertices = source.vertices;

        Vector3[] normals = source.normals;
        if (normals != null && normals.Length == source.vertexCount)
        {
            mesh.normals = normals;
        }

        Vector2[] uv = source.uv;
        if (uv != null && uv.Length == source.vertexCount)
        {
            mesh.uv = uv;
        }

        mesh.subMeshCount = perSubMesh.Length;
        Vector3[] positions = source.vertices;
        var used = new Bounds();
        bool any = false;
        for (int sub = 0; sub < perSubMesh.Length; sub++)
        {
            List<int> indices = perSubMesh[sub];
            var final = new List<int>(indices);

            if (addBackFaces)
            {
                for (int i = indices.Count - 3; i >= 0; i -= 3)
                {
                    final.Add(indices[i]);
                    final.Add(indices[i + 2]);
                    final.Add(indices[i + 1]);
                }
            }

            mesh.SetTriangles(final, sub);

            foreach (int index in indices)
            {
                if (!any)
                {
                    used = new Bounds(positions[index], Vector3.zero);
                    any = true;
                }
                else
                {
                    used.Encapsulate(positions[index]);
                }
            }
        }

        // 정점 배열을 통째로 쓰므로 RecalculateBounds 는 집 전체 크기를 내놓는다.
        // 문짝 메쉬가 집만 한 바운즈를 가지면 컬링·그림자 범위가 쓸데없이 커진다.
        mesh.bounds = any ? used : new Bounds();
        return mesh;
    }

    private static void SaveMesh(Mesh mesh, string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            // 이미 참조하고 있는 프리팹이 끊기지 않도록 에셋 인스턴스는 유지하고 내용만 덮는다.
            EditorUtility.CopySerialized(mesh, existing);
            EditorUtility.SetDirty(existing);
            return;
        }

        AssetDatabase.CreateAsset(mesh, path);
    }

    /// <summary>벤더 메쉬를 오두막 프리팹 안에 놓는 자세. 문이 프리팹 -Z(마을 중심)를
    /// 보도록 돌린다. +Z 면 문은 180도, -X 면 문은 -90도다.</summary>
    private static Quaternion HolderRotation(DoorFace face)
    {
        return face == DoorFace.PlusZ
            ? Quaternion.Euler(0f, 180f, 0f)
            : Quaternion.Euler(0f, -90f, 0f);
    }

    /// <summary>몸통 + 경첩 + 문짝 (+ 실내) 구조로 오두막 프리팹을 다시 만든다.</summary>
    private static void RebuildCottage(
        Variant variant, Bounds meshBounds, Material[] materials,
        Vector3[] leafMin, Vector3[] leafMax, string bodyMeshPath, string[] doorMeshPaths)
    {
        string cottagePath = $"{CottageFolder}/{variant.CottageName}.prefab";
        GameObject root = LoadOrCreateCottage(cottagePath);
        try
        {
            Transform old = root.transform.Find("HouseMesh");
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            Transform oldInterior = root.transform.Find("Interior");
            if (oldInterior != null)
            {
                Object.DestroyImmediate(oldInterior.gameObject);
            }

            Quaternion rotation = HolderRotation(variant.Face);

            // 회전한 몸통의 바운즈 중심을 원점에 맞춘다. 집이 커져도 프리팹 원점이 늘
            // 집 한가운데라, 배치 코드가 집 크기를 몰라도 된다.
            Vector3 rotatedCenter = rotation * meshBounds.center;
            Vector3 meshOffset = variant.FixedMeshOffset
                ?? new Vector3(-rotatedCenter.x, 0f, -rotatedCenter.z);

            // 벤더 메쉬 좌표계를 그대로 쓰는 부모. 아래 자식들의 좌표는 전부 메쉬 로컬이다.
            var holder = new GameObject("HouseMesh");
            holder.transform.SetParent(root.transform, false);
            holder.transform.localPosition = meshOffset;
            holder.transform.localRotation = rotation;
            holder.transform.SetSiblingIndex(0);

            var body = new GameObject("Body");
            body.transform.SetParent(holder.transform, false);
            Mesh bodyMesh = AssetDatabase.LoadAssetAtPath<Mesh>(bodyMeshPath);
            body.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
            body.AddComponent<MeshRenderer>().sharedMaterials = materials;
            body.AddComponent<MeshCollider>().sharedMesh = bodyMesh;

            if (!variant.Enterable)
            {
                // 문을 열면 집 안이 그대로 뚫려 보인다 — 벽이 한 겹이라 반대편 풍경까지
                // 비친다. 문틀 바로 뒤에 어두운 판을 세워 "안이 어둡다"로 보이게 한다.
                var backdrop = GameObject.CreatePrimitive(PrimitiveType.Cube);
                backdrop.name = "DoorwayBackdrop";
                Object.DestroyImmediate(backdrop.GetComponent<Collider>());
                backdrop.transform.SetParent(holder.transform, false);
                backdrop.transform.localPosition = variant.Face == DoorFace.PlusZ
                    ? new Vector3(0f, 1.15f, variant.DoorPlane - 0.10f)
                    : new Vector3(variant.DoorPlane + 0.10f, 1.15f, 0f);
                backdrop.transform.localScale = variant.Face == DoorFace.PlusZ
                    ? new Vector3(1.30f, 2.40f, 0.06f)
                    : new Vector3(0.06f, 2.40f, 1.30f);
                backdrop.GetComponent<MeshRenderer>().sharedMaterial = LoadOrCreateDarkMaterial(variant.MeshFolder);
            }

            for (int leaf = 0; leaf < variant.Leaves; leaf++)
            {
                // 경첩은 문짝 바깥쪽 모서리. 쌍문의 둘째 문짝은 반대편 모서리에 달고
                // 반대 방향으로 연다. 문짝 정점은 메쉬 로컬 좌표 그대로이므로
                // leaf.localPosition = -hinge 로 두면 제자리다.
                bool mirrored = leaf == 1;
                Vector3 edge = mirrored ? leafMax[leaf] : leafMin[leaf];
                Vector3 hingeLocal = variant.Face == DoorFace.PlusZ
                    ? new Vector3(edge.x, 0f, variant.DoorPlane)
                    : new Vector3(variant.DoorPlane, 0f, edge.z);

                var hinge = new GameObject(leaf == 0 ? "DoorHinge" : $"DoorHinge{leaf + 1}");
                hinge.transform.SetParent(holder.transform, false);
                hinge.transform.localPosition = hingeLocal;
                HouseDoor door = hinge.AddComponent<HouseDoor>();
                if (mirrored)
                {
                    var serializedDoor = new SerializedObject(door);
                    SerializedProperty angle = serializedDoor.FindProperty("_openAngle");
                    angle.floatValue = -angle.floatValue;
                    serializedDoor.ApplyModifiedPropertiesWithoutUndo();
                }

                var leafObject = new GameObject("DoorLeaf");
                leafObject.transform.SetParent(hinge.transform, false);
                leafObject.transform.localPosition = -hingeLocal;
                leafObject.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(doorMeshPaths[leaf]);
                leafObject.AddComponent<MeshRenderer>().sharedMaterials = materials;
            }

            // 프리팹 공간에서의 집 바운즈. 문 z, 깃발 높이, 실내 크기 계산에 쓴다.
            Bounds prefabBounds = new Bounds(meshOffset + rotatedCenter, RotatedSize(rotation, meshBounds.size));
            float doorZ = prefabBounds.min.z;

            ConfigureCollider(root, prefabBounds, variant.Enterable);
            ConfigureHouse(root, prefabBounds, doorZ);

            if (variant.Enterable)
            {
                BuildInterior(root, prefabBounds, materials, variant.HasFloor, variant.MeshFolder);
            }

            PrefabUtility.SaveAsPrefabAsset(root, cottagePath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static Vector3 RotatedSize(Quaternion rotation, Vector3 size)
    {
        Vector3 r = rotation * size;
        return new Vector3(Mathf.Abs(r.x), Mathf.Abs(r.y), Mathf.Abs(r.z));
    }

    /// <summary>없으면 <c>House</c> 가 달린 빈 루트를 만든다. 있으면 그 프리팹을 연다 —
    /// 기존 PF_Cottage 는 예전 인스펙터 값(배달 반경 등)을 그대로 지킨다.</summary>
    private static GameObject LoadOrCreateCottage(string cottagePath)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(cottagePath) != null)
        {
            return PrefabUtility.LoadPrefabContents(cottagePath);
        }

        var fresh = new GameObject(System.IO.Path.GetFileNameWithoutExtension(cottagePath));
        fresh.AddComponent<House>();
        PrefabUtility.SaveAsPrefabAsset(fresh, cottagePath);
        Object.DestroyImmediate(fresh);
        return PrefabUtility.LoadPrefabContents(cottagePath);
    }

    /// <summary>벽 콜라이더. 들어갈 수 없는 집은 상자 하나로 통째로 막고, 들어갈 수 있는
    /// 집은 몸통 MeshCollider 가 벽을 맡으므로 상자를 뺀다 — 상자가 남아 있으면 문이
    /// 뚫려 있어도 못 들어간다.</summary>
    private static void ConfigureCollider(GameObject root, Bounds prefabBounds, bool enterable)
    {
        var box = root.GetComponent<BoxCollider>();
        if (enterable)
        {
            if (box != null)
            {
                Object.DestroyImmediate(box);
            }
            return;
        }

        if (box == null)
        {
            box = root.AddComponent<BoxCollider>();
        }
        box.center = prefabBounds.center;
        box.size = prefabBounds.size;
    }

    /// <summary>집 크기에 맞춰 <see cref="House"/> 의 자리값을 채운다. 전시 슬롯과
    /// 배달 존은 문 앞(계단이 있으면 계단 아래), 깃발은 지붕 뒤쪽 위다. 예전엔 Small
    /// 크기로 박혀 있어서 큰 집은 깃발이 지붕에 묻히고 슬롯이 집 안에 들어갔다.</summary>
    private static void ConfigureHouse(GameObject root, Bounds prefabBounds, float doorZ)
    {
        House house = root.GetComponent<House>() ?? root.AddComponent<House>();
        var serialized = new SerializedObject(house);

        Vector3 frontSpot = new Vector3(0f, 1.4f, doorZ - 0.9f);
        serialized.FindProperty("_displaySlotLocal").vector3Value = frontSpot;
        serialized.FindProperty("_deliveryZoneCenter").vector3Value = frontSpot;
        serialized.FindProperty("_flagPoleLocal").vector3Value =
            new Vector3(0f, prefabBounds.max.y + 0.4f, prefabBounds.center.z + prefabBounds.extents.z * 0.5f);
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>바닥과 조명. 껍데기뿐인 벤더 집은 바닥이 없어 얇은 판 하나를 깐다(콜라이더는
    /// 지면이 맡는다). 벽 안쪽 면은 빛을 못 받아 검으므로, 천장 없이 지붕 밑까지 비추도록
    /// 범위를 집 크기로 잡은 점광원을 하나 둔다.</summary>
    private static void BuildInterior(
        GameObject root, Bounds prefabBounds, Material[] materials, bool hasFloor, string materialFolder)
    {
        var interior = new GameObject("Interior");
        interior.transform.SetParent(root.transform, false);

        if (!hasFloor)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.transform.SetParent(interior.transform, false);
            floor.transform.localPosition = new Vector3(prefabBounds.center.x, 0.02f, prefabBounds.center.z);
            floor.transform.localScale = new Vector3(
                Mathf.Max(1f, prefabBounds.size.x - 0.9f), 0.04f, Mathf.Max(1f, prefabBounds.size.z - 0.9f));
            int floorMaterial = FindSubMesh(materials, FloorMaterialName);
            floor.GetComponent<MeshRenderer>().sharedMaterial =
                floorMaterial >= 0 ? materials[floorMaterial] : LoadOrCreateDarkMaterial(materialFolder);
        }

        var lampObject = new GameObject("InteriorLight");
        lampObject.transform.SetParent(interior.transform, false);
        lampObject.transform.localPosition = new Vector3(
            prefabBounds.center.x, prefabBounds.size.y * 0.45f, prefabBounds.center.z);
        Light lamp = lampObject.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.range = Mathf.Max(prefabBounds.size.x, prefabBounds.size.z) * 0.9f;
        lamp.intensity = 2.2f;
        lamp.color = new Color(1f, 0.86f, 0.66f);
        lamp.shadows = LightShadows.None;
    }

    private static Material LoadOrCreateDarkMaterial(string folder)
    {
        string path = folder + "/M_DoorwayDark.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            return existing;
        }

        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
        {
            name = "M_DoorwayDark",
        };
        material.SetColor("_BaseColor", new Color(0.09f, 0.07f, 0.06f));
        material.SetFloat("_Smoothness", 0f);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
