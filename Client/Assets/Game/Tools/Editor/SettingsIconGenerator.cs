#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 설정 창 모달과 헤더에 쓰는 기호 아이콘을 PNG 스프라이트로 생성합니다.
///
/// <para><b>왜 폰트 문자를 쓰지 않는가.</b> 처음에는 <c>↶</c>(U+21B6), <c>✎</c>(U+270E),
/// <c>▣</c>(U+25A3)를 TMP 텍스트로 찍었는데, 문화재돌봄체에 이 세 글리프가 모두 없어서
/// 실행하면 전부 <c>□</c>로 치환됐습니다. 폴백 폰트를 얹으면 그 글자만 서체가 달라지므로,
/// 디자인 킷 §1("다른 서체를 섞지 않는다")에 맞게 <b>스프라이트로 그립니다.</b></para>
///
/// <para>흰색 실루엣으로 그리고 <c>Image.color</c>로 크레용색을 입힙니다. 색을 굽지 않아야
/// 비활성·강조 상태에서 같은 스프라이트를 다시 쓸 수 있습니다.</para>
///
/// <para>거리장(SDF)으로 그려 가장자리를 부드럽게 만듭니다. 선은 둥근 끝(rounded cap)을
/// 쓰는데, 손으로 그린 크레용 표시와 어울리고 작은 크기에서 끝이 뭉개지지 않습니다.</para>
/// </summary>
public static class SettingsIconGenerator
{
    private const string TextureFolder = "Assets/Game/UI/Settings/Textures";
    private const string GeneratedMarker = "settings-icons-v4";
    private const int Size = 128;

    public const string RevertIconPath = TextureFolder + "/icon_revert.png";
    public const string PencilIconPath = TextureFolder + "/icon_pencil.png";
    public const string MonitorIconPath = TextureFolder + "/icon_monitor.png";
    public const string RingIconPath = TextureFolder + "/icon_ring.png";

    [MenuItem("Tools/SSketch/설정 아이콘 재생성")]
    public static void Regenerate() => Generate(true);

    public static void EnsureIcons() => Generate(false);

    private static void Generate(bool force)
    {
        EnsureFolder();

        if (!force
            && AssetImporter.GetAtPath(RevertIconPath)?.userData == GeneratedMarker
            && AssetImporter.GetAtPath(PencilIconPath)?.userData == GeneratedMarker
            && AssetImporter.GetAtPath(MonitorIconPath)?.userData == GeneratedMarker
            && AssetImporter.GetAtPath(RingIconPath)?.userData == GeneratedMarker)
        {
            return;
        }

        Write(RevertIconPath, DrawRevert);
        Write(PencilIconPath, DrawPencil);
        Write(MonitorIconPath, DrawMonitor);
        Write(RingIconPath, DrawRing);
        LogPrinter.Log(LogTag.SettingsIconGenerator, "[SettingsIconGenerator] 설정 아이콘 4종을 생성했습니다.");
    }

    private static void EnsureFolder()
    {
        if (AssetDatabase.IsValidFolder(TextureFolder))
            return;

        if (!AssetDatabase.IsValidFolder("Assets/Game/UI/Settings"))
            AssetDatabase.CreateFolder("Assets/Game/UI", "Settings");
        AssetDatabase.CreateFolder("Assets/Game/UI/Settings", "Textures");
    }

    private static void Write(string path, Func<Vector2, float> shape)
    {
        Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[Size * Size];

        // 화소 중심을 0~1로 정규화합니다. 가장자리 부드럽기는 한 화소 남짓이면 충분합니다.
        const float antiAlias = 1.4f / Size;
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                Vector2 point = new Vector2((x + .5f) / Size, (y + .5f) / Size);
                float distance = shape(point);
                float alpha = Mathf.Clamp01(.5f - distance / (antiAlias * 2f));
                pixels[y * Size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        File.WriteAllBytes(Path.GetFullPath(path), texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.spritePixelsPerUnit = 100f;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.userData = GeneratedMarker;
        importer.SaveAndReimport();
    }

    // ---- 모양 --------------------------------------------------------------
    // 각 함수는 "도형 표면까지의 부호 있는 거리"를 돌려줍니다. 음수가 안쪽입니다.

    /// <summary>되돌림 화살표입니다. 위를 덮는 호를 그리고 왼쪽 끝에 아래를 향한 촉을 답니다.</summary>
    private static float DrawRevert(Vector2 p)
    {
        Vector2 center = new Vector2(.5f, .48f);
        const float radius = .26f;
        const float half = .055f;

        // 촉이 붙는 170°에서 호를 끊습니다. 180°까지 끌고 가면 촉의 한쪽 날개가
        // 호 안에 묻혀 화살표로 읽히지 않습니다.
        float distance = Arc(p, center, radius, -15f, 160f) - half;

        // 촉은 선 두 개가 아니라 채운 삼각형입니다. 선으로 그리면 호와 겹치는 쪽이
        // 뭉쳐서 두께만 늘어난 것처럼 보입니다.
        // 밑변은 선 두께(0.11)의 두 배 넘게 잡습니다. 좁으면 호가 그냥 굵어진 것처럼 보입니다.
        Vector2[] head =
        {
            new Vector2(.24f, .345f),
            new Vector2(.105f, .50f),
            new Vector2(.375f, .50f)
        };

        return Mathf.Min(distance, Polygon(p, head));
    }

    /// <summary>연필입니다. 뾰족한 촉과 몸통을 한 덩어리 다각형으로 그립니다.</summary>
    private static float DrawPencil(Vector2 p)
    {
        Vector2 along = new Vector2(.7071f, .7071f);
        Vector2 across = new Vector2(-.7071f, .7071f);
        Vector2 tip = new Vector2(.22f, .22f);
        Vector2 end = new Vector2(.78f, .78f);
        const float half = .085f;
        const float shoulder = .2f;

        Vector2[] body =
        {
            tip,
            tip + along * shoulder - across * half,
            end - across * half,
            end + across * half,
            tip + along * shoulder + across * half
        };

        float distance = Polygon(p, body);

        // 촉과 몸통을 나누는 띠 하나. 없으면 작은 크기에서 그냥 막대로 보입니다.
        Vector2 band = tip + along * (shoulder + .055f);
        float bandDistance = Mathf.Max(
            Segment(p, band - across * half, band + across * half) - .022f,
            distance);
        return Mathf.Min(distance, bandDistance);
    }

    /// <summary>모니터입니다. 둥근 사각 테두리와 받침으로 그립니다.</summary>
    private static float DrawMonitor(Vector2 p)
    {
        // 화면을 위로 올려 목이 보일 자리를 냅니다. 받침과 화면이 붙으면 목이 사라져
        // 모니터가 아니라 상자처럼 보입니다.
        const float half = .048f;
        float screen = Mathf.Abs(RoundBox(p, new Vector2(.5f, .585f), new Vector2(.32f, .205f), .055f)) - half;
        float neck = Segment(p, new Vector2(.5f, .38f), new Vector2(.5f, .235f)) - .045f;
        float stand = Segment(p, new Vector2(.32f, .205f), new Vector2(.68f, .205f)) - half;
        return Mathf.Min(screen, Mathf.Min(neck, stand));
    }

    /// <summary>모달 기호를 감싸는 동그라미입니다. 반지름을 조금씩 흔들어 손으로 그린 느낌을 냅니다.</summary>
    private static float DrawRing(Vector2 p)
    {
        Vector2 center = new Vector2(.5f, .5f);
        Vector2 offset = p - center;
        float angle = Mathf.Atan2(offset.y, offset.x);
        // 완벽한 원은 크레용 표시와 어울리지 않습니다. 두 개의 느린 파동으로 살짝 일그러뜨립니다.
        float radius = .42f + Mathf.Sin(angle * 2f + .7f) * .012f + Mathf.Sin(angle * 3f) * .008f;
        return Mathf.Abs(offset.magnitude - radius) - .032f;
    }

    // ---- 거리 함수 ----------------------------------------------------------

    private static float Segment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 pa = p - a;
        Vector2 ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
        return (pa - ba * h).magnitude;
    }

    /// <summary>호입니다. 짧은 선분으로 잘게 나눠 최솟값을 취합니다.</summary>
    private static float Arc(Vector2 p, Vector2 center, float radius, float fromDegrees, float toDegrees)
    {
        const int steps = 72;
        float best = float.MaxValue;
        Vector2 previous = PointOnCircle(center, radius, fromDegrees);
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            Vector2 current = PointOnCircle(center, radius, Mathf.Lerp(fromDegrees, toDegrees, t));
            best = Mathf.Min(best, Segment(p, previous, current));
            previous = current;
        }

        return best;
    }

    private static Vector2 PointOnCircle(Vector2 center, float radius, float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        return center + new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * radius;
    }

    private static float RoundBox(Vector2 p, Vector2 center, Vector2 halfSize, float radius)
    {
        Vector2 d = new Vector2(
            Mathf.Abs(p.x - center.x) - halfSize.x + radius,
            Mathf.Abs(p.y - center.y) - halfSize.y + radius);
        float outside = new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude;
        return outside + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - radius;
    }

    /// <summary>볼록·오목 모두 되는 다각형 거리입니다. 안쪽이 음수입니다.</summary>
    private static float Polygon(Vector2 p, IReadOnlyList<Vector2> vertices)
    {
        float distance = float.MaxValue;
        bool inside = false;
        for (int i = 0, j = vertices.Count - 1; i < vertices.Count; j = i++)
        {
            distance = Mathf.Min(distance, Segment(p, vertices[i], vertices[j]));
            bool crosses = vertices[i].y > p.y != vertices[j].y > p.y;
            if (crosses)
            {
                float x = (vertices[j].x - vertices[i].x) * (p.y - vertices[i].y)
                    / (vertices[j].y - vertices[i].y) + vertices[i].x;
                if (p.x < x)
                    inside = !inside;
            }
        }

        return inside ? -distance : distance;
    }
}
#endif
