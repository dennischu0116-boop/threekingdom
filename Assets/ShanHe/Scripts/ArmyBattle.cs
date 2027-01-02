using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ShanHe.ThreeD
{
    public sealed partial class ArmyControl : CombatManager.Arena
    {
        public CombatManager Combat=>current?.combat;
        public event Action<CombatEntry> CombatCue;
        string fallen;
        float deathUntil;
        const float Eye=2.4f;
        Vector3 CombatCenter(string id)=>Entity(id).transform.position-Lift;
        Vector3 CombatManager.Arena.Center(string id)=>CombatCenter(id);

        bool CombatManager.Arena.Clear(Vector3 a,Vector3 b,bool shot)=>Sight(a,b,shot);
        bool Sight(Vector3 a,Vector3 b,bool shot)
        {
            Vector3 lift=Vector3.up*Eye;
            if(Physics.Linecast(a+lift,b+lift,~0,QueryTriggerInteraction.Ignore))return false;
            int n=Mathf.CeilToInt(Vector3.Distance(a,b));
            var source=SliceSettings.HexAt(a);
            var destination=SliceSettings.HexAt(b);
            for(int i=1;i<n;i++)
            {
                var v=Vector3.Lerp(a,b,(float)i/n);
                var h=SliceSettings.HexAt(v);
                var cell=Territory.At(h);
                if(cell!=null&&cell.HasBuilding&&h!=source&&h!=destination)return false;
                for(int j=0;j<2;j++)
                    if(profile.reservedXZ[j].Contains(new Vector2(v.x,v.z)))return false;
                float height=land.Height(v);
                if(height>=v.y+Eye)return false;
                if(!shot&&(height<=SliceSettings.WaterLevel||cell==null||
                    (cell.Terrain&(Land.Steep|Land.River))!=0))
                {
                    Floor(v,DeckAt(v),out bool bridge);
                    if(!bridge)return false;
                }
            }
            return true;
        }

        sealed class Pulse
        {
            public float attack,hit;
            public Vector3 direction;
            public bool flashing;
            public Transform arrow;
            public string victim;
            public Vector3 start,end;
        }
        readonly Dictionary<string,Pulse> effects=new Dictionary<string,Pulse>();
        GameObject projectile;
        Transform Arrow()
        {
            if(!projectile)projectile=Resources.Load<GameObject>("ArmyUnits/Projectile");
            var obj=projectile?Object.Instantiate(projectile):GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.transform.SetParent(map.transform,false);
            if(!projectile)obj.transform.localScale=new Vector3(.09f,.09f,1.6f);
            foreach(var c in obj.GetComponentsInChildren<Collider>())c.enabled=false;
            return obj.transform;
        }

        void CombatManager.Arena.Notify(CombatEntry e)
        {
            string id=e.actor;
            if(e.kind==CombatEvent.End){combatEnded.Add(id);combatEnded.Add(e.target);}
            if(e.kind==CombatEvent.Destroyed)
            {
                var a=(Local.GetArmy(id)??current.opponent.GetArmy(id)).Value;
                fallen=(a.PlayerID==profile.playerId?"我軍 ":"敵軍 ")+a.ArmyName+" 已消滅";
                deathUntil=Time.time+3;
                if(ranks.TryGetValue(id,out var r))r.root.gameObject.SetActive(false);
                Finish(id);
            }
            if(e.kind==CombatEvent.Attack||e.kind==CombatEvent.Loss)
            {
                if(!effects.TryGetValue(id,out var fx))effects[id]=fx=new Pulse();
                if(e.kind==CombatEvent.Loss)fx.hit=.26f;
                else
                {
                    fx.attack=.26f;
                    fx.direction=(CombatCenter(e.target)-CombatCenter(id)).normalized;
                    if(e.shot)
                    {
                        fx.victim=e.target;
                        fx.start=CombatCenter(id)+Vector3.up*Eye;
                        fx.end=CombatCenter(e.target)+Vector3.up*Eye;
                        if(!fx.arrow)fx.arrow=Arrow();
                        fx.arrow.gameObject.SetActive(true);
                        fx.arrow.rotation=Quaternion.LookRotation(fx.direction);
                    }
                }
            }
            CombatCue?.Invoke(e);
        }

        void RemoveEffect(string id)
        {
            if(effects.Remove(id,out var fx)&&fx.arrow)Object.Destroy(fx.arrow.gameObject);
        }

        readonly MaterialPropertyBlock flash=new MaterialPropertyBlock();
        void Fight(float dt)
        {
            Combat.Advance(dt,Local,current.opponent,this);
            Sync();
            TrackTargets();
            Claims(dt);
            foreach(var pair in effects)
            {
                var fx=pair.Value;
                if(!ranks.TryGetValue(pair.Key,out var r))continue;
                float strike=Mathf.Sin(Mathf.PI*fx.attack/.26f);
                float recoil=Mathf.Sin(Mathf.PI*fx.hit/.26f);
                r.root.position=r.center+fx.direction*(.28f*strike)-r.root.forward*(.18f*recoil);
                r.root.localScale=Vector3.one*(1+.045f*recoil);
                if(fx.flashing!=(fx.hit>.14f))
                {
                    fx.flashing=fx.hit>.14f;
                    flash.SetColor("_Color",new Color(2,.42f,.33f));
                    for(int i=0;i<r.figures.Length;i++)
                    {
                        var body=r.figures[i]?.body;
                        if(body)body.GetComponent<Renderer>().SetPropertyBlock(fx.flashing?flash:null);
                    }
                }
                if(fx.arrow&&fx.arrow.gameObject.activeSelf)
                {
                    if(!Entity(fx.victim)||fx.attack<=0)fx.arrow.gameObject.SetActive(false);
                    else fx.arrow.position=Vector3.Lerp(fx.start,fx.end,1-fx.attack/.26f);
                }
                fx.hit=Mathf.Max(0,fx.hit-dt);
                fx.attack=Mathf.Max(0,fx.attack-dt);
            }
        }

        string BattleInfo()
        {
            int loss=selected.Sum(id=>Combat.Losses(id));
            var names=selected.Select(id=>Combat.Target(id)??Combat.Priority(id)).Where(id=>id!=null)
                .Select(id=>current.opponent.GetArmy(id)?.ArmyName).Distinct().ToArray();
            if(names.Length==0&&loss==0)return null;
            return (names.Length>0?"攻擊 "+string.Join("、",names):"受擊")+"  −"+loss;
        }
    }
}
