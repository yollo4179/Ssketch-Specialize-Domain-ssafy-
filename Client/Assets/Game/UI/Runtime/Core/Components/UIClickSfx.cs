using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 화면 안의 <see cref="Button"/>에 공통 클릭음을 겁니다.
/// </summary>
/// <remarks>
/// <see cref="WeaponAudio"/>와 같은 관례입니다 — 부르는 쪽이 <c>GameInstance</c> →
/// <c>Services</c> → <c>Audio</c> 를 더듬지 않도록 여기 모으고, 서비스가 아직 없으면
/// (부팅 전, 씬 단독 실행) <b>조용히 아무것도 하지 않습니다</b>. 소리 하나 때문에
/// 버튼이 안 눌리는 쪽이 더 나쁩니다.
///
/// <b>버튼마다 손으로 달지 않는 이유</b>는 지금 버튼을 만드는 경로가 둘이기 때문입니다.
/// <see cref="UIBase.GetButton"/>으로 이름을 찾아 쓰는 화면이 있고, <c>[SerializeField]</c>
/// 로 직접 물고 있는 화면이 있습니다(<c>UI_SettingsModal</c>). 어느 한쪽만 고치면 나머지
/// 절반이 조용합니다. 그래서 경로를 묻지 않고 <b>자식에 달린 버튼을 전부</b> 훑습니다.
/// </remarks>
public static class UIClickSfx
{
    /// <summary>
    /// <paramref name="root"/> 아래의 모든 버튼에 클릭음을 답니다. 꺼져 있는 것도 포함합니다.
    /// </summary>
    /// <remarks>
    /// <b>같은 버튼에 두 번 달리지 않습니다.</b> 이미 단 버튼에는 <see cref="UIClickSfxMark"/>를
    /// 남겨 두고 다음 번에는 건너뜁니다 — 화면은 열고 닫을 때마다 다시 훑으므로, 표시가
    /// 없으면 두 번째 열 때부터 소리가 겹쳐 울립니다.
    ///
    /// 목록 행처럼 화면이 열린 뒤에 생기는 버튼은 이 훑기에 잡히지 않습니다. 만든 쪽에서
    /// 새 행을 넘겨 한 번 더 부르십시오.
    /// </remarks>
    public static void Attach(GameObject root)
    {
        if (root == null) return;

        Button[] buttons = root.GetComponentsInChildren<Button>(true);
        for (int index = 0; index < buttons.Length; index++)
        {
            Button button = buttons[index];
            if (button == null || button.GetComponent<UIClickSfxMark>() != null) continue;

            button.gameObject.AddComponent<UIClickSfxMark>();
            button.onClick.AddListener(Play);
        }
    }

    /// <summary>클릭음을 한 번 울립니다. 2D라 거리와 무관합니다.</summary>
    public static void Play()
    {
        // Instance 가 아니라 Current 입니다. Instance 는 없으면 @GameInstance 를 새로 만들고
        // DontDestroyOnLoad 까지 부릅니다 - 버튼 한 번 눌렀다고 게임 인스턴스가 생겨서는 안 되고,
        // 에디트 모드 테스트에서는 그 자체가 오류로 잡힙니다.
        // UnityEngine.Object 는 파괴된 뒤에도 ?. 에는 null 로 안 잡힙니다. 명시적으로 뺍니다.
        GameInstance instance = GameInstance.Current;
        AppServices services = instance != null ? instance.Services : null;
        if (services == null) return;

        services.Audio.PlaySfx(eSfxId.UI_BUTTON_CLICK);
    }
}
