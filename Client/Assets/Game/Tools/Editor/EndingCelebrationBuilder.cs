using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

public static class EndingCelebrationBuilder
{
    public const string Folder="Assets/Game/Features/Match/Prefabs/EndingCelebration";
    public const string PrefabPath=Folder+"/PF_EndingCelebration.prefab";
    private static Material gold,cream,purple,teal,rose,dark,glow;

    [MenuItem("Tools/Ending/Build Festival Ending")]
    public static void Build()
    {
        if(EditorApplication.isPlaying)throw new System.InvalidOperationException("Stop Play Mode first.");
        EnsureFolder(Folder);
        gold=Mat("FestivalGold",new Color(.95f,.62f,.13f),.7f);
        cream=Mat("IvoryStone",new Color(.88f,.82f,.68f));
        purple=Mat("RoyalVelvet",new Color(.22f,.035f,.27f));
        teal=Mat("FestivalTeal",new Color(.035f,.48f,.47f));
        rose=Mat("FestivalRose",new Color(.85f,.13f,.33f));
        dark=Mat("MidnightBlue",new Color(.035f,.045f,.10f));
        glow=Mat("LanternGold",new Color(1,.76f,.29f));
        glow.EnableKeyword("_EMISSION");glow.SetColor("_EmissionColor",new Color(2.4f,1.2f,.28f));EditorUtility.SetDirty(glow);
        var config=AssetDatabase.LoadAssetAtPath<EndingCelebrationConfig>(Folder+"/EndingCelebrationConfig.asset");
        if(config==null){config=ScriptableObject.CreateInstance<EndingCelebrationConfig>();AssetDatabase.CreateAsset(config,Folder+"/EndingCelebrationConfig.asset");}
        config.SeatedPose=Pose("Seated",0);config.KneelingPose=Pose("Kneeling",1);config.ChairPose=Pose("HumanChair",2);EditorUtility.SetDirty(config);
        var actor=BuildMannequin();
        var root=new GameObject("PF_EndingCelebration");
        try
        {
            var t=root.transform;var stage=root.AddComponent<EndingCelebration>();stage.Config=config;stage.ActorTemplate=actor;
            Shape(t,"FestivalFloor",PrimitiveType.Cylinder,new Vector3(0,-.18f,0),new Vector3(23,.18f,19),dark);
            Shape(t,"GoldFloorRim",PrimitiveType.Cylinder,new Vector3(0,-.23f,0),new Vector3(23.3f,.08f,19.3f),gold);
            Box(t,"IvoryStage",new Vector3(0,.05f,1),new Vector3(14,.1f,8),cream);
            Box(t,"PurpleCarpet",new Vector3(-2.7f,.115f,-1),new Vector3(3.8f,.025f,9),purple);
            foreach(float x in new[]{-4.53f,-.87f})Box(t,"CarpetGoldTrim",new Vector3(x,.135f,-1),new Vector3(.06f,.015f,9),gold);
            Shape(t,"ChampionDais",PrimitiveType.Cylinder,new Vector3(-2.7f,.3f,1),new Vector3(4.4f,.2f,3.7f),gold);
            Shape(t,"ChampionDaisTop",PrimitiveType.Cylinder,new Vector3(-2.7f,.51f,1),new Vector3(4.15f,.025f,3.45f),purple);
            Transform throne=Group(t,"GoldenThrone",new Vector3(-2.7f,.55f,1));stage.GoldThrone=throne.gameObject;
            Box(throne,"GoldSeat",new Vector3(0,.72f,0),new Vector3(1.45f,.22f,1.12f),gold);
            Box(throne,"VelvetCushion",new Vector3(0,.87f,-.04f),new Vector3(1.21f,.12f,.93f),purple);
            Box(throne,"ThroneBack",new Vector3(0,1.53f,.47f),new Vector3(1.52f,2.1f,.17f),gold);
            Box(throne,"BackVelvet",new Vector3(0,1.59f,.365f),new Vector3(1.2f,1.75f,.06f),purple);
            for(int side=-1;side<=1;side+=2)
            {
                Box(throne,"Armrest",new Vector3(side*.76f,1.06f,-.07f),new Vector3(.17f,.15f,1.24f),gold);
                for(int back=-1;back<=1;back+=2)Box(throne,"Leg",new Vector3(side*.62f,.35f,back*.4f),new Vector3(.17f,.7f,.17f),gold);
                Shape(throne,"Finial",PrimitiveType.Sphere,new Vector3(side*.66f,2.68f,.47f),Vector3.one*.26f,gold);
            }
            for(int i=-3;i<=3;i++)
            {
                var ray=Box(throne,"CrownRay",new Vector3(i*.19f,2.68f+(.3f-Mathf.Abs(i)*.07f),.47f),new Vector3(.12f,.60f-Mathf.Abs(i)*.08f,.15f),gold);
                ray.localRotation=Quaternion.Euler(0,0,-i*12);
            }
            Box(throne,"WinnerFootstool",new Vector3(0,.35f,-.63f),new Vector3(1.15f,.36f,.58f),gold);
            stage.WinnerSeat=Group(t,"WinnerSeat",new Vector3(-2.7f,.55f,1));stage.WinnerSeat.localRotation=Quaternion.Euler(0,180,0);
            stage.HumanChair=Group(t,"HumanChair",new Vector3(-2.7f,.55f,1));stage.HumanChair.localRotation=Quaternion.Euler(0,90,0);
            stage.KneelingPlaces=new Transform[3];
            var places=new[]{new Vector3(-5.1f,.12f,-1),new Vector3(-.9f,.12f,-1.75f),new Vector3(.75f,.12f,-.65f)};
            for(int i=0;i<3;i++){stage.KneelingPlaces[i]=Group(t,"KneelingPlace"+i,places[i]);stage.KneelingPlaces[i].localRotation=Quaternion.Euler(0,150+i*20,0);}
            Transform art=Group(t,"ChampionArtwork",new Vector3(3.1f,0,1.2f));
            Box(art,"ArtPedestal",new Vector3(0,.7f,.15f),new Vector3(3,.3f,1.35f),purple);
            Box(art,"ArtPlinth",new Vector3(0,.32f,.15f),new Vector3(2.5f,.6f,1),cream);
            Box(art,"FrameBack",new Vector3(0,2.85f,.06f),new Vector3(2.55f,2.85f,.12f),gold);
            stage.ArtworkRenderer=Shape(art,"Painting",PrimitiveType.Quad,new Vector3(0,2.85f,-.025f),new Vector3(2.25f,2.5f,1),Mat("Canvas",Color.white)).GetComponent<Renderer>();
            Box(art,"CaptionBacking",new Vector3(0,1.14f,-.65f),new Vector3(3.6f,.84f,.09f),dark);
            stage.ArtworkCaption=Text(art,"ArtworkCaption","우승자의 대표작\n평점 — / 10",new Vector3(0,1.14f,-.72f),new Vector2(3.5f,.8f),2.2f);
            Box(t,"WinnerTitleBacking",new Vector3(-2.7f,4.65f,.95f),new Vector3(5.4f,1.15f,.06f),dark);
            stage.WinnerCaption=Text(t,"WinnerCaption","THE GRAND FINALE\n우승자",new Vector3(-2.7f,4.65f,.8f),new Vector2(5.3f,1.1f),3.4f);
            Decorate(t);
            stage.Confetti=Group(t,"Confetti",Vector3.zero);var random=new System.Random(917);
            for(int i=0;i<100;i++)
            {
                var bit=Box(stage.Confetti,"Confetti"+i,new Vector3((float)random.NextDouble()*16-8,1+(float)random.NextDouble()*6,(float)random.NextDouble()*9-2),new Vector3(.07f,.035f,.014f),new[]{gold,teal,rose,cream}[i%4]);bit.localRotation=Quaternion.Euler(i*41,i*23,i*13);
            }
            var cam=new GameObject("EndingCamera",typeof(Camera),typeof(AudioListener));cam.transform.SetParent(t,false);
            stage.ShotCamera=cam.GetComponent<Camera>();cam.tag="MainCamera";stage.ShotCamera.nearClipPlane=.1f;stage.ShotCamera.farClipPlane=120;
            var sun=new GameObject("FestivalKeyLight",typeof(Light));sun.transform.SetParent(t,false);sun.transform.rotation=Quaternion.Euler(35,-25,0);
            sun.GetComponent<Light>().type=LightType.Directional;sun.GetComponent<Light>().intensity=1.3f;
            var sky=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/FestivalSky.mat");
            if(sky==null){sky=new Material(Shader.Find("Skybox/Procedural"));AssetDatabase.CreateAsset(sky,Folder+"/FestivalSky.mat");}
            sky.SetColor("_SkyTint",new Color(.38f,.46f,.62f));sky.SetFloat("_Exposure",1.1f);EditorUtility.SetDirty(sky);
            var zone=new SerializedObject(root.AddComponent<LocalDaylightZone>());
            zone.FindProperty("_skybox").objectReferenceValue=sky;zone.FindProperty("_sunColor").colorValue=new Color(1,.84f,.66f);
            zone.FindProperty("_sunIntensity").floatValue=1.3f;zone.FindProperty("_ambientColor").colorValue=new Color(.66f,.67f,.76f);zone.ApplyModifiedPropertiesWithoutUndo();
            stage.SetCameraTime(0);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,PrefabPath);AssetDatabase.SaveAssets();WireScene(prefab);
        }
        finally{Object.DestroyImmediate(root);}
    }
    private static void Decorate(Transform root)
    {
        Box(root,"FestivalBackdrop",new Vector3(0,2.85f,5.4f),new Vector3(14.2f,5.5f,.25f),dark);
        foreach(float x in new[]{-5f,5f})Box(root,"PleatedCurtain",new Vector3(x,2.8f,5.2f),new Vector3(2.2f,5.3f,.16f),purple);
        for(int side=-1;side<=1;side+=2)
        {
            float x=side*7;
            Shape(root,"FestivalColumn",PrimitiveType.Cylinder,new Vector3(x,2.6f,3.6f),new Vector3(.45f,2.5f,.45f),cream);
            Shape(root,"ColumnFoot",PrimitiveType.Cylinder,new Vector3(x,.24f,3.6f),new Vector3(1.1f,.2f,1.1f),gold);
            Shape(root,"ColumnCrown",PrimitiveType.Sphere,new Vector3(x,5.25f,3.6f),Vector3.one*.64f,gold);
            Box(root,"SilkBanner",new Vector3(x-side*.5f,3.8f,3.55f),new Vector3(1.2f,2.7f,.04f),side<0?teal:rose);
            for(int k=0;k<6;k++)Shape(root,"Balloon",PrimitiveType.Sphere,new Vector3(side*(7.7f+k%2*.5f),2.3f+k*.47f,1+k*.4f),new Vector3(.5f,.65f,.5f),new[]{gold,teal,rose}[k%3]);
        }
        for(int i=0;i<28;i++)
        {
            float x=-8+i*16f/27,y=5.9f-1.2f*(1-x*x/64);
            Shape(root,"FestoonBulb",PrimitiveType.Sphere,new Vector3(x,y,3.8f),Vector3.one*.11f,glow);
            var flag=Box(root,"Pennant",new Vector3(x,y-.3f,3.82f),new Vector3(.29f,.42f,.025f),new[]{rose,teal,gold}[i%3]);flag.localRotation=Quaternion.Euler(0,0,45);
            if(i<27)
            {float nx=x+16f/27,ny=5.9f-1.2f*(1-nx*nx/64);var line=Box(root,"FestoonWire",new Vector3((x+nx)/2,(y+ny)/2,3.8f),new Vector3(Vector2.Distance(new Vector2(x,y),new Vector2(nx,ny)),.025f,.025f),gold);line.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(ny-y,nx-x)*Mathf.Rad2Deg);}
        }
        for(int i=0;i<19;i++)
        {float angle=i*Mathf.PI/18;var arch=Box(root,"GrandArch",new Vector3(Mathf.Cos(angle)*6,Mathf.Sin(angle)*4+1,5),new Vector3(.22f,1.06f,.24f),gold);arch.localRotation=Quaternion.Euler(0,0,angle*Mathf.Rad2Deg);}
    }
    private static EndingPoseProfile Pose(string name,int role)
    {
        string path=Folder+"/Pose_"+name+".asset";var pose=AssetDatabase.LoadAssetAtPath<EndingPoseProfile>(path);
        if(pose!=null)return pose;
        pose=ScriptableObject.CreateInstance<EndingPoseProfile>();
        if(role==1){pose.HipHeight=.44f;pose.Torso=new Vector3(0,1,.65f);pose.UpperLeg=Vector3.down;pose.LowerLeg=Vector3.back;pose.LowerArm=new Vector3(0,-.4f,.65f);pose.HeadBow=22;pose.ThighLength=.35f;}
        if(role==2){pose.HipHeight=.72f;pose.Torso=Vector3.forward;pose.UpperLeg=Vector3.down;pose.LowerLeg=Vector3.back;pose.LowerArm=Vector3.down;pose.ThighLength=.55f;}
        AssetDatabase.CreateAsset(pose,path);return pose;
    }
    private static EndingActorView BuildMannequin()
    {
        var root=new GameObject("PF_EndingActor");
        try
        {
            var view=root.AddComponent<EndingActorView>();view.Mannequin=Group(root.transform,"NeutralMannequin",Vector3.zero);
            view.Head=Shape(view.Mannequin,"Head",PrimitiveType.Sphere,Vector3.up*1.6f,new Vector3(.32f,.37f,.32f),cream);
            Box(view.Head,"FaceDirection",new Vector3(0,0,.47f),new Vector3(.4f,.10f,.13f),gold);
            view.Pelvis=Shape(view.Mannequin,"Pelvis",PrimitiveType.Sphere,Vector3.up*.95f,new Vector3(.32f,.25f,.25f),purple);
            view.Segments=new Transform[9];for(int i=0;i<9;i++)view.Segments[i]=Shape(view.Mannequin,"Limb"+i,PrimitiveType.Cylinder,Vector3.zero,Vector3.one,i==0?teal:cream);
            view.PoseMannequin(Pose("Seated",0));
            return PrefabUtility.SaveAsPrefabAsset(root,Folder+"/PF_EndingActor.prefab").GetComponent<EndingActorView>();
        }
        finally{Object.DestroyImmediate(root);}
    }
    private static void WireScene(GameObject prefab)
    {
        const string path="Assets/Game/App/Scenes/EndingScene.unity";
        Scene previous=SceneManager.GetActiveScene(),scene=SceneManager.GetSceneByPath(path);bool opened=!scene.isLoaded;
        if(opened)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
        try
        {
            EndingEntryPoint entry=null;
            foreach(var root in scene.GetRootGameObjects())
            {
                if(root.GetComponent<EndingCelebration>()!=null){Object.DestroyImmediate(root);continue;}
                foreach(var camera in root.GetComponentsInChildren<Camera>(true)){camera.enabled=false;var listener=camera.GetComponent<AudioListener>();if(listener!=null)listener.enabled=false;}
                foreach(var light in root.GetComponentsInChildren<Light>(true))light.enabled=false;
                var found=root.GetComponentInChildren<EndingEntryPoint>(true);if(found!=null)entry=found;
            }
            if(entry==null){var obj=new GameObject("EndingEntryPoint");SceneManager.MoveGameObjectToScene(obj,scene);entry=obj.AddComponent<EndingEntryPoint>();}
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
            var serialized=new SerializedObject(entry);serialized.FindProperty("_celebration").objectReferenceValue=instance.GetComponent<EndingCelebration>();serialized.ApplyModifiedPropertiesWithoutUndo();EditorSceneManager.SaveScene(scene);
        }
        finally{if(opened)EditorSceneManager.CloseScene(scene,true);if(previous.isLoaded)SceneManager.SetActiveScene(previous);}
    }
    private static TMP_Text Text(Transform parent,string name,string value,Vector3 pos,Vector2 size,float fontSize)
    {var t=Group(parent,name,pos);var text=t.gameObject.AddComponent<TextMeshPro>();text.font=UIFonts.Default;text.text=value;text.alignment=TextAlignmentOptions.Center;text.fontSize=fontSize;text.color=new Color(1,.88f,.55f);text.rectTransform.sizeDelta=size;text.enableWordWrapping=false;return text;}
    private static Transform Group(Transform parent,string name,Vector3 pos){var t=new GameObject(name).transform;t.SetParent(parent,false);t.localPosition=pos;return t;}
    private static Transform Box(Transform parent,string name,Vector3 pos,Vector3 size,Material material)=>Shape(parent,name,PrimitiveType.Cube,pos,size,material);
    private static Transform Shape(Transform parent,string name,PrimitiveType type,Vector3 pos,Vector3 size,Material material)
    {var obj=GameObject.CreatePrimitive(type);obj.name=name;obj.transform.SetParent(parent,false);obj.transform.localPosition=pos;obj.transform.localScale=size;obj.GetComponent<Renderer>().sharedMaterial=material;Object.DestroyImmediate(obj.GetComponent<Collider>());return obj.transform;}
    private static Material Mat(string name,Color color,float metal=0)
    {string path=Folder+"/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);if(mat==null){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}mat.color=color;mat.SetFloat("_Metallic",metal);mat.SetFloat("_Smoothness",.65f);EditorUtility.SetDirty(mat);return mat;}
    private static void EnsureFolder(string path){if(AssetDatabase.IsValidFolder(path))return;string parent=path.Substring(0,path.LastIndexOf('/'));EnsureFolder(parent);AssetDatabase.CreateFolder(parent,path.Substring(path.LastIndexOf('/')+1));}
}
