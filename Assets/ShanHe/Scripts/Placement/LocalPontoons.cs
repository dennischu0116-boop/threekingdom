using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShanHe.ThreeD
{
    public enum PontoonPhase { Construction, Completed, Destroyed }

    [Serializable]
    public struct BridgeSpan
    {
        public Vector2Int start,end;
        public int direction;
        public Vector3 a,b;
        public float length,waterStart,waterEnd;
        public Vector3 Axis => (b-a).normalized;
        public Vector3 Point(float distance)=>a+Axis*distance;
        public float Distance(Vector3 p)
        {
            p.y=0;
            return Vector3.Distance(p,Point(Mathf.Clamp(Vector3.Dot(p-a,Axis),0,length)));
        }
    }

    [Serializable]
    public sealed class PontoonRecord
    {
        public string id;
        public int owner,hp;
        public BridgeSpan span;
        public long startedUnixMs;
        public float remaining,repairRemaining;
        public PontoonPhase phase;
        public bool Passable=>phase==PontoonPhase.Completed;
    }

    // Future pathfinding can query either bank and subscribe to removal for units in transit.
    public interface IBridgeLinks
    {
        IEnumerable<Vector2Int> Crossings(Vector2Int bank);
        event Action<PontoonRecord> Opened;
        event Action<PontoonRecord> Removed;
    }

    // Combat supplies visibility, line of sight, range and an already resolved hit.
    public interface IBridgeCombat
    {
        bool TryResolve(string attackerId,PontoonRecord target,out int player,out Vector3 origin,
            out bool ranged,out float range,out bool visible,out bool clearSight,out int damage);
    }

    public interface IPontoonService : IBridgeLinks
    {
        IReadOnlyList<PontoonRecord> Records {get;}
        string Preview(Vector2Int start,int direction,out BridgeSpan span);
        string Build(Vector2Int start,int direction,out PontoonRecord record);
        string Repair(string id);
        bool Attack(string attackerId,string id);
    }

    public sealed class LocalPontoons : IPontoonService
    {
        public readonly PontoonSettings Settings;
        readonly List<PontoonRecord> records=new List<PontoonRecord>();
        readonly BuildingManager buildings;
        readonly Terrain terrain;
        readonly IHexTerritory territory;
        readonly PlacementProfile profile;
        public IBridgeCombat Combat {get;set;}
        public IReadOnlyList<PontoonRecord> Records=>records;
        public event Action<PontoonRecord> Opened,Removed;
        public int Owned
        {
            get{int count=0;foreach(var b in records)if(b.owner==profile.playerId&&b.phase!=PontoonPhase.Destroyed)count++;return count;}
        }
        public LocalPontoons(PontoonSettings settings,PlacementProfile map,Terrain ground,IHexTerritory owners,BuildingManager manager)
        {
            Settings=settings;profile=map;terrain=ground;territory=owners;buildings=manager;
        }

        static Vector3 Center(Vector2Int h)=>SliceSettings.HexCenter(h.x,h.y);
        public float Height(Vector3 p)=>terrain.SampleHeight(p)+terrain.transform.position.y;
        bool Water(Vector3 p)=>Height(p)<=SliceSettings.WaterLevel||
            Mathf.Abs(p.x-SliceSettings.RiverX(p.z))<=SliceSettings.RiverWidth(p.z);
        static bool Inside(Vector3 p)=>p.x>4&&p.x<SliceSettings.Width-4&&p.z>4&&p.z<SliceSettings.Depth-4;
        bool Landing(Vector3 p)
        {
            var data=terrain.terrainData;
            return Inside(p)&&!Water(p)&&data.GetSteepness(p.x/data.size.x,p.z/data.size.z)<=Settings.landingSlope;
        }
        public bool Blocks(Vector2Int h)
        {
            foreach(var b in records)
                if(b.phase!=PontoonPhase.Destroyed&&b.span.Distance(Center(h))<SliceSettings.HexRadius*.8f+2.4f)return true;
            return false;
        }
        public Vector2Int? SuggestedBank()
        {
            var candidates=territory is LocalTerritory local?local.Coordinates:profile.territory;
            foreach(var h in candidates)
                if(StartReason(h)==null)return h;
            return null;
        }
        public string StartReason(Vector2Int h)
        {
            if(!territory.Owns(profile.playerId,h))return "起點未佔領";
            if(!Landing(Center(h)))return "起點需為可通行陸地";
            if(buildings.HasArmy?.Invoke(h)==true)return "起點已有軍團";
            if(buildings.Occupancy.At(h)!=null)return "起點已有建築";
            if(Owned>=Settings.maxOwnedBridges)return "已達浮橋上限";
            foreach(var step in RiverPassTerrain.Adjacent)
                if(Water(Center(h+step))||Water(Vector3.Lerp(Center(h),Center(h+step),.8f)))return null;
            return "請選擇緊鄰河道的己方格";
        }
        public string Preview(Vector2Int start,int direction,out BridgeSpan span)
        {
            span=default;
            if(direction<0||direction>=6)return "方向無效";
            var offset=RiverPassTerrain.Adjacent[direction];
            var a=Center(start);
            var delta=Center(start+offset)-a;
            float step=delta.magnitude;
            span=new BridgeSpan{start=start,end=start+offset,direction=direction,a=a,b=a+delta,length=step};
            var issue=StartReason(start);
            if(issue!=null)return issue;
            // Scan in half-metre increments until the first dry hex centre on the far bank.
            bool crossed=false;
            for(int n=1;;n++)
            {
                if(n*step>Settings.maxSpan)return "超過最大跨越長度";
                span.end=start+offset*n;span.b=Center(span.end);span.length=n*step;
                if(!Inside(span.b))return "超出河道範圍";
                for(float t=(n-1)*step;t<n*step;t+=.5f)
                {
                    var p=span.Point(t);
                    if(Water(p))
                    {
                        if(span.waterEnd>0)return "不可跨越多段河道";
                        if(!crossed){span.waterStart=t;crossed=true;}
                    }
                    else if(crossed&&span.waterEnd==0)span.waterEnd=t;
                }
                if(!crossed)return "需從岸邊朝河面延伸";
                if(span.waterEnd>0&&!Water(span.b))break;
            }
            if((a.x-SliceSettings.RiverX(a.z))*(span.b.x-SliceSettings.RiverX(span.b.z))>=0)return "沒有到達對岸";
            if(buildings.HasArmy?.Invoke(span.end)==true)return "對岸已有軍團";
            if(!Landing(span.b)||span.length-span.waterEnd<2)return "對岸無法登陸";
            var across=Vector3.Cross(Vector3.up,span.Axis);
            float bankCeiling=Mathf.Max(Height(a),Height(span.b))+1.5f;
            for(float t=0;t<=span.length+.5f;t+=.5f)
            {
                var p=span.Point(Mathf.Min(t,span.length));
                foreach(var rect in profile.reservedXZ)
                    if(Vector2.Distance(new Vector2(p.x,p.z),new Vector2(Mathf.Clamp(p.x,rect.xMin,rect.xMax),
                        Mathf.Clamp(p.z,rect.yMin,rect.yMax)))<3.9f)return "與石橋或保護區重疊";
                foreach(var b in records)
                    if(b.phase!=PontoonPhase.Destroyed&&b.span.Distance(p)<7.8f)return "與其他浮橋重疊";
                foreach(var b in buildings.Occupancy.Active)
                    if(Vector3.Distance(Center(b.cell),p)<SliceSettings.HexRadius*.8f+2.4f)return "橋線已有建築";
                for(int j=-1;j<=1;j++)
                {
                    var edge=p+across*(j*2.3f);
                    if(!Inside(edge))return "超出地圖";
                    if((t<1||t>span.length-1)&&!Landing(edge))return "岸邊過陡或太窄";
                    // The bank face lies below the ramp. Test the actual landing surface
                    // at both ends and reject terrain protruding through the corridor.
                    if(Height(edge)>bankCeiling)return "引道有山地阻擋";
                }
            }
            if(!buildings.Stock.CanPay(new Price(0,Settings.woodCost)))return "木材不足";
            return null;
        }

        public string Build(Vector2Int start,int direction,out PontoonRecord record)
        {
            record=null;
            var reason=Preview(start,direction,out var span);
            if(reason!=null)return reason;
            if(!buildings.Stock.Pay(new Price(0,Settings.woodCost)))return "木材不足";
            record=new PontoonRecord{id=Guid.NewGuid().ToString("N"),owner=profile.playerId,span=span,
                startedUnixMs=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),hp=Settings.maxHealth,
                phase=PontoonPhase.Construction,remaining=Settings.constructionDuration};
            records.Add(record);
            return null;
        }

        public IEnumerable<Vector2Int> Crossings(Vector2Int bank)
        {
            // Map crossings are permanent. Only deployable bridges have a lifecycle.
            foreach(var link in profile.fixedCrossings)
            {
                if(link.west==bank)yield return link.east;
                if(link.east==bank)yield return link.west;
            }
            foreach(var b in records)
            {
                if(!b.Passable)continue;
                if(b.span.start==bank)yield return b.span.end;
                if(b.span.end==bank)yield return b.span.start;
            }
        }
        public string Repair(string id)
        {
            var b=records.Find(x=>x.id==id);
            if(b==null||b.owner!=profile.playerId||b.phase==PontoonPhase.Destroyed)return "需重新建造";
            if(b.hp>=Settings.maxHealth||b.repairRemaining>0)return "目前無需修復";
            if(!buildings.Stock.Pay(new Price(0,Settings.repairWoodCost)))return "木材不足";
            b.repairRemaining=Settings.repairDuration;return null;
        }
        public bool Attack(string attackerId,string id)
        {
            var b=records.Find(x=>x.id==id);
            if(Combat==null||b==null||b.phase==PontoonPhase.Destroyed||
               !Combat.TryResolve(attackerId,b,out int player,out var origin,out bool ranged,out float range,
                    out bool visible,out bool clear,out int damage))return false;
            if(!visible||!clear||player==b.owner||damage<=0)return false;
            float distance=Mathf.Max(0,b.span.Distance(origin)-2.3f);
            if(distance>range||(!ranged&&distance>Settings.meleeReach))return false;
            Hit(b,damage);return true;
        }
        // Local inspector actions simulate a resolved hit, never a combat authorization.
        internal void Hit(PontoonRecord b,int damage)
        {
            if(b.phase==PontoonPhase.Destroyed||damage<=0)return;
            b.hp=Mathf.Max(0,b.hp-Mathf.RoundToInt(damage*Settings.incomingDamageMultiplier));
            if(b.hp>0)return;
            bool wasOpen=b.Passable;
            b.phase=PontoonPhase.Destroyed;b.remaining=b.repairRemaining=0;
            if(wasOpen)Removed?.Invoke(b);
        }
        public void Tick(float seconds)
        {
            if(seconds<=0)return;
            foreach(var b in records)
            {
                if(b.phase==PontoonPhase.Destroyed)continue;
                if(b.repairRemaining>0)
                {
                    b.repairRemaining=Mathf.Max(0,b.repairRemaining-seconds);
                    if(b.repairRemaining==0)b.hp=Mathf.Min(Settings.maxHealth,b.hp+Settings.repairAmount);
                }
                if(b.phase!=PontoonPhase.Construction)continue;
                b.remaining=Mathf.Max(0,b.remaining-seconds);
                if(b.remaining==0){b.phase=PontoonPhase.Completed;Opened?.Invoke(b);}
            }
        }
    }
}
