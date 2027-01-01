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
        double combatMs,peakCombat;
        int framesFought;
        bool profiling;
        void ProfileFight(float dt)
        {
            long stamp=System.Diagnostics.Stopwatch.GetTimestamp();
            Fight(dt);
            double elapsed=1000d*(System.Diagnostics.Stopwatch.GetTimestamp()-stamp)/System.Diagnostics.Stopwatch.Frequency;
            combatMs+=elapsed;
            peakCombat=Math.Max(peakCombat,elapsed);
            framesFought++;
        }

        void StageBattle(Hex[] red,Hex[] blue)
        {
            var match=new ArmyMatch();
            var session=new Session();
            void Spawn(int side,Hex[] spots,out ArmyManager owner)
            {
                var roster=new[]{5,1,3,7,6}.Select(g=>g+8*(side-1)).ToArray();
                string error=match.Register(side,side,roster,out owner)??owner.AssignGeneral(0,roster[0])??
                    owner.AssignGeneral(1,roster[1])??owner.StartDeployment(spots[0],spots[1]);
                if(error!=null)throw new Exception(error);
                for(int i=2;i<spots.Length;i++)
                {
                    int g=roster[i];
                    var u=i==2?new UnitComposition(0,1500,0,0):i==3?new UnitComposition(0,0,0,1500):
                        new UnitComposition(0,0,1500,0);
                    error=owner.CreateArmy(g,GeneralRoster.Name(g),u,spots[i],out _);
                    if(error!=null)throw new Exception(error);
                }
            }
            Spawn(1,blue,out session.local);
            Spawn(2,red,out session.opponent);
            current=session;
            localRevision=otherRevision=-1;
            Sync();
            if(Count!=red.Length+blue.Length)throw new Exception("Invalid combat staging");
        }

        public void CheckCombat(Action<string> log)
        {
            void Test(bool ok,string label)
            {
                if(!ok)throw new Exception("FAIL "+label);
                log("PASS "+label);
            }
            checkRanks=false;
            var legal=Territory.Coordinates.Where(Stand).OrderBy(h=>h.x).ThenBy(h=>h.y).ToArray();
            var pairs=(from h in legal from d in RiverPassTerrain.Adjacent
                       let q=h+d where Stand(q)&&Vector3.Distance(Node(h),Node(q))<=22
                       where Sight(Node(h),Node(q),false) select (h,q)).ToArray();
            // Use the same deployment anchors as the default RiverPass selection test.
            StageBattle(new[]{new Hex(2,0),new Hex(-2,3)},new[]{new Hex(8,6),new Hex(9,8)});
            var lead=Local.GetPlayerArmies()[0];
            var foe=current.opponent.GetPlayerArmies()[0];
            SelectArmy(lead.ArmyID);
            var order=legal.Where(h=>Allowed(h,1)&&!Taken(h)&&Vector3.Distance(Node(h),Node(foe.Position))<48
                &&Sight(Node(h),Node(foe.Position),true)).OrderBy(h=>HexPathfinder.Distance(h,lead.Position))
                .First(h=>IssueMoveCommand(h)==null);
            for(int i=0;i<1600&&!Combat.Engaged(lead.ArmyID);i++){Advance(.1f);Fight(.1f);}
            Test(Combat.Engaged(lead.ArmyID)&&Combat.Attacks>0,"original spawn march "+lead.Position+" toward "+order+" in "+Combat.Ticks+"s");
            var park=legal.OrderBy(h=>h.x).First();
            var far=legal.OrderByDescending(h=>h.x).First();
            void Probe((Hex h,Hex q) p,string name)
            {
                var spare=legal.Where(h=>Vector3.Distance(Node(h),Node(p.h))>86&&
                    Vector3.Distance(Node(h),Node(p.q))>86).ToArray();
                StageBattle(new[]{spare.First(),p.h},new[]{spare.Last(),p.q});
                Fight(1);
                var id=Local.GetPlayerArmies()[1].ArmyID;
                Test(Combat.Engaged(id)&&Combat.Losses(id)>0&&Local.GetArmy(id).Value.ArmyState==ArmyState.Fighting,
                    name+" "+p.h+" "+p.q);
            }
            foreach(var link in profile.fixedCrossings)
            {
                var pair=pairs.Where(p=>p.h==link.west||p.h==link.east).First();
                Probe(pair,"bridgehead "+link.west);
            }
            Probe(pairs.OrderBy(p=>Vector3.Distance(Node(p.h),SliceSettings.CityCenter)).First(),"city perimeter");
            Probe(pairs.First(p=>(Territory.At(p.h).Terrain&Land.Forest)!=0),"forest");
            var plain=pairs.First(p=>Allowed(p.h,1)&&Allowed(p.q,1)&&
                (Territory.At(p.h).Terrain&Land.Plain)!=0&&p.h.x>=7&&p.h.x<12&&p.h.y>=1&&p.h.y<7&&pairs.Any(o=>o.h==p.h&&o.q!=p.q&&Allowed(o.q,1)));
            Probe(plain,"plain");
            var sightLines=(from h in legal from q in legal
                let dist=Vector3.Distance(Node(h),Node(q)) where dist>26&&dist<47
                select (h,q)).ToArray();
            var ridge=sightLines.First(p=>{
                var mid=(Node(p.h)+Node(p.q))*.5f;
                return land.Height(mid)>mid.y+Eye&&!Sight(Node(p.h),Node(p.q),true);
            });
            Test(!Sight(Node(ridge.h),Node(ridge.q),true),"terrain occlusion "+ridge);
            var bow=sightLines.First(p=>p.h.x>=7&&p.h.x<11&&p.h.y>=1&&p.h.y<7&&Sight(Node(p.h),Node(p.q),true));
            var obstruction=new BuildingRecord{instanceId=Guid.NewGuid().ToString("N"),cell=SliceSettings.HexAt((Node(bow.h)+Node(bow.q))*.5f)};
            Territory.Occupancy.Add(obstruction);
            Test(!Sight(Node(bow.h),Node(bow.q),true),"building occlusion "+obstruction.cell);
            Territory.Occupancy.Release(obstruction);
            StageBattle(new[]{bow.q,park},new[]{bow.h,far});
            var archer=Local.GetPlayerArmies()[0].ArmyID;
            var enemy=current.opponent.GetPlayerArmies()[0].ArmyID;
            SelectArmy(archer);
            Fight(1);
            Test(Combat.Target(archer)==enemy&&effects[archer].arrow&&BattleInfo()!=null,"visible arrow and target HUD "+bow);
            var away=legal.First(h=>h!=park&&h!=far&&h.x<0&&Vector3.Distance(Node(h),Node(bow.h))>70);
            current.opponent.UpdatePosition(enemy,away);Sync();Fight(1);
            Test(!Combat.Engaged(archer)&&!effects[archer].arrow.gameObject.activeSelf,"moving target leaves range");
            current.opponent.UpdatePosition(enemy,bow.q);
            current.opponent.UpdateSoldiers(enemy,new UnitComposition(0,0,1,0));Sync();Fight(1);
            Test(!Entity(enemy)&&!ranks.ContainsKey(enemy)&&!Combat.Engaged(archer)&&!effects[archer].arrow.gameObject.activeSelf,
                "dead target, arrow and rank cleanup");

            var start=plain.h;
            var destination=pairs.First(p=>p.h==start&&p.q!=plain.q&&Allowed(p.q,1)).q;
            StageBattle(new[]{park,plain.q},new[]{far,start});
            string id=Local.GetPlayerArmies()[1].ArmyID;
            SelectArmy(id);
            Test(IssueMoveCommand(destination)==null,"march before contact");
            Advance(.02f);
            var pos=Entity(id).transform.position;
            Fight(1);Advance(.1f);
            Test(Entity(id).transform.position==pos&&Target(id)==destination&&Combat.Engaged(id),"fight preserves paused edge");
            var blocker=current.opponent.GetPlayerArmies()[1].ArmyID;
            current.opponent.UpdatePosition(blocker,away);Sync();Fight(1);Advance(.1f);
            Test(Entity(id).transform.position!=pos&&Local.GetArmy(id).Value.ArmyState==ArmyState.Moving,"resume after contact");
            current.opponent.UpdatePosition(blocker,plain.q);Sync();Fight(1);
            StopCommand();current.opponent.EliminateArmy(blocker);Sync();Fight(1);
            Test(Local.GetArmy(id).Value.ArmyState==ArmyState.Idle&&!Target(id).HasValue,"player stop respected");

            StageBattle(new[]{bow.q,park},new[]{bow.h,far});
            Fight(1);
            Test(Combat.Log.Count(e=>e.shot)==2,"opposing archers simultaneous shots");
            var front=new List<Hex>();var back=new List<Hex>();
            foreach(var pair in pairs.Where(p=>p.h.x>=6&&p.h.x<=13&&p.h.y>=0&&p.h.y<=7))
            {
                if(front.Contains(pair.h)||front.Contains(pair.q)||back.Contains(pair.h)||back.Contains(pair.q))continue;
                front.Add(pair.h);back.Add(pair.q);
                if(front.Count==5)break;
            }
            Test(front.Count==5,"ten distinct legal sites");
            StageBattle(front.ToArray(),back.ToArray());
            for(int i=0;i<300&&Count>1;i++){Fight(1);UpdateRanks(.05f);if(!Active(current).Any(a=>Combat.Engaged(a.ArmyID)))break;}
            int dead=Combat.Log.Count(e=>e.kind==CombatEvent.Destroyed);
            Test(dead>1&&Count==10-dead&&ranks.Count==Count,"multiple deaths and release "+dead);
            Test(Combat.Log.Where(e=>e.kind==CombatEvent.Start).GroupBy(e=>e.actor)
                .Any(g=>g.Select(e=>e.target).Distinct().Count()>1),"retargeting");
            log($"STRESS ticks {Combat.Ticks} attacks {Combat.Attacks} searches {Combat.Searches}");
            StageBattle(front.ToArray(),back.ToArray());
            Fight(1);
            Test(Count==10&&Combat.Attacks==10,"five vs five simultaneous");
            log("FRONT "+string.Join(" ",front)+" vs "+string.Join(" ",back));
            profiling=true;
        }

        public string CombatProfile()
        {
            if(framesFought==0||Count!=10||Combat.Ticks<3)throw new Exception("Missing combat frames");
            return $"armies {Count} figures {ranks.Values.Sum(r=>r.count)} updates {framesFought} meanMs {combatMs/framesFought:F4} peakMs {peakCombat:F4} ticks {Combat.Ticks} interval {Combat.rules.tick} searches {Combat.Searches} attacks {Combat.Attacks} managedBytes {GC.GetTotalMemory(false)} allocatedBytes {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()} objects {UnityEngine.Object.FindObjectsByType<GameObject>().Length}";
        }

        public bool CombatReloaded()=>Count==10&&Combat.Ticks>=3&&ranks.Count==10&&
            Active(current).All(a=>a.ArmyState==ArmyState.Fighting&&Combat.Engaged(a.ArmyID));
    }
}
#endif
