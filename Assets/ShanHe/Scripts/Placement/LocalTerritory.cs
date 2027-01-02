using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShanHe.ThreeD
{
    [Serializable]
    public sealed class TerritoryFaction
    {
        [Min(1)] public int id;
        public string title;
        public Color color;
        public Vector2Int[] initialCells=Array.Empty<Vector2Int>();
    }

    [Serializable]
    public sealed class TerritoryRules
    {
        [Min(.01f)] public float captureSeconds=10;
        [Min(.01f)] public float neutralSeconds=3;
        [Min(1)] public int minimumTroops=500;
        [Min(0)] public int pointsPerCell=1;
        public Land blocked=Land.River|Land.Steep;
        [Range(0,.3f)] public float fillOpacity=.075f;
        public TerritoryFaction[] factions={
            new TerritoryFaction{id=1,title="魏",color=new Color(.22f,.42f,1)},
            new TerritoryFaction{id=2,title="蜀",color=new Color(.24f,.76f,.39f)},
            new TerritoryFaction{id=3,title="吳",color=new Color(.95f,.27f,.18f)},
            new TerritoryFaction{id=4,title="第四陣營",color=new Color(.69f,.43f,.92f)}
        };
    }

    public sealed class TerritoryCell
    {
        public readonly Vector2Int Coordinate;
        public readonly Land Terrain;
        public int Owner {get;internal set;}
        public int Claimant {get;internal set;}
        public float Progress {get;internal set;}
        internal double Elapsed;
        public float Remaining {get;internal set;}
        public bool Paused {get;internal set;}
        public BuildingRecord Building=>occupancy.At(Coordinate);
        public bool HasBuilding=>Building!=null;
        public int BuildingHealth=>Building?.hp??0;
        readonly BuildingOccupancy occupancy;
        internal TerritoryCell(Vector2Int cell,Land terrain,BuildingOccupancy occupancy)
        {Coordinate=cell;Terrain=terrain;this.occupancy=occupancy;}
        internal void Reset()
        {Claimant=0;Elapsed=0;Progress=0;Remaining=0;Paused=false;}
    }

    // IDs are faction IDs. Zero means neutral. Runtime ownership never writes to the asset.
    public sealed class LocalTerritory : IHexTerritory
    {
        struct Presence
        {
            public int faction,troops;
            public Vector2Int cell;
            public bool retreating,fighting;
        }

        readonly Dictionary<Vector2Int,TerritoryCell> cells=new Dictionary<Vector2Int,TerritoryCell>();
        readonly Dictionary<int,int> counts=new Dictionary<int,int>();
        readonly Dictionary<string,Presence> units=new Dictionary<string,Presence>();
        readonly Dictionary<Vector2Int,List<string>> present=new Dictionary<Vector2Int,List<string>>();
        readonly HashSet<Vector2Int> protectedCells=new HashSet<Vector2Int>();
        public readonly TerritoryRules Rules;
        public readonly BuildingOccupancy Occupancy=new BuildingOccupancy();
        public IEnumerable<TerritoryCell> Cells=>cells.Values;
        public IEnumerable<Vector2Int> Coordinates=>cells.Keys;
        public event Action<TerritoryCell> OwnerChanged;

        public LocalTerritory(PlacementProfile profile,IHexTerrain terrain=null)
        {
            Rules=profile.ownership;
            foreach(var faction in Rules.factions)
            {
                if(faction.id<=0||counts.ContainsKey(faction.id))throw new ArgumentException("Faction IDs must be positive and unique");
                counts.Add(faction.id,0);
            }
            // Enclose all terrain tiles, then let the sampled footprint decide inclusion.
            var box=new Bounds(new Vector3(160,0,135),new Vector3(320,0,270));
            foreach(var tile in Terrain.activeTerrains)
            {
                box.Encapsulate(tile.transform.position);
                box.Encapsulate(tile.transform.position+tile.terrainData.size);
            }
            var nw=SliceSettings.HexAt(new Vector3(box.min.x,0,box.max.z));
            var se=SliceSettings.HexAt(new Vector3(box.max.x,0,box.min.z));
            for(int r=se.y-1;r<=nw.y+1;r++)for(int q=nw.x-1;q<=se.x+1;q++)
            {
                var h=new Vector2Int(q,r);
                var land=terrain==null?Land.None:terrain.At(h).land;
                if(terrain!=null&&land==Land.None)continue;
                cells.Add(h,new TerritoryCell(h,land,Occupancy));
                var center=SliceSettings.HexCenter(q,r);
                for(int i=0;i<Math.Min(2,profile.reservedXZ?.Length??0);i++)
                {
                    var city=profile.reservedXZ[i];
                    if(Mathf.Abs(center.x-city.center.x)<=city.width*.5f+2 &&
                        Mathf.Abs(center.z-city.center.y)<=city.height*.5f+2)protectedCells.Add(h);
                }
            }
            foreach(var cell in profile.territory)SetOwner(cell,profile.playerId);
            foreach(var faction in Rules.factions)
                foreach(var h in faction.initialCells)SetOwner(h,faction.id);
        }

        public TerritoryCell At(Vector2Int h)=>cells.TryGetValue(h,out var cell)?cell:null;
        public bool Owns(int player,Vector2Int h)=>player>0&&At(h)?.Owner==player;
        public int Score(int faction)=>counts.TryGetValue(faction,out var count)?count*Rules.pointsPerCell:0;
        public string Name(int id)
        {
            foreach(var team in Rules.factions)if(team.id==id)return team.title;
            return "中立";
        }
        public bool Capturable(TerritoryCell cell)=>cell!=null&&!protectedCells.Contains(cell.Coordinate)&&cell.Terrain!=Land.None&&(cell.Terrain&Rules.blocked)==0;

        // Existing setup/test entry point. Gameplay reports presence instead of forcing ownership.
        public void SetOwner(Vector2Int h,int owner)
        {
            var cell=At(h);
            if(cell==null||cell.Owner==owner||owner!=0&&!counts.ContainsKey(owner))return;
            if(cell.Owner!=0)counts[cell.Owner]--;
            if(owner!=0)counts[owner]++;
            cell.Owner=owner;cell.Reset();
            OwnerChanged?.Invoke(cell);
        }

        // Call on each traversed cell and on strength, retreat or combat changes.
        public void Report(string id,int faction,Vector2Int h,int troops,bool retreating=false,bool fighting=false)
        {
            if(string.IsNullOrWhiteSpace(id))throw new ArgumentException("Army ID required");
            if(!cells.ContainsKey(h)||!counts.ContainsKey(faction)){Leave(id);return;}
            if(units.TryGetValue(id,out var old)&&old.cell!=h)Leave(id);
            if(!present.TryGetValue(h,out var list))present.Add(h,list=new List<string>());
            if(!units.ContainsKey(id))list.Add(id);
            units[id]=new Presence{cell=h,faction=faction,troops=troops,retreating=retreating,fighting=fighting};
            Evaluate(cells[h],list,0);
        }

        public void Leave(string id)
        {
            if(!units.Remove(id,out var unit))return;
            var list=present[unit.cell];list.Remove(id);
            if(list.Count==0)present.Remove(unit.cell);
            Evaluate(cells[unit.cell],list,0);
        }

        public void Tick(float seconds)
        {
            if(seconds<=0)return;
            foreach(var pair in present)Evaluate(cells[pair.Key],pair.Value,seconds);
        }

        void Evaluate(TerritoryCell cell,List<string> list,float seconds)
        {
            if(!Capturable(cell)){cell.Reset();return;}
            int claimant=0;
            bool fighting=false;
            foreach(var id in list)
            {
                var u=units[id];
                fighting|=u.fighting;
                if(u.retreating||u.troops<Rules.minimumTroops||u.faction==cell.Owner)continue;
                if(claimant!=0&&claimant!=u.faction)fighting=true;
                if(claimant==0||u.faction==cell.Claimant)claimant=u.faction;
            }
            if(claimant==0){cell.Reset();return;}
            if(claimant!=cell.Claimant){cell.Reset();cell.Claimant=claimant;}
            if(cell.Progress==0)cell.Remaining=cell.Owner==0?Rules.neutralSeconds:Rules.captureSeconds;
            cell.Paused=fighting;
            if(fighting)return;
            float duration=Mathf.Max(.01f,cell.Owner==0?Rules.neutralSeconds:Rules.captureSeconds);
            cell.Elapsed+=seconds;
            cell.Remaining=Mathf.Max(0,duration-(float)cell.Elapsed);
            cell.Progress=(float)Math.Min(100d,100d*cell.Elapsed/duration);
            if(cell.Elapsed+1e-6<duration)return;
            SetOwner(cell.Coordinate,claimant);
        }
    }
}
