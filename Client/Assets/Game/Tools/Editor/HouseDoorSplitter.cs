using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 벤더 집 메쉬(polyperfect House_Medieval 계열)에 통째로 붙어 있는 문짝을 별도 메쉬로
/// 떼어내고, 오두막 프리팹을 "몸통 + 경첩 + 문짝" 구조로 세운다.
///
/// 팩 원본은 문이 벽에 박힌 단일 메쉬라 회전시킬 수가 없다. 그래서 삼각형 단위로 갈라
/// 메쉬 두 개(<c>*_Body</c>, <c>*_DoorLeaf</c>)를 만들어 저장한다 — 만들어진 메쉬는
/// 벤더 에셋에서 파생된 것이므로 원본과 같은 <c>ThirdPartyUsed/</c> 아래에 둔다.
///
/// 처음엔 Small 한 종만 있었고 문 판정 수치가 상수였다. Big/Large/Medium 을 더하면서
/// 집마다 다른 것(문이 놓인 면과 평면 좌표, 몸통 크기)을 <see cref="Variant"/> 표로
/// 빼냈다. 문짝 판정 자체는 같다 — 갈색(M_11) 서브메시에서, 문 평면 위에 놓인,
/// 바깥을 보는 삼각형. 양옆 기둥과 상인방은 문틀이라 몸통에 남긴다.
///
/// 새 집을 더할 때는 문 평면 좌표를 재야 한다. 갈색 서브메시의 축 방향 면을 좌표별로
/// 묶어 보면 폭 1.0 × 높이 1.76 짜리 묶음이 문이다(분리 결과 bbox 는 콘솔에 찍힌다).
/// </summary>
public static class HouseDoorSplitter
{
    private const string UsedRoot = "Assets/ThirdPartyUsed/polyperfect/Low Poly Ultimate Pack/_M";
    private const string PrefabFolder = UsedRoot + "/Prefabs_M/Medieval_M";
    private const string MeshFolder = UsedRoot + "/Meshes_M/Medieval_M";
    private const string CottageFolder = "Assets/Game/Features/Drawing/Prefabs";

    /// <summary>문짝 판정 허용치. 문 평면 좌표에서 이만큼 벗어난 삼각형은 벽으로 본다.</summary>
    private const float DoorPlaneTolerance = 0.03f;

    /// <summary>문짝 폭의 절반과 최대 높이. 네 집 모두 문짝이 1.0 × 1.76 이라 공통이다.
    /// 문틀 기둥(x≈±0.6)은 이 폭 밖이라 몸통에 남는다.</summary>
    private const float DoorHalfWidth = 0.56f;
    private const float DoorMaxHeight = 2.0f;

    /// <summary>문짝 서브메시의 재질 이름. 인덱스는 집마다 다르지만 이름은 같다.</summary>
    private const string DoorMaterialName = "M_11_Brown_Medium";

    /// <summary>실내 바닥에 쓰는 재질. 벤더 팔레트의 밝은 나무색이다.</summary>
    private const string FloorMaterialName = "M_14_Brown_lightest";

    /// <summary>문이 놓인 면. 벤더 메쉬 로컬 좌표 기준이다.</summary>
    private enum DoorFace { PlusZ, MinusX }

    /// <summary>집 한 종을 만드는 데 필요한 것 전부.</summary>
    private sealed class Variant
    {
        public string Stem;          // 벤더 프리팹·메쉬 이름 (House_Medieval_Small)
        public string CottageName;   // 만들 프리팹 이름 (PF_Cottage)
        public DoorFace Face;        // 문이 놓인 면
        public float DoorPlane;      // 그 면의 좌표 (z 또는 x)

        /// <summary>true 면 들어갈 수 있는 집으로 만든다 — 벽 안쪽 면, 바닥, 실내 조명을
        /// 더하고 문 뒤 가림판과 출입을 막던 상자 콜라이더를 뺀다.</summary>
        public bool Enterable;

        /// <summary>Small 은 예전 수치(앞벽 z=-2.2 가 되도록 +Z 로 1.05m)를 그대로 쓴다.
        /// null 이면 몸통 바운즈 중심을 원점에 맞춘다.</summary>
        public Vector3? FixedMeshOffset;
    }

    private static readonly Variant[] Variants =
    {
        new Variant
        {
            Stem = "House_Medieval_Small", CottageName = "PF_Cottage",
            Face = DoorFace.PlusZ, DoorPlane = 2.88f,
            Enterable = false, FixedMeshOffset = new Vector3(0f, 0f, 1.05f),
        },
        new Variant
        {
            Stem = "House_Medieval_Medium", CottageName = "PF_CottageMedieval_Medium",
            Face = DoorFace.PlusZ, DoorPlane = 2.80f, Enterable = false,
        },
        new Variant
        {
            Stem = "House_Medieval_Big", CottageName = "PF_CottageMedieval_Big",
            Face = DoorFace.MinusX, DoorPlane = -4.13f, Enterable = false,
        },
        new Variant
        {
            Stem = "House_Medieval_Large", CottageName = "PF_CottageMedieval_Large",
            Face = DoorFace.MinusX, DoorPlane = -4.21f, Enterable = false,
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

        Debug.LogError($"[HouseDoor] 모르는 오두막입니다: {cottageName}");
    }

    private static void Split(Variant variant)
    {
        string sourcePath = $"{PrefabFolder}/{variant.Stem}.prefab";
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
        if (source == null)
        {
            Debug.LogError($"[HouseDoor] 원본 프리팹이 없습니다: {sourcePath}");
            return;
        }

        MeshFilter sourceFilter = source.GetComponentInChildren<MeshFilter>(true);
        Mesh sourceMesh = sourceFilter.sharedMesh;
        Material[] materials = sourceFilter.GetComponent<Renderer>().sharedMaterials;

        int doorSubMesh = FindSubMesh(materials, DoorMaterialName);
        if (doorSubMesh < 0)
        {
            Debug.LogError($"[HouseDoor] {variant.Stem}: 문짝 재질({DoorMaterialName})이 없습니다.");
            return;
        }

        Vector3[] vertices = sourceMesh.vertices;
        var doorIndices = new List<int>[sourceMesh.subMeshCount];
        var bodyIndices = new List<int>[sourceMesh.subMeshCount];

        int doorTriangles = 0;
        Vector3 doorMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        Vector3 doorMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);

        for (int sub = 0; sub < sourceMesh.subMeshCount; sub++)
        {
            doorIndices[sub] = new List<int>();
            bodyIndices[sub] = new List<int>();

            int[] triangles = sourceMesh.GetTriangles(sub);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]];
                Vector3 b = vertices[triangles[i + 1]];
                Vector3 c = vertices[triangles[i + 2]];

                bool isDoor = sub == doorSubMesh && IsDoorLeaf(variant, a, b, c);
                List<int> target = isDoor ? doorIndices[sub] : bodyIndices[sub];
                target.Add(triangles[i]);
                target.Add(triangles[i + 1]);
                target.Add(triangles[i + 2]);

                if (!isDoor)
                {
                    continue;
                }

                doorTriangles++;
                doorMin = Vector3.Min(doorMin, Vector3.Min(a, Vector3.Min(b, c)));
                doorMax = Vector3.Max(doorMax, Vector3.Max(a, Vector3.Max(b, c)));
            }
        }

        if (doorTriangles == 0)
        {
            Debug.LogError($"[HouseDoor] {variant.Stem}: 문짝 삼각형을 찾지 못했습니다. 판정 수치를 확인하세요.");
            return;
        }

        // 들어갈 수 있는 집은 벽 안쪽 면이 있어야 한다. 한 겹짜리 벽은 안에서 보면
        // 컬링돼 사라지고 바깥 풍경이 그대로 비친다.
        Mesh bodyMesh = BuildMesh(sourceMesh, bodyIndices, addBackFaces: variant.Enterable);
        bodyMesh.name = variant.Stem + "_Body";

        // 문짝은 앞면만 있는 단면이다. 열면 뒷면이 보이므로 뒤집은 면을 더해 준다.
        Mesh doorMesh = BuildMesh(sourceMesh, doorIndices, addBackFaces: true);
        doorMesh.name = variant.Stem + "_DoorLeaf";

        string bodyPath = $"{MeshFolder}/{variant.Stem}_Body.asset";
        string doorPath = $"{MeshFolder}/{variant.Stem}_DoorLeaf.asset";
        SaveMesh(bodyMesh, bodyPath);
        SaveMesh(doorMesh, doorPath);

        RebuildCottage(variant, sourceMesh.bounds, materials, doorMin, bodyPath, doorPath);

        Debug.Log(
            $"[HouseDoor] {variant.Stem}: 문짝 {doorTriangles}삼각형 분리 " +
            $"(bbox {doorMin:F2} ~ {doorMax:F2})\n{bodyPath}\n{doorPath}\n" +
            $"{CottageFolder}/{variant.CottageName}.prefab 재구성 완료");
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

    private static bool IsDoorLeaf(Variant variant, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 center = (a + b + c) / 3f;
        Vector3 normal = Vector3.Cross(b - a, c - a).normalized;

        switch (variant.Face)
        {
            case DoorFace.PlusZ:
                // 문틀 안쪽으로 향한 면(법선 -Z)까지 가져가면 문틀이 뜯긴다. 바깥을 보는 면만.
                return Mathf.Abs(center.z - variant.DoorPlane) <= DoorPlaneTolerance
                    && Mathf.Abs(center.x) <= DoorHalfWidth
                    && center.y >= 0f && center.y <= DoorMaxHeight
                    && normal.z > 0.9f;

            case DoorFace.MinusX:
                return Mathf.Abs(center.x - variant.DoorPlane) <= DoorPlaneTolerance
                    && Mathf.Abs(center.z) <= DoorHalfWidth
                    && center.y >= 0f && center.y <= DoorMaxHeight
                    && normal.x < -0.9f;
        }

        return false;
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
        }

        mesh.RecalculateBounds();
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
        Variant variant, Bounds meshBounds, Material[] materials, Vector3 doorMin,
        string bodyMeshPath, string doorMeshPath)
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

            // 문짝의 경첩 위치와, 경첩에서 문짝 메쉬까지의 되돌림 오프셋. 문짝 정점은
            // 메쉬 로컬 좌표 그대로이므로 leaf.localPosition = -hinge 로 두면 제자리다.
            Vector3 hingeLocal = variant.Face == DoorFace.PlusZ
                ? new Vector3(doorMin.x, 0f, variant.DoorPlane)
                : new Vector3(variant.DoorPlane, 0f, doorMin.z);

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
                backdrop.GetComponent<MeshRenderer>().sharedMaterial = LoadOrCreateDarkMaterial();
            }

            var hinge = new GameObject("DoorHinge");
            hinge.transform.SetParent(holder.transform, false);
            hinge.transform.localPosition = hingeLocal;
            hinge.AddComponent<HouseDoor>();

            var leaf = new GameObject("DoorLeaf");
            leaf.transform.SetParent(hinge.transform, false);
            leaf.transform.localPosition = -hingeLocal;
            leaf.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(doorMeshPath);
            leaf.AddComponent<MeshRenderer>().sharedMaterials = materials;

            // 프리팹 공간에서의 집 바운즈. 문 z, 깃발 높이, 실내 크기 계산에 쓴다.
            Bounds prefabBounds = new Bounds(meshOffset + rotatedCenter, RotatedSize(rotation, meshBounds.size));
            float doorZ = prefabBounds.min.z;

            ConfigureCollider(root, prefabBounds, variant.Enterable);
            ConfigureHouse(root, prefabBounds, doorZ);

            if (variant.Enterable)
            {
                BuildInterior(root, prefabBounds, materials);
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
    /// 배달 존은 문 앞, 깃발은 지붕 뒤쪽 위다. 예전엔 Small 크기로 박혀 있어서 큰 집은
    /// 깃발이 지붕에 묻히고 슬롯이 집 안에 들어갔다.</summary>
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

    /// <summary>바닥과 조명. 벤더 집은 껍데기뿐이라 바닥이 없고, 벽 안쪽 면은 빛을 못
    /// 받아 검다. 바닥은 얇은 판 하나로 충분하고(콜라이더는 지면이 맡는다), 조명은
    /// 천장 없이 지붕 밑까지 비추도록 범위를 집 크기로 잡는다.</summary>
    private static void BuildInterior(GameObject root, Bounds prefabBounds, Material[] materials)
    {
        var interior = new GameObject("Interior");
        interior.transform.SetParent(root.transform, false);

        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Floor";
        Object.DestroyImmediate(floor.GetComponent<Collider>());
        floor.transform.SetParent(interior.transform, false);
        floor.transform.localPosition = new Vector3(prefabBounds.center.x, 0.02f, prefabBounds.center.z);
        floor.transform.localScale = new Vector3(
            Mathf.Max(1f, prefabBounds.size.x - 0.9f), 0.04f, Mathf.Max(1f, prefabBounds.size.z - 0.9f));
        int floorMaterial = FindSubMesh(materials, FloorMaterialName);
        floor.GetComponent<MeshRenderer>().sharedMaterial =
            floorMaterial >= 0 ? materials[floorMaterial] : LoadOrCreateDarkMaterial();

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

    private static Material LoadOrCreateDarkMaterial()
    {
        const string path = MeshFolder + "/M_DoorwayDark.mat";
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
