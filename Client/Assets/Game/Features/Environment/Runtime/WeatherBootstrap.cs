using UnityEngine;

/// <summary>
/// 날씨 상태 오브젝트와 월드 콘솔을 씬에 세웁니다. <c>InGameEntryPoint.Start()</c>에서
/// 다른 Bootstrap과 같은 자리에 한 번 호출됩니다.
///
/// 콘솔을 프리팹이 아니라 프리미티브로 조립하는 이유는 아직 룩이 확정되지 않았기
/// 때문입니다. 낮/밤 콘솔(<c>PF_DayNightConsole</c>)처럼 모양이 정해지면 프리팹으로
/// 승격하고 <c>ePrefabId</c>에 등록하는 것이 맞습니다.
/// </summary>
public static class WeatherBootstrap
{
    private const float HiddenDebugConsoleY = -1000f;

    public static void EnsureBuilt(MapLayoutConfig layout, WeatherConfig weatherConfig = null)
    {
        if (Object.FindFirstObjectByType<WeatherController>() != null)
        {
            return;
        }

        GameObject root = new GameObject("Weather");
        WeatherController controller = root.AddComponent<WeatherController>();
        controller.SetConfig(weatherConfig);

        // 날씨 기능은 유지하되 디버그 조작부만 플레이어에게 보이지 않게 지하에 둔다.
        BuildConsole(layout);
    }

    private static void BuildConsole(MapLayoutConfig layout)
    {
        Vector3 position = MapLayoutConfig.PositionOnRing(
            layout.WeatherConsoleRadius, layout.WeatherConsoleAngleDeg);

        // 중앙을 향하는 회전은 지상 X/Z 좌표로 먼저 계산한다. Y를 내린 뒤 normalized를
        // 사용하면 콘솔이 지상을 향해 기울어진다.
        Quaternion rotation = Quaternion.LookRotation(-position.normalized, Vector3.up);
        position.y = HiddenDebugConsoleY;

        GameObject console = new GameObject("WeatherConsole");
        console.transform.position = position;

        // 낮/밤 콘솔과 같은 규칙 — 정면이 마을 중앙(플레이어가 오는 쪽)을 보게 한다.
        console.transform.rotation = rotation;

        GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
        post.name = "Post";
        post.transform.SetParent(console.transform, false);
        post.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        post.transform.localScale = new Vector3(0.22f, 1f, 0.22f);
        post.GetComponent<Renderer>().sharedMaterial =
            RuntimeMaterial(new Color(0.28f, 0.30f, 0.34f));

        GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        panel.name = "Panel";
        panel.transform.SetParent(console.transform, false);
        panel.transform.localPosition = new Vector3(0f, 1.05f, 0.06f);
        panel.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
        panel.transform.localScale = new Vector3(0.62f, 0.42f, 0.06f);

        // 콜라이더는 기둥 것만 남긴다 — 패널까지 있으면 상호작용 레이가 두 번 맞는다.
        Object.Destroy(panel.GetComponent<Collider>());

        Renderer panelRenderer = panel.GetComponent<Renderer>();
        panelRenderer.sharedMaterial = RuntimeMaterial(Color.white);

        WeatherButton button = console.AddComponent<WeatherButton>();
        button.Configure(panelRenderer);
    }

    /// <summary>URP 기본 셰이더로 런타임 머티리얼을 만듭니다. 프리팹으로 저장되지 않는
    /// 씬 인스턴스라 에셋 유실 문제가 없습니다.</summary>
    private static Material RuntimeMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                        ?? Shader.Find("Standard");
        Material material = new Material(shader) { name = "RuntimeWeatherConsole" };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        return material;
    }
}
