using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Hex=UnityEngine.Vector2Int;

namespace ShanHe.ThreeD
{
    public sealed partial class ArmyControl
    {
        readonly ArmyFigures models=new ArmyFigures();
        readonly Dictionary<string,Rank> ranks=new Dictionary<string,Rank>();
        readonly Dictionary<Hex,MeshCollider[]> floors=new Dictionary<Hex,MeshCollider[]>();
        readonly Dictionary<Hex,float> widths=new Dictionary<Hex,float>();
        readonly FormationSystem.Matching matching=new FormationSystem.Matching();
        readonly Collider[] nearby=new Collider[24];
        const int Max=FormationSystem.Capacity;
        const float ChangeSeconds=.78f;
        static readonly string[] Shapes={"—","橫列","縱列","方陣","疏列"};

        sealed class Rank
        {
            public Transform root;
            public UnitType type;
            public readonly ArmyFigures.Figure[] figures=new ArmyFigures.Figure[Max];
            public readonly Vector2[] from=new Vector2[Max],to=new Vector2[Max],slots=new Vector2[Max],temp=new Vector2[Max];
            public int count, strength, builds;
            public Vector3 center;
            public float blend=1,clock,extent,clearance;
            public FormationPlan layout;
            public Hex? deck;
            public bool walking,turning;
        }

        string FormationHeader()
        {
            return "軍團 · "+string.Join("／",selected.Select(id=>Types[(int)GeneralRoster.Unit(Local.GetArmy(id).Value.GeneralID)]).Distinct())+" · 代理";
        }

        string FormationStatus()
        {
            var info=selected.Select(id=>Local.GetArmy(id).Value.Layout).ToArray();
            string actual=info.All(x=>x.active==info[0].active)?Shapes[(int)info[0].active]:"混合";
            string chosen=info.All(x=>x.battle==info[0].battle)?Shapes[(int)info[0].battle]:"混合";
            string mode=info.Any(x=>x.narrow)?"縮列":info.Any(x=>x.marching)?"行軍":"部署";
            return $"{mode} {actual} · 戰陣 {chosen} · "+(info.Any(x=>x.adjusting)?"調整中":"就位");
        }

        public void ReleaseModels(){Territory.OwnerChanged-=OwnershipChanged;models.Dispose();}

        void Unbind(string id)
        {
            if(ranks.Remove(id,out var rank))UnityEngine.Object.Destroy(rank.root.gameObject);
            RemoveEffect(id);
            current.group.Remove(id);
            if(current.group.Count<2)current.group.Clear();
        }

        void Bind(ArmyData a)
        {
            Entity(a.ArmyID).GetComponent<Renderer>().enabled=false;
            if(ranks.TryGetValue(a.ArmyID,out var previous))
            {
                if(previous.type==GeneralRoster.Unit(a.GeneralID))return;
                UnityEngine.Object.Destroy(previous.root.gameObject);
            }
            var root=new GameObject("Ranks "+a.ArmyID).transform;
            root.SetParent(map.transform,false);
            ranks[a.ArmyID]=new Rank{root=root,type=GeneralRoster.Unit(a.GeneralID)};
        }

        public bool ChooseFormation(Formation shape)
        {
            if(Drafting||selected.Count==0||(int)shape<1||(int)shape>4)return false;
            foreach(var id in selected)
                if(!Local.GetArmy(id).HasValue||Local.GetArmy(id).Value.ArmyState==ArmyState.Disbanded)return false;
            foreach(var id in selected)
            {
                var p=Local.GetArmy(id).Value.Layout;
                p.battle=shape;
                if(!p.marching&&!p.narrow)p.active=shape;
                Local.SetFormation(id,p);
            }
            UpdateRanks(0);
            return true;
        }

        public bool GroupSelection()
        {
            if(selected.Count<2||selected.Count>ArmyManager.Limit)return false;
            current.group.Clear();
            current.group.UnionWith(selected);
            return true;
        }
        public void SelectGroup()
        {
            if(current.group.Count<2)return;
            Deselect();
            selected.UnionWith(current.group);
        }
        public void Ungroup()=>current.group.Clear();

        // Same logical roster as ArmyManager. One addressable position for every soldier
        // inside its representative's footprint, even when detailed meshes are culled.
        public Vector3 SoldierPosition(string id,int soldier)
        {
            var r=ranks[id];
            if(soldier<0||soldier>=r.strength)throw new ArgumentOutOfRangeException(nameof(soldier));
            int i=soldier*r.count/r.strength;
            int first=(i*r.strength+r.count-1)/r.count;
            int end=((i+1)*r.strength+r.count-1)/r.count;
            int cols=Mathf.CeilToInt(Mathf.Sqrt(end-first));
            int j=soldier-first;
            float pitch=FormationSystem.Radius(r.type)/cols;
            var offset=new Vector3(j%cols-(cols-1)*.5f,0,(Mathf.CeilToInt((end-first)/(float)cols)-1)*.5f-j/cols);
            return r.figures[i].root.TransformPoint(offset*pitch);
        }

        void Arrange(Rank r,FormationPlan p,int strength,bool friendly)
        {
            int n=FormationSystem.Figures(strength);
            r.strength=strength;
            if(n==r.count&&p.active==r.layout.active&&p.narrow==r.layout.narrow&&
               p.spacing==r.layout.spacing&&p.lineColumns==r.layout.lineColumns&&
               p.looseColumns==r.layout.looseColumns&&p.marchColumns==r.layout.marchColumns)return;
            // Finish the current permutation before starting another to preserve separation.
            if(r.blend<1&&r.count==n)return;
            FormationSystem.Layout(r.temp,n,r.type,p);
            r.builds++;
            if(n!=r.count)
            {
                for(int i=0;i<Math.Max(r.count,n);i++)
                {
                    if(r.figures[i]==null)r.figures[i]=models.Create(r.type,r.root,friendly);
                    r.figures[i].root.gameObject.SetActive(i<n);
                }
                r.count=n;
                Array.Copy(r.temp,r.to,n);
                Array.Copy(r.temp,r.from,n);
                r.blend=1;
            }
            else
            {
                Array.Copy(r.slots,r.from,n);
                matching.Assign(r.from,r.temp,r.to,n);
                r.blend=0;
            }
            r.layout=p;
        }

        // Look ahead from the entry ramp until the entire tail is clear.
        Hex? DeckAt(Vector3 center)
        {
            foreach(var pair in ports)
            {
                var start=pair.Value;var end=ports[banks[pair.Key]];
                if(start.x>end.x)continue;
                if(Mathf.Abs(center.z-start.z)<10 && center.x>=start.x-10 && center.x<=end.x+10)
                    return pair.Key;
            }
            return null;
        }

        float Floor(Vector3 point,Hex? deck,out bool hitDeck)
        {
            hitDeck=false;
            if(deck.HasValue)
            {
                var ray=new Ray(new Vector3(point.x,200,point.z),Vector3.down);
                float top=float.NegativeInfinity;
                foreach(var mesh in floors[deck.Value])
                    if(mesh.Raycast(ray,out var hit,240))top=Mathf.Max(top,hit.point.y);
                if(!float.IsNegativeInfinity(top)){hitDeck=true;return top;}
            }
            return land.Height(point);
        }

        float Clearance(ArmyData a,Vector3 center,Hex? deck)
        {
            if(deck.HasValue)return widths[deck.Value];
            float radius=7;
            int hits=Physics.OverlapSphereNonAlloc(center+Vector3.up,7,nearby,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<hits;i++)
            {
                var c=nearby[i];
                if(c is TerrainCollider || c is MeshCollider && c.bounds.size.y<.5f)continue;
                var closest=c.bounds.ClosestPoint(center);
                radius=Mathf.Min(radius,Vector2.Distance(new Vector2(center.x,center.z),new Vector2(closest.x,closest.z)));
            }
            var cell=Territory.At(a.Position);
            if(cell!=null&&(cell.Terrain&(Land.Forest|Land.ForestEdge))!=0)radius=Mathf.Min(radius,3);
            return 2*radius;
        }

        void UpdateRanks(float dt)
        {
            if(Drafting)return;
            foreach(var pair in ranks)
            {
                var id=pair.Key;
                var manager=Local.GetArmy(id).HasValue?Local:current.opponent;
                var a=manager.GetArmy(id).Value;
                var r=pair.Value;
                var anchor=Entity(id).transform;
                var center=anchor.position-Lift;
                bool shift=(r.center-center).sqrMagnitude>.000001f;
                bool active=current.paths.TryGetValue(id,out var m)&&!m.paused&&!current.combat.Engaged(id);
                if(shift||r.builds==0)r.deck=DeckAt(center);
                var p=a.Layout;
                float width=shift||r.builds==0?Clearance(a,center,r.deck):r.clearance;
                r.clearance=width;
                p.narrow=r.deck.HasValue||(active&&width<7);
                p.marching=active;
                p.active=active||p.narrow?Formation.Column:p.battle;
                float yaw=p.heading;
                string victim=current.combat.Target(id);
                bool aiming=victim!=null&&Entity(victim);
                if(active||aiming)
                {
                    var direction=aiming?Entity(victim).transform.position-anchor.position:Node(m.Next)-Node(m.Here);
                    if(!aiming&&m.returning)direction=-direction;
                    yaw=Mathf.Repeat(Mathf.MoveTowardsAngle(yaw,Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg,
                        (r.type==UnitType.Cavalry?80:130)*dt),360);
                }
                r.turning=Mathf.Abs(Mathf.DeltaAngle(yaw,p.heading))>.001f;
                r.walking=active&&shift;
                bool rebuild=r.strength!=a.SoldierCount||r.builds==0;
                int old=r.builds;
                Arrange(r,p,a.SoldierCount,manager==Local);
                float prior=r.blend;
                r.blend=Mathf.Min(1,r.blend+dt/ChangeSeconds);
                p.heading=yaw;
                p.adjusting=r.blend<1||p.active!=r.layout.active||p.narrow!=r.layout.narrow||r.turning;
                if(p.heading!=a.Layout.heading || p.active!=a.Layout.active || p.adjusting!=a.Layout.adjusting || p.narrow!=a.Layout.narrow || p.marching!=a.Layout.marching)manager.SetFormation(id,p);
                bool update=rebuild||r.builds!=old||shift||r.turning||prior!=r.blend;
                r.center=center;
                r.clock+=dt*(r.type==UnitType.Cavalry?12:9);
                if(update)
                {
                    r.root.SetPositionAndRotation(center,Quaternion.Euler(0,yaw,0));
                    r.extent=0;
                }
                for(int i=0;i<r.count;i++)
                {
                    var f=r.figures[i];
                    if(update)
                    {
                        var v=r.slots[i]=Vector2.Lerp(r.from[i],r.to[i],Mathf.SmoothStep(0,1,r.blend));
                        var pos=r.root.TransformPoint(new Vector3(v.x,0,v.y));
                        pos.y=Floor(pos,r.deck,out _)+.012f;
                        f.root.position=pos;
                        r.extent=Mathf.Max(r.extent,v.magnitude+FormationSystem.Radius(r.type));
                    }
                    f.Pose(r.clock+i*2.4f,r.walking,r.turning,p.adjusting);
                }
            }
        }
    }
}
