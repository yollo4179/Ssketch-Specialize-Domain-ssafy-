using System;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// 어느 화면에서 어떤 곡이 흐르는지 고정합니다.
/// </summary>
/// <remarks>
/// 음악은 <b>틀렸어도 조용히 굴러갑니다</b> — 빌드도 되고 예외도 없고, 밤에 낮 곡이
/// 흘러도 로그가 남지 않습니다. 사람이 귀로 잡아야 하는 종류의 고장이라, 규칙만이라도
/// 여기서 못박아 둡니다.
/// </remarks>
public sealed class BgmPlanTests
{
    private static eBgmId Resolve(
        eSceneId scene, GamePhase phase = GamePhase.Day, bool night = false)
    {
        Assert.IsTrue(
            BgmPlan.TryResolve(SceneCatalog.GetSceneName(scene), phase, night, out eBgmId id),
            $"{scene} 에 곡이 정해져 있지 않습니다.");
        return id;
    }

    /// <summary>
    /// 로비가 시작 화면과 같은 곡이어야 하는 것은 취향이 아니라 이어짐 때문입니다 —
    /// 번호가 다르면 방 목록을 열고 닫을 때마다 곡이 끊고 다시 시작합니다.
    /// </summary>
    [Test]
    public void 시작화면과_로비는_같은_곡이다()
    {
        Assert.AreEqual(eBgmId.START_MENU_DAY, Resolve(eSceneId.Start));
        Assert.AreEqual(eBgmId.START_MENU_DAY, Resolve(eSceneId.Lobby));
    }

    /// <summary>
    /// 메인 화면은 아무 곳이나 누르면 낮↔밤 그림이 바뀝니다. 그림만 바뀌고 곡이 그대로면
    /// 밤 화면에 낮 곡이 흘러 어긋납니다.
    /// </summary>
    [Test]
    public void 메인화면_밤_스킨은_곡도_바뀐다()
    {
        Assert.AreEqual(
            eBgmId.START_MENU_NIGHT, Resolve(eSceneId.Start, night: true));
        Assert.AreNotEqual(
            Resolve(eSceneId.Start, night: true), Resolve(eSceneId.Start),
            "낮과 밤이 같은 곡이면 스킨을 바꾼 티가 나지 않습니다.");
    }

    /// <summary>
    /// 밤으로 바꿔 두고 방 목록에 들어갔을 때 곡만 낮으로 돌아오면, 같은 화면인데 음악이
    /// 뒤바뀐 것처럼 들립니다. 스킨 선택은 취향이라 화면을 옮겨도 유지합니다.
    /// </summary>
    [Test]
    public void 밤_스킨은_로비까지_따라간다()
    {
        Assert.AreEqual(
            eBgmId.START_MENU_NIGHT, Resolve(eSceneId.Lobby, night: true));
    }

    /// <summary>
    /// 스킨은 메인 화면의 것입니다 — 대기방·인게임·엔딩은 자기 곡이 있어야 합니다.
    /// (인게임의 밤은 스킨이 아니라 <see cref="GamePhase.Night"/>가 정합니다.)
    /// </summary>
    [Test]
    public void 밤_스킨은_게임_안까지_번지지_않는다()
    {
        Assert.AreEqual(
            eBgmId.WAITING_ROOM, Resolve(eSceneId.WaitingRoom, night: true));
        Assert.AreEqual(
            eBgmId.DAY_DRAWING, Resolve(eSceneId.InGame, GamePhase.Day, night: true));
        Assert.AreEqual(
            eBgmId.ENDING_CUTSCENE, Resolve(eSceneId.Ending, night: true));
    }

    [Test]
    public void 대기방과_엔딩은_전용_곡이다()
    {
        Assert.AreEqual(eBgmId.WAITING_ROOM, Resolve(eSceneId.WaitingRoom));
        Assert.AreEqual(eBgmId.ENDING_CUTSCENE, Resolve(eSceneId.Ending));
    }

    [Test]
    public void 인게임은_페이즈마다_곡이_갈린다()
    {
        Assert.AreEqual(eBgmId.DAY_DRAWING, Resolve(eSceneId.InGame, GamePhase.Day));
        Assert.AreEqual(eBgmId.NIGHT_SABOTAGE, Resolve(eSceneId.InGame, GamePhase.Night));
        Assert.AreEqual(eBgmId.MORNING_REVIEW, Resolve(eSceneId.InGame, GamePhase.Morning));
    }

    /// <summary>
    /// 로딩 화면에서 false 를 돌려주는 것은 "조용히 하라"가 아니라 "그대로 두라"입니다.
    /// 여기서 곡을 멈추면 다음 씬이 같은 곡을 다시 거는 동안 짧은 무음이 생깁니다.
    /// </summary>
    [Test]
    public void 로딩과_개발용_씬은_곡을_정하지_않는다()
    {
        Assert.IsFalse(
            BgmPlan.TryResolve(SceneCatalog.GetSceneName(eSceneId.Loading),
                GamePhase.Day, false, out eBgmId loading),
            "로딩 화면이 곡을 바꾸면 안 됩니다.");
        Assert.AreEqual(eBgmId.NONE, loading);

        Assert.IsFalse(
            BgmPlan.TryResolve("NetworkTest", GamePhase.Day, false, out _),
            "개발용 씬은 음악을 건드리지 않습니다.");
        Assert.IsFalse(
            BgmPlan.TryResolve("DrawingSandbox", GamePhase.Night, true, out _),
            "샌드박스 씬은 음악을 건드리지 않습니다.");
    }

    /// <summary>
    /// <c>eBgmId</c> 주석이 정한 구간(100 화면 / 200 페이즈 / 300 특수)을 지킵니다.
    /// 번호는 카탈로그가 곡을 물고 있는 열쇠라 한 번 정하면 못 바꿉니다 — 새 곡을
    /// 아무 구간에나 붙이기 시작하면 되돌릴 수 없습니다.
    /// </summary>
    [Test]
    public void 번호_구간_규약을_지킨다()
    {
        Assert.AreEqual(1, (int)eBgmId.START_MENU_DAY / 100, "화면 곡은 100번대입니다.");
        Assert.AreEqual(1, (int)eBgmId.WAITING_ROOM / 100, "화면 곡은 100번대입니다.");
        Assert.AreEqual(1, (int)eBgmId.START_MENU_NIGHT / 100, "화면 곡은 100번대입니다.");
        Assert.AreEqual(2, (int)eBgmId.DAY_DRAWING / 100, "페이즈 곡은 200번대입니다.");
        Assert.AreEqual(2, (int)eBgmId.NIGHT_SABOTAGE / 100, "페이즈 곡은 200번대입니다.");
        Assert.AreEqual(2, (int)eBgmId.MORNING_REVIEW / 100, "페이즈 곡은 200번대입니다.");
        Assert.AreEqual(3, (int)eBgmId.ENDING_CUTSCENE / 100, "특수 곡은 300번대입니다.");
    }

    /// <summary>
    /// 표에 번호를 적어도 카탈로그에 곡을 잇지 않으면 <b>아무 소리도 나지 않습니다</b>
    /// (경고 한 줄만 남습니다). 번호를 추가하고 카탈로그를 잊는 것이 가장 흔한 실수라
    /// 여기서 막습니다.
    /// </summary>
    [Test]
    public void 모든_번호가_카탈로그에_연결되어_있다()
    {
        var catalog = Resources.Load<AudioCatalog>("AudioCatalog");
        Assert.IsNotNull(catalog, "Resources 에 AudioCatalog 이 없습니다.");

        foreach (eBgmId id in Enum.GetValues(typeof(eBgmId)))
        {
            if (id == eBgmId.NONE) continue;

            Assert.IsTrue(catalog.TryGetBgm(id, out AudioCatalog.BgmEntry entry),
                $"{id} 가 AudioCatalog 에 없습니다. 번호만 추가하면 소리가 나지 않습니다.");
            Assert.IsNotNull(entry.Clip, $"{id} 에 곡이 비어 있습니다.");
        }
    }
}
