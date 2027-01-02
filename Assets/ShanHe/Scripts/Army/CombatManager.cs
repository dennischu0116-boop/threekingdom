using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShanHe.ThreeD
{
    // Phase 5 tuning values for the tactical map. Intervals in game seconds, range in metres.
    public sealed class CombatRules
    {
        public struct Stats
        {
            public float attack, defense, range, interval;
            public Stats(float a,float d,float r,float seconds)
            { attack=a; defense=d; range=r; interval=seconds; }
        }
        public double tick=1;
        public float minimum=40, damageScale=1, perLoss=20, lossCap=.18f;
        public float spearVsHorse=1.4f, pressedBow=.45f, flank=.85f, rear=.7f;
        public readonly Stats[] units={
            new Stats(.92f,.60f,22,1), new Stats(1.10f,.42f,22,1),
            new Stats(1.24f,.22f,48,2), new Stats(1.18f,.38f,22,1)
        };
        public float Contact=>units[(int)UnitType.ShieldInfantry].range;

        public int Loss(ArmyData a,ArmyData b,bool shot,float facing)
        {
            var type=GeneralRoster.Unit(a.GeneralID);
            var victim=GeneralRoster.Unit(b.GeneralID);
            float scale=type==UnitType.SpearInfantry&&victim==UnitType.Cavalry?spearVsHorse:
                type==UnitType.Archer&&!shot?pressedBow:1;
            float armor=facing<-.5f?rear:facing<.5f?flank:1;
            float power=a.SoldierCount*units[(int)type].attack*scale;
            float defense=b.SoldierCount*units[(int)victim].defense*armor;
            float damage=Mathf.Max(minimum,power-defense)*damageScale;
            return Mathf.Clamp(Mathf.FloorToInt(damage/perLoss),1,Mathf.CeilToInt(b.SoldierCount*lossCap));
        }
    }

    public enum CombatEvent { Start, Attack, Loss, Destroyed, End }
    public readonly struct CombatEntry
    {
        public readonly long tick;
        public readonly CombatEvent kind;
        public readonly string actor,target;
        public readonly int amount;
        public readonly bool shot;
        public CombatEntry(long t,CombatEvent k,string a,string b,int count,bool ranged)
        { tick=t;kind=k;actor=a;target=b;amount=count;shot=ranged; }
    }

    public sealed class CombatManager
    {
        public readonly CombatRules rules=new CombatRules();
        public long Ticks {get;private set;}
        public long Searches {get;private set;}
        public long Attacks {get;private set;}
        public double Time {get;private set;}
        double remainder;
        readonly Queue<CombatEntry> history=new Queue<CombatEntry>();
        public IEnumerable<CombatEntry> Log=>history;
        readonly Dictionary<string,string> targets=new Dictionary<string,string>();
        readonly Dictionary<string,double> ready=new Dictionary<string,double>();
        readonly Dictionary<string,ArmyState> prior=new Dictionary<string,ArmyState>();
        readonly Dictionary<string,int> losses=new Dictionary<string,int>();
        readonly Dictionary<string,ArmyManager> owners=new Dictionary<string,ArmyManager>();
        readonly List<ArmyData> armies=new List<ArmyData>(10);
        readonly List<string> ended=new List<string>();
        readonly Dictionary<string,string> priorities=new Dictionary<string,string>();
        public string Priority(string id)=>priorities.TryGetValue(id,out var v)?v:null;
        public void Focus(string id,string enemy)
        {
            if(enemy==null)priorities.Remove(id);
            else priorities[id]=enemy;
        }
        public bool UnderAttack(string id)=>targets.ContainsValue(id);
        public string Target(string id)=>targets.TryGetValue(id,out var v)?v:null;
        public int Losses(string id)=>losses.TryGetValue(id,out int n)?n:0;
        public bool Engaged(string id)=>targets.ContainsKey(id);

        public void StopAfterCombat(string id)
        {
            if(Engaged(id))prior[id]=ArmyState.Idle;
        }

        public interface Arena
        {
            Vector3 Center(string id);
            bool Clear(Vector3 from,Vector3 to,bool ranged);
            void Notify(CombatEntry entry);
        }

        void Emit(Arena field,CombatEvent kind,string id,string target=null,int amount=0,bool shot=false)
        {
            var e=new CombatEntry(Ticks,kind,id,target,amount,shot);
            if(history.Count>=1024)history.Dequeue();
            history.Enqueue(e);
            field.Notify(e);
        }

        public void Advance(double seconds,ArmyManager first,ArmyManager second,Arena field)
        {
            if(!(rules.tick>0) || double.IsInfinity(rules.tick) || seconds<0 ||
               double.IsInfinity(seconds)||double.IsNaN(seconds))throw new ArgumentOutOfRangeException();
            remainder+=seconds;
            while(remainder+1e-8>=rules.tick)
            {
                remainder-=rules.tick;
                Time+=rules.tick;
                Ticks++;
                armies.Clear();owners.Clear();losses.Clear();
                Add(first);Add(second);
                // All attacks at one timestamp use the same living snapshot, then losses commit once.
                foreach(var a in armies)Act(a,field);
                foreach(var a in armies)
                {
                    string id=a.ArmyID;
                    int loss=Losses(id);
                    if(loss==0)continue;
                    Check(owners[id].ApplyLoss(id,loss));
                    Emit(field,CombatEvent.Loss,id,null,loss);
                    if(loss==a.SoldierCount)Emit(field,CombatEvent.Destroyed,id);
                }
                ended.Clear();
                foreach(var pair in targets)
                    if(!Alive(pair.Key)||!Alive(pair.Value))ended.Add(pair.Key);
                foreach(string id in ended)End(id,field);
            }
        }

        void Add(ArmyManager owner)
        {
            foreach(var a in owner.GetPlayerArmies())
                if(a.SoldierCount>0){armies.Add(a);owners.Add(a.ArmyID,owner);}
        }

        bool Alive(string id)=>owners.TryGetValue(id,out var owner)&&
            owner.GetArmy(id).Value.ArmyState!=ArmyState.Disbanded;

        static void Check(string error)
        {
            if(error!=null)throw new InvalidOperationException(error);
        }

        void End(string id,Arena field)
        {
            if(!targets.TryGetValue(id,out var target))return;
            targets.Remove(id);
            if(Alive(id))
            {
                if(owners[id].GetArmy(id).Value.ArmyState==ArmyState.Fighting)
                    Check(owners[id].UpdateArmyState(id,prior[id]));
            }
            else ready.Remove(id);
            prior.Remove(id);
            Emit(field,CombatEvent.End,id,target);
        }

        void Act(ArmyData a,Arena field)
        {
            string id=a.ArmyID;
            if(a.ArmyState==ArmyState.Retreating){End(id,field);return;}
            var type=GeneralRoster.Unit(a.GeneralID);
            var stats=rules.units[(int)type];
            Vector3 p=field.Center(id);
            ArmyData best=default;
            float score=float.PositiveInfinity;
            bool ranged=false;
            Searches++;
            foreach(var b in armies)
            {
                if(a.FactionID==b.FactionID || a.PlayerID==b.PlayerID)continue;
                var point=field.Center(b.ArmyID);
                var v=point-p;v.y=0;
                float d=v.magnitude;
                if(d>stats.range)continue;
                bool shot=type==UnitType.Archer&&d>rules.Contact;
                if(!field.Clear(p,point,shot))continue;
                var enemy=GeneralRoster.Unit(b.GeneralID);
                bool preferred=(type==UnitType.SpearInfantry&&enemy==UnitType.Cavalry)||
                    (type==UnitType.Cavalry&&(enemy==UnitType.Archer||b.ArmyState==ArmyState.Retreating));
                float rank=d-(preferred?stats.range:0);
                if(Priority(id)==b.ArmyID)rank-=3*stats.range;
                if(type==UnitType.Archer&&!shot)rank-=5*stats.range;
                if(rank>=score)continue;
                best=b;score=rank;ranged=shot;
            }
            string victim=best.ArmyID;
            if(victim==null){End(id,field);return;}
            if(Target(id)!=victim)
            {
                if(Engaged(id))Emit(field,CombatEvent.End,id,Target(id));
                else
                {
                    prior[id]=a.ArmyState==ArmyState.Fighting?ArmyState.Idle:a.ArmyState;
                    Check(owners[id].UpdateArmyState(id,ArmyState.Fighting));
                }
                targets[id]=victim;
                Emit(field,CombatEvent.Start,id,victim);
            }
            if(ready.TryGetValue(id,out double next)&&Time+1e-8<next)return;
            ready[id]=Time+stats.interval;
            var toward=p-field.Center(victim);toward.y=0;
            var facing=Quaternion.Euler(0,best.Layout.heading,0)*Vector3.forward;
            int count=rules.Loss(a,best,ranged,Vector3.Dot(facing,toward.normalized));
            int total=Losses(victim);
            count=Math.Min(count,best.SoldierCount-total);
            if(count<=0)return;
            losses[victim]=total+count;
            Attacks++;
            Emit(field,CombatEvent.Attack,id,victim,count,ranged);
        }
    }
}
