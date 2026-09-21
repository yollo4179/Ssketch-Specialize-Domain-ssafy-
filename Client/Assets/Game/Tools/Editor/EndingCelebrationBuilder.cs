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
    private const string ReturnWaitingRoomTexturePath=
        "Assets/Game/UI/Ending/Textures/return_to_waiting_room.png";
    private const string ReturnMainMenuTexturePath=
        "Assets/Game/UI/Ending/Textures/return_to_main_menu.png";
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

            // 무대 양옆 기둥. 도형으로 쌓던 것을 실제 대리석 기둥으로 바꿨습니다 —
            // 원기둥+구 세 개로는 아무리 붙여도 "기둥처럼 보이는 것"에 그쳤습니다.
            if(Place(root,"SM_Bld_Pillar_Large_01","FestivalPillar",
                new Vector3(x,0,3.6f),Vector3.zero,1f)==null)
            {
                // 팩이 없는 환경에서도 무대가 서야 합니다. 예전 도형으로 물러납니다.
                Shape(root,"FestivalColumn",PrimitiveType.Cylinder,new Vector3(x,2.6f,3.6f),new Vector3(.45f,2.5f,.45f),cream);
                Shape(root,"ColumnFoot",PrimitiveType.Cylinder,new Vector3(x,.24f,3.6f),new Vector3(1.1f,.2f,1.1f),gold);
                Shape(root,"ColumnCrown",PrimitiveType.Sphere,new Vector3(x,5.25f,3.6f),Vector3.one*.64f,gold);
            }

            // 불 화로를 무대 <b>앞</b> 모서리에 둡니다. 카메라가 z=-12 에서 앞만 보고
            // 있어서, 무대 안쪽(z=2)에 두면 옥좌 옆에 얹힌 것처럼 겹쳐 보입니다.
            // 앞 모서리는 비어 있고 카메라에 가장 가까워 불빛이 가장 크게 읽힙니다.
            // 무릎 자리(x=-5.1,z=-1)를 피해 뒤로 물립니다.
            Transform brazier=Place(root,"SM_Prop_Brazier_01","Brazier",
                new Vector3(x-side*.9f,0,-2f),Vector3.zero,1f);
            if(brazier!=null)
            {
                // <b>화로 프리팹에는 불이 없습니다.</b> 메시 하나뿐이라 그릇만 놓입니다 —
                // 불꽃 FX 를 따로 얹어야 불이 붙습니다. 얹을 높이는 그릇에서 잽니다.
                float rim=TopOf(brazier);
                Place(brazier,"FX_Fire_Small_01","BrazierFlame",
                    new Vector3(0,rim-.12f,0),Vector3.zero,1.2f);

                // <b>불꽃 FX 에도 조명은 없습니다.</b> 파티클이 스스로 빛나 보일 뿐이라
                // 주변은 그대로 어둡습니다. 무대 조명이 방향광 하나뿐이어서 평평해
                // 보이던 것을 여기서 함께 덜어 냅니다 — 불이 실제로 주변을 비춥니다.
                var glowLight=new GameObject("BrazierLight",typeof(Light));
                glowLight.transform.SetParent(brazier,false);
                glowLight.transform.localPosition=new Vector3(0,rim+.25f,0);
                var point=glowLight.GetComponent<Light>();
                point.type=LightType.Point;
                point.color=new Color(1f,.62f,.26f);
                point.intensity=4.2f;

                // 무대 절반을 덮되 반대쪽 화로와 겹쳐 하얗게 뜨지 않을 만큼입니다.
                point.range=9f;
                point.shadows=LightShadows.None;
            }

            // 조각상은 커튼에서 떼어 앞으로 당깁니다. z=4.9 는 뒤 배경판(z=5.4)과
            // 주름 커튼(x=±5, z=5.2, 높이 5.3m)에 바로 붙어 있어서, 어두운 벽 앞의
            // 어두운 조각상이 되어 <b>18m 밖 카메라에서 아예 보이지 않았습니다.</b>
            Place(root,"SM_Prop_Statue_01","Statue",
                new Vector3(x-side*.9f,0,3.3f),new Vector3(0,side<0?200:160,0),1f);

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
            var serialized=new SerializedObject(entry);
            serialized.FindProperty("_celebration").objectReferenceValue=
                instance.GetComponent<EndingCelebration>();
            serialized.FindProperty("_returnToWaitingRoomTexture").objectReferenceValue=
                AssetDatabase.LoadAssetAtPath<Texture2D>(ReturnWaitingRoomTexturePath);
            serialized.FindProperty("_returnToMainMenuTexture").objectReferenceValue=
                AssetDatabase.LoadAssetAtPath<Texture2D>(ReturnMainMenuTexturePath);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene);
        }
        finally{if(opened)EditorSceneManager.CloseScene(scene,true);if(previous.isLoaded)SceneManager.SetActiveScene(previous);}
    }
    private static TMP_Text Text(Transform parent,string name,string value,Vector3 pos,Vector2 size,float fontSize)
    {var t=Group(parent,name,pos);var text=t.gameObject.AddComponent<TextMeshPro>();text.font=UIFonts.Default;text.text=value;text.alignment=TextAlignmentOptions.Center;text.fontSize=fontSize;text.color=new Color(1,.88f,.55f);text.rectTransform.sizeDelta=size;text.enableWordWrapping=false;return text;}
    /// <summary>
    /// 서드파티 프리팹을 무대에 놓습니다. 못 찾으면 null 을 돌려주고, 부르는 쪽이
    /// 예전 도형으로 물러납니다.
    /// </summary>
    /// <remarks>
    /// <b>이름으로 찾습니다.</b> 경로로 박아 두면 팩을 ThirdPartyUsed 로 승격할 때
    /// (AssetDatabase.MoveAsset) 경로가 바뀌어 빌더가 조용히 깨집니다. 이름은 승격
    /// 전후가 같습니다.
    ///
    /// <b>콜라이더는 떼어냅니다.</b> 엔딩은 보기만 하는 화면이라 물리가 필요 없고,
    /// 남겨 두면 나중에 캐릭터를 세울 때 서로 밀어냅니다.
    /// </remarks>
    private static Transform Place(
        Transform parent,string prefabName,string name,Vector3 pos,Vector3 euler,float scale)
    {
        string path=null;
        foreach(string guid in AssetDatabase.FindAssets(prefabName+" t:Prefab"))
        {
            string candidate=AssetDatabase.GUIDToAssetPath(guid);
            if(System.IO.Path.GetFileNameWithoutExtension(candidate)!=prefabName)continue;
            path=candidate;break;
        }
        if(path==null)
        {
            LogPrinter.LogWarning($"[Ending] 프리팹 {prefabName} 을 찾지 못해 건너뜁니다. "
                + "Synty PolygonAncientEmpire 팩이 프로젝트에 있는지 확인하십시오.");
            return null;
        }

        var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var instance=(GameObject)PrefabUtility.InstantiatePrefab(source,parent);
        instance.name=name;
        instance.transform.localPosition=pos;
        instance.transform.localRotation=Quaternion.Euler(euler);
        instance.transform.localScale=Vector3.one*scale;
        foreach(var collider in instance.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(collider);
        return instance.transform;
    }

    /// <summary>놓인 오브젝트의 윗면 높이(부모 기준)를 잽니다.</summary>
    /// <remarks>
    /// 그릇 위에 불을 얹으려면 그릇이 얼마나 높은지 알아야 하는데, 서드파티 프리팹의
    /// 치수를 코드에 숫자로 박아 두면 <b>팩이 갱신되는 순간 불이 공중에 뜨거나 그릇에
    /// 묻힙니다.</b> 그래서 메시에서 직접 잽니다.
    /// </remarks>
    private static float TopOf(Transform t)
    {
        var renderers=t.GetComponentsInChildren<Renderer>(true);
        if(renderers.Length==0)return 0f;
        var bounds=renderers[0].bounds;
        for(int i=1;i<renderers.Length;i++)bounds.Encapsulate(renderers[i].bounds);
        return bounds.max.y-t.position.y;
    }

    private static Transform Group(Transform parent,string name,Vector3 pos){var t=new GameObject(name).transform;t.SetParent(parent,false);t.localPosition=pos;return t;}
    private static Transform Box(Transform parent,string name,Vector3 pos,Vector3 size,Material material)=>Shape(parent,name,PrimitiveType.Cube,pos,size,material);
    private static Transform Shape(Transform parent,string name,PrimitiveType type,Vector3 pos,Vector3 size,Material material)
    {var obj=GameObject.CreatePrimitive(type);obj.name=name;obj.transform.SetParent(parent,false);obj.transform.localPosition=pos;obj.transform.localScale=size;obj.GetComponent<Renderer>().sharedMaterial=material;Object.DestroyImmediate(obj.GetComponent<Collider>());return obj.transform;}
    private static Material Mat(string name,Color color,float metal=0)
    {string path=Folder+"/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);if(mat==null){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}mat.color=color;mat.SetFloat("_Metallic",metal);mat.SetFloat("_Smoothness",.65f);EditorUtility.SetDirty(mat);return mat;}
    private static void EnsureFolder(string path){if(AssetDatabase.IsValidFolder(path))return;string parent=path.Substring(0,path.LastIndexOf('/'));EnsureFolder(parent);AssetDatabase.CreateFolder(parent,path.Substring(path.LastIndexOf('/')+1));}
}
