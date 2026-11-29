using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RivalRouteAudit
{
    [Serializable] class Map { public Vector3 origin; public int width,height; public float cell; public int[] road; public Vector3[] route; }
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MooMooMeadows.unity");Physics.SyncTransforms();
        var kart=GameObject.FindGameObjectWithTag("Player").GetComponent<Player>();
        var path=kart.GetComponent<ItemManager>().path;
        var points=Enumerable.Range(0,path.childCount).Select(i=>path.GetChild(i).position).ToArray();
        float minX=points.Min(p=>p.x)-70,maxX=points.Max(p=>p.x)+70;
        float minZ=points.Min(p=>p.z)-70,maxZ=points.Max(p=>p.z)+70;
        var map=new Map {origin=new Vector3(minX,points.Max(p=>p.y)+50,minZ),cell=3,
            width=Mathf.CeilToInt((maxX-minX)/3),height=Mathf.CeilToInt((maxZ-minZ)/3),route=points};
        map.road=new int[map.width*map.height];
        for(int x=0;x<map.width;x++)for(int z=0;z<map.height;z++)
        {
            Vector3 start=map.origin+new Vector3(x*3,0,z*3);float nearest=float.PositiveInfinity;int value=0;
            foreach(var hit in Physics.RaycastAll(start,Vector3.down,200,kart.mask,QueryTriggerInteraction.Ignore))
            {
                if(hit.normal.y<.4f || hit.distance>=nearest || hit.transform.IsChildOf(kart.transform))continue;
                if(!hit.collider.CompareTag("Ground") && !hit.collider.CompareTag("Dirt") &&
                    !hit.collider.CompareTag("TrickCollider") && !hit.collider.CompareTag("GliderPanel"))continue;
                nearest=hit.distance;value=hit.collider.CompareTag("Dirt")?1:2;
            }
            map.road[z*map.width+x]=value;
        }
        Directory.CreateDirectory("Training/Results");File.WriteAllText("Training/Results/road-map.json",JsonUtility.ToJson(map));
        Debug.Log("ROUTE AUDIT PASS");
    }
}
