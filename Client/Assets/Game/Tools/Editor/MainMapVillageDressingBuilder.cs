using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Authored, deterministic village vignettes added to the existing wetland prefab.</summary>
public static class MainMapVillageDressingBuilder
{
    private const string Folder = "Assets/Game/Features/Environment/Prefabs/MainVillageNature/Wetlands";
    private const string Vendor = "Assets/ThirdPartyUsed/Synty/PolygonNature/Prefabs/";
    private const string RootName = "Village_Life_and_Wild_Gardens";
    private static Terrain terrain;
    private static MapLayoutConfig layout;
    private static List<Vector3[]> paths;
    private static readonly List<Bounds> occupied = new List<Bounds>();
    private static readonly List<Vector3> centers = new List<Vector3>();
    private static readonly List<Vector3> waterPoints = new List<Vector3>();
    private static readonly List<MeshFilter> primitiveMeshes = new List<MeshFilter>();
    private static System.Random random;
    private static Material wood, darkWood, brass, teal, rose, linen, clay, stone;
    private static float Next(float a, float b) => Mathf.Lerp(a,b,(float)random.NextDouble());

    [MenuItem("Tools/Main Map/Dress Village with Workshops and Gardens")]
    public static void Apply()
    {
        if(EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
        layout=AssetDatabase.LoadAssetAtPath<MapLayoutConfig>("Assets/Game/Features/Map/Config/MapLayoutConfig.asset");
        string path=AssetDatabase.GetAssetPath(layout.EnvironmentPrefab);
        if(string.IsNullOrEmpty(path))throw new InvalidOperationException("Missing authored environment.");
        var map=PrefabUtility.LoadPrefabContents(path);
        try { BuildDetails(map); PrefabUtility.SaveAsPrefabAsset(map,path); AssetDatabase.SaveAssets(); }
        finally { PrefabUtility.UnloadPrefabContents(map); }
    }

    public static void BuildDetails(GameObject map)
    {
        layout=AssetDatabase.LoadAssetAtPath<MapLayoutConfig>("Assets/Game/Features/Map/Config/MapLayoutConfig.asset");
        terrain=map.GetComponentInChildren<Terrain>();
        if(terrain==null)throw new InvalidOperationException("Village dressing needs terrain.");
        var previous=map.transform.Find(RootName);
        if(previous!=null)Object.DestroyImmediate(previous.gameObject);
        paths=VillagePaths.Build(layout); random=new System.Random(918204);
        occupied.Clear(); centers.Clear(); waterPoints.Clear();
        var creeks=map.transform.Find("Flowing_Woodland_Creeks");
        if(creeks!=null)foreach(var f in creeks.GetComponentsInChildren<MeshFilter>())
            foreach(var v in f.sharedMesh.vertices){var p=f.transform.TransformPoint(v);p.y=0;waterPoints.Add(p);}
        foreach(var c in map.GetComponentsInChildren<Collider>())
            if(c.enabled&&!c.isTrigger&&!(c is TerrainCollider))
            {
                var b=c.bounds;
                if(Mathf.Max(b.size.x,b.size.z)>15)continue; // mountain AABBs extend far beyond their actual slopes
                occupied.Add(b);
            }
        wood=Mat("HoneyWood",new Color(.44f,.26f,.12f));
        darkWood=Mat("DarkTimber",new Color(.19f,.12f,.085f));
        brass=Mat("AgedBrass",new Color(.64f,.43f,.16f));
        teal=Mat("SageCanvas",new Color(.24f,.43f,.36f));
        rose=Mat("TerracottaCanvas",new Color(.58f,.26f,.23f));
        linen=Mat("WarmLinen",new Color(.88f,.79f,.59f));
        clay=Mat("ClayPots",new Color(.49f,.25f,.16f));
        stone=Mat("GardenStone",new Color(.43f,.45f,.39f));
        Transform root=Group(map.transform,RootName,Vector3.zero);
        string[] names={"Painters_Workshop","Herbalist_Market","Woodcutters_Yard","Garden_Pergola","Old_Well_Court","Ruined_Sculpture_Garden"};
        int made=0;
        // Three destinations per quadrant. All receive two open approaches and stand off the paths.
        for(int i=0;i<24;i++)
        {
            Vector3 p;
            if(!FindSite(i%4,out p))continue;
            centers.Add(p);
            var g=Group(root,names[i%6]+"_"+i.ToString("00"),new Vector3(p.x,Height(p),p.z));
            g.localRotation=Quaternion.Euler(0,Next(0,360),0);
            primitiveMeshes.Clear();
            switch(i%6)
            {
                case 0: Workshop(g);break;
                case 1: Market(g);break;
                case 2: Lumber(g);break;
                case 3: Pergola(g);break;
                case 4: Well(g);break;
                default: Ruins(g);break;
            }
            BakePrimitives(g);
            made++;
        }
        if(made<12)throw new InvalidOperationException("Insufficient safe village sites: "+made);
        int flowers=PlantGardens(root);
        Debug.Log("[VillageDressing] Added "+made+" themed destinations and "+flowers+" varied understory plants. Seed=918204.");
    }

    private static bool FindSite(int quadrant,out Vector3 p)
    {
        for(int attempt=0;attempt<2200;attempt++)
        {
            p=MapLayoutConfig.PositionOnRing(Next(18,58),quadrant*90+Next(8,82));
            if(Protected(p,3.7f)||NearWater(p,4.5f))continue;
            bool blocked=false;
            foreach(var b in occupied){var test=p;test.y=b.center.y;if(b.SqrDistance(test)<4.1f*4.1f){blocked=true;break;}}
            foreach(var c in centers)if(Vector3.Distance(c,p)<9)blocked=true;
            float low=Height(p),high=low;
            for(int j=0;j<8;j++){float h=Height(p+MapLayoutConfig.PositionOnRing(3.6f,j*45));low=Mathf.Min(low,h);high=Mathf.Max(high,h);}
            if(!blocked&&high-low<.55f)return true;
        }
        p=Vector3.zero;return false;
    }
    private static bool Protected(Vector3 p,float radius)
    {
        if(p.magnitude<12+radius||VillagePaths.IsNearPath(paths,p,radius+1.2f))return true;
        foreach(float a in layout.HouseAnglesDeg)
            if(Vector3.Distance(p,MapLayoutConfig.PositionOnRing(layout.HouseRingRadius,a))<13+radius)return true;
        foreach(var prop in layout.PlacedProps)
            if(Vector3.Distance(p,MapLayoutConfig.PositionOnRing(prop.Radius,prop.AngleDeg))<prop.Clearance+radius+1.5f)return true;
        return false;
    }
    private static float Height(Vector3 p)
    {
        Vector3 q=p-terrain.transform.localPosition;
        return terrain.transform.localPosition.y+terrain.terrainData.GetInterpolatedHeight(q.x/terrain.terrainData.size.x,q.z/terrain.terrainData.size.z);
    }
    private static bool NearWater(Vector3 p,float distance)
    { p.y=0;foreach(var v in waterPoints)if((p-v).sqrMagnitude<distance*distance)return true;return false; }
    private static void Workshop(Transform g)
    {
        Awning(g,rose); Table(g,new Vector3(0,0,1.1f));
        for(int i=0;i<3;i++)
        {
            float x=-1.7f+i*1.55f;
            Box(g,"Easel leg",new Vector3(x-.36f,.8f,-1),new Vector3(.12f,1.65f,.14f),wood);
            Box(g,"Easel leg",new Vector3(x+.36f,.8f,-1),new Vector3(.12f,1.65f,.14f),wood);
            Box(g,"Canvas frame",new Vector3(x,1.35f,-1.03f),new Vector3(1.05f,1.13f,.12f),darkWood);
            Box(g,"Painted canvas",new Vector3(x,1.35f,-1.11f),new Vector3(.91f,.98f,.05f),linen,false);
            Box(g,"Landscape painting",new Vector3(x,1.12f,-1.15f),new Vector3(.78f,.36f,.025f),i%2==0?teal:rose,false);
        }
        Barrel(g,new Vector3(2.4f,0,1.2f)); Crate(g,new Vector3(-2.3f,0,1.3f),1);
        for(int i=0;i<4;i++)Pot(g,new Vector3(-.9f+i*.6f,1.04f,1.1f),.28f,i%2==0?rose:teal);
    }
    private static void Market(Transform g)
    {
        Awning(g,teal); Table(g,new Vector3(0,0,.7f));
        for(int i=0;i<5;i++)Pot(g,new Vector3(-1.25f+i*.62f,1.04f,.7f),.3f,i%2==0?clay:linen);
        Crate(g,new Vector3(-2.25f,0,1),1);Crate(g,new Vector3(-2.25f,1,1),.75f);
        Barrel(g,new Vector3(2.15f,0,.8f));Barrel(g,new Vector3(2.3f,0,-.45f));
        Box(g,"Handcart bed",new Vector3(0,.52f,-1.7f),new Vector3(1.7f,.18f,1.1f),wood);
        for(int s=-1;s<=1;s+=2)
        {
            var wheel=Part(g,"Cart wheel",PrimitiveType.Cylinder,new Vector3(s*.95f,.5f,-1.7f),new Vector3(.9f,.09f,.9f),darkWood,true);
            wheel.localRotation=Quaternion.Euler(0,0,90);
            Box(g,"Cart rail",new Vector3(s*.7f,.93f,-1.7f),new Vector3(.13f,.65f,1.1f),wood);
        }
        Crate(g,new Vector3(0,.62f,-1.7f),.7f);
    }
    private static void Lumber(Transform g)
    {
        for(int z=0;z<3;z++)for(int x=0;x<3-z;x++)
        {
            var log=Part(g,"Stacked timber",PrimitiveType.Cylinder,new Vector3(-1+x*.75f+z*.37f,.38f+z*.62f,1.15f),new Vector3(.68f,1.45f,.68f),wood,true);
            log.localRotation=Quaternion.Euler(90,0,0);
        }
        Crate(g,new Vector3(2.2f,0,.7f),1.1f);Crate(g,new Vector3(2.15f,1.1f,.7f),.8f);
        Table(g,new Vector3(0,0,-1.5f));Barrel(g,new Vector3(-2.3f,0,-1.2f));
        Box(g,"Timber back screen",new Vector3(0,1.05f,2.65f),new Vector3(4.6f,2.1f,.22f),darkWood);
    }
    private static void Pergola(Transform g)
    {
        Awning(g,linen);
        Bench(g,new Vector3(-1.6f,0,0),90);Bench(g,new Vector3(1.6f,0,0),-90);
        for(int i=-1;i<=1;i++)Pot(g,new Vector3(i*1.4f,0,2.05f),.8f,clay);
        Box(g,"Planter back",new Vector3(0,.58f,2.1f),new Vector3(4.8f,1.15f,1),stone);
        for(int i=0;i<5;i++)Plant("Plants/SM_Plant_Bush_Leaves_02",g,new Vector3(-1.9f+i*.95f,1.15f,2.1f),.8f);
    }
    private static void Well(Transform g)
    {
        for(int i=0;i<10;i++)
        {
            var p=MapLayoutConfig.PositionOnRing(1.05f,i*36);p.y=.57f;
            var b=Box(g,"Well stone",p,new Vector3(.69f,1.14f,.35f),stone);
            b.localRotation=Quaternion.Euler(0,i*36,0);
        }
        for(int s=-1;s<=1;s+=2)Box(g,"Well upright",new Vector3(s*1.35f,1.6f,0),new Vector3(.22f,3.2f,.22f),wood);
        Box(g,"Well lintel",new Vector3(0,3.1f,0),new Vector3(3.2f,.24f,.3f),wood);
        Box(g,"Well roof",new Vector3(0,3.3f,0),new Vector3(3.5f,.22f,2),teal);
        Part(g,"Bucket rope",PrimitiveType.Cylinder,new Vector3(0,2.2f,0),new Vector3(.035f,.8f,.035f),darkWood,false);
        Part(g,"Hanging bucket",PrimitiveType.Cylinder,new Vector3(0,1.4f,0),new Vector3(.42f,.22f,.42f),brass,false);
        Part(g,"Well water",PrimitiveType.Cylinder,new Vector3(0,.4f,0),new Vector3(1.85f,.035f,1.85f),teal,false);
        Barrel(g,new Vector3(2.35f,0,.8f));Bench(g,new Vector3(0,0,-2.5f),0);
        Pot(g,new Vector3(-2.2f,0,1),.8f,clay);
    }
    private static void Ruins(Transform g)
    {
        Plant("Props/SM_Prop_Pillar_Arch_Broken_Moss_01",g,new Vector3(0,0,1.2f),.85f,true);
        Plant("Props/SM_Prop_Pillar_Broken_Moss_01",g,new Vector3(-2,0,-.7f),.85f,true);
        Plant("Props/SM_Prop_Pillar_Moss_01",g,new Vector3(2,0,.1f),.72f,true);
        Bench(g,new Vector3(0,0,-2.1f),0);
    }
    private static void Awning(Transform g,Material cloth)
    {
        for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
            Box(g,"Canopy post",new Vector3(x*2.65f,1.55f,z*2.3f),new Vector3(.16f,3.4f,.16f),darkWood);
        for(int i=0;i<6;i++)
        {
            var roof=Box(g,"Striped canopy",new Vector3(-2.25f+i*.9f,3.15f,0),new Vector3(.9f,.13f,4.95f),i%2==0?cloth:linen,false);
            roof.localRotation=Quaternion.Euler(5,0,0);
        }
        Box(g,"Back beam",new Vector3(0,2.8f,2.3f),new Vector3(5.5f,.16f,.16f),wood);
    }
    private static void Table(Transform g,Vector3 p)
    {
        Box(g,"Worktop",p+Vector3.up*.95f,new Vector3(3.15f,.18f,1.05f),wood);
        for(int s=-1;s<=1;s+=2)Box(g,"Table trestle",p+new Vector3(s*1.25f,.4f,0),new Vector3(.24f,1.05f,.8f),darkWood);
    }
    private static void Bench(Transform g,Vector3 p,float yaw)
    {
        var b=Group(g,"Garden bench",p);b.localRotation=Quaternion.Euler(0,yaw,0);
        Box(b,"Seat",new Vector3(0,.55f,0),new Vector3(2.2f,.16f,.65f),wood);
        Box(b,"Back",new Vector3(0,1,.25f),new Vector3(2.2f,.65f,.13f),wood);
        for(int s=-1;s<=1;s+=2)Box(b,"Leg",new Vector3(s*.8f,.23f,0),new Vector3(.2f,.7f,.5f),darkWood);
    }
    private static void Crate(Transform g,Vector3 p,float size)
    {
        Box(g,"Supply crate",p+Vector3.up*(size*.5f),Vector3.one*size,wood);
        for(int s=-1;s<=1;s+=2)
            Box(g,"Crate brace",p+new Vector3(s*size*.33f,size*.5f,-size*.505f),new Vector3(size*.1f,size,.035f),darkWood,false);
    }
    private static void Barrel(Transform g,Vector3 p)
    {
        Part(g,"Oak barrel",PrimitiveType.Cylinder,p+Vector3.up*.62f,new Vector3(.95f,.62f,.95f),wood,true);
        for(int i=0;i<3;i++)Part(g,"Barrel hoop",PrimitiveType.Cylinder,p+Vector3.up*(.14f+i*.48f),new Vector3(.98f,.04f,.98f),darkWood,false);
    }
    private static void Pot(Transform g,Vector3 p,float size,Material material)
    {
        Part(g,"Garden pottery",PrimitiveType.Cylinder,p+Vector3.up*(size*.4f),new Vector3(size,size*.4f,size),material,false);
        Part(g,"Pot rim",PrimitiveType.Cylinder,p+Vector3.up*(size*.8f),new Vector3(size*1.1f,size*.06f,size*1.1f),material,false);
        Plant("Plants/SM_Plant_PurpleFlower_01",g,p+Vector3.up*(size*.84f),size*.8f);
    }
    private static int PlantGardens(Transform root)
    {
        string[] species={"SM_Plant_Flowers_01","SM_Plant_PurpleFlower_01","SM_Plant_FlowerPatch_01","SM_Plant_Mushrooms_01","SM_Plant_Mushrooms_02","SM_Plant_Mushrooms_05","SM_Plant_Mushrooms_06","SM_Plant_Fern_Leaves_02","SM_Plant_Bush_Leaves_03","SM_Plant_02","SM_Plant_03","SM_Plant_07"};
        var garden=Group(root,"Wildflower_Mushroom_and_Herb_Drifts",Vector3.zero);int count=0;
        for(int patch=0;patch<100;patch++)
        {
            Vector3 p=MapLayoutConfig.PositionOnRing(Next(16,67),Next(0,360));
            if(Protected(p,1)||NearWater(p,1.6f))continue;
            bool blocked=false;
            foreach(var c in centers)if(Vector3.Distance(c,p)<4.4f)blocked=true;
            foreach(var b in occupied){var q=p;q.y=b.center.y;if(b.SqrDistance(q)<1)blocked=true;}
            if(blocked)continue;
            for(int j=0;j<9;j++)
            {
                Vector3 q=p+MapLayoutConfig.PositionOnRing(Next(.2f,2.2f),Next(0,360));
                if(Protected(q,.4f)||NearWater(q,1.4f))continue;
                q.y=Height(q);
                Plant("Plants/"+species[(patch+j%3)%species.Length],garden,q,Next(.6f,1.25f));count++;
            }
        }
        return count;
    }
    private static Transform Plant(string path,Transform parent,Vector3 p,float scale,bool solid=false)
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Vendor+path+".prefab");
        if(prefab==null)throw new InvalidOperationException("Missing used prefab "+path);
        var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);
        go.transform.localPosition=p;go.transform.localScale=Vector3.one*scale;
        go.transform.localRotation=Quaternion.Euler(0,Next(0,360),0);
        foreach(var c in go.GetComponentsInChildren<Collider>())Object.DestroyImmediate(c);
        if(solid)foreach(var f in go.GetComponentsInChildren<MeshFilter>())
            if(f.sharedMesh!=null)f.gameObject.AddComponent<MeshCollider>().sharedMesh=f.sharedMesh;
        return go.transform;
    }
    private static Transform Box(Transform g,string name,Vector3 p,Vector3 size,Material mat,bool solid=true)
        =>Part(g,name,PrimitiveType.Cube,p,size,mat,solid);
    private static Transform Part(Transform g,string name,PrimitiveType type,Vector3 p,Vector3 size,Material mat,bool solid)
    {
        var go=GameObject.CreatePrimitive(type);go.name=name;go.transform.SetParent(g,false);
        go.transform.localPosition=p;go.transform.localScale=size;
        go.GetComponent<Renderer>().sharedMaterial=mat;
        primitiveMeshes.Add(go.GetComponent<MeshFilter>());
        if(!solid)Object.DestroyImmediate(go.GetComponent<Collider>());
        GameObjectUtility.SetStaticEditorFlags(go,StaticEditorFlags.BatchingStatic);
        return go.transform;
    }
    private static void BakePrimitives(Transform group)
    {
        string folder=Folder+"/VillageDressingMeshes";
        if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder(Folder,"VillageDressingMeshes");
        var batches=new Dictionary<Material,List<CombineInstance>>();
        foreach(var filter in primitiveMeshes)
        {
            var material=filter.GetComponent<Renderer>().sharedMaterial;
            if(!batches.TryGetValue(material,out var list)){list=new List<CombineInstance>();batches.Add(material,list);}
            list.Add(new CombineInstance{mesh=filter.sharedMesh,transform=group.worldToLocalMatrix*filter.transform.localToWorldMatrix});
        }
        foreach(var batch in batches)
        {
            string path=folder+"/"+group.name+"_"+batch.Key.name+".asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(mesh==null){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}
            mesh.Clear();mesh.CombineMeshes(batch.Value.ToArray(),true,true);mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var child=Group(group,"Batched_"+batch.Key.name,Vector3.zero);
            child.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            child.gameObject.AddComponent<MeshRenderer>().sharedMaterial=batch.Key;
        }
        foreach(var filter in primitiveMeshes)
        {
            Object.DestroyImmediate(filter.GetComponent<Renderer>());
            Object.DestroyImmediate(filter);
        }
        primitiveMeshes.Clear();
    }
    private static Transform Group(Transform parent,string name,Vector3 p)
    {var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localPosition=p;return go.transform;}
    private static Material Mat(string name,Color color)
    {
        string path=Folder+"/Dressing_"+name+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat==null){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}
        mat.color=color;mat.SetFloat("_Smoothness",.18f);mat.enableInstancing=true;EditorUtility.SetDirty(mat);return mat;
    }
}
