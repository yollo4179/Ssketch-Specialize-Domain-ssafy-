using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Four organic terrain surfaces, painted in irregular patches rather than a repeated stone field.</summary>
public static class MainMapGroundPaletteBuilder
{
    private const string Folder="Assets/Game/Features/Environment/Prefabs/MainVillageNature/Wetlands";
    private const string Textures="Assets/ThirdPartyUsed/Synty/PolygonNature/Textures/Ground/";
    private const string Plants="Assets/ThirdPartyUsed/Synty/PolygonNature/Prefabs/Plants/";
    private const string Rocks="Assets/ThirdPartyUsed/Synty/PolygonNature/Prefabs/Rocks/";
    private const string GrassGroup="Ground_GrassTufts";

    /// <summary>Scatter attempts. Roughly half survive the trail and clump tests.</summary>
    private const int CoverTarget=9000;

    [MenuItem("Tools/Main Map/Paint Organic Ground Palette")]
    public static void Apply()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        var layout=AssetDatabase.LoadAssetAtPath<MapLayoutConfig>("Assets/Game/Features/Map/Config/MapLayoutConfig.asset");
        string path=AssetDatabase.GetAssetPath(layout.EnvironmentPrefab);
        var map=PrefabUtility.LoadPrefabContents(path);
        try{Paint(map);PrefabUtility.SaveAsPrefabAsset(map,path);AssetDatabase.SaveAssets();}
        finally{PrefabUtility.UnloadPrefabContents(map);}
    }

    public static void Paint(GameObject map)
    {
        var terrain=map.GetComponentInChildren<Terrain>();
        if(terrain==null)throw new InvalidOperationException("Missing village terrain.");
        var source=terrain.terrainData;
        string dataPath=Folder+"/OrganicGroundTerrain.asset";
        var data=AssetDatabase.LoadAssetAtPath<TerrainData>(dataPath);
        if(data==null){data=Object.Instantiate(source);AssetDatabase.CreateAsset(data,dataPath);}
        else if(data!=source)EditorUtility.CopySerialized(source,data);
        terrain.terrainData=data;
        terrain.GetComponent<TerrainCollider>().terrainData=data;

        // Dedicated layers: never alter the shared waiting-room/vendor terrain layers.
        // Normal maps give the flat low-poly ground a grain; without them the terrain reads as
        // a smooth beige sheet and its triangulation shows through as soft diagonal shading.
        data.terrainLayers=new[]{
            Layer("Meadow","Grass_01.png",new Vector2(7.3f,6.1f),new Vector2(1.7f,3.2f),"Grass_01_Normals.png",.6f),
            Layer("WarmEarth","Sand_01.png",new Vector2(9.7f,8.1f),new Vector2(4.3f,1.1f),"Mud_01_Normal.png",.45f),
            Layer("LeafLitter","Leaves_01.png",new Vector2(1.7f,2.1f),new Vector2(.8f,2.6f),"Leaves_01_Normals.png",.7f),
            Layer("ScatteredGravel","Pebbles_Sand_01.png",new Vector2(6.3f,5.7f),new Vector2(2.9f,4.1f),"Pebbles_01_Normals.png",.8f)};
        var layout=AssetDatabase.LoadAssetAtPath<MapLayoutConfig>("Assets/Game/Features/Map/Config/MapLayoutConfig.asset");
        var paths=VillagePaths.Build(layout);
        var water=new List<Vector3>();
        var creeks=map.transform.Find("Flowing_Woodland_Creeks");
        if(creeks!=null)foreach(var f in creeks.GetComponentsInChildren<MeshFilter>())
            foreach(var v in f.sharedMesh.vertices){var p=map.transform.InverseTransformPoint(f.transform.TransformPoint(v));p.y=0;water.Add(p);}
        var trees=new List<Vector3>();
        var grove=map.transform.Find("Birch_Willow_and_Pine_Groves");
        if(grove!=null)foreach(Transform t in grove){var p=t.localPosition;p.y=0;trees.Add(p);}
        data.alphamapResolution=512;
        int n=data.alphamapResolution;
        var paint=new float[n,n,4];
        for(int z=0;z<n;z++)for(int x=0;x<n;x++)
        {
            Vector3 p=terrain.transform.localPosition+new Vector3(x*data.size.x/(n-1),0,z*data.size.z/(n-1));p.y=0;
            float broad=Noise(p,.045f,18,63),fine=Noise(p,.19f,51,13);
            // Two octaves of warp: the broad one bends the trail, the tight one frays its edge.
            // One octave alone left a soft airbrushed band that reads as machine-made.
            Vector3 warped=p+new Vector3((Noise(p,.07f,7,32)-.5f)*2.4f,0,(Noise(p,.08f,39,8)-.5f)*2.4f)
                +new Vector3((Noise(p,.33f,61,17)-.5f)*.9f,0,(Noise(p,.31f,12,74)-.5f)*.9f);
            float distance=PathDistance(paths,warped);
            float trail=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.25f,3.7f,distance));
            float plaza=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(6.5f,10,p.magnitude+(fine-.5f)*2));
            trail=Mathf.Max(trail,plaza);
            float bankDistance=Distance(water,p);
            float bank=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.5f,4,bankDistance));
            float shade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,5.5f,Distance(trees,p)));
            // A very low frequency stain keeps wide open ground from settling into one flat tone.
            float macro=Noise(p,.013f,5,44);
            float dry=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.46f,.72f,broad*.75f+macro*.25f));
            float earth=Mathf.Clamp01(.08f+dry*.25f+trail*.65f+bank*.4f);
            float leafPatch=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.44f,.67f,Noise(p,.14f,24,91)));
            float leaves=shade*.16f*leafPatch*(1-trail*.9f)*(1-bank*.7f);
            // The worn ground was one flat tone: gravel barely showed on trails, so the widest
            // part of the map had nothing for the eye to hold. Patchy gravel breaks it without
            // turning the path back into the old stone field.
            float grit=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.44f,.72f,Noise(p,.26f,83,27)));
            float gravel=grit*(.05f+trail*.38f+bank*.3f);
            float meadow=Mathf.Max(.06f,1-earth-leaves-gravel);
            float sum=meadow+earth+leaves+gravel;
            paint[z,x,0]=meadow/sum;paint[z,x,1]=earth/sum;paint[z,x,2]=leaves/sum;paint[z,x,3]=gravel/sum;
        }
        data.SetAlphamaps(0,0,paint);
        // Detail prototypes from the earlier attempt must go, or their white tufts stay behind.
        data.detailPrototypes=new DetailPrototype[0];
        EditorUtility.SetDirty(data);

        int cover=ScatterGroundCover(map,terrain,paths,water,trees);
        Debug.Log("[OrganicGround] Painted meadow, warm earth, leaf litter and sparse gravel; "
            +cover+" ground cover plants scattered off the trails; terrain heights unchanged.");
    }
    /// <summary>
    /// Ground cover: short grass and flowers everywhere, tall grass out in the meadow.
    /// </summary>
    /// <remarks>
    /// <b>Terrain detail meshes were tried first and abandoned.</b> Unity draws mesh details
    /// through its own VertexLit path, which ignores the Synty plant material — the tufts came
    /// out as bright white paper shapes, and <c>healthyColor</c> did not tint them. Prop
    /// instances render with the vendor material the rest of the village already uses.
    ///
    /// <b>Three bands, not one.</b> An even carpet of the same tuft is the repetition problem in
    /// another form. Short grass and the odd flower cover open ground; tall grass is kept for the
    /// meadow away from the trails, so walking out of the village reads as walking into deeper
    /// growth.
    ///
    /// <b>They stay off the trails.</b> Grass across a worn path says nothing walks here.
    ///
    /// Colliders are stripped and nothing is marked static: <see cref="GrassSway"/> bends these
    /// transforms at runtime, and a static-batched object cannot move.
    /// </remarks>
    private static int ScatterGroundCover(GameObject map,Terrain terrain,List<Vector3[]> paths,
        List<Vector3> water,List<Vector3> trees)
    {
        // Only the slender blades. Grass_03 and Grass_05 are spiky clumps and Undergrowth_01 is
        // a flat moss mat — scattered by the thousand they read as lumps of weed rather than a
        // meadow. Grass_02 fans out into long leaves and Reeds_01 stands tall, which is the
        // silhouette this village wants.
        // Grass_01 is dropped even though it is the "short" mesh: it is three wide folded
        // blades, and shrunk to ankle height it reads as a dark lump of clay stuck in the dirt,
        // not as grass. Short grass is the same slender fan as the tall one, simply smaller.
        var shortGrass=Load("SM_Plant_Grass_02");
        var tallGrass=Load("SM_Plant_Grass_02","SM_Plant_Reeds_01");
        var flowers=Load("SM_Plant_Flowers_01","SM_Plant_PurpleFlower_01");
        if(shortGrass.Count==0&&tallGrass.Count==0)
        {Debug.LogWarning("[OrganicGround] No Synty plant prefabs found; skipped ground cover.");return 0;}

        var old=map.transform.Find(GrassGroup);
        if(old!=null)Object.DestroyImmediate(old.gameObject);
        var group=new GameObject(GrassGroup).transform;
        group.SetParent(map.transform,false);
        // 반경을 조금 넓힙니다. 작은 풀은 같은 각도로 누워도 화면에서 덜 보이므로,
        // 한 걸음에 더 여러 포기가 반응해야 지나간 티가 납니다.
        group.gameObject.AddComponent<GrassSway>().Configure(1.7f, 58f, 2.6f);

        // A fixed seed keeps the village identical between runs — a map that reshuffles every
        // rebuild cannot be reviewed or compared against a screenshot.
        var random=new System.Random(20260918);
        var data=terrain.terrainData;
        var homes=HouseCenters();
        int placed=0;

        for(int i=0;i<CoverTarget;i++)
        {
            Vector3 p=terrain.transform.localPosition+new Vector3(
                (float)random.NextDouble()*data.size.x,0,(float)random.NextDouble()*data.size.z);
            Vector3 warped=p+new Vector3((Noise(p,.07f,7,32)-.5f)*2.4f,0,(Noise(p,.08f,39,8)-.5f)*2.4f);
            float trail=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.4f,4.6f,PathDistance(paths,warped)));
            float plaza=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(6.5f,11,p.magnitude));
            float open=1-Mathf.Max(trail,plaza);

            // Houses sit on raised bases, and the terrain runs on underneath them. Scattering by
            // ground position alone put grass and pebbles inside rooms and along the plinths.
            if(InsideHouse(homes,p))continue;

            if(open<.3f)continue;

            float clump=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.42f,.78f,Noise(p,.16f,66,29)));
            float bank=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.6f,5,Distance(water,p)));
            float shade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,6,Distance(trees,p)));

            // The meadow is open ground far from trails, water and tree cover — that is where
            // grass is allowed to grow tall.
            float meadow=open*(1-bank)*(1-shade*.7f)
                *Mathf.SmoothStep(0,1,Mathf.InverseLerp(14f,30f,p.magnitude));

            // Tall grass is the exception, not the rule: it needs deep meadow and still only
            // takes a fraction of the rolls there. Letting it grow everywhere open filled the
            // map with 6,700 tall tufts and buried the village.
            List<GameObject> pool;float minScale,maxScale;
            double roll=random.NextDouble();
            if(meadow>.72f&&roll<meadow*.38f&&tallGrass.Count>0)
            {pool=tallGrass;minScale=1.25f;maxScale=2.15f;}
            else if(roll>.94f&&flowers.Count>0)
            {pool=flowers;minScale=.5f;maxScale=.9f;}
            else
            {
                if(shortGrass.Count==0)continue;
                float chance=open*Mathf.Clamp01(clump*.55f+bank*.3f+shade*.2f);
                if(random.NextDouble()>chance)continue;
                pool=shortGrass;minScale=.5f;maxScale=.85f;
            }

            var prefab=pool[random.Next(pool.Count)];
            var blade=(GameObject)PrefabUtility.InstantiatePrefab(prefab,group);
            Vector3 local=p;local.y=SampleLocalHeight(terrain,p);
            blade.transform.localPosition=local;
            blade.transform.localRotation=Quaternion.Euler(0,(float)random.NextDouble()*360f,0);
            float scale=Mathf.Lerp(minScale,maxScale,(float)random.NextDouble());
            blade.transform.localScale=new Vector3(scale,scale*(.85f+(float)random.NextDouble()*.45f),scale);
            foreach(var collider in blade.GetComponentsInChildren<Collider>())Object.DestroyImmediate(collider);
            placed++;
        }
        return placed;
    }

    /// <summary>
    /// Loose stones on the worn ground itself.
    /// </summary>
    /// <remarks>
    /// <b>Uniform scatter cannot fill a path.</b> Trails and the plaza are a couple of percent of
    /// a 250m map, so nine thousand random samples dropped seven stones on them. This pass walks
    /// the path polylines and the plaza disc directly, which is the only way to get an even
    /// spread where people actually look.
    ///
    /// Sparse on purpose: worn ground should read as walked on, not as a rock garden.
    /// </remarks>
    private static int ScatterPathDebris(Transform group,Terrain terrain,List<Vector3[]> paths,
        List<GameObject> pebbles,System.Random random)
    {
        if(pebbles.Count==0)return 0;
        var homes=HouseCenters();
        int placed=0;

        foreach(var path in paths)
        {
            for(int i=1;i<path.Length;i++)
            {
                Vector3 a=path[i-1],b=path[i];a.y=0;b.y=0;
                int drops=Mathf.RoundToInt(Vector3.Distance(a,b)*.55f);
                for(int d=0;d<drops;d++)
                {
                    Vector3 along=Vector3.Lerp(a,b,(float)random.NextDouble());
                    Vector3 side=Vector3.Cross((b-a).normalized,Vector3.up)
                        *((float)random.NextDouble()*5.4f-2.7f);
                    if(InsideHouse(homes,along+side))continue;
                    placed+=Drop(group,terrain,along+side,pebbles,random);
                }
            }
        }

        // The plaza is the widest bare surface and the one players stand on the longest.
        for(int i=0;i<220;i++)
        {
            float angle=(float)random.NextDouble()*360f;
            float radius=Mathf.Sqrt((float)random.NextDouble())*10.5f;
            Vector3 spot=MapLayoutConfig.PositionOnRing(radius,angle);
            if(InsideHouse(homes,spot))continue;
            placed+=Drop(group,terrain,spot,pebbles,random);
        }
        return placed;
    }

    private static int Drop(Transform group,Terrain terrain,Vector3 p,List<GameObject> pebbles,
        System.Random random)
    {
        var stone=(GameObject)PrefabUtility.InstantiatePrefab(pebbles[random.Next(pebbles.Count)],group);
        Vector3 seat=p;seat.y=SampleLocalHeight(terrain,p);
        stone.transform.localPosition=seat;
        stone.transform.localRotation=Quaternion.Euler(
            (float)random.NextDouble()*14f-7f,(float)random.NextDouble()*360f,
            (float)random.NextDouble()*14f-7f);
        stone.transform.localScale=Vector3.one*(.18f+(float)random.NextDouble()*.3f);
        // No colliders: a pebble that blocks a footstep is a bug, not decoration.
        foreach(var collider in stone.GetComponentsInChildren<Collider>())Object.DestroyImmediate(collider);
        return 1;
    }

    /// <summary>집 네 채의 중심입니다.</summary>
    private static List<Vector3> HouseCenters()
    {
        var layout=AssetDatabase.LoadAssetAtPath<MapLayoutConfig>(
            "Assets/Game/Features/Map/Config/MapLayoutConfig.asset");
        var homes=new List<Vector3>();
        if(layout==null)return homes;
        foreach(float angle in layout.HouseAnglesDeg)
            homes.Add(MapLayoutConfig.PositionOnRing(layout.HouseRingRadius,angle));
        return homes;
    }

    /// <summary>
    /// 집과 그 기단 위입니까.
    /// </summary>
    /// <remarks>
    /// 지형은 집 <b>밑으로도 이어집니다.</b> 그래서 땅 높이만 보고 심으면 방 안과 기단
    /// 위에 풀·자갈이 돋아납니다 — 실제로 그렇게 나왔습니다. 발자국 반경(9.5m)에 기단이
    /// 비어져 나온 만큼 여유를 더해 통째로 비웁니다.
    /// </remarks>
    private static bool InsideHouse(List<Vector3> homes,Vector3 p)
    {
        const float Margin=1.6f;
        foreach(var home in homes)
        {
            Vector3 flat=p-home;flat.y=0;
            if(flat.sqrMagnitude<(MapLayoutConfig.HouseFootprintRadius+Margin)
                *(MapLayoutConfig.HouseFootprintRadius+Margin))return true;
        }
        return false;
    }

    private static List<GameObject> Load(params string[] names)=>LoadFrom(Plants,names);

    private static List<GameObject> LoadFrom(string folder,params string[] names)
    {
        var loaded=new List<GameObject>();
        foreach(string name in names)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(folder+name+".prefab");
            if(prefab!=null)loaded.Add(prefab);
        }
        return loaded;
    }

    private static float SampleLocalHeight(Terrain terrain,Vector3 local)
    {
        Vector3 size=terrain.terrainData.size;
        Vector3 offset=local-terrain.transform.localPosition;
        return terrain.transform.localPosition.y
            +terrain.terrainData.GetInterpolatedHeight(offset.x/size.x,offset.z/size.z);
    }

    private static float Noise(Vector3 p,float frequency,float x,float z)=>Mathf.PerlinNoise(p.x*frequency+x,p.z*frequency+z);
    private static float Distance(List<Vector3> points,Vector3 p)
    {float best=float.MaxValue;foreach(var q in points)best=Mathf.Min(best,(p-q).sqrMagnitude);return Mathf.Sqrt(best);}
    private static float PathDistance(List<Vector3[]> paths,Vector3 p)
    {
        float best=float.MaxValue;
        foreach(var path in paths)for(int i=1;i<path.Length;i++)
        {
            Vector3 a=path[i-1],v=path[i]-a;a.y=0;v.y=0;
            float t=Mathf.Clamp01(Vector3.Dot(p-a,v)/Mathf.Max(.0001f,v.sqrMagnitude));
            best=Mathf.Min(best,(p-a-v*t).sqrMagnitude);
        }
        return Mathf.Sqrt(best);
    }
    private static TerrainLayer Layer(string name,string file,Vector2 size,Vector2 offset,string normal,float normalScale)
    {
        string path=Folder+"/Ground_"+name+".terrainlayer";
        var layer=AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
        if(layer==null){layer=new TerrainLayer();AssetDatabase.CreateAsset(layer,path);}
        layer.diffuseTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Textures+file);
        if(layer.diffuseTexture==null)throw new InvalidOperationException("Missing ground texture "+file);
        layer.tileSize=size;layer.tileOffset=offset;
        // A missing normal map is not fatal: the surface simply stays flat, as it was before.
        layer.normalMapTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Textures+normal);
        layer.normalScale=layer.normalMapTexture!=null?normalScale:0;
        layer.smoothness=.04f;layer.metallic=0;
        EditorUtility.SetDirty(layer);return layer;
    }
}
