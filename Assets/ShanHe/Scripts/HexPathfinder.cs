using System;
using System.Collections.Generic;
using UnityEngine;
using Hex = UnityEngine.Vector2Int;

namespace ShanHe.ThreeD
{
    // RiverPass calibration, not a unit stat. Passable terrain costs are at least one.
    public static class MarchRules
    {
        public const float SecondsPerCost=3f, North=3f, South=3.75f;
        public const float RetrySeconds=2f;
        public const int MaxRetries=3;
        public static float Cost(Land land)
        {
            if((land&(Land.River|Land.Steep))!=0)return float.PositiveInfinity;
            if((land&Land.Forest)!=0)return 1.6f;
            if((land&Land.Hill)!=0)return 2;
            if((land&Land.Gentle)!=0)return 1.25f;
            return (land&Land.Plain)!=0?1:float.PositiveInfinity;
        }
    }

    // Reuse the live territory coordinates. No rectangular node generation.
    internal sealed class HexPathfinder
    {
        readonly Dictionary<Hex,Hex[]> neighbours=new Dictionary<Hex,Hex[]>();
        readonly Dictionary<Hex,Hex> parent=new Dictionary<Hex,Hex>();
        readonly Dictionary<Hex,float> best=new Dictionary<Hex,float>();
        readonly SortedSet<(float priority,int serial, int q,int r,float cost)> open =
            new SortedSet<(float,int,int,int,float)>();
        readonly Func<Hex,Hex,float> edge;
        public int Searches {get;private set;}
        public long Ticks {get;private set;}
        public long Expanded {get;private set;}
        public int MaxExpanded {get;private set;}
        public long MaxTicks {get;private set;}

        public HexPathfinder(IEnumerable<Hex> cells, Func<Hex,Hex,float> cost)
        {
            edge=cost;
            var valid=new HashSet<Hex>(cells);
            var list=new List<Hex>(6);
            foreach(var h in valid)
            {
                list.Clear();
                foreach(var offset in RiverPassTerrain.Adjacent)
                    if(valid.Contains(h+offset))list.Add(h+offset);
                neighbours.Add(h,list.ToArray());
            }
        }

        public static int Distance(Hex a,Hex b)
        {
            var d=a-b;
            return (Math.Abs(d.x)+Math.Abs(d.y)+Math.Abs(d.x+d.y))/2;
        }

        // Only allow explicit links whose cost covers at least the skipped hex distance.
        public void Link(Hex a,Hex b)
        {
            if(!neighbours.ContainsKey(a)||!neighbours.ContainsKey(b))return;
            Add(a,b);Add(b,a);
        }
        void Add(Hex a,Hex b)
        {
            var links=neighbours[a];
            if(Array.IndexOf(links,b)>=0)return;
            Array.Resize(ref links,links.Length+1);
            links[links.Length-1]=b;
            neighbours[a]=links;
        }

        public float Find(Hex from,Hex to,Func<Hex,bool> allowed,List<Hex> path,bool zeroHeuristic=false)
        {
            var start=System.Diagnostics.Stopwatch.GetTimestamp();
            Searches++;
            path.Clear();
            best.Clear();parent.Clear();open.Clear();
            int serial=0,expanded=0;
            try
            {
                if(!neighbours.ContainsKey(from)||!neighbours.ContainsKey(to)||!allowed(from)||!allowed(to))
                    return float.PositiveInfinity;
                best.Add(from,0);
                open.Add((0,serial++,from.x,from.y,0));
                while(open.Count>0)
                {
                    var top=open.Min;
                    open.Remove(top);
                    var h=new Hex(top.q,top.r);
                    if(top.cost>best[h])continue;
                    expanded++;
                    if(h==to)
                    {
                        for(var v=to;v!=from;v=parent[v])path.Add(v);
                        path.Add(from);
                        path.Reverse();
                        return top.cost;
                    }
                    foreach(var next in neighbours[h])
                    {
                        if(!allowed(next))continue;
                        float step=edge(h,next);
                        if(float.IsInfinity(step))continue;
                        float g=top.cost+step;
                        if(best.TryGetValue(next,out var old)&&old<=g)continue;
                        parent[next]=h;
                        best[next]=g;
                        open.Add((g+(zeroHeuristic?0:Distance(next,to)),serial++,next.x,next.y,g));
                    }
                }
                return float.PositiveInfinity;
            }
            finally
            {
                long ticks=System.Diagnostics.Stopwatch.GetTimestamp()-start;
                Ticks+=ticks;MaxTicks=Math.Max(MaxTicks,ticks);
                Expanded+=expanded;MaxExpanded=Math.Max(MaxExpanded,expanded);
            }
        }
    }
}
