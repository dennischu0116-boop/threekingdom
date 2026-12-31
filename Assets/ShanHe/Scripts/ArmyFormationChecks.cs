#if UNITY_EDITOR
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Hex=UnityEngine.Vector2Int;

namespace ShanHe.ThreeD
{
    public sealed partial class ArmyControl
    {
        int sampledFrames,deckFeet,narrowFrames,forestFrames;
        readonly HashSet<string> deckCoverage=new HashSet<string>();
        readonly HashSet<UnitType> bridgeTypes=new HashSet<UnitType>();
        int maxConcurrent, turns, bridgeTurns;
        bool checkRanks;
        double updateMs,worstMs;
        int updates;

        void InspectRanks()
        {
            sampledFrames++;
            int concurrent=0;
            foreach(var pair in ranks)
            {
                var r=pair.Value;
                if(r.walking)concurrent++;
                if(r.count!=FormationSystem.Figures(r.strength))throw new Exception("Strength mismatch");
                if(r.layout.narrow)narrowFrames++;
                if(r.turning){turns++;if(r.deck.HasValue)bridgeTurns++;}
                if(!r.deck.HasValue&&r.layout.narrow&&r.clearance<=6 &&
                    (Territory.At(Local.GetArmy(pair.Key).Value.Position).Terrain&(Land.Forest|Land.ForestEdge))!=0)
                    forestFrames++;
                float radius=FormationSystem.Radius(r.type);
                for(int i=0;i<r.count;i++)
                {
                    var f=r.figures[i];
                    if(f.root.parent!=r.root)throw new Exception("Foreign slot");
                    for(int j=0;j<i;j++)
                        if((r.slots[j]-r.slots[i]).sqrMagnitude+1e-5f<4*radius*radius)
                            throw new Exception("Internal overlap "+r.type+" "+r.count);
                    if(!r.deck.HasValue)continue;
                    Hex a=r.deck.Value;
                    var foot=f.root.position;
                    if(foot.x<Node(a).x||foot.x>Node(banks[a]).x)continue;
                    bool onDeck;
                    float floor=Floor(foot,a,out onDeck);
                    if(!onDeck)continue;
                    if(foot.y<floor-.002f || foot.y>floor+.03f)throw new Exception("Deck height");
                    deckFeet++;
                    if(foot.x>Node(a).x+8 && foot.x<Node(banks[a]).x-8 &&
                       Mathf.Abs(foot.z-Node(a).z)+radius>widths[a]*.5f)throw new Exception("Deck edge");
                }
                if(r.deck.HasValue && current.paths.TryGetValue(pair.Key,out var m) &&
                   decks.ContainsKey((m.Here,m.Next)) && m.progress>.3f&&m.progress<.7f)
                {
                    var a=r.deck.Value;
                    if(!r.layout.narrow||r.layout.active!=Formation.Column)throw new Exception("Not in column");
                    foreach(var v in r.slots)
                    {
                        if(Mathf.Abs(v.x)+radius>widths[a]*.5f)throw new Exception("Envelope");
                        var world=r.root.TransformPoint(new Vector3(v.x,0,v.y));
                        Floor(world,a,out bool hit);
                        if(!hit)throw new Exception("No deck under file");
                    }
                    deckCoverage.Add($"{r.type} {m.Here}->{m.Next}");
                    bridgeTypes.Add(r.type);
                }
                foreach(var other in ranks.Values)
                {
                    if(r==other)continue;
                    var delta=r.center-other.center;delta.y=0;
                    if(delta.magnitude>r.extent+other.extent)continue;
                    for(int i=0;i<r.count;i++)
                    for(int j=0;j<other.count;j++)
                    {
                        var d=r.figures[i].root.position-other.figures[j].root.position;d.y=0;
                        if(d.magnitude<radius+FormationSystem.Radius(other.type))throw new Exception("Army overlap");
                    }
                }
            }
            maxConcurrent=Math.Max(maxConcurrent,concurrent);
        }

        void Measure(float dt)
        {
            long stamp=System.Diagnostics.Stopwatch.GetTimestamp();
            UpdateRanks(dt);
            double elapsed=1000d*(System.Diagnostics.Stopwatch.GetTimestamp()-stamp)/System.Diagnostics.Stopwatch.Frequency;
            updateMs+=elapsed;worstMs=Math.Max(worstMs,elapsed);updates++;
        }

        public void CheckFormations(Action<string> log)
        {
            void Assert(bool valid,string name)
            {
                if(!valid)throw new Exception("FAIL "+name);
                log("PASS "+name);
            }
            foreach(var item in deckCoverage.OrderBy(x=>x))log("DECK "+item);
            Assert(deckCoverage.Count==16&&bridgeTypes.Count==4&&deckFeet>0,"both directions, both bridges, four units");
            Assert(narrowFrames>0&&forestFrames>0,"narrow and forest corridors");
            Assert(turns>0&&bridgeTurns>0,"turns including ramps");
            Assert(maxConcurrent==5,"five concurrently marching");
            Assert(ranks.Values.All(r=>r.extent<6),"bounds within transit guard");
            Assert(ranks.Values.Where(r=>r.type==UnitType.Cavalry).Any(r=>r.figures[0].body.name=="Horse and rider"),
                "mounted proxy single mesh");
            log($"SAMPLES steps {sampledFrames} deckFeet {deckFeet} narrow {narrowFrames} forest {forestFrames} turns {turns} ramps {bridgeTurns}");
            var ids=Local.GetPlayerArmies().Select(a=>a.ArmyID).ToArray();
            var enemy=current.opponent.GetPlayerArmies()[0];
            var homes=new[]{new Hex(7,6),new Hex(8,6),new Hex(7,5),new Hex(8,5),new Hex(9,5)};
            for(int i=0;i<ids.Length;i++)
            {
                var id=ids[i];
                var a=Local.GetArmy(id).Value;
                var u=a.UnitComposition;
                if(u.shield>0)u.shield=1500;
                if(u.spear>0)u.spear=1500;
                if(u.archer>0)u.archer=1500;
                if(u.cavalry>0)u.cavalry=1500;
                Local.UpdateSoldiers(id,u);
                Local.UpdatePosition(id,homes[i]);
            }
            Sync();
            Assert(ids.All(id=>ranks[id].count==16),"strength update 7500 troops");
            var soldierSet=new HashSet<Vector3>();
            for(int i=0;i<1500;i++)soldierSet.Add(SoldierPosition(ids[0],i));
            Assert(soldierSet.Count==1500,"individual logical addresses");
            SelectArmy(ids[0]);SelectArmy(ids[1],true);
            Assert(GroupSelection()&&ChooseFormation(Formation.Line),"pair switch and group");
            Assert(!SelectArmy(enemy.ArmyID,true)&&current.opponent.GetArmy(enemy.ArmyID).Value.Layout.battle==enemy.Layout.battle,
                "enemy isolated");
            Assert(FormationHeader().Contains("代理")&&FormationStatus().Contains("橫列"),"multi HUD");
            for(int j=0;j<15;j++){UpdateRanks(.1f);InspectRanks();}
            Assert(Local.GetArmy(ids[2]).Value.Layout.battle!=Formation.Line,"unselected unchanged");
            foreach(var id in ids.Skip(2))SelectArmy(id,true);
            Assert(GroupSelection()&&ChooseFormation(Formation.Loose),"five switch together");
            for(int j=0;j<12;j++){UpdateRanks(.1f);InspectRanks();}
            for(int i=0;i<5;i++)
            {
                SelectArmy(ids[i]);
                ChooseFormation((Formation)(1+i%4));
            }
            for(int j=0;j<12;j++){UpdateRanks(.1f);InspectRanks();}
            Assert(ids.Select(id=>Local.GetArmy(id).Value.Formation).Distinct().Count()==4,"independent shapes");
            int builds=ranks.Values.Sum(r=>r.builds);
            for(int j=0;j<8;j++)UpdateRanks(.1f);
            Assert(builds==ranks.Values.Sum(r=>r.builds),"idle reuses slots");
            SelectGroup();
            Assert(SelectionCount==5 && FormationStatus().Contains("混合"),"select group and mixed HUD");
            Ungroup();
            Assert(current.group.Count==0&&Local.GetPlayerArmies().Length==5,"ungroup keeps all armies");
            var err=IssueMoveCommand(new Hex(3,3));
            Assert(err==null,"five military orders"+err);
            for(int j=0;j<10;j++){Advance(.1f);Sync();InspectRanks();}
            StopCommand();
            for(int j=0;j<12;j++){Advance(.1f);Sync();InspectRanks();}
            Assert(ids.All(id=>Local.GetArmy(id).Value.ArmyState==ArmyState.Idle),"group stop");
            ResumeCommand();
            Assert(ids.All(id=>Local.GetArmy(id).Value.ArmyState==ArmyState.Moving),"group resume");
            Assert(ChooseFormation(Formation.Square)&&ids.All(id=>Local.GetArmy(id).Value.Layout.battle==Formation.Square),
                "remember modified combat formation on march");
            for(int j=0;j<1500 && current.paths.Count>0;j++){Advance(.1f);Sync();InspectRanks();}
            for(int j=0;j<16;j++)UpdateRanks(.1f);
            Assert(ids.All(id=>Local.GetArmy(id).Value.Formation==Formation.Square &&
                !Local.GetArmy(id).Value.Layout.adjusting && !current.paths.ContainsKey(id)),"restored after bridge");
            foreach(var size in new[]{new Vector2(850,488),new Vector2(1280,720),new Vector2(1920,1080),new Vector2(640,360)})
            {
                float scale=Mathf.Min(1,size.y/488,size.x/850);
                Assert((size.x/scale-274)>270 && 438<size.y/scale-39,"HUD layout bounds "+size);
            }
            Assert(ids.All(id=>Local.GetArmy(id).Value.Position.x<=4),"five reach opposite bank");
            log($"PROFILE local 5 x 1500 figures {ids.Sum(id=>ranks[id].count)} total armies {ranks.Count} total figures {ranks.Values.Sum(r=>r.count)}");
            foreach(var id in ids)log("END "+Local.GetArmy(id).Value.Position);
            for(int i=0;i<ids.Length;i++)Local.UpdatePosition(ids[i],homes[i]);
            Sync();
            var order=IssueMoveCommand(new Hex(3,3));
            Assert(order==null,"begin measured group march"+order);
            checkRanks=true;
            updates=0;updateMs=worstMs=0;
        }

        public string ProfileReport()=> $"updates {updates} meanMs {updateMs/Math.Max(1,updates):F4} peakMs {worstMs:F4}";
    }
}
#endif