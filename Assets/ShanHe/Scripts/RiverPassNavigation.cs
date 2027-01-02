using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Hex=UnityEngine.Vector2Int;

namespace ShanHe.ThreeD
{
    public sealed partial class ArmyControl
    {
        HexPathfinder finder;
        LocalTerritory Territory=>map.Placement.Territory;
        readonly Dictionary<Hex,Hex> banks=new Dictionary<Hex,Hex>();
        readonly Dictionary<Hex,Vector3> ports=new Dictionary<Hex,Vector3>();
        readonly Dictionary<(Hex,Hex),Vector3[]> decks=new Dictionary<(Hex,Hex),Vector3[]>();
        readonly Dictionary<(Hex,Hex),bool> dry=new Dictionary<(Hex,Hex),bool>();
        readonly HashSet<Hex> closures=new HashSet<Hex>();
        static readonly Vector3 Lift=Vector3.up*2.5f;

        void InitNavigation()
        {
            finder=new HexPathfinder(Territory.Coordinates,Edge);
            var meshes=Object.FindObjectsByType<MeshCollider>();
            foreach(var link in profile.fixedCrossings)
            {
                var a=link.west;
                var b=link.east;
                banks.Add(a,b);banks.Add(b,a);
                var p=Ground(a);
                var q=Ground(b);
                // Local's fixed bridge reservations describe the deck centre line, not the bank hex Z.
                var deck=profile.reservedXZ.Skip(3).First(r=>r.xMin<(p.x+q.x)/2 && r.xMax>(p.x+q.x)/2 &&
                    Mathf.Abs(r.center.y-p.z)<SliceSettings.HexRadius);
                p.z=q.z=deck.center.y;
                var colliders=meshes.Where(m=>m.enabled && m.bounds.size.x>=5 &&
                    Mathf.Abs(m.bounds.center.z-p.z)<.2f && m.bounds.max.x>p.x && m.bounds.min.x<q.x).ToArray();
                var points=new Vector3[Mathf.CeilToInt(q.x-p.x)*2+1];
                bool continuous=true;
                for(int i=0;i<points.Length;i++)
                {
                    var v=Vector3.Lerp(p,q,i/(points.Length-1f));
                    var ray=new Ray(new Vector3(v.x,200,v.z),Vector3.down);
                    float y=float.NegativeInfinity;
                    foreach(var m in colliders)
                        if(m.Raycast(ray,out var hit,240))y=Mathf.Max(y,hit.point.y);
                    if(float.IsNegativeInfinity(y))
                    {
                        y=land.Height(v);
                        if(deck.Contains(new Vector2(v.x,v.z))||y<=SliceSettings.WaterLevel)continuous=false;
                    }
                    v.y=y;
                    points[i]=v;
                    if(i>0&&Mathf.Abs(v.y-points[i-1].y)>.55f)continuous=false;
                }
                if(!continuous){Debug.LogWarning("No continuous deck for "+a+" "+b);continue;}
                ports[a]=points[0];ports[b]=points[points.Length-1];
                floors[a]=colliders;
                widths[a]=colliders.Min(c=>c.bounds.size.z);
                decks[(a,b)]=points;decks[(b,a)]=points.Reverse().ToArray();
                finder.Link(a,b);
            }
            foreach(var bridge in map.Placement.Bridges.Records)
                if(bridge.Passable)finder.Link(bridge.span.start,bridge.span.end);
            map.Placement.Bridges.Opened+=b=>finder.Link(b.span.start,b.span.end);
        }

        // Temporary navigation closures never edit territory or terrain.
        public void SetBlocked(Hex h,bool blocked)
        {
            if(blocked)closures.Add(h);else closures.Remove(h);
        }

        Vector3 Node(Hex h)
        {
            if(current!=null&&current.posts.TryGetValue(h,out var post)&&Territory.At(h)?.HasBuilding==true)return post;
            return ports.TryGetValue(h,out var p)?p:Ground(h);
        }

        bool Stand(Hex h)=>Stand(h,false);
        bool Stand(Hex h,bool receiving)
        {
            var c=Territory.At(h);
            if(c==null || (!receiving&&c.HasBuilding) || float.IsInfinity(MarchRules.Cost(c.Terrain)))return false;
            var p=Node(h);
            for(int i=0;i<3;i++)
            {
                var r=profile.reservedXZ[i];
                if(p.x>=r.xMin-2 && p.x<=r.xMax+2 && p.z>=r.yMin-2 && p.z<=r.yMax+2)return false;
            }
            return p.y>SliceSettings.WaterLevel;
        }

        bool Allowed(Hex h,int faction)
        {
            if(closures.Contains(h)||!Stand(h))return false;
            var c=Territory.At(h);
            return c.Owner==0||c.Owner==faction;
        }

        bool Dry(Hex a,Hex b)
        {
            if(dry.TryGetValue((a,b),out var value))return value;
            var p=Node(a);var q=Node(b);
            value=true;
            for(int i=1;i<24;i++)
            {
                var v=Vector3.Lerp(p,q,i/24f);
                if(land.Height(v)<=SliceSettings.WaterLevel){value=false;break;}
                for(int j=0;j<3;j++)
                {
                    var r=profile.reservedXZ[j];
                    if(v.x>=r.xMin-2&&v.x<=r.xMax+2&&v.z>=r.yMin-2&&v.z<=r.yMax+2)value=false;
                }
            }
            dry[(a,b)]=dry[(b,a)]=value;
            return value;
        }

        float Edge(Hex a,Hex b)
        {
            int distance=HexPathfinder.Distance(a,b);
            if(distance==1)return Dry(a,b)?MarchRules.Cost(Territory.At(b).Terrain):float.PositiveInfinity;
            if(decks.ContainsKey((a,b)))return Mathf.Max(distance,a.y==profile.fixedCrossings[0].west.y?
                MarchRules.North:MarchRules.South);
            foreach(var link in map.Placement.Bridges.Records)
                if(link.Passable && ((link.span.start==a&&link.span.end==b)||(link.span.start==b&&link.span.end==a)))
                    return Mathf.Max(distance,MarchRules.North);
            return float.PositiveInfinity;
        }

        Vector3 Surface(Hex a,Hex b,float t)
        {
            if(decks.TryGetValue((a,b),out var points))
            {
                float f=t*(points.Length-1);
                int i=Mathf.Min((int)f,points.Length-2);
                return Vector3.Lerp(points[i],points[i+1],f-i);
            }
            var v=Vector3.Lerp(Node(a),Node(b),t);
            float y=land.Height(v);
            if(HexPathfinder.Distance(a,b)>1)return v;
            if(ports.ContainsKey(a)||ports.ContainsKey(b))
            {
                var ray=new Ray(new Vector3(v.x,200,v.z),Vector3.down);
                if(Physics.Raycast(ray,out var hit,240)&& hit.collider is MeshCollider && hit.point.y<y+4)
                    y=hit.point.y;
            }
            v.y=y;
            return v;
        }
    }
}
