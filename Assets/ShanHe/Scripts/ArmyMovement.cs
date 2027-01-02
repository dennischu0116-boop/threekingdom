using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Hex=UnityEngine.Vector2Int;

namespace ShanHe.ThreeD
{
    public sealed partial class ArmyControl
    {
        sealed class March
        {
            public List<Hex> route=new List<Hex>();
            public int index, retries;
            public long priority;
            public float progress,wait;
            public Hex goal;
            public bool paused,returning,invasion;
            public Hex Here=>route[index];
            public Hex Next=>route[index+1];
        }
        readonly List<string> movers=new List<string>();
        readonly List<Hex> replacement=new List<Hex>();
        readonly Dictionary<string,LineRenderer> lines=new Dictionary<string,LineRenderer>();
        int waits,reroutes;
        readonly HashSet<Hex> unavailable=new HashSet<Hex>();
        Hex? rejected;

        bool Taken(Hex h,string except=null,bool moving=true)
        {
            if(current==null)return false;
            foreach(var id in entities.Keys)
            {
                if(id==except)continue;
                if(current.paths.TryGetValue(id,out var m))
                {
                    if((moving||m.paused)&&(m.Here==h || (m.progress>0&&m.Next==h)))return true;
                }
                else if((Local.GetArmy(id)??current.opponent.GetArmy(id))?.Position==h)return true;
            }
            return false;
        }

        bool Busy(string id,Hex h)
        {
            if(Taken(h,id))return true;
            // Acquire both ends before entering the approach. Release only after the exit is clear.
            return banks.TryGetValue(h,out var far)&&Taken(far,id);
        }

        float Plan(string id,Hex start,Hex goal,List<Hex> route,bool avoidMoving=false,HashSet<Hex> reserved=null)
        {
            int faction=Local.GetArmy(id).Value.FactionID;
            unavailable.Clear();
            if(reserved!=null)unavailable.UnionWith(reserved);
            foreach(var other in entities.Keys)
            {
                if(other==id)continue;
                if(current.paths.TryGetValue(other,out var p))
                {
                    if(!avoidMoving&&!p.paused)continue;
                    unavailable.Add(p.Here);
                    if(p.progress>0)unavailable.Add(p.Next);
                }
                else unavailable.Add((Local.GetArmy(other)??current.opponent.GetArmy(other)).Value.Position);
            }
            return finder.Find(start,goal,h=>h==start || (!unavailable.Contains(h)&&Allowed(h,faction)),route);
        }

        public string IssueMoveCommand(Hex target)
        {
            if(selected.Count==0)return "請先選取軍團";
            rejected=target;
            var targetCell=Territory.At(target);
            if(targetCell==null||!Stand(target,true))return "主城、河流或地形禁止進入";
            if(targetCell.Owner!=0&&targetCell.Owner!=profile.playerId)return Invade(target);
            if(selected.Any(id=>{var a=Local.GetArmy(id).Value;
                int owner=Territory.At(a.Position).Owner;
                return owner!=0&&owner!=a.FactionID&&targetCell.Owner!=a.FactionID;}))
                return "攻佔完成前只能退回己方土地";
            if(!Allowed(target,Local.GetArmy(selected.First()).Value.FactionID) ||
                (Occupied(target)&&!(selected.Count==1 && Local.GetArmy(selected.First()).Value.Position==target)))
                return "目標地形、領土或占用無效";
            var plans=new Dictionary<string,March>();
            var goals=new HashSet<Hex>();
            foreach(var pair in current.paths)
                if(!selected.Contains(pair.Key))goals.Add(pair.Value.goal);
            if(goals.Contains(target))return "目標已分配";
            foreach(string id in selected.OrderBy(k=>HexPathfinder.Distance(Local.GetArmy(k).Value.Position,target)))
            {
                var a=Local.GetArmy(id).Value;
                if(a.ArmyState!=ArmyState.Idle && a.ArmyState!=ArmyState.Moving)return "軍團無法接令";
                March best=null;
                float cost=float.PositiveInfinity;
                for(int i=-1;i<6;i++)
                {
                    var goal=i<0?target:target+RiverPassTerrain.Adjacent[i];
                    if(goals.Contains(goal)||Taken(goal,id))continue;
                    var candidate=new March{goal=goal};
                    // A parked unit can seal a narrow exit. Reserve earlier destinations while planning.
                    float g=Plan(id,a.Position,goal,candidate.route,false,goals);
                    if(g<cost){cost=g;best=candidate;}
                    if(i<0)break;
                }
                if(best==null)return "沒有合法路線或相鄰終點";
                goals.Add(best.goal);
                plans.Add(id,best);
            }
            foreach(var pair in plans)
            {
                ClearAttack(pair.Key);
                CommitMarch(pair.Key,pair.Value,target);
            }
            notice=null;
            rejected=null;
            return null;
        }

        void CommitMarch(string id,March m,Hex target)
        {
            if(m.invasion&&Territory.At(target).HasBuilding)
            {
                var center=Ground(target);
                var toward=Node(m.Here)-center;
                toward.y=0;
                var edge=center+toward.normalized*9;
                edge.y=land.Height(edge);
                current.posts[target]=edge;
            }
            Territory.Leave(id);
            if(current.paths.TryGetValue(id,out var prev)&&prev.progress>0)
            {
                m.progress=prev.progress;
                if(m.route.Count<2||m.Next!=prev.Next)
                {
                    m.route.Insert(1,prev.Next);
                    m.returning=true;
                }
            }
            if(m.route.Count==1){Finish(id);return;}
            Local.UpdateArmyState(id,ArmyState.Moving);
            m.priority=++current.issued;
            current.paths[id]=m;
            current.orders[id]=target;
            Trace(id,m);
        }

        void Hold(string id)
        {
            if(!current.paths.TryGetValue(id,out var m))return;
            m.paused=true;
            current.orders.Remove(id);
            if(current.combat.Engaged(id))current.combat.StopAfterCombat(id);
            else Local.UpdateArmyState(id,ArmyState.Idle);
            if(lines.TryGetValue(id,out var line))line.positionCount=0;
        }

        void Finish(string id,string problem=null)
        {
            current.orders.Remove(id);
            current.paths.Remove(id);
            if(Local.GetArmy(id)?.ArmyState==ArmyState.Moving)Local.UpdateArmyState(id,ArmyState.Idle);
            if(lines.TryGetValue(id,out var line))line.positionCount=0;
            if(problem!=null){ClearAttack(id);notice=problem;}
        }

        void Halt(bool resume)
        {
            foreach(var id in selected)
            {
                if(!resume)ClearAttack(id);
                if(!current.paths.TryGetValue(id,out var m))continue;
                if(resume&&m.paused&&!current.combat.Engaged(id))
                {
                    m.paused=false;
                    current.orders[id]=m.goal;
                    Local.UpdateArmyState(id,ArmyState.Moving);
                    Trace(id,m);
                }
                else if(!resume)Hold(id);
            }
            rejected=null;
            notice=null;
        }

        public void StopCommand()=>Halt(false);
        public void ResumeCommand()=>Halt(true);
        public void CancelCommand()
        {
            Halt(false);
            foreach(var id in selected)
                if(current.paths.TryGetValue(id,out var m))
                {
                    if(m.progress==0)Finish(id);
                    else {m.goal=m.Here;m.returning=true;m.route.RemoveRange(m.index+2,m.route.Count-m.index-2);}
                }
        }

        void Trace(string id,March m)
        {
            if(m.paused)return;
            if(!lines.TryGetValue(id,out var line))
            {
                var obj=new GameObject("March path");
                obj.transform.SetParent(map.transform,false);
                lines[id]=line=obj.AddComponent<LineRenderer>();
                line.useWorldSpace=true;
                line.sharedMaterial=map.highlightMaterial;
                line.widthMultiplier=.55f;
                line.startColor=line.endColor=Color.cyan;
                line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            int count=1+(m.route.Count-m.index-1)*8;
            line.positionCount=count;
            line.SetPosition(0,Entity(id).transform.position);
            for(int i=m.index;i<m.route.Count-1;i++)
                for(int j=1;j<=8;j++)
                    line.SetPosition((i-m.index)*8+j,Surface(m.route[i],m.route[i+1],j/8f)+Vector3.up*.7f);
        }

        void ShowMarch(string id,March m)
        {
            var t=Entity(id).transform;
            t.position=Surface(m.Here,m.Next,m.progress)+Lift;
            if(!m.paused&&lines.TryGetValue(id,out var line)&&line.positionCount>0)
                for(int i=0;i<=Mathf.FloorToInt(m.progress*8);i++)line.SetPosition(i,t.position);
        }

        bool Repath(string id,March m,bool traffic)
        {
            if(m.invasion)return false;
            reroutes++;
            if(float.IsInfinity(Plan(id,m.Here,m.goal,replacement,traffic)))return false;
            m.route.Clear();m.route.AddRange(replacement);m.index=0;
            if(m.route.Count<2){Finish(id);return true;}
            Trace(id,m);
            return true;
        }

        bool YieldApproach(string id,March m,int faction)
        {
            if(m.invasion||!banks.ContainsKey(m.Next)||m.retries>=MarchRules.MaxRetries)return false;
            foreach(var pair in current.paths)
            {
                var crossing=pair.Value;
                if(pair.Key==id || crossing.paused || !banks.ContainsKey(crossing.Here)
                    || !crossing.route.Contains(m.Here))continue;
                foreach(var d in RiverPassTerrain.Adjacent)
                {
                    var bay=m.Here+d;
                    if(banks.ContainsKey(bay)||crossing.route.Contains(bay)||!Allowed(bay,faction)||
                        Taken(bay,id)||float.IsInfinity(Edge(m.Here,bay)))continue;
                    if(float.IsInfinity(Plan(id,bay,m.goal,replacement)))continue;
                    var here=m.Here;
                    m.route.Clear();m.route.Add(here);m.route.AddRange(replacement);
                    m.index=0;m.wait=0;m.retries++;reroutes++;
                    Trace(id,m);
                    return true;
                }
            }
            return false;
        }

        static int CompareOrders(string a,string b)=>current.paths[a].priority.CompareTo(current.paths[b].priority);

        bool ExitNeeded(March m)
        {
            if(!banks.ContainsKey(m.Next))return false;
            foreach(var other in current.paths.Values)
            {
                if(other.paused||other.priority>=m.priority)continue;
                int gate=other.route.IndexOf(m.Next,other.index);
                if(gate>=0 && other.route.IndexOf(m.goal,gate)>=0)return true;
            }
            return false;
        }

        void Advance(float dt)
        {
            AdvanceCenter(dt);
#if UNITY_EDITOR
            if(checkRanks){Measure(dt);return;}
#endif
            UpdateRanks(dt);
        }

        bool RanksBlocked(string id,Hex from,Hex to)
        {
            if(!ranks.TryGetValue(id,out var mine))return false;
            Vector3 a=Node(from),edge=Node(to)-a;
            edge.y=0;
            foreach(var other in ranks.Values)
            {
                if(other==mine)continue;
                var delta=other.center-a;
                delta.y=0;
                var gap=delta-edge*Mathf.Clamp01(Vector3.Dot(delta,edge)/edge.sqrMagnitude);
                float required=mine.extent+other.extent;
                if(gap.sqrMagnitude<required*required)return true;
            }
            return false;
        }

        void AdvanceCenter(float dt)
        {
            if(Drafting||current.paths.Count==0)return;
            movers.Clear();
            foreach(var pair in current.paths)if(!pair.Value.paused&&!current.combat.Engaged(pair.Key))movers.Add(pair.Key);
            // Dictionary enumeration is unrelated to command order after a slot is reused.
            // Send through traffic before a unit whose destination closes the exit.
            movers.Sort(CompareOrders);
            foreach(var id in movers)
            {
                var m=current.paths[id];
                var army=Local.GetArmy(id);
                if(!army.HasValue||army.Value.ArmyState!=ArmyState.Moving){Finish(id);continue;}
                int faction=army.Value.FactionID;
                float duration=Edge(m.Here,m.Next)*MarchRules.SecondsPerCost;
                if(float.IsInfinity(duration))
                {
                    m.progress=0;
                    Entity(id).transform.position=Node(m.Here)+Lift;
                }
                bool legal=m.invasion?CanInvade(army.Value,m.goal):Allowed(m.goal,faction)&&Allowed(m.Next,faction);
                if(!m.returning&&(!legal||float.IsInfinity(duration)))
                {
                    if(m.progress>0)m.returning=true;
                    else if(++m.retries>MarchRules.MaxRetries||!Repath(id,m,false))
                        Finish(id,"路線失效，無法通行");
                    if(!m.returning)continue;
                }
                if(m.returning)
                {
                    m.progress=Mathf.Max(0,m.progress-dt/duration);
                    ShowMarch(id,m);
                    if(m.progress==0)
                    {
                        m.returning=false;
                        if(m.goal==m.Here)Finish(id);
                        else if(!Repath(id,m,false))Finish(id,"沒有替代路線");
                    }
                    continue;
                }
                if(m.progress==0 && (Busy(id,m.Next)||ExitNeeded(m)||RanksBlocked(id,m.Here,m.Next)))
                {
                    if(m.wait==0)waits++;
                    m.wait+=dt;
                    if(m.wait>=MarchRules.RetrySeconds && YieldApproach(id,m,faction))continue;
                    // A queue behind a bridge must wait for the deck AND both ramps.
                    // Stationary units trigger a prompt alternative instead.
                    float limit=Taken(m.Next,id,false)?MarchRules.RetrySeconds:
                        MarchRules.SecondsPerCost*(MarchRules.South+4);
                    if(m.wait>=limit)
                    {
                        m.wait=0;
                        if(++m.retries>MarchRules.MaxRetries)Finish(id,"通道持續阻塞，已停止");
                        else if(!Repath(id,m,true)&&Taken(m.Next,id,false))
                            Finish(id,"軍團阻塞，沒有替代路線");
                    }
                    continue;
                }
                m.wait=0;
                var heading=Node(m.Next)-Node(m.Here);
                heading.y=0;
                var tr=Entity(id).transform;
                tr.rotation=Quaternion.RotateTowards(tr.rotation,Quaternion.LookRotation(heading),dt*240);
                m.progress=Mathf.Min(1,m.progress+dt/duration);
                ShowMarch(id,m);
                if(m.progress<1)continue;
                current.posts.Remove(m.Here);
                Local.UpdatePosition(id,m.Next);
                m.index++;m.progress=0;m.retries=0;
                if(m.Here==m.goal)Finish(id);
                else Trace(id,m);
            }
        }
    }
}
