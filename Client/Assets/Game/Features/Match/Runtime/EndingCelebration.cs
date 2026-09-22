using TMPro;
using UnityEngine;

/// <summary>Presentation-only cast with replaceable visual models and reusable poses.</summary>
public sealed class EndingCelebration : MonoBehaviour
{
    public EndingCelebrationConfig Config;
    public Camera ShotCamera;
    public GameObject GoldThrone;
    public Transform WinnerSeat, HumanChair, Confetti;
    public Transform[] KneelingPlaces;
    public EndingActorView ActorTemplate;
    public Renderer ArtworkRenderer;
    public TMP_Text ArtworkCaption, WinnerCaption;
    public bool UsesHumanChair {get;private set;}
    private bool _initialized;
    private float _elapsed;
    private Material _paintingMaterial;
    private bool _ownsConfig;

    private void Start()=>Initialize();
    public void Initialize()
    {
        if(_initialized)return;
        _initialized=true;
        if(Config==null){Config=ScriptableObject.CreateInstance<EndingCelebrationConfig>();_ownsConfig=true;}
        var winner=MatchResult.Champion;
        if(winner==null)
        {
            WinnerCaption.text=MatchResult.RequiresDeathmatch?"결투 결과를 기다립니다":"우승 결과가 없습니다";
            ArtworkCaption.text="게임을 완료하면 우승 작품이 전시됩니다";
            SetCameraTime(0);return;
        }
        UsesHumanChair=MatchResult.DeathmatchWinner!=null&&!string.IsNullOrEmpty(MatchResult.DeathmatchLoserLabel);
        GoldThrone.SetActive(!UsesHumanChair);
        if(UsesHumanChair)WinnerSeat.localPosition+=Vector3.up*.05f;
        Spawn(winner,Config.SeatedPose,WinnerSeat,"Winner");
        int i=0;
        foreach(var entry in MatchResult.Ranking)
        {
            if(entry==winner)continue;
            bool chair=UsesHumanChair&&entry.ActorLabel==MatchResult.DeathmatchLoserLabel;
            Spawn(entry,chair?Config.ChairPose:Config.KneelingPose,chair?HumanChair:KneelingPlaces[i++%KneelingPlaces.Length],chair?"FinalOpponentChair":"KneelingFinalist");
        }
        WinnerCaption.text="<size=55%>THE GRAND FINALE</size>\n"+winner.Label+"\n<size=55%>"+
            (UsesHumanChair?"결투 우승":"최종 우승")+" · 누적 "+winner.Score+"점</size>";
        var bestPainting=MatchResult.BestPainting;
        if(bestPainting!=null)
        {
            _paintingMaterial=new Material(ArtworkRenderer.sharedMaterial);
            _paintingMaterial.mainTexture=bestPainting;
            ArtworkRenderer.sharedMaterial=_paintingMaterial;
            float aspect=bestPainting.width/(float)bestPainting.height;
            float height=Mathf.Min(2.5f,2.25f/aspect);
            ArtworkRenderer.transform.localScale=new Vector3(height*aspect,height,.025f);
            ArtworkCaption.text="전체 최고점 작품\n<size=120%>평점 "+MatchResult.BestPaintingScore.ToString("0.#")+" / 5</size>\n<size=70%>"+
                MatchResult.BestPaintingArtist+" · "+MatchResult.BestPaintingRound+"라운드</size>";
        }
        else ArtworkCaption.text="전체 최고점 작품\n평가된 작품이 없습니다";
        SetCameraTime(0);
    }
    private void Spawn(MatchResult.Entry entry,EndingPoseProfile pose,Transform anchor,string role)
    {
        if(ActorTemplate==null||anchor==null)return;
        var actor=Instantiate(ActorTemplate,anchor.position,anchor.rotation,transform);
        actor.name=role+"_"+entry.ActorLabel;
        var model=EndingCharacterResolver.ModelFor(Config,entry.SkinId);
        if(model!=null)
        {
            actor.ModelHeight=model.Height;
            actor.ModelOffset=pose==Config.SeatedPose?model.SeatedOffset:
                pose==Config.ChairPose?model.ChairOffset:model.KneelingOffset;
        }
        actor.Configure(EndingCharacterResolver.Resolve(Config,entry.SkinId),pose);
    }
    private void Update()
    {
        if(!_initialized)return;
        _elapsed+=Time.unscaledDeltaTime;SetCameraTime(_elapsed);
        if(Confetti==null)return;
        foreach(Transform bit in Confetti)
        {
            var p=bit.localPosition;p.y-=Time.unscaledDeltaTime*Config.ConfettiSpeed;
            if(p.y<.2f)p.y+=6.6f;bit.localPosition=p;
            bit.Rotate(17*Time.unscaledDeltaTime,27*Time.unscaledDeltaTime,0);
        }
    }
    public void SetCameraTime(float seconds)
    {
        if(Config==null||ShotCamera==null)return;
        float t=Mathf.SmoothStep(0,1,Mathf.Clamp01(seconds/Config.CameraSeconds));
        ShotCamera.transform.localPosition=Vector3.Lerp(Config.CameraStart,Config.CameraFinish,t);
        ShotCamera.transform.LookAt(transform.TransformPoint(Config.LookAt));
        float aspect=Mathf.Max(.5f,ShotCamera.aspect);
        ShotCamera.fieldOfView=aspect<1.5f?Mathf.Min(80,Config.FieldOfView*1.5f/aspect):Config.FieldOfView;
    }
    private void OnDestroy()
    {
        if(_paintingMaterial!=null){if(Application.isPlaying)Destroy(_paintingMaterial);else DestroyImmediate(_paintingMaterial);}
        if(_ownsConfig&&Config!=null){if(Application.isPlaying)Destroy(Config);else DestroyImmediate(Config);}
    }
}
