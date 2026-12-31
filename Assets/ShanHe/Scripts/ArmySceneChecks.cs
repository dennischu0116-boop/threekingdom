#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;

namespace ShanHe.ThreeD
{
    public sealed partial class ArmyControl
    {
        public void CheckScene(Action<string> log, bool reloaded)
        {
            void Check(bool ok,string label)
            {
                if(!ok)throw new Exception("FAIL "+label);
                log("PASS "+label);
            }
            if(reloaded)
            {
                Check(Count==Active(current).Count() && Count==4,"scene reload restores exact entity count");
                Check(Active(current).All(a=>Entity(a.ArmyID) &&
                    Entity(a.ArmyID).transform.position==(current.paths.TryGetValue(a.ArmyID,out var m)
                        ?Surface(m.Here,m.Next,m.progress):Node(a.Position))+Lift),"reloaded IDs and positions match");
                Check(Local.GetPlayerArmies().Any(a=>a.Layout.battle==Formation.Loose &&
                    a.Layout.active==Formation.Column && ranks[a.ArmyID].count>0),"reload restores march and battle preference");
                Check(Local.GetPlayerArmies().Any(a=>Target(a.ArmyID).HasValue),"reload retains orders");
                return;
            }
            var wei=new[]{1,3,2,5,7};
            var shu=new[]{9,11,10,13,15};
            Check(Deploy(wei,wei)!=null && Drafting && Count==0,"invalid draft leaves no entities");
            var err=Deploy(wei,shu);
            Check(err==null,"deploy both sides"+err);
            var all=Active(current).ToArray();
            Check(Count==4&&all.Select(a=>a.Position).Distinct().Count()==4,"unique positions");
            foreach(var a in all)
                Check(map.Placement.Territory.Owns(a.FactionID,a.Position)&&Clear(a.Position)
                    &&Entity(a.ArmyID)&&a.SoldierCount==1500,"legal spawn P"+a.PlayerID+" "+a.Position);
            var own=Local.GetPlayerArmies();
            string one=own[0].ArmyID,two=own[1].ArmyID;
            var original=Entity(one);
            Sync();
            Check(Deploy(wei,shu)!=null&&Count==4&&Entity(one)==original,"duplicate deployment blocked");
            Check(map.Placement.Manager.Validate(profile.buildings[0].id,own[0].Position,0)=="軍團駐留中","building overlap rejected");
            map.strategyCamera.focus=(Entity(one).transform.position+Entity(two).transform.position)/2;
            map.strategyCamera.distance=220;
            map.strategyCamera.Snap();
            Vector2 p=camera.WorldToScreenPoint(Entity(one).transform.position);
            Vector2 q=camera.WorldToScreenPoint(Entity(two).transform.position);
            Check(!map.strategyCamera.OverUI(p)&&!map.strategyCamera.OverUI(q)&&p.x>0&&q.x>0&&p.x<Screen.width&&q.x<Screen.width,"both initial armies on screen");
            Check(Click(p,false)&&selected.SetEquals(new[]{one}),"projected single click");
            Check(Click(q,true)&&selected.Count==2,"additive click");
            Check(!SelectArmy(current.opponent.GetPlayerArmies()[0].ArmyID)&&selected.Count==2,"enemy rejected");
            Click(new Vector2(-2000,-2000),false);
            Check(selected.Count==0,"empty clears");
            SelectBox(Box(Vector2.Max(p,q)+Vector2.one,Vector2.Min(p,q)-Vector2.one),false);
            Check(selected.Count==2&&Summary().Contains("2 軍"),"reverse drag box and group UI");
            // Phase 3 now requires a reachable, non-hostile target with adjacent room.
            var h=new Vector2Int(7,5);
            Check(IssueMoveCommand(new Vector2Int(999,999))!=null&&IssueMoveCommand(own[1].Position)!=null,
                "off map and occupied targets rejected");
            Local.UpdateArmyState(two,ArmyState.Fighting);
            Check(IssueMoveCommand(h)!=null && Target(one)==null,"group rejection atomic");
            Local.UpdateArmyState(two,ArmyState.Idle);
            Check(IssueMoveCommand(h)==null && selected.All(id=>Target(id)==h)&&Local.GetArmy(one).Value.Position==own[0].Position,
                "group command recorded without movement");
            CancelCommand();
            Check(selected.All(id=>Target(id)==null&&Local.GetArmy(id).Value.ArmyState==ArmyState.Idle),"cancel");
            SelectArmy(one);
            Check(OrderAt(new Vector2(50,Screen.height-40))!=null && Target(one)==null,"UI rejects ground command");
            var free=map.Placement.Territory.Coordinates.Where(c=>!Occupied(c)&&Clear(c)&&Allowed(c,1))
                .OrderBy(c=>(Ground(c)-map.strategyCamera.focus).sqrMagnitude)
                .First(c=>!map.strategyCamera.OverUI(camera.WorldToScreenPoint(Ground(c))));
            Check(OrderAt(camera.WorldToScreenPoint(Ground(free)))==null&&Target(one)==free,"single terrain ray command");
            StopCommand();
            Check(Target(one)==null,"stop");
            Local.UpdateFood(one,123);
            Local.UpdateMorale(one,73);
            Check(Summary().Contains("123")&&Summary().Contains("73")&&Summary().Contains(GeneralRoster.Name(own[0].GeneralID)),
                "live single UI");
            Check(CompleteRecruitment(1,5,new UnitComposition(42,0,0,0),out _ )!=null&&Count==4,"invalid recruit rejected");
            Check(CompleteRecruitment(1,5,new UnitComposition(0,0,500,0),out var next)==null&&Count==5&&Entity(next),
                "single reserve spawn");
            Local.DisbandArmy(one);
            Sync();
            Check(!Entity(one)&&Count==4&&selected.Count==0&&Summary()=="","disband clears selection and UI");
            SelectArmy(two);
            Check(ChooseFormation(Formation.Loose),"select loose before reload");
            Check(IssueMoveCommand(own[0].Position)==null,"released position target");
            var newHex=map.Placement.Territory.Coordinates.First(c=>Clear(c)&&!Occupied(c)&&c!=own[0].Position);
            Local.UpdatePosition(next,newHex);
            Sync();
            Check(Entity(next).transform.position==Ground(newHex)+Vector3.up*2.5f,"manager to entity position");
        }
    }
}
#endif
