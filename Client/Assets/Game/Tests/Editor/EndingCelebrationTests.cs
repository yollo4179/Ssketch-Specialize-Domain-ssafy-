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
        MatchResult.OfferParticipantPainting("E11",high,8.7f,2);
        MatchResult.OfferParticipantPainting("E12",other,9.9f,3);
        Assert.IsTrue(low==null);Assert.AreSame(high,MatchResult.ChampionArtwork.Texture);
        Assert.That(MatchResult.ChampionArtwork.AverageScore,Is.EqualTo(8.7f));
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
    [Test] public void PrefabDoesNotReferenceCurrentCharacterMeshes()
    {
        foreach(string path in AssetDatabase.GetDependencies(EndingCelebrationBuilder.PrefabPath,true))Assert.That(path,Does.Not.Contain("ConceptCharacters"));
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
