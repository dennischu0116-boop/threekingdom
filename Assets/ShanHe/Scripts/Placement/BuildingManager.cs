using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShanHe.ThreeD
{
    public enum BuildingPhase { Constructing, Operating, Damaged, Repairing, Destroyed, Rebuilding }

    [Serializable]
    public sealed class BuildingRecord
    {
        public string instanceId, dataId, previousId, garrisonId;
        public string lastReleasedGarrison;
        public int formerGarrisonOwner;
        public int owner, rotationStep, hp;
        public Vector2Int cell;
        public OutdoorKind kind;
        public BuildingPhase phase;
        public float remaining, storedFood, capacity, produced;
        public bool Finished => phase==BuildingPhase.Operating||phase==BuildingPhase.Damaged||phase==BuildingPhase.Repairing;
        public bool Working => phase==BuildingPhase.Constructing||phase==BuildingPhase.Rebuilding||phase==BuildingPhase.Repairing;
    }

    public sealed class BuildingOccupancy
    {
        readonly Dictionary<Vector2Int,BuildingRecord> live=new Dictionary<Vector2Int,BuildingRecord>();
        readonly Dictionary<string,BuildingRecord> history=new Dictionary<string,BuildingRecord>();
        public IEnumerable<BuildingRecord> Active => live.Values;
        public BuildingRecord At(Vector2Int h) => live.TryGetValue(h,out var b)?b:null;
        public BuildingRecord ById(string id) => id!=null&&history.TryGetValue(id,out var b)?b:null;
        internal void Add(BuildingRecord b){live.Add(b.cell,b);history.Add(b.instanceId,b);}
        internal void Release(BuildingRecord b){if(At(b.cell)==b)live.Remove(b.cell);}
    }

    public readonly struct Price
    {
        public readonly int gold, wood;
        public Price(int gold,int wood){this.gold=gold;this.wood=wood;}
        public override string ToString() => $"金 {gold}  木 {wood}";
    }

    public sealed class ResourceStock
    {
        readonly Dictionary<string,BuildingRecord> stores=new Dictionary<string,BuildingRecord>();
        readonly float baseCapacity;
        // Former owner's share above physical capacity remains separate from spendable food.
        public float Retained {get;private set;}
        internal void Retain(float amount){Retained+=amount-Deposit(amount);}
        public float BaseFood {get;private set;}
        public int Gold {get;private set;}
        public float Wood {get;private set;}
        public float Capacity {get;private set;}
        public float Food
        {
            get{float sum=BaseFood;foreach(var b in stores.Values)sum+=b.storedFood;return sum;}
        }
        public ResourceStock(PlacementProfile p)
        {
            baseCapacity=Capacity=p.baseCapacity;BaseFood=Mathf.Min(p.food,p.baseCapacity);Gold=p.gold;Wood=p.wood;
        }
        public bool CanPay(Price p) => p.gold>=0&&p.wood>=0&&Gold>=p.gold&&Wood>=p.wood;
        internal bool Pay(Price p)
        {
            if(!CanPay(p))return false;
            Gold-=p.gold;Wood-=p.wood;return true;
        }
        internal void Open(BuildingRecord b,float amount){stores.Add(b.instanceId,b);b.capacity=amount;Capacity+=amount;}
        internal void Close(BuildingRecord b)
        {
            if(stores.Remove(b.instanceId)){Capacity-=b.capacity;b.capacity=0;b.storedFood=0;}
        }
        internal void Lumber(float amount){Wood+=amount;}
        internal float Deposit(float amount)
        {
            float saved=Mathf.Min(amount,baseCapacity-BaseFood);
            BaseFood+=saved;
            foreach(var b in stores.Values)
            {
                if(saved>=amount)break;
                float part=Mathf.Min(amount-saved,b.capacity-b.storedFood);
                b.storedFood+=part;saved+=part;
            }
            return saved;
        }
    }

    // All placement and state changes go through this local authority, never through the renderer.
    public sealed class BuildingManager
    {
        readonly Dictionary<string,BuildingData> data=new Dictionary<string,BuildingData>();
        readonly IHexTerrain terrain;
        readonly IHexTerritory territory;
        readonly int owner;
        public readonly ResourceStock Stock;
        readonly Dictionary<int,ResourceStock> stocks;
        public ResourceStock StockFor(int faction)=>stocks[faction];
        public float WarLoss {get;private set;}
        public float Spoiled {get;private set;}
        public void Receive(TerritoryCell cell)
        {
            var b=cell.Building;
            if(b==null||b.owner==cell.Owner||cell.Owner==0)return;
            int former=b.owner;
            if(b.kind==OutdoorKind.Granary&&b.Finished)
            {
                float food=b.storedFood;
                var next=StockFor(cell.Owner);
                StockFor(former).Close(b);
                StockFor(former).Retain(food*.4f);
                WarLoss+=food*.2f;
                next.Open(b,Data(b).storageCapacity);
                Spoiled+=food*.4f-next.Deposit(food*.4f);
            }
            if(!string.IsNullOrEmpty(b.garrisonId))
            {
                b.lastReleasedGarrison=b.garrisonId;b.formerGarrisonOwner=former;
                b.garrisonId=null;
            }
            b.owner=cell.Owner;
        }
        internal LocalPontoons Bridges;
        internal System.Func<Vector2Int,bool> HasArmy;
        public readonly BuildingOccupancy Occupancy;
        public BuildingManager(PlacementProfile profile,IHexTerrain terrain,IHexTerritory territory,BuildingOccupancy occupancy=null,Dictionary<int,ResourceStock> accounts=null)
        {
            Occupancy=occupancy??new BuildingOccupancy();
            owner=profile.playerId;this.terrain=terrain;this.territory=territory;stocks=accounts??new Dictionary<int,ResourceStock>();
            foreach(var f in profile.ownership.factions)
                if(!stocks.ContainsKey(f.id))stocks.Add(f.id,new ResourceStock(profile));
            Stock=stocks[owner];
            foreach(var d in profile.buildings)data.Add(d.id,d);
        }
        public BuildingData Data(BuildingRecord b)=>data[b.dataId];
        public Price Cost(BuildingData d)
        {
            int count=0;
            if(d.softLimit>0)foreach(var b in Occupancy.Active)if(b.owner==owner&&b.dataId==d.id)count++;
            float factor=d.softLimit==0?1:1+Mathf.Max(0,count+1-d.softLimit)*d.increasePerExtra;
            return new Price(Mathf.CeilToInt(d.goldCost*factor),Mathf.CeilToInt(d.woodCost*factor));
        }
        public string Validate(string id,Vector2Int cell,int rotation)
        {
            if(id==null||!data.TryGetValue(id,out var d)||!d.prefab)return "建築資料無效";
            if(rotation<0||rotation>5)return "旋轉角度無效";
            if(!territory.Owns(owner,cell))return "未佔領領土";
            if(Occupancy.At(cell)!=null)return "格子已有建築";
            if(HasArmy?.Invoke(cell)==true)return "軍團駐留中";
            if(Bridges!=null&&Bridges.Blocks(cell))return "浮橋引道範圍";
            var site=terrain.At(cell);
            if(site.reserved)return "主城或既有建築範圍";
            if(site.land==Land.None||site.land==Land.River||site.land==Land.Steep||(site.land&d.allowed)==0)
                return "地形不符 · "+site.Description;
            if(!Stock.CanPay(Cost(d)))return "資源不足";
            return null;
        }
        public string Build(string id,Vector2Int cell,int rotation,out BuildingRecord result,string previousId=null)
        {
            result=null;
            if(previousId!=null)
            {
                var old=Occupancy.ById(previousId);
                if(old==null||old.owner!=owner||old.cell!=cell||old.dataId!=id||old.phase!=BuildingPhase.Destroyed)return "重建資料無效";
            }
            var reason=Validate(id,cell,rotation);if(reason!=null)return reason;
            var d=data[id];
            if(!Stock.Pay(Cost(d)))return "資源不足";
            result=new BuildingRecord{instanceId=Guid.NewGuid().ToString("N"),dataId=id,kind=d.kind,owner=owner,
                cell=cell,rotationStep=rotation,hp=d.maxHealth,remaining=d.buildSeconds,previousId=previousId,
                phase=previousId==null?BuildingPhase.Constructing:BuildingPhase.Rebuilding};
            Occupancy.Add(result);return null;
        }
        bool Live(BuildingRecord b)=>b!=null&&Occupancy.At(b.cell)==b;
        public string Repair(BuildingRecord b)
        {
            if(!Live(b)||b.owner!=owner||b.phase!=BuildingPhase.Damaged)return "目前無法修復";
            if(!territory.Owns(b.owner,b.cell))return "未佔領領土";
            var d=Data(b);
            if(!Stock.Pay(new Price(d.repairGold,d.repairWood)))return "資源不足";
            b.phase=BuildingPhase.Repairing;b.remaining=d.repairSeconds;return null;
        }
        public bool SetGarrison(BuildingRecord b,string armyId)
        {
            if(!Live(b)||b.owner!=owner||!b.Finished||b.kind!=OutdoorKind.MilitaryCamp)return false;
            b.garrisonId=armyId;return true;
        }
        public float Defense(BuildingRecord b)=>Live(b)&&b.Finished&&b.kind==OutdoorKind.MilitaryCamp&&!string.IsNullOrEmpty(b.garrisonId)?Data(b).garrisonDefense:0;
        public float Vision(BuildingRecord b)=>Live(b)&&b.Finished&&b.kind==OutdoorKind.MilitaryCamp?Data(b).visionMetres:0;
        public bool InSight(int player,Vector2Int cell)
        {
            var point=SliceSettings.HexCenter(cell.x,cell.y);
            foreach(var b in Occupancy.Active)
                if(b.owner==player&&Vision(b)>0&&Vector3.Distance(point,SliceSettings.HexCenter(b.cell.x,b.cell.y))<=Vision(b))return true;
            return false;
        }
        public event Action<BuildingRecord> Destroyed;
        public void Damage(BuildingRecord b,int amount)
        {
            if(!Live(b)||amount<=0)return;
            int hit=Mathf.Max(1,Mathf.CeilToInt(amount*(1-Defense(b))));
            b.hp=Mathf.Max(0,b.hp-hit);
            if(b.hp==0)
            {
                if(b.kind==OutdoorKind.Granary)StockFor(b.owner).Close(b);
                b.phase=BuildingPhase.Destroyed;b.remaining=0;b.garrisonId=null;Occupancy.Release(b);Destroyed?.Invoke(b);
            }
            else if(b.Finished){b.phase=BuildingPhase.Damaged;b.remaining=0;}
        }
        public void Tick(float dt)
        {
            while(dt>0)
            {
                float step=dt;
                foreach(var b in Occupancy.Active)
                    if(b.Working)step=Mathf.Min(step,b.remaining);
                foreach(var b in Occupancy.Active)
                {
                    if(!b.Finished)continue;
                    float amount=Data(b).productionPerSecond*step;
                    if(b.kind==OutdoorKind.Farmland)b.produced+=StockFor(b.owner).Deposit(amount);
                    if(b.kind==OutdoorKind.LumberCamp){StockFor(b.owner).Lumber(amount);b.produced+=amount;}
                }
                FinishWork(step);
                dt-=step;
            }
        }
        void FinishWork(float dt)
        {
            foreach(var b in Occupancy.Active)
            {
                if(!b.Working)continue;
                var d=Data(b);
                b.remaining=Mathf.Max(0,b.remaining-dt);
                if(b.remaining>0)continue;
                if(b.phase==BuildingPhase.Repairing)b.hp=d.maxHealth;
                else if(b.kind==OutdoorKind.Granary)StockFor(b.owner).Open(b,d.storageCapacity);
                b.phase=b.hp==d.maxHealth?BuildingPhase.Operating:BuildingPhase.Damaged;
            }
        }
    }
}
