#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Hex=UnityEngine.Vector2Int;

namespace ShanHe.ThreeD
{
    public sealed partial class ArmyControl
    {
        public void TestMovement(Action<string> log)
        {
            void Check(bool ok,string name)
            {
                if(!ok)throw new InvalidOperationException("FAIL "+name);
                log("PASS "+name);
            }
            var path=new List<Hex>();
            var origin=new Hex(0,0);
            var neighbours=RiverPassTerrain.Adjacent;
            var ring=neighbours.Append(origin).ToArray();
            var weighted=new HexPathfinder(ring,(a,b)=>b==origin?5:1);
            foreach(var h in neighbours)
                Check(weighted.Find(origin,h,x=>true,path)==1&&path.Count==2,"adjacent "+h);
            Check(weighted.Find(origin,origin,x=>true,path)==0 && path.Count==1,"same node");
            var east=new Hex(1,0);var west=-east;
            Check(weighted.Find(east,west,x=>true,path)==3 && !path.Contains(origin),"weighted minimum");
            Check(weighted.Find(east,west,x=>x!=origin,path)==3,"detour");
            Check(float.IsInfinity(weighted.Find(east,west,x=>x==east||x==west,path))&&path.Count==0,"unreachable");
            Check(MarchRules.Cost(Land.Plain)==1&&MarchRules.Cost(Land.Gentle)==1.25f&&
                MarchRules.Cost(Land.Forest|Land.ForestEdge)==1.6f&&MarchRules.Cost(Land.Hill)==2,"terrain and flags");
            Check(float.IsInfinity(MarchRules.Cost(Land.Steep))&&float.IsInfinity(MarchRules.Cost(Land.River)),"steep and water");
            Check(Territory.Coordinates.Count()==387,"387 live hexes, actual "+Territory.Coordinates.Count());
            Check(decks.Count==4,"four directed deck profiles");
            foreach(var link in profile.fixedCrossings)
            {
                var points=decks[(link.west,link.east)];
                log($"PROFILE {link.west} {link.east} samples {points.Length} Z {points[0].z} Y {points.Min(p=>p.y):F2}..{points.Max(p=>p.y):F2}");
                Check(points.All(p=>p.y>SliceSettings.WaterLevel) && HexAtEnd(points,link.west,link.east),"deck above water and bank roundtrip");
            }
            Check(!Stand(SliceSettings.HexAt(SliceSettings.CityCenter))&&!Stand(SliceSettings.HexAt(new Vector3(-6,0,8))),"cities blocked");
            Check(Territory.Cells.Where(c=>(c.Terrain&(Land.River|Land.Steep))!=0).All(c=>!Stand(c.Coordinate)),"no illegal terrain nodes");
            Check(!Allowed(new Hex(2,0),1)&&!Allowed(new Hex(500,-8),1),"enemy and boundary blocked");
            var n=new Hex(7,6);var w=new Hex(3,5);
            var s=new Hex(9,1);var v=new Hex(4,1);
            var north=profile.fixedCrossings[0];
            var south=profile.fixedCrossings[1];
            foreach(var link in profile.fixedCrossings)SetBlocked(link.west,true);
            Check(float.IsInfinity(finder.Find(n,w,x=>Stand(x)&&!closures.Contains(x),path)),"both bridges blocked: no southern or outer bypass");
            closures.Clear();
            float cost=finder.Find(new Hex(9,9),new Hex(3,2),x=>Allowed(x,1),path);
            int steps=path.Count;
            Check(steps>=6 && path.All(h=>Allowed(h,1)) &&
                Mathf.Approximately(cost,finder.Find(new Hex(9,9),new Hex(3,2),x=>Allowed(x,1),path,true)),
                $"long route vs Dijkstra {steps} nodes cost {cost:F2}");

            foreach(var id in current.paths.Keys.ToArray())Finish(id);
            foreach(int g in Local.Reserves())
            {
                var err=CompleteRecruitment(profile.playerId,g,(GeneralRoster.Unit(g)==UnitType.ShieldInfantry?new UnitComposition(500,0,0,0):new UnitComposition(0,0,0,500)),out _);
                Check(err==null,"reserve "+g+err);
            }
            var troops=Local.GetPlayerArmies();
            Check(troops.Length==5 && troops.Select(a=>GeneralRoster.Unit(a.GeneralID)).Distinct().Count()==4,"five armies, four types");
            string[] ids=troops.Select(a=>a.ArmyID).ToArray();
            var parking=new[]{new Hex(10,1),new Hex(11,1),new Hex(12,1),new Hex(11,2),new Hex(10,2)};
            void Stage(params Hex[] cells)
            {
                foreach(var id in current.paths.Keys.ToArray())Finish(id);
                closures.Clear();Deselect();
                for(int i=0;i<ids.Length;i++)
                {
                    var h=i<cells.Length?cells[i]:parking[i];
                    if(!Allowed(h,1))throw new Exception("invalid staging "+h);
                    Local.UpdatePosition(ids[i],h);
                }
                Sync();
                for(int i=0;i<cells.Length;i++)SelectArmy(ids[i],true);
            }
            void Send(Hex h)
            {
                string error=IssueMoveCommand(h);
                if(error!=null)throw new Exception("order "+h+" "+error);
            }
            void Tick(float delta)
            {
                Advance(delta);Sync();InspectRanks();
                for(int i=0;i<ids.Length;i++)
                    for(int j=0;j<i;j++)
                    {
                        var a=Entity(ids[i]).transform.position;
                        var b=Entity(ids[j]).transform.position;
                        if(new Vector2(a.x-b.x,a.z-b.z).sqrMagnitude<9 ||
                            Local.GetArmy(ids[i]).Value.Position==Local.GetArmy(ids[j]).Value.Position)
                            throw new Exception($"overlap {i}/{j} {a} {b}");
                    }
            }
            float Run()
            {
                int i=0;
                while(current.paths.Count>0&&i++<3600)Tick(.1f);
                if(current.paths.Count!=0)throw new Exception("timeout");
                return i*.1f;
            }
            bool Arrived(int i,Hex h)=>Local.GetArmy(ids[i]).Value.Position==h&&
                Local.GetArmy(ids[i]).Value.ArmyState==ArmyState.Idle&&
                Vector3.Distance(Entity(ids[i]).transform.position,Node(h)+Lift)<.01f;
            foreach(var unit in troops.GroupBy(a=>GeneralRoster.Unit(a.GeneralID)))
            {
                string id=unit.First().ArmyID;
                int k=Array.IndexOf(ids,id);
                foreach(var pair in new[]{(n,w),(w,n),(s,v),(v,s)})
                {
                    var setup=parking.ToArray();setup[k]=pair.Item1;
                    Stage(setup);SelectArmy(id);
                    Send(pair.Item2);
                    var route=current.paths[id].route;
                    string desc=string.Join(" ",route);
                    if(!route.Contains(pair.Item1==n||pair.Item1==w?north.west:south.west))throw new Exception(desc);
                    var elapsed=Run();
                    Check(Arrived(k,pair.Item2),$"{unit.Key} {desc} {elapsed:F1}s");
                }
            }
            Stage(n);Send(w);
            int baseline=finder.Searches;
            for(int j=0;j<10;j++)Tick(.1f);
            var initial=Entity(ids[0]).transform.position;
            Check(Vector3.Distance(initial,Node(n)+Lift)>0 && finder.Searches==baseline,"smooth movement without per-frame A*");
            StopCommand();Tick(.5f);
            Check(initial==Entity(ids[0]).transform.position&&Local.GetArmy(ids[0]).Value.ArmyState==ArmyState.Idle,"stop freezes in flight");
            ResumeCommand();Run();Check(Arrived(0,w),"resume and arrive");
            Stage(n);Send(w);Tick(.4f);CancelCommand();Tick(.3f);
            Check(Target(ids[0])==null && Local.GetArmy(ids[0]).Value.ArmyState==ArmyState.Idle,"cancel mid-edge");
            Send(s);Run();Check(Arrived(0,s),"new target after cancellation");
            Stage(n);Send(w);Tick(.5f);Send(s);Run();Check(Arrived(0,s),"replace while moving");
            Stage(n);Send(w);SetBlocked(north.east,true);Tick(.1f);
            Check(current.paths[ids[0]].route.Contains(south.east),"blocked north reroutes south");
            Run();Check(Arrived(0,w),"alternate route arrival");
            Stage(n);Send(w);SetBlocked(w,true);Tick(.1f);
            Check(Arrived(0,n)&&Target(ids[0])==null,"invalid destination stops");
            Stage(n);Send(w);SetBlocked(north.east,true);SetBlocked(south.east,true);Tick(.1f);
            Check(Arrived(0,n)&&!current.paths.Any(),"no route bounded failure");
            Stage(n);Send(w);
            var block=new BuildingRecord{instanceId=Guid.NewGuid().ToString("N"),cell=north.east};
            Territory.Occupancy.Add(block);
            Tick(.1f);
            Check(current.paths[ids[0]].route.Contains(south.west),"new building changes route");
            Territory.Occupancy.Release(block);
            Stage(n,new Hex(8,6));Send(w);
            var assigned=current.paths.ToDictionary(p=>p.Key,p=>p.Value.goal);
            Run();
            Check(assigned.All(p=>Arrived(Array.IndexOf(ids,p.Key),p.Value)),"two simultaneous arrivals");
            Stage(n,w);SelectArmy(ids[0]);Send(new Hex(3,4));SelectArmy(ids[1]);Send(new Hex(8,6));
            var time=Run();
            Check(Arrived(0,new Hex(3,4))&&Arrived(1,new Hex(8,6)),"opposing bridge traffic "+time);
            Stage(new Hex(11,1),new Hex(3,1));
            SelectArmy(ids[0]);Send(v);SelectArmy(ids[1]);Send(s);
            Check(current.paths[ids[0]].route.Contains(south.east)&&current.paths[ids[1]].route.Contains(south.west),"opposite orders share same bridge");
            time=Run();
            Check(Arrived(0,v)&&Arrived(1,s),"oncoming traffic clears south bridge "+time);
            Stage(n,new Hex(8,6),new Hex(7,5),new Hex(8,5),new Hex(9,5));
            int pre=waits;
            Send(new Hex(3,3));
            assigned=current.paths.ToDictionary(p=>p.Key,p=>p.Value.goal);
            foreach(var p in current.paths.Values)log("PLAN "+string.Join(" ",p.route));
            time=Run();
            foreach(var a in assigned)log($"GROUP {a.Value} actual {Local.GetArmy(a.Key).Value.Position}");
            Check(assigned.Count==5&&assigned.Values.Distinct().Count()==5&&assigned.All(p=>Arrived(Array.IndexOf(ids,p.Key),p.Value))
                &&waits>pre,$"five arrivals, queued, separation checked, {time:F1}s");
            Check(troops.All(a=>{var b=Local.GetArmy(a.ArmyID).Value;return b.SoldierCount==a.SoldierCount &&
                b.GeneralID==a.GeneralID&&b.FactionID==a.FactionID;}),"identity and troops preserved");
            double ms=1000d/System.Diagnostics.Stopwatch.Frequency;
            log($"SEARCH count {finder.Searches} expanded {finder.Expanded} maxNodes {finder.MaxExpanded} meanMs {finder.Ticks*ms/finder.Searches:F4} maxMs {finder.MaxTicks*ms:F4} waits {waits} replans {reroutes}");
        }

        static bool HexAtEnd(Vector3[] points,Hex a,Hex b) =>
            SliceSettings.HexAt(points[0])==a&&SliceSettings.HexAt(points[points.Length-1])==b;
    }
}
#endif