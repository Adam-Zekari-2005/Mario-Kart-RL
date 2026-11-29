using System.Collections.Generic;
using UnityEngine;

// Search road connectivity rather than taking a straight line across an island
// of grass. Independently implemented; no external racing AI code is embedded.
public static class RivalBonusRoute
{
    const float Cell=3;
    static readonly Vector2Int[] Neighbours={new Vector2Int(-1,0),new Vector2Int(1,0),new Vector2Int(0,-1),new Vector2Int(0,1),
        new Vector2Int(-1,-1),new Vector2Int(-1,1),new Vector2Int(1,-1),new Vector2Int(1,1)};
    struct Entry { public Vector2Int cell; public float priority; public int id; }
    sealed class Ordering:IComparer<Entry>
    { public int Compare(Entry a,Entry b){int score=a.priority.CompareTo(b.priority);return score!=0?score:a.id.CompareTo(b.id);} }
    public static List<Vector3> Find(Vector3 start,Vector3 goal,RivalTrajectoryPlanner road)
    {
        var origin=goal;
        Vector2Int Key(Vector3 p)=>new Vector2Int(Mathf.RoundToInt((p.x-origin.x)/Cell),Mathf.RoundToInt((p.z-origin.z)/Cell));
        Vector3 Point(Vector2Int p)=>road.OnSurface(origin+new Vector3(p.x*Cell,0,p.y*Cell));
        bool Valid(Vector2Int p)=>Mathf.Abs(p.x)<50 && Mathf.Abs(p.y)<50 && Clear(Point(p),road);
        Vector2Int from=Key(start),to=Vector2Int.zero;
        if(!Valid(from)||!Valid(to))return null;
        var open=new SortedSet<Entry>(new Ordering());
        var costs=new Dictionary<Vector2Int,float>();var parents=new Dictionary<Vector2Int,Vector2Int>();
        var closed=new HashSet<Vector2Int>();int id=0;
        costs[from]=0;open.Add(new Entry{cell=from,priority=(from-to).magnitude*Cell,id=id++});
        while(open.Count>0 && closed.Count<8000)
        {
            Entry first=open.Min;open.Remove(first);var current=first.cell;
            if(!closed.Add(current))continue;
            if(current==to)
            {
                var result=new List<Vector3>{goal};
                while(current!=from){current=parents[current];result.Add(Point(current));}
                result.Reverse();result[0]=start;
                var smooth=new List<Vector3>{start};int index=0;
                while(index<result.Count-1)
                {
                    int furthest=index+1;
                    for(int j=index+2;j<result.Count;j++)
                    {if(!Segment(result[index],result[j],road))break;furthest=j;}
                    smooth.Add(result[furthest]);index=furthest;
                }
                return smooth;
            }
            foreach(var delta in Neighbours)
            {
                var next=current+delta;
                if(closed.Contains(next)||!Valid(next)||!Segment(Point(current),Point(next),road))continue;
                float edge=delta.magnitude*Cell;
                // Prefer a small road margin to grazing the grass boundary.
                Vector3 point=Point(next);
                if(!road.RoadAt(point+Vector3.right*4)||!road.RoadAt(point-Vector3.right*4)||
                    !road.RoadAt(point+Vector3.forward*4)||!road.RoadAt(point-Vector3.forward*4))edge+=2;
                float cost=costs[current]+edge;
                if(costs.TryGetValue(next,out float old)&&old<=cost)continue;
                costs[next]=cost;parents[next]=current;
                open.Add(new Entry{cell=next,priority=cost+(next-to).magnitude*Cell,id=id++});
            }
        }
        return null;
    }
    static bool Clear(Vector3 p,RivalTrajectoryPlanner road)=>road.RoadAt(p)&&road.RoadAt(p+Vector3.right*1.8f)&&
        road.RoadAt(p-Vector3.right*1.8f)&&road.RoadAt(p+Vector3.forward*1.8f)&&road.RoadAt(p-Vector3.forward*1.8f);
    static bool Segment(Vector3 a,Vector3 b,RivalTrajectoryPlanner road)
    {
        int count=Mathf.CeilToInt(Vector3.Distance(a,b)/2);
        for(int i=0;i<=count;i++)if(!Clear(Vector3.Lerp(a,b,i/(float)Mathf.Max(1,count)),road))return false;
        return true;
    }
}
