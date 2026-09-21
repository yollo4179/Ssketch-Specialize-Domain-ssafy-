using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

/// <summary>Seats the main-map creek edges inside their banks; never touches waiting-room assets.</summary>
public static class MainMapShorelineRepair
{
    private sealed class Route
    {
        public readonly List<Vector3> Points=new List<Vector3>();
        public readonly List<float> Widths=new List<float>();
    }
    [MenuItem("Tools/Main Map/Repair Floating Creek Edges")]
    public static void Apply()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
        var config=AssetDatabase.LoadAssetAtPath<MapLayoutConfig>("Assets/Game/Features/Map/Config/MapLayoutConfig.asset");
        string path=AssetDatabase.GetAssetPath(config.EnvironmentPrefab);
        var map=PrefabUtility.LoadPrefabContents(path);
        try{Repair(map);PrefabUtility.SaveAsPrefabAsset(map,path);AssetDatabase.SaveAssets();}
        finally{PrefabUtility.UnloadPrefabContents(map);}
    }
    public static void Repair(GameObject map)
    {
        var creeks=map.transform.Find("Flowing_Woodland_Creeks");
        var terrain=map.GetComponentInChildren<Terrain>();
        if(creeks==null||terrain==null)throw new InvalidOperationException("Main-map creeks and terrain are required.");
        var routes=new List<Route>();var boundary=new List<Vector3>();
        float water=0;
        foreach(var filter in creeks.GetComponentsInChildren<MeshFilter>())
        {
            var mesh=filter.sharedMesh;var v=mesh.vertices;var uv=mesh.uv;var route=new Route();
            int rows=0;
            for(int i=0;i+1<v.Length;i+=2)
            {
                if(Mathf.Abs(uv[i].x)>.001f||Mathf.Abs(uv[i+1].x-1)>.001f||Mathf.Abs(uv[i].y-uv[i+1].y)>.001f)break;
                Vector3 a=filter.transform.TransformPoint(v[i]),b=filter.transform.TransformPoint(v[i+1]);
                route.Points.Add((a+b)*.5f);route.Widths.Add(Vector3.Distance(a,b)*.5f);water=a.y;rows++;
                if(rows>1){SampleEdge(boundary,filter.transform.TransformPoint(v[i-2]),a);SampleEdge(boundary,filter.transform.TransformPoint(v[i-1]),b);}
            }
            if(rows<2)throw new InvalidOperationException("Invalid creek strip "+filter.name);
            routes.Add(route);
            var vertices=new List<Vector3>();var coords=new List<Vector2>();var triangles=new List<int>();
            for(int i=0;i<rows*2;i++){vertices.Add(v[i]);coords.Add(uv[i]);}
            for(int i=1;i<rows;i++){int n=i*2;triangles.AddRange(new[]{n-2,n,n-1,n-1,n,n+1});}
            foreach(int end in new[]{0,rows-1})
            {
                Vector3 center=(v[end*2]+v[end*2+1])*.5f;
                Vector3 side=(v[end*2+1]-v[end*2]).normalized;
                Vector3 neighbor=end==0?(v[2]+v[3])*.5f:(v[(rows-2)*2]+v[(rows-2)*2+1])*.5f;
                Vector3 outward=(center-neighbor).normalized;
                float width=Vector3.Distance(v[end*2],v[end*2+1])*.5f;
                int start=vertices.Count;vertices.Add(center);coords.Add(new Vector2(.5f,.5f));
                Vector3 previous=Vector3.zero;
                for(int j=0;j<=24;j++)
                {
                    float angle=j*Mathf.PI/24;
                    Vector3 p=center+width*(side*Mathf.Cos(angle)+outward*Mathf.Sin(angle));
                    vertices.Add(p);coords.Add(new Vector2(.5f+.5f*Mathf.Cos(angle),.5f+.5f*Mathf.Sin(angle)));
                    if(j>0)
                    {
                        int a=start+j,b=start+j+1;
                        if(Vector3.Cross(vertices[a]-center,vertices[b]-center).y<0){int swap=a;a=b;b=swap;}
                        triangles.AddRange(new[]{start,a,b});
                        SampleEdge(boundary,filter.transform.TransformPoint(previous),filter.transform.TransformPoint(p));
                    }
                    previous=p;
                }
            }
            mesh.Clear();mesh.SetVertices(vertices);mesh.SetUVs(0,coords);mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
        }
        var data=terrain.terrainData;int resolution=data.heightmapResolution;
        var heights=data.GetHeights(0,0,resolution,resolution);
        var old=(float[,])heights.Clone();Vector3 origin=terrain.transform.position,size=data.size;
        for(int z=0;z<resolution;z++)for(int x=0;x<resolution;x++)
        {
            Vector3 p=origin+new Vector3(x*size.x/(resolution-1),0,z*size.z/(resolution-1));
            float d=Distance(routes,p);
            if(d>2.3f)continue;
            float bank=water+.23f;
            float target=Mathf.Lerp(water-.46f,bank,Mathf.SmoothStep(0,1,Mathf.InverseLerp(-1.4f,-.3f,d)));
            float blend=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,2.3f,d));
            heights[z,x]=Mathf.Lerp(heights[z,x],(target-origin.y)/size.y,blend);
        }
        // At the coarse terrain grid, bury each mesh perimeter even at curved corners.
        foreach(var p in boundary)
        {
            int x=Mathf.Clamp(Mathf.FloorToInt((p.x-origin.x)/size.x*(resolution-1)),0,resolution-2);
            int z=Mathf.Clamp(Mathf.FloorToInt((p.z-origin.z)/size.z*(resolution-1)),0,resolution-2);
            float minimum=(water+.055f-origin.y)/size.y;
            for(int dz=0;dz<2;dz++)for(int dx=0;dx<2;dx++)heights[z+dz,x+dx]=Mathf.Max(heights[z+dz,x+dx],minimum);
        }
        data.SetHeights(0,0,heights);EditorUtility.SetDirty(data);
        // Keep existing plants and cover seated after raising the banks.
        foreach(string name in new[]{"Reeds_Ferns_and_River_Stones","Flower_and_Fern_Patches","Natural_Rock_Groups","Birch_Willow_and_Pine_Groves","Distributed_Solid_Cover"})
        {
            var group=map.transform.Find(name);if(group==null)continue;
            foreach(Transform child in group)
            {
                Vector3 p=child.position;
                float u=Mathf.Clamp01((p.x-origin.x)/size.x),v=Mathf.Clamp01((p.z-origin.z)/size.z);
                float fx=u*(resolution-1),fz=v*(resolution-1);int x=Mathf.Min((int)fx,resolution-2),z=Mathf.Min((int)fz,resolution-2);
                float before=Mathf.Lerp(Mathf.Lerp(old[z,x],old[z,x+1],fx-x),Mathf.Lerp(old[z+1,x],old[z+1,x+1],fx-x),fz-z)*size.y;
                child.position+=Vector3.up*(data.GetInterpolatedHeight(u,v)-before);
            }
        }
        Debug.Log("[ShorelineRepair] Seated "+boundary.Count+" perimeter samples; replaced overlapping round caps with outer semicircles.");
    }
    private static void SampleEdge(List<Vector3> samples,Vector3 a,Vector3 b)
    {int n=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)/.25f));for(int i=0;i<=n;i++)samples.Add(Vector3.Lerp(a,b,i/(float)n));}
    private static float Distance(List<Route> routes,Vector3 p)
    {
        float best=float.MaxValue;p.y=0;
        foreach(var route in routes)for(int i=1;i<route.Points.Count;i++)
        {
            Vector3 a=route.Points[i-1],b=route.Points[i];a.y=b.y=0;Vector3 line=b-a;
            float t=Mathf.Clamp01(Vector3.Dot(p-a,line)/Mathf.Max(.0001f,line.sqrMagnitude));
            best=Mathf.Min(best,Vector3.Distance(p,a+line*t)-Mathf.Lerp(route.Widths[i-1],route.Widths[i],t));
        }
        return best;
    }
}
