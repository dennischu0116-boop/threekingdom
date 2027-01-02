using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ShanHe.ThreeD
{
    // Only match data survives a scene reload. No scene references in the session.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed partial class ArmyControl
    {
        sealed class Session
        {
            public ArmyManager local, opponent;
            public readonly CombatManager combat=new CombatManager();
            public readonly Dictionary<string,Vector2Int> tracked=new Dictionary<string,Vector2Int>();
            public readonly Dictionary<Vector2Int,Vector3> posts=new Dictionary<Vector2Int,Vector3>();
            public long issued;
            public readonly HashSet<string> group=new HashSet<string>();
            public readonly Dictionary<string,March> paths=new Dictionary<string,March>();
            public readonly Dictionary<string,Vector2Int> orders = new Dictionary<string,Vector2Int>();
        }
        static Session current;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetMatch() => current = null;

        readonly MapInteraction map;
        readonly PlacementProfile profile;
        readonly RiverPassTerrain land;
        readonly Camera camera;
        readonly Dictionary<string,GameObject> entities = new Dictionary<string,GameObject>();
        readonly HashSet<string> selected = new HashSet<string>();
        int localRevision=-1, otherRevision=-1;
        string notice;
        public bool Drafting => current == null;
        internal ArmyManager Local => current?.local;
        public int SelectionCount => selected.Count;
        public int Count => entities.Count;
        public GameObject Entity(string id) => entities.TryGetValue(id,out var obj) ? obj : null;
        public Vector2Int? Target(string id) => current!=null && current.orders.TryGetValue(id,out var h)
            ? h : (Vector2Int?)null;

        public ArmyControl(MapInteraction map, PlacementProfile profile)
        {
            this.map=map;
            this.profile=profile;
            camera=map.strategyCamera.GetComponent<Camera>();
            land=new RiverPassTerrain(profile,map.terrain);
            InitNavigation();
            Territory.OwnerChanged+=OwnershipChanged;
            map.Placement.Manager.HasArmy=Occupied;
            Sync();
        }

        static IEnumerable<ArmyData> Active(Session s) =>
            s.local.GetPlayerArmies().Concat(s.opponent.GetPlayerArmies());

        bool Occupied(Vector2Int h) => Taken(h);

        Vector3 Ground(Vector2Int h)
        {
            var p=SliceSettings.HexCenter(h.x,h.y);
            p.y=land.Height(p);
            return p;
        }

        bool Clear(Vector2Int h)
        {
            var cell=map.Placement.Territory.At(h);
            if(cell==null || cell.HasBuilding || cell.Terrain==Land.None ||
                (cell.Terrain & (Land.River|Land.Steep))!=0 || land.At(h).reserved ||
                map.Placement.Manager.Bridges.Blocks(h)) return false;
            var p=Ground(h);
            if(!RiverPassTerrain.Tile(map.terrain,p))return false;
            foreach(var collider in Physics.OverlapBox(p+Vector3.up*3, new Vector3(2,3,2),
                Quaternion.identity,~0,QueryTriggerInteraction.Ignore))
                if(!(collider is TerrainCollider))return false;
            return true;
        }

        // RiverPass Local reserves the first two rectangles for the two city platforms.
        Vector2Int[] Sites(int side, int faction, int count)
        {
            var home=profile.reservedXZ[side].center;
            return map.Placement.Territory.Cells.Where(c=>c.Owner==faction).Select(c=>c.Coordinate)
                .OrderBy(h=>{var p=Ground(h);return (new Vector2(p.x,p.z)-home).sqrMagnitude;})
                .ThenBy(h=>h.x).ThenBy(h=>h.y)
                .Where(h=>!Occupied(h)&&Clear(h)).Take(count).ToArray();
        }

        public string Deploy(int[] wei, int[] shu)
        {
            if(!Drafting)return "本局已部署";
            if(profile.reservedXZ.Length<2 || profile.playerId!=1)return "缺少雙方出生配置";
            Physics.SyncTransforms();
            var match=new ArmyMatch();
            var draft=new Session();
            var error=match.Register(profile.playerId,1,wei,out draft.local)
                ?? match.Register(2,2,shu,out draft.opponent);
            if(error!=null)return error;
            for(int i=0;i<2;i++)
            {
                var generals=i==0?wei:shu;
                var owner=i==0?draft.local:draft.opponent;
                var sites=Sites(i,i+1,2);
                if(sites.Length!=2)return "主城周圍沒有兩格合法部署點";
                error=owner.AssignGeneral(0,generals[0])??owner.AssignGeneral(1,generals[1])
                    ??owner.StartDeployment(sites[0],sites[1]);
                if(error!=null)return error;
            }
            current=draft;
            Sync();
            if(Count!=4)
            {
                current=null;
                foreach(var obj in entities.Values)Object.Destroy(obj);
                entities.Clear();
                localRevision=otherRevision=-1;
                return "部署失敗";
            }
            var pair=Local.GetPlayerArmies();
            map.strategyCamera.focus=(Ground(pair[0].Position)+Ground(pair[1].Position))/2;
            map.strategyCamera.distance=220;
            return null;
        }

        // The recruitment service must authorize payment and completion before calling.
        internal string CompleteRecruitment(int player,int general,UnitComposition units,out string id)
        {
            id=null;
            if(Drafting || (player!=profile.playerId && player!=2))return "未知玩家";
            bool own=player==profile.playerId;
            var manager=own?Local:current.opponent;
            if(!manager.Reserves().Contains(general) || units.Total<=0)return "預備武將或兵力無效";
            if(Active(current).Any(a=>!Entity(a.ArmyID)||!Stand(a.Position)))return "現有部署無效";
            var sites=Sites(own?0:1,GeneralRoster.Faction(general),1);
            if(sites.Length==0)return "沒有合法部署點";
            string error=manager.CreateArmy(general,GeneralRoster.Name(general),units,sites[0],out id);
            if(error==null)Sync();
            return error;
        }

        public void Sync()
        {
            if(Drafting || (localRevision==Local.Revision && otherRevision==current.opponent.Revision
                && entities.Values.All(o=>o)))return;
            var all=Active(current).ToArray();
            var cells=new HashSet<Vector2Int>();
            var ids=new HashSet<string>();
            foreach(var a in all)
                if(!ids.Add(a.ArmyID)|| !cells.Add(a.Position)|| !Stand(a.Position,current.posts.ContainsKey(a.Position)))
                {
                    notice="軍團座標重疊或不可部署";
                    return;
                }
            foreach(var id in entities.Keys.Where(id=>!ids.Contains(id)).ToArray())
            {
                Object.Destroy(entities[id]);
                entities.Remove(id);
                Territory.Leave(id);
                ClearAttack(id);
                Unbind(id);
                selected.Remove(id);
                Finish(id);
                if(lines.Remove(id,out var oldLine))Object.Destroy(oldLine.gameObject);
            }
            foreach(var a in all)
            {
                if(a.ArmyState!=ArmyState.Moving&&!current.combat.Engaged(a.ArmyID))current.orders.Remove(a.ArmyID);
                if(!Entity(a.ArmyID))
                {
                    var obj=GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    obj.GetComponent<Collider>().enabled=false;
                    obj.name="Army Proxy "+a.ArmyID;
                    obj.transform.SetParent(map.transform,true);
                    obj.transform.localScale=new Vector3(3,2.5f,3);
                    var tint=new MaterialPropertyBlock();
                    tint.SetColor("_Color",a.PlayerID==profile.playerId?new Color(.14f,.63f,1):new Color(.93f,.29f,.17f));
                    obj.GetComponent<Renderer>().SetPropertyBlock(tint);
                    entities[a.ArmyID]=obj;
                }
                Bind(a);
                if(current.paths.TryGetValue(a.ArmyID,out var march))
                {
                    if(march.Here==a.Position && (march.paused || a.ArmyState==ArmyState.Moving || current.combat.Engaged(a.ArmyID)))
                    {
                        if(!lines.ContainsKey(a.ArmyID))Trace(a.ArmyID,march);
                        ShowMarch(a.ArmyID,march);
                        continue;
                    }
                    Finish(a.ArmyID);
                }
                Entity(a.ArmyID).transform.position=Node(a.Position)+Lift;
            }
            localRevision=Local.Revision;
            otherRevision=current.opponent.Revision;
            UpdateRanks(0);
        }

        public void Deselect() {selected.Clear();notice=confirm=null;}
        public bool SelectArmy(string id,bool additive=false)
        {
            if(Drafting || id==null || !Entity(id) || !Local.GetArmy(id).HasValue)return false;
            if(!additive)Deselect();
            if(!selected.Add(id)&&additive)selected.Remove(id);
            return true;
        }

        public void SelectBox(Rect pixels,bool additive)
        {
            if(Drafting)return;
            if(!additive)Deselect();
            foreach(var a in Local.GetPlayerArmies())
            {
                var point=camera.WorldToScreenPoint(Entity(a.ArmyID).transform.position);
                if(point.z>0 && pixels.Contains(point))selected.Add(a.ArmyID);
            }
        }

        void Focus(ArmyData a)
        {
            map.strategyCamera.focus=Ground(a.Position);
            map.strategyCamera.distance=130;
        }
    }
}
