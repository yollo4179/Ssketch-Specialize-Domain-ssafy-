using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 벤더 집 메쉬(House_Medieval_Small)에 통째로 붙어 있는 문짝을 별도 메쉬로 떼어내고,
/// <c>PF_Cottage</c>를 "몸통 + 경첩 + 문짝" 구조로 다시 세운다.
///
/// 팩 원본은 문이 벽에 박힌 단일 메쉬라 회전시킬 수가 없다. 그래서 삼각형 단위로 갈라
/// 메쉬 두 개(<c>*_Body</c>, <c>*_DoorLeaf</c>)를 만들어 저장한다 — 만들어진 메쉬는
/// 벤더 에셋에서 파생된 것이므로 원본과 같은 <c>ThirdPartyUsed/</c> 아래에 둔다.
///
/// 문짝 판정은 좌표로 한다. 문짝은 앞면(+Z) 평면 z=2.88에 놓인, 바깥을 보는(법선 +Z)
/// 갈색(M_11) 삼각형들이다. 양옆 x≈±0.6의 기둥과 위쪽 상인방은 문틀이라 몸통에 남긴다.
/// 다른 집으로 바꾸면 이 수치를 다시 재야 한다(문짝 bbox는 콘솔에 찍는다).
/// </summary>
public static class HouseDoorSplitter
{
    private const string SourcePrefab =
        "Assets/ThirdPartyUsed/polyperfect/Low Poly Ultimate Pack/_M/Prefabs_M/Medieval_M/House_Medieval_Small.prefab";
    private const string MeshFolder =
        "Assets/ThirdPartyUsed/polyperfect/Low Poly Ultimate Pack/_M/Meshes_M/Medieval_M";
    private const string BodyMeshPath = MeshFolder + "/House_Medieval_Small_Body.asset";
    private const string DoorMeshPath = MeshFolder + "/House_Medieval_Small_DoorLeaf.asset";
    private const string CottagePrefab = "Assets/Game/Features/Drawing/Prefabs/PF_Cottage.prefab";

    /// <summary>문짝이 놓인 평면과 범위. 벤더 메쉬 로컬 좌표다.</summary>
    private const float DoorPlaneZ = 2.88f;
    private const float DoorPlaneTolerance = 0.03f;
    private const float DoorHalfWidth = 0.56f;
    private const float DoorMaxHeight = 2.0f;

    /// <summary>문짝이 쓰는 서브메쉬(M_11_Brown_Medium). 문틀·벽과 재질이 갈린다.</summary>
    private const int DoorSubMesh = 1;

    /// <summary>PF_Cottage 안에서 벤더 메쉬가 놓이는 자세 — 문이 -Z(마을 중심)를 보도록
    /// 180도 돌리고, 앞벽이 z=-2.2에 오도록 +Z로 1.05m 민 값이다.</summary>
    private static readonly Vector3 MeshOffset = new Vector3(0f, 0f, 1.05f);

    [MenuItem("Tools/Third Party/6. 오두막 문 분리 + PF_Cottage 재구성")]
    private static void Split()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePrefab);
        if (source == null)
        {
            Debug.LogError($"[HouseDoor] 원본 프리팹이 없습니다: {SourcePrefab}");
            return;
        }

        MeshFilter sourceFilter = source.GetComponentInChildren<MeshFilter>(true);
        Mesh sourceMesh = sourceFilter.sharedMesh;
        Material[] materials = sourceFilter.GetComponent<Renderer>().sharedMaterials;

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

                List<int> target = IsDoorLeaf(sub, a, b, c) ? doorIndices[sub] : bodyIndices[sub];
                target.Add(triangles[i]);
                target.Add(triangles[i + 1]);
                target.Add(triangles[i + 2]);

                if (target != doorIndices[sub])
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
            Debug.LogError("[HouseDoor] 문짝 삼각형을 찾지 못했습니다. 판정 수치를 확인하세요.");
            return;
        }

        Mesh bodyMesh = BuildMesh(sourceMesh, bodyIndices, addBackFaces: false);
        bodyMesh.name = "House_Medieval_Small_Body";

        // 문짝은 앞면만 있는 단면이다. 열면 뒷면이 보이므로 뒤집은 면을 더해 준다.
        Mesh doorMesh = BuildMesh(sourceMesh, doorIndices, addBackFaces: true);
        doorMesh.name = "House_Medieval_Small_DoorLeaf";

        SaveMesh(bodyMesh, BodyMeshPath);
        SaveMesh(doorMesh, DoorMeshPath);

        float hingeX = doorMin.x;
        RebuildCottage(materials, hingeX);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log(
            $"[HouseDoor] 문짝 {doorTriangles}삼각형 분리 (bbox {doorMin:F2} ~ {doorMax:F2}), " +
            $"경첩 x={hingeX:F2}\n{BodyMeshPath}\n{DoorMeshPath}\n{CottagePrefab} 재구성 완료");
    }

    private static bool IsDoorLeaf(int subMesh, Vector3 a, Vector3 b, Vector3 c)
    {
        if (subMesh != DoorSubMesh)
        {
            return false;
        }

        Vector3 center = (a + b + c) / 3f;
        if (Mathf.Abs(center.z - DoorPlaneZ) > DoorPlaneTolerance)
        {
            return false;
        }

        if (Mathf.Abs(center.x) > DoorHalfWidth || center.y < 0f || center.y > DoorMaxHeight)
        {
            return false;
        }

        // 문틀 안쪽으로 향한 면(법선 -Z)까지 가져가면 문틀이 뜯긴다. 바깥을 보는 면만.
        Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
        return normal.z > 0.9f;
    }

    private static Mesh BuildMesh(Mesh source, List<int>[] perSubMesh, bool addBackFaces)
    {
        var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };

        // 정점 배열은 원본을 그대로 쓴다. 쓰이지 않는 정점이 남지만(메쉬 2개가 각각
        // 1,693개), 인덱스를 다시 매기다 실수하는 것보다 안전하고 용량도 무시할 수준이다.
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

    /// <summary>PF_Cottage를 몸통 + 경첩 + 문짝 구조로 다시 만든다.</summary>
    private static void RebuildCottage(Material[] materials, float hingeX)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(CottagePrefab);
        try
        {
            Transform old = root.transform.Find("HouseMesh");
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            // 벤더 메쉬 좌표계를 그대로 쓰는 부모. 아래 자식들의 좌표는 전부 메쉬 로컬이다.
            var holder = new GameObject("HouseMesh");
            holder.transform.SetParent(root.transform, false);
            holder.transform.localPosition = MeshOffset;
            holder.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            holder.transform.SetSiblingIndex(0);

            var body = new GameObject("Body");
            body.transform.SetParent(holder.transform, false);
            Mesh bodyMesh = AssetDatabase.LoadAssetAtPath<Mesh>(BodyMeshPath);
            body.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
            body.AddComponent<MeshRenderer>().sharedMaterials = materials;
            body.AddComponent<MeshCollider>().sharedMesh = bodyMesh;

            // 문을 열면 집 안이 그대로 뚫려 보인다 — 벽이 한 겹이라 반대편 풍경까지 비친다.
            // 문틀 바로 뒤에 어두운 판을 세워 "안이 어둡다"로 보이게 한다. Quad는 한쪽 면만
            // 있어서 방향을 잘못 잡으면 통째로 안 보이므로, 방향을 안 타는 얇은 큐브를 쓴다.
            var backdrop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backdrop.name = "DoorwayBackdrop";
            Object.DestroyImmediate(backdrop.GetComponent<Collider>());
            backdrop.transform.SetParent(holder.transform, false);
            // 문틀 안쪽(폭 약 1.02m, 높이 약 2.0m)보다 넉넉하게 잡는다 — 딱 맞추면 위쪽
            // 틈으로 반대편 벽의 창문이 비친다.
            backdrop.transform.localPosition = new Vector3(0f, 1.15f, DoorPlaneZ - 0.10f);
            backdrop.transform.localScale = new Vector3(1.30f, 2.40f, 0.06f);
            backdrop.GetComponent<MeshRenderer>().sharedMaterial = LoadOrCreateDarkMaterial();

            var hinge = new GameObject("DoorHinge");
            hinge.transform.SetParent(holder.transform, false);
            hinge.transform.localPosition = new Vector3(hingeX, 0f, DoorPlaneZ);
            hinge.AddComponent<HouseDoor>();

            var leaf = new GameObject("DoorLeaf");
            leaf.transform.SetParent(hinge.transform, false);
            leaf.transform.localPosition = new Vector3(-hingeX, 0f, -DoorPlaneZ);
            leaf.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(DoorMeshPath);
            leaf.AddComponent<MeshRenderer>().sharedMaterials = materials;

            PrefabUtility.SaveAsPrefabAsset(root, CottagePrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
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
