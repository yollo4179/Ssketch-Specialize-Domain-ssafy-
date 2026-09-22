using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class EndingCelebrationTests
{
    private GameObject _stage;
    [SetUp] public void Before()=>MatchResult.Clear("Ending test setup");
    [TearDown] public void After()
    {
        if(_stage!=null)Object.DestroyImmediate(_stage);
        MatchResult.Clear("Ending test cleanup");
    }
    private static void Rank(bool tied=false)
    {
        MatchResult.SetRanking(new List<MatchResult.Entry>{
            new MatchResult.Entry{ActorLabel="E11",Label="Same name",Score=24,SkinId=2},
            new MatchResult.Entry{ActorLabel="E12",Label="Same name",Score=tied?24:20,SkinId=4},
            new MatchResult.Entry{ActorLabel="E13",Label="Third",Score=18},
            new MatchResult.Entry{ActorLabel="E14",Label="Fourth",Score=12}},3,tied,2);
    }
    private EndingCelebration Stage()
    {
        _stage=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(EndingCelebrationBuilder.PrefabPath));
        var stage=_stage.GetComponent<EndingCelebration>();stage.Initialize();return stage;
    }
    [Test] public void NormalEndingHasGoldenThroneAndThreeKneelingActors()
    {
        Rank();var stage=Stage();Assert.IsTrue(stage.GoldThrone.activeSelf);
        Assert.That(_stage.GetComponentsInChildren<EndingActorView>().Length,Is.EqualTo(4));
        int kneeling=0;foreach(var actor in _stage.GetComponentsInChildren<EndingActorView>())if(actor.name.StartsWith("KneelingFinalist"))kneeling++;
        Assert.That(kneeling,Is.EqualTo(3));stage.Initialize();Assert.That(_stage.GetComponentsInChildren<EndingActorView>().Length,Is.EqualTo(4));
    }
    [Test] public void DuelUsesIdentityEvenWithDuplicateNamesAndReplacesChairOnly()
    {
        Rank(true);Assert.IsNull(MatchResult.Champion);MatchResult.SetDeathmatchOutcome("E12","E11");
        Assert.That(MatchResult.Champion.SkinId,Is.EqualTo(4));var stage=Stage();
        Assert.IsTrue(stage.UsesHumanChair);Assert.IsFalse(stage.GoldThrone.activeSelf);
        Assert.IsNotNull(_stage.transform.Find("FinalOpponentChair_E11"));
        Assert.IsNotNull(_stage.transform.Find("Winner_E12"));
        int kneeling=0;foreach(var actor in _stage.GetComponentsInChildren<EndingActorView>())if(actor.name.StartsWith("KneelingFinalist"))kneeling++;
        Assert.That(kneeling,Is.EqualTo(2));
    }
    [Test] public void WinnerArtworkIsTheirHighestRatedWorkAndPreservesFractionalRating()
    {
        Rank();var low=new Texture2D(2,2);var high=new Texture2D(2,2);var other=new Texture2D(2,2);
        MatchResult.OfferParticipantPainting("E11",low,3.1f,1);
        MatchResult.OfferParticipantPainting("E11",high,4.7f,2);
        MatchResult.OfferParticipantPainting("E12",other,4.9f,3);
        Assert.IsTrue(low==null);Assert.AreSame(high,MatchResult.ChampionArtwork.Texture);
        Assert.That(MatchResult.ChampionArtwork.AverageScore,Is.EqualTo(4.7f));
        MatchResult.OfferBestPainting(other,"Second artist",4.9f,3);
        var stage=Stage();
        Assert.AreSame(other,stage.ArtworkRenderer.sharedMaterial.mainTexture);
        Assert.That(stage.ArtworkCaption.text,Does.Contain("4.9 / 5"));
        Assert.That(stage.ArtworkCaption.text,Does.Contain("Second artist · 3라운드"));
        MatchResult.SetDeathmatchOutcome("E12","E11");Assert.AreSame(other,MatchResult.ChampionArtwork.Texture);
    }
    [Test] public void UnknownOutcomeDoesNotInventWinnerAndNewRankingClearsDuel()
    {
        Rank(true);MatchResult.SetDeathmatchOutcome(null,null);Assert.IsNull(MatchResult.Champion);
        MatchResult.SetDeathmatchOutcome("E12","E11");Rank();Assert.That(MatchResult.Champion.ActorLabel,Is.EqualTo("E11"));Assert.IsNull(MatchResult.DeathmatchLoserLabel);
    }
    [Test] public void EmptySceneIsSafeAndDoesNotSpawnFakeParticipants()
    {
        var stage=Stage();Assert.That(stage.GetComponentsInChildren<EndingActorView>().Length,Is.Zero);Assert.That(stage.ArtworkCaption.text,Does.Contain("게임을 완료"));
    }
    /// <summary>
    /// 엔딩은 인게임과 <b>같은 표</b>로 캐릭터를 찾습니다.
    /// </summary>
    /// <remarks>
    /// 예전에는 반대였습니다 — 엔딩 프리팹이 캐릭터 에셋을 참조하지 못하게 막고, 대신
    /// <c>CharacterModels</c> 배열을 손으로 채우게 했습니다. 그 배열이 <b>끝내 비어 있어서</b>
    /// 엔딩에는 아무도 실제 모습으로 서지 못했습니다.
    ///
    /// 지금은 <see cref="CharacterSkinCatalog"/>·<see cref="PrefabCatalog"/>로 풉니다. 표를 두 벌
    /// 두지 않으므로 캐릭터가 늘어도 엔딩이 저절로 따라옵니다. 대신 지켜야 할 것이 하나
    /// 생깁니다 — <b>플레이어 프리팹의 게임 로직 부품이 무대에 따라 들어오면 안 됩니다.</b>
    /// 그것은 <see cref="EndingActorView"/>가 떼어냅니다.
    /// </remarks>
    [Test] public void 캐릭터는_인게임과_같은_표로_풀린다()
    {
        var config=AssetDatabase.LoadAssetAtPath<EndingCelebrationConfig>(
            "Assets/Game/Features/Match/Prefabs/EndingCelebration/EndingCelebrationConfig.asset");
        Assert.IsNotNull(config.SkinCatalog,"스킨 표가 연결돼 있지 않습니다.");
        Assert.IsNotNull(config.Characters,"프리팹 표가 연결돼 있지 않습니다.");
        Assert.That(config.CharacterModels,Is.Empty,
            "직접 지정이 남아 있습니다 — 표가 두 벌이 되면 인게임과 엔딩의 캐릭터가 갈립니다.");

        for(uint skin=0;skin<config.SkinCatalog.Count;skin++)
            Assert.IsNotNull(EndingCharacterResolver.Resolve(config,skin),
                "스킨 "+skin+" 을 캐릭터로 풀지 못했습니다.");
    }

    [Test] public void 무대에_세운_캐릭터에는_게임_로직_부품이_남지_않는다()
    {
        Rank();var stage=Stage();
        foreach(var actor in _stage.GetComponentsInChildren<EndingActorView>())
        {
            Assert.IsNull(actor.GetComponentInChildren<CharacterController>(true),
                actor.name+" 에 CharacterController 가 남았습니다.");
            Assert.IsNull(actor.GetComponentInChildren<PlayerInputReader>(true),
                actor.name+" 에 입력 판독기가 남았습니다.");
            Assert.IsNull(actor.GetComponentInChildren<Collider>(true),
                actor.name+" 에 콜라이더가 남았습니다.");
        }
    }
    [Test] public void ArtAndRatingStayInFrameThroughoutCameraMove()
    {
        Rank();var stage=Stage();stage.ArtworkCaption.ForceMeshUpdate(true);
        foreach(float aspect in new[]{16f/9f,1.5f,4f/3f})
        {
            stage.ShotCamera.aspect=aspect;
            for(int second=0;second<=18;second+=3)
            {
                stage.SetCameraTime(second);
                foreach(var renderer in new[]{stage.ArtworkRenderer,stage.ArtworkCaption.GetComponent<Renderer>()})
                {
                    Bounds bounds=renderer.bounds;
                    for(int corner=0;corner<8;corner++)
                    {
                        Vector3 p=bounds.center+Vector3.Scale(bounds.extents,new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1));
                        Vector3 screen=stage.ShotCamera.WorldToViewportPoint(p);
                        Assert.That(screen.z,Is.GreaterThan(0));Assert.That(screen.x,Is.InRange(0f,1f));Assert.That(screen.y,Is.InRange(0f,1f));
                    }
                }
            }
        }
    }
}
