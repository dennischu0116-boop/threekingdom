using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Hex=UnityEngine.Vector2Int;

namespace ShanHe.ThreeD
{
    public sealed partial class ArmyControl
    {
        readonly List<string> refreshOrders=new List<string>();
        string transfer;
        float transferUntil;

        void OwnershipChanged(TerritoryCell c)
        {
            transfer=$"{c.Coordinate}  {Territory.Name(c.Owner)} 取得領土";
            if(c.HasBuilding)transfer+=" · 接收"+map.Placement.Manager.Data(c.Building).displayName;
            transferUntil=Time.time+3;
        }

        // A hostile cell is a single terminal step. It never becomes an A* transit node.
        bool CanInvade(ArmyData a,Hex goal)
        {
            var c=Territory.At(goal);
            var home=Territory.At(a.Position);
            return c!=null&&home!=null&&c.Owner!=a.FactionID&&home.Owner==a.FactionID&&
                Territory.Capturable(c)&&a.SoldierCount>=Territory.Rules.minimumTroops&&
                !closures.Contains(goal)&&Stand(goal,true)&&(HexPathfinder.Distance(a.Position,goal)==1||banks.TryGetValue(a.Position,out var far)&&far==goal)&&
                !float.IsInfinity(Edge(a.Position,goal));
        }

        string Invade(Hex goal)
        {
            if(selected.Count!=1)return "請選一軍逐格攻佔";
            var id=selected.First();
            var a=Local.GetArmy(id).Value;
            if(a.SoldierCount<Territory.Rules.minimumTroops)return $"佔領至少需要 {Territory.Rules.minimumTroops} 人";
            if(a.ArmyState==ArmyState.Retreating||Combat.Engaged(id)||current.paths.TryGetValue(id,out var old)&&old.progress>0)
                return "請先結束交戰或抵達相鄰格";
            if(!CanInvade(a,goal))return "須先控制相鄰出發格，不能越過敵地";
            if(Taken(goal,id)||current.paths.Any(p=>p.Key!=id&&p.Value.goal==goal))return "目標格已有軍團或命令";
            var m=new March{goal=goal,invasion=true};
            m.route.Add(a.Position);m.route.Add(goal);
            ClearAttack(id);
            CommitMarch(id,m,goal);
            rejected=null;
            return null;
        }

        bool InReach(ArmyData a,Vector3 p,Vector3 q)
        {
            var type=GeneralRoster.Unit(a.GeneralID);
            var v=q-p;v.y=0;
            return v.magnitude<=Combat.rules.units[(int)type].range&&
                Sight(p,q,type==UnitType.Archer&&v.magnitude>Combat.rules.Contact);
        }

        March Approach(string id,ArmyData target,HashSet<Hex> goals)
        {
            var a=Local.GetArmy(id).Value;
            var point=CombatCenter(target.ArmyID);
            if(InReach(a,CombatCenter(id),point))return new March{goal=a.Position};
            if(Combat.Engaged(id))return null;
            March best=null;
            float cost=float.PositiveInfinity;
            foreach(var h in Territory.Coordinates)
            {
                if(goals.Contains(h)||Taken(h,id))continue;
                bool hostile=!Allowed(h,a.FactionID);
                if(hostile&&(Territory.At(h).Owner==0||Territory.At(h).HasBuilding||
                    current.paths.TryGetValue(id,out var segment)&&segment.progress>0||!CanInvade(a,h)))continue;
                if(!InReach(a,Node(h),point))continue;
                var option=new March{goal=h};
                float g;
                if(hostile)
                {
                    option.invasion=true;
                    option.route.Add(a.Position);option.route.Add(h);
                    g=Edge(a.Position,h);
                }
                else g=Plan(id,a.Position,h,option.route,false,goals);
                if(g<cost){best=option;cost=g;}
            }
            return best;
        }

        public string IssueAttack(string target)
        {
            if(Drafting||selected.Count==0)return "請先選取己方軍團";
            var enemy=current.opponent.GetArmy(target);
            if(!enemy.HasValue||!Entity(target)||enemy.Value.ArmyState==ArmyState.Disbanded||
                enemy.Value.SoldierCount<=0)return "敵方目標無效";
            var goals=new HashSet<Hex>(current.paths.Where(p=>!selected.Contains(p.Key)).Select(p=>p.Value.goal));
            var plans=new Dictionary<string,March>();
            foreach(var id in selected.OrderBy(k=>GeneralRoster.Unit(Local.GetArmy(k).Value.GeneralID)==UnitType.Archer))
            {
                var a=Local.GetArmy(id).Value;
                if(a.FactionID==enemy.Value.FactionID||a.SoldierCount<=0||a.ArmyState==ArmyState.Retreating)
                    return "軍團無法攻擊";
                var m=Approach(id,enemy.Value,goals);
                if(m==null)return "缺少合法攻擊位置，請先逐格推進或解除阻擋";
                plans.Add(id,m);goals.Add(m.goal);
            }
            foreach(var pair in plans)AttackPlan(pair.Key,pair.Value,target);
            rejected=null;
            return null;
        }

        void AttackPlan(string id,March m,string target)
        {
            if(m.route.Count==0)Hold(id);
            else CommitMarch(id,m,m.goal);
            Combat.Focus(id,target);
            current.tracked[id]=current.opponent.GetArmy(target).Value.Position;
        }

        void TrackTargets()
        {
            refreshOrders.Clear();
            foreach(var pair in current.tracked)
            {
                var enemy=current.opponent.GetArmy(Combat.Priority(pair.Key));
                if(!enemy.HasValue||!Entity(enemy.Value.ArmyID)||!Entity(pair.Key)||
                   enemy.Value.Position!=pair.Value||(!Combat.Engaged(pair.Key)&&!current.paths.ContainsKey(pair.Key)&&
                   !InReach(Local.GetArmy(pair.Key).Value,CombatCenter(pair.Key),CombatCenter(enemy.Value.ArmyID))))
                    refreshOrders.Add(pair.Key);
            }
            foreach(var id in refreshOrders)
            {
                var target=Combat.Priority(id);
                var enemy=current.opponent.GetArmy(target);
                if(Entity(id)&&enemy.HasValue&&Entity(target))
                {
                    var m=Approach(id,enemy.Value,new HashSet<Hex>(current.paths.Where(x=>x.Key!=id).Select(x=>x.Value.goal)));
                    if(m!=null){AttackPlan(id,m,target);continue;}
                    notice="目標已離開可攻擊區域";
                }
                ClearAttack(id);
                if(Entity(id)&&current.paths.TryGetValue(id,out var old))
                {
                    Hold(id);
                    if(old.progress==0)Finish(id);
                    else {old.goal=old.Here;old.returning=true;}
                }
            }
        }

        void ClearAttack(string id)
        {
            current.tracked.Remove(id);
            Combat.Focus(id,null);
        }

        // Maintain one presence per real army, including both factions. In-flight anchors
        // still retain their former logical hex until they arrive and must not earn time.
        readonly HashSet<string> combatEnded=new HashSet<string>();
        void Claims(float dt)
        {
            var allies=Local.GetPlayerArmies();
            var opponents=current.opponent.GetPlayerArmies();
            foreach(var a in allies.Concat(opponents))
            {
                string id=a.ArmyID;
                var cell=Territory.At(a.Position);
                if(cell==null||cell.Owner==a.FactionID||a.SoldierCount<Territory.Rules.minimumTroops||
                    !Territory.Capturable(cell)||a.ArmyState==ArmyState.Retreating||
                    current.paths.TryGetValue(id,out var m)&&(!m.paused||m.progress>0))
                {
                    Territory.Leave(id);
                    continue;
                }
                bool contested=combatEnded.Contains(id)||Combat.Engaged(id)||Combat.UnderAttack(id);
                if(!contested)
                {
                    var foes=a.PlayerID==profile.playerId?opponents:allies;
                    foreach(var b in foes)
                        if(b.SoldierCount>0&&b.ArmyState!=ArmyState.Retreating&&Entity(b.ArmyID)&&
                            InReach(b,CombatCenter(b.ArmyID),CombatCenter(id))){contested=true;break;}
                }
                Territory.Report(id,a.FactionID,a.Position,a.SoldierCount,false,contested);
            }
            Territory.Tick(dt);
            combatEnded.Clear();
        }

        string FrontStatus()
        {
            foreach(var id in selected)
            {
                var a=Local.GetArmy(id).Value;
                var cell=Territory.At(a.Position);
                if(cell==null)continue;
                if(cell.Claimant==a.FactionID)return ClaimLabel(cell);
                if(cell.Owner!=a.FactionID&&a.SoldierCount<Territory.Rules.minimumTroops)
                    return $"兵力不足，佔領需 {Territory.Rules.minimumTroops} 人";
            }
            return "右鍵敵軍攻擊 · 相鄰敵地逐格攻佔";
        }

        string ClaimLabel(TerritoryCell c)=>$"{Territory.Name(c.Owner)} → {Territory.Name(c.Claimant)}  {c.Progress:F0}%  {c.Remaining:F1} 秒"+
            (c.Paused?" 暫停":"");
    }
}
