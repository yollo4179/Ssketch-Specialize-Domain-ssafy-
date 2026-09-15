using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// 결투장의 승부 규칙을 고정합니다 — <b>밀려 떨어지면 진다</b> 하나입니다.
/// </summary>
/// <remarks>
/// 판정을 <see cref="DuelArenaStage"/>에서 떼어 낸 이유가 이 파일입니다. 실제로 사람을
/// 밀어 떨어뜨려 보지 않고도 "언제 지는가"를 좌표로 먹여 확인할 수 있어야, 원판 크기나
/// 장외 높이를 바꿀 때 규칙이 조용히 뒤집히지 않습니다.
///
/// 특히 <b>동시 탈락</b>을 검사합니다. 마지막 둘이 같이 떨어졌을 때 아무나 이기게 하면,
/// 동점을 조용히 가리지 않기로 한 팀 결정 d6을 결투장에서 다시 어기는 셈입니다.
/// </remarks>
public sealed class DuelArenaBoutTests
{
    private const float EliminationY = -10f;

    /// <summary>테스트가 좌표를 직접 움직일 수 있는 참가자입니다.</summary>
    private sealed class Puppet
    {
        public Vector3? Position = Vector3.zero;
        public DuelArenaBout.Fighter Fighter;
    }

    private static (DuelArenaBout bout, List<Puppet> puppets) Bout(
        int count, float missingGraceSeconds = 3f)
    {
        var puppets = new List<Puppet>(count);
        var fighters = new List<DuelArenaBout.Fighter>(count);

        for (int index = 0; index < count; index++)
        {
            var puppet = new Puppet();
            puppet.Fighter = new DuelArenaBout.Fighter(
                "E" + (index + 1), "화가 " + (index + 1), index == 0, () => puppet.Position);

            puppets.Add(puppet);
            fighters.Add(puppet.Fighter);
        }

        return (new DuelArenaBout(fighters, missingGraceSeconds), puppets);
    }

    [Test]
    public void 원판_위에_서_있으면_아무도_지지_않는다()
    {
        (DuelArenaBout bout, List<Puppet> puppets) = Bout(4);

        bout.Tick(EliminationY, 0.1f);

        Assert.IsFalse(bout.IsSettled, "아무도 안 떨어졌는데 승부가 났습니다.");
        Assert.AreEqual(puppets.Count, bout.StandingCount);
    }

    [Test]
    public void 장외로_떨어지면_탈락하고_마지막_한_명이_이긴다()
    {
        (DuelArenaBout bout, List<Puppet> puppets) = Bout(3);

        puppets[2].Position = new Vector3(0f, EliminationY - 1f, 0f);
        bout.Tick(EliminationY, 0.1f);

        Assert.IsTrue(puppets[2].Fighter.IsOut, "장외로 내려갔는데 탈락하지 않았습니다.");
        Assert.IsFalse(bout.IsSettled, "둘이 남았는데 승부가 났습니다.");

        puppets[1].Position = new Vector3(0f, EliminationY - 5f, 0f);
        bout.Tick(EliminationY, 0.1f);

        Assert.IsTrue(bout.IsSettled);
        Assert.AreSame(puppets[0].Fighter, bout.Winner, "마지막까지 남은 사람이 이겨야 합니다.");
        Assert.AreEqual(2, bout.Eliminated.Count);
        Assert.AreSame(puppets[2].Fighter, bout.Eliminated[0], "먼저 떨어진 사람이 앞이어야 합니다.");
    }

    /// <summary>
    /// 남은 전원이 같은 순간에 떨어지면 승자가 없습니다 — 아무나 이기게 하지 않습니다.
    /// </summary>
    [Test]
    public void 동시_장외는_승부가_아니라_재대결이다()
    {
        (DuelArenaBout bout, List<Puppet> puppets) = Bout(2);

        puppets[0].Position = new Vector3(0f, EliminationY - 2f, 0f);
        puppets[1].Position = new Vector3(0f, EliminationY - 2f, 0f);
        bout.Tick(EliminationY, 0.1f);

        Assert.IsFalse(bout.IsSettled, "동시에 떨어졌는데 우승자가 나왔습니다.");
        Assert.IsTrue(bout.NeedsRematch);
        Assert.IsFalse(puppets[0].Fighter.IsOut, "재대결인데 탈락 처리가 남았습니다.");
        Assert.IsFalse(puppets[1].Fighter.IsOut);
    }

    [Test]
    public void 재대결은_탈락_기록을_되돌린다()
    {
        (DuelArenaBout bout, List<Puppet> puppets) = Bout(3);

        puppets[2].Position = new Vector3(0f, EliminationY - 1f, 0f);
        bout.Tick(EliminationY, 0.1f);
        Assert.AreEqual(1, bout.Eliminated.Count);

        bout.Reset();

        Assert.AreEqual(0, bout.Eliminated.Count);
        Assert.AreEqual(3, bout.StandingCount);
        Assert.IsFalse(bout.NeedsRematch);
    }

    /// <summary>
    /// 원격 캐릭터는 스킨 교체·재접속 사이에 한두 프레임 비어 있습니다. 그 순간을
    /// 장외로 세면 원판 위에 멀쩡히 서 있던 사람이 집니다.
    /// </summary>
    [Test]
    public void 위치를_잠깐_모르는_것은_장외가_아니다()
    {
        (DuelArenaBout bout, List<Puppet> puppets) = Bout(2, missingGraceSeconds: 3f);

        puppets[1].Position = null;
        for (int tick = 0; tick < 10; tick++) bout.Tick(EliminationY, 0.1f);

        Assert.IsFalse(puppets[1].Fighter.IsOut, "1초 사라진 것으로 탈락시켰습니다.");
        Assert.IsFalse(bout.IsSettled);
    }

    /// <summary>
    /// 반대로 영영 돌아오지 않는 사람을 계속 기다리면 판이 끝나지 않습니다.
    /// </summary>
    [Test]
    public void 오래_사라지면_탈락으로_본다()
    {
        (DuelArenaBout bout, List<Puppet> puppets) = Bout(2, missingGraceSeconds: 1f);

        puppets[1].Position = null;
        for (int tick = 0; tick < 20; tick++) bout.Tick(EliminationY, 0.1f);

        Assert.IsTrue(puppets[1].Fighter.IsOut, "나가 버린 사람 때문에 판이 끝나지 않습니다.");
        Assert.IsTrue(bout.IsSettled);
        Assert.AreSame(puppets[0].Fighter, bout.Winner);
    }

    [Test]
    public void 승부가_난_뒤에는_더_판정하지_않는다()
    {
        (DuelArenaBout bout, List<Puppet> puppets) = Bout(2);

        puppets[1].Position = new Vector3(0f, EliminationY - 1f, 0f);
        bout.Tick(EliminationY, 0.1f);
        Assert.IsTrue(bout.IsSettled);

        // 우승자까지 떨어져도 결과가 뒤집히지 않아야 합니다 — 승부는 이미 났습니다.
        puppets[0].Position = new Vector3(0f, EliminationY - 30f, 0f);
        bout.Tick(EliminationY, 0.1f);

        Assert.AreSame(puppets[0].Fighter, bout.Winner);
        Assert.IsFalse(bout.NeedsRematch);
    }
}
