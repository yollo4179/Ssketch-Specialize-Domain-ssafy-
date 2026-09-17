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
    private static eBgmId Resolve(eSceneId scene, GamePhase phase = GamePhase.Day)
    {
        Assert.IsTrue(
            BgmPlan.TryResolve(SceneCatalog.GetSceneName(scene), phase, out eBgmId id),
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
        Assert.AreEqual(eBgmId.START_MENU, Resolve(eSceneId.Start));
        Assert.AreEqual(eBgmId.START_MENU, Resolve(eSceneId.Lobby));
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
                GamePhase.Day, out eBgmId loading),
            "로딩 화면이 곡을 바꾸면 안 됩니다.");
        Assert.AreEqual(eBgmId.NONE, loading);

        Assert.IsFalse(
            BgmPlan.TryResolve("NetworkTest", GamePhase.Day, out _),
            "개발용 씬은 음악을 건드리지 않습니다.");
        Assert.IsFalse(
            BgmPlan.TryResolve("DrawingSandbox", GamePhase.Night, out _),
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
        Assert.AreEqual(1, (int)eBgmId.START_MENU / 100, "화면 곡은 100번대입니다.");
        Assert.AreEqual(1, (int)eBgmId.WAITING_ROOM / 100, "화면 곡은 100번대입니다.");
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
