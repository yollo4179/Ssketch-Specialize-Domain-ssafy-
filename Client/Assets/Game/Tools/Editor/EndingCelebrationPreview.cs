using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Editor-only sample results; never included in builds or saved into the scene.</summary>
[InitializeOnLoad]
public static class EndingCelebrationPreview
{
    private const string Key="SSketch.EndingPreview";
    private const string AutoConnectKey="SSketch.DevPlaytest.Enabled";
    private const string RestoreKey="SSketch.EndingPreview.RestoreAutoConnect";
    static EndingCelebrationPreview()
    {
        EditorApplication.playModeStateChanged+=state=>
        {
            if(state!=PlayModeStateChange.EnteredEditMode||!SessionState.GetBool(RestoreKey,false))return;
            EditorPrefs.SetBool(AutoConnectKey,true);
            SessionState.SetBool(RestoreKey,false);
        };
    }
    [MenuItem("Tools/Ending/Preview Golden Throne")]
    public static void Golden()=>Open(false);
    [MenuItem("Tools/Ending/Preview Deathmatch Chair")]
    public static void Deathmatch()=>Open(true);
    private static void Open(bool duel)
    {
        if(EditorApplication.isPlaying)throw new System.InvalidOperationException("Stop Play Mode before previewing the ending.");
        if(EditorSceneManager.GetActiveScene().isDirty)
            throw new System.InvalidOperationException("현재 씬의 변경을 저장한 뒤 엔딩 미리보기를 실행하세요.");
        EditorSceneManager.OpenScene("Assets/Game/App/Scenes/EndingScene.unity");
        SessionState.SetBool(RestoreKey,EditorPrefs.GetBool(AutoConnectKey,false));
        EditorPrefs.SetBool(AutoConnectKey,false);
        SessionState.SetInt(Key,duel?1:0);
        EditorApplication.isPlaying=true;
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Seed()
    {
        int mode=SessionState.GetInt(Key,-1);
        if(mode<0)return;
        SessionState.SetInt(Key,-1);
        MatchResult.Clear("Editor-only ending preview");
        MatchResult.SetRanking(new List<MatchResult.Entry>{
            new MatchResult.Entry{ActorLabel="Preview1",Label="미리보기 우승자",Score=27},
            new MatchResult.Entry{ActorLabel="Preview2",Label=mode==1?"결투 우승자":"화가 2",Score=mode==1?27:23},
            new MatchResult.Entry{ActorLabel="Preview3",Label="화가 3",Score=19},
            new MatchResult.Entry{ActorLabel="Preview4",Label="화가 4",Score=16}},3,mode==1,2);
        var texture=new Texture2D(128,128,TextureFormat.RGB24,false);
        for(int y=0;y<128;y++)for(int x=0;x<128;x++)
        {
            Color color=new Color(.09f,.21f,.34f);
            if(y<46+18*Mathf.Sin(x*.05f))color=new Color(.10f,.52f,.45f);
            if((x-92)*(x-92)+(y-88)*(y-88)<190)color=new Color(1,.73f,.23f);
            texture.SetPixel(x,y,color);
        }
        texture.Apply();MatchResult.OfferParticipantPainting(mode==1?"Preview2":"Preview1",texture,9.4f,3);
        if(mode==1)MatchResult.SetDeathmatchOutcome("Preview2","Preview1");
    }
}
