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
        public void FrontChecks(Action<string> log)
        {
            void Verify(bool ok,string label)
            {
                if(!ok)throw new Exception("FAIL "+label);
                log("PASS "+label);
            }
            var t=Territory;
            var manager=map.Placement.Manager;
            var legal=t.Coordinates.Where(Stand).ToArray();
            var far=legal.OrderBy(h=>h.x).First();
            var spare=legal.OrderByDescending(h=>h.x).First();
            var start=new Hex(8,1);
            var goal=new Hex(9,1);
            var third=new Hex(10,1);
            string id=null,other=null;
            void Stage(Hex h,Hex foe)
            {
                StageBattle(new[]{far,foe},new[]{spare,h});
                id=Local.GetPlayerArmies()[1].ArmyID;
                other=current.opponent.GetPlayerArmies()[1].ArmyID;
                SelectArmy(id);
            }
            void March(Hex end)
            {
                string problem=IssueMoveCommand(end);
                if(problem!=null)throw new Exception(end+" "+problem);
                for(int i=0;i<1200&&current.paths.ContainsKey(id);i++){Advance(.1f);Sync();}
                Verify(Local.GetArmy(id).Value.Position==end,"march arrives "+end);
            }
            void MoveEnemy(Hex h)
            {
                current.opponent.UpdatePosition(other,h);Sync();
            }
            Hex remote=legal.First(h=>h.x<0&&h!=far);
            Stage(start,remote);
            t.SetOwner(start,1);t.SetOwner(goal,0);t.SetOwner(third,2);
            Verify(IssueMoveCommand(third)!=null&&!Allowed(third,1),"no leap to enemy rear");
            Verify(new[]{SliceSettings.HexAt(SliceSettings.CityCenter),SliceSettings.HexAt(new Vector3(-6,0,8))}
                .All(h=>!t.Capturable(t.At(h))&&IssueMoveCommand(h)!=null),"both capitals excluded");
            March(goal);
            Local.UpdateSoldiers(id,new UnitComposition(499,0,0,0));Sync();Fight(4);
            Verify(t.At(goal).Progress==0&&t.At(goal).Owner==0,"499 cannot capture");
            Local.UpdateSoldiers(id,new UnitComposition(500,0,0,0));Sync();Fight(2);
            Verify(t.At(goal).Owner==0&&Mathf.Approximately(t.At(goal).Remaining,1),"neutral incomplete after two");
            March(start);
            Verify(t.At(goal).Progress==0,"leaving resets");
            March(goal);Fight(2.9f);Fight(.1f);
            Verify(t.Owns(1,goal),"500 captures neutral in three");
            Local.UpdateSoldiers(id,new UnitComposition(1500,0,0,0));Sync();
            March(third);Fight(4);
            var c=t.At(third);
            Verify(c.Owner==2&&Mathf.Approximately(c.Progress,40)&&!Allowed(third,1),"hold enemy at four seconds");
            t.Report("second",1,third,900);Fight(1);t.Leave("second");
            Verify(Mathf.Approximately(c.Progress,50),"same side no acceleration");
            MoveEnemy(goal);
            Fight(1);
            Verify(c.Paused&&Mathf.Approximately(c.Progress,50)&&Combat.Target(other)==id&&Combat.Target(id)==other,
                "defender counterattack pauses actual claim");
            current.opponent.UpdateSoldiers(other,new UnitComposition(1,0,0,0));Sync();Fight(1);
            Verify(!Entity(other)&&Mathf.Approximately(c.Progress,50),"victory retains progress");
            Fight(4.9f);Verify(c.Owner==2,"enemy not early");Fight(.1f);
            Verify(c.Owner==1&&c.Progress==0,"ten seconds excluding combat");
            Stage(third,remote);t.SetOwner(third,2);Fight(3);MoveEnemy(goal);
            Local.UpdateSoldiers(id,new UnitComposition(1,0,0,0));Sync();Fight(1);
            Verify(!Entity(id)&&c.Owner==2&&c.Progress==0,"defender victory clears claim");

            foreach(var link in profile.fixedCrossings)
            {
                var near=RiverPassTerrain.Adjacent.Select(d=>link.west+d)
                    .First(h=>Stand(h)&&Sight(Node(h),Node(link.west),false)&&Vector3.Distance(Node(h),Node(link.west))<=22);
                Stage(near,link.west);
                Verify(IssueAttack(other)==null,"bridge order "+link.west);
                Fight(1);
                Verify(Combat.Target(id)==other&&Combat.Target(other)==id,"both fight at "+link.west);
            }

            // Exercise the same projected right-click handler as the game, with a real march.
            Stage(start,third);t.SetOwner(goal,1);t.SetOwner(third,2);
            var original=camera.transform.position;
            var orientation=camera.transform.rotation;
            camera.transform.SetPositionAndRotation(Node(third)+Vector3.up*85,Quaternion.Euler(90,0,0));
            var pixel=camera.WorldToScreenPoint(Entity(other).transform.position);
            var order=OrderAt(pixel);
            camera.transform.SetPositionAndRotation(original,orientation);
            Verify(order==null&&Combat.Priority(id)==other&&current.paths.ContainsKey(id),"projected attack click "+order);
            StopCommand();
            Verify(Combat.Priority(id)==null&&!Target(id).HasValue,"stop clears directive");
            Verify(IssueAttack(other)==null,"reissue");CancelCommand();
            Verify(Combat.Priority(id)==null,"cancel clears directive");
            Verify(IssueAttack(other)==null,"resume approach");
            for(int i=0;i<200&&!Combat.Engaged(id);i++){Advance(.1f);Fight(.1f);}
            Verify(Combat.Target(id)==other,"A closes and attacks B");
            current.opponent.UpdateSoldiers(other,new UnitComposition(1,0,0,0));Sync();Fight(1);
            Verify(Combat.Priority(id)==null&&Combat.Target(id)==null&&!Target(id).HasValue,"dead priority cleared");

            var center=legal.First(h=>h.x>6&&RiverPassTerrain.Adjacent.Count(d=>Stand(h+d)&&
                Sight(Node(h+d),Node(h),false)&&Vector3.Distance(Node(h+d),Node(h))<=22)>=5);
            var around=RiverPassTerrain.Adjacent.Select(d=>center+d).Where(h=>Stand(h)&&
                Sight(Node(h),Node(center),false)&&Vector3.Distance(Node(h),Node(center))<=22).Take(5).ToArray();
            StageBattle(new[]{far,center},around);
            other=current.opponent.GetPlayerArmies()[1].ArmyID;
            foreach(var unit in Local.GetPlayerArmies())SelectArmy(unit.ArmyID,true);
            Verify(IssueAttack(other)==null,"five share priority "+center);
            Fight(1);
            foreach(var unit in Local.GetPlayerArmies())
                Verify(Combat.Target(unit.ArmyID)==other&&Combat.Log.Any(e=>e.kind==CombatEvent.Attack&&e.actor==unit.ArmyID),
                    "focus fire "+GeneralRoster.Unit(unit.GeneralID));
            Stage(start,remote);
            var sites=new HashSet<Hex>();
            BuildingRecord Build(OutdoorKind kind)
            {
                var data=profile.buildings.First(d=>d.kind==kind);
                foreach(var h in legal.OrderBy(h=>HexPathfinder.Distance(h,start)))
                {
                    if(sites.Contains(h)||h==start||h==goal||h==third||Taken(h)||
                        Vector3.Distance(Node(h),Node(start))<65||Vector3.Distance(Node(h),Node(spare))<65||
                        Vector3.Distance(Node(h),Node(far))<65||Vector3.Distance(Node(h),Node(remote))<65)continue;
                    t.SetOwner(h,1);
                    if(manager.Validate(data.id,h,0)!=null)continue;
                    if(manager.Build(data.id,h,0,out var b)!=null)continue;
                    manager.Tick(data.buildSeconds+.01f);sites.Add(h);return b;
                }
                throw new Exception("No fixture for "+kind);
            }
            var store=Build(OutdoorKind.Granary);
            var stock=manager.Stock;
            stock.Deposit(stock.Capacity-stock.Food-200);
            float amount=store.storedFood;
            var opponent=manager.StockFor(2);
            float before=opponent.Food;
            manager.Damage(store,1);int health=store.hp;
            void Receive(BuildingRecord b)
            {
                var side=RiverPassTerrain.Adjacent.Select(d=>b.cell+d).First(h=>Stand(h)&&!Taken(h));
                MoveEnemy(side);
                current.posts[b.cell]=Vector3.Lerp(Ground(b.cell),Ground(side),.43f);
                MoveEnemy(b.cell);
                Fight(9);
                Verify(b.owner==1,"pending transfer "+b.kind);
                Fight(1);
                Verify(b.owner==2&&t.Owns(2,b.cell),"received "+b.kind);
            }
            // Enter the actual building footprint via the terminal approach.
            var entry=RiverPassTerrain.Adjacent.Select(d=>store.cell+d).First(h=>Stand(h)&&!Taken(h)&&!float.IsInfinity(Edge(h,store.cell)));
            t.SetOwner(entry,1);
            t.SetOwner(store.cell,2);
            Verify(amount>0&&Mathf.Approximately(stock.Retained,amount*.4f)&&
                Mathf.Approximately(manager.WarLoss,amount*.2f)&&Mathf.Approximately(opponent.Food-before,amount*.4f)&&
                store.hp==health,"granary 40/20/40 and damaged HP "+amount);
            float received=opponent.Food;t.SetOwner(store.cell,2);
            Verify(opponent.Food==received,"no duplicate loot");
            Stage(entry,remote);
            March(store.cell);Fight(9);
            Verify(store.owner==2&&store.hp==health,"granary pending at nine");
            Fight(1);
            Verify(store.owner==1&&t.Owns(1,store.cell)&&store.hp==health,"granary returned at ten");
            Stage(start,remote);
            var farm=Build(OutdoorKind.Farmland);
            Receive(farm);
            before=opponent.Food;float mine=stock.Food;
            manager.Tick(1);
            Verify(opponent.Food>before&&stock.Food==mine,$"farm changes production account B {before}->{opponent.Food}/{opponent.Capacity} A {mine}->{stock.Food} phase {farm.phase} produced {farm.produced}");
            var wood=Build(OutdoorKind.LumberCamp);
            Receive(wood);
            float ownWood=stock.Wood,otherWood=opponent.Wood;
            manager.Tick(1);
            Verify(stock.Wood==ownWood&&opponent.Wood>otherWood,"lumber changes production account");
            var camp=Build(OutdoorKind.MilitaryCamp);
            Verify(manager.SetGarrison(camp,id),"garrison attached");
            Receive(camp);
            Verify(camp.garrisonId==null&&camp.lastReleasedGarrison==id&&camp.formerGarrisonOwner==1&&Local.GetArmy(id).Value.SoldierCount==1500,
                "garrison retained by original army");
            MoveEnemy(remote);
            t.SetOwner(start,2);Fight(2);
            Verify(t.At(start).Progress==20,"save partial occupation");
        }

        public bool FrontReloaded()
        {
            var buildings=Territory.Occupancy.Active.ToArray();
            return Count==4&&buildings.Length==4&&buildings.All(b=>Territory.Owns(b.owner,b.cell))&&
                buildings.Any(b=>b.formerGarrisonOwner==1&&!string.IsNullOrEmpty(b.lastReleasedGarrison))&&
                Territory.At(new Hex(8,1)).Claimant==1&&Territory.At(new Hex(8,1)).Progress>=20;
        }
    }
}
#endif
