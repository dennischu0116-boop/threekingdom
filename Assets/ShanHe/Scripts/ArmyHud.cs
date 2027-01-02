using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ShanHe.ThreeD
{
    public sealed partial class ArmyControl
    {
        readonly List<int> picks=new List<int>();
        int[] firstSide;
        Vector2 start,rightStart;
        bool pressed,right,boxing,rotated;
        string confirm;
        static readonly string[] Types={"盾","槍","弓","騎"};
        static readonly string[] States={"待命","移動命令","交戰","撤退","佔領","防守","解散","支援"};

        public static Rect Box(Vector2 a,Vector2 b) =>
            Rect.MinMaxRect(Mathf.Min(a.x,b.x),Mathf.Min(a.y,b.y),Mathf.Max(a.x,b.x),Mathf.Max(a.y,b.y));

        string PickArmy(Vector2 pixel)
        {
            string nearest=null;
            float best=float.MaxValue;
            foreach(var pair in entities)
            {
                var p=camera.WorldToScreenPoint(pair.Value.transform.position);
                if(p.z<=0)continue;
                float s=map.strategyCamera.HudScale;
                var delta=pixel-(Vector2)p;
                if(delta.sqrMagnitude<best && (delta.magnitude<=17*s ||
                    (Mathf.Abs(delta.x)<46*s && delta.y>=14*s && delta.y<37*s)))
                { best=delta.sqrMagnitude;nearest=pair.Key; }
            }
            // The outside files can be well beyond the centre label when zoomed in.
            if(nearest==null)
                foreach(var pair in ranks)
                    for(int i=0;i<pair.Value.count;i++)
                    {
                        var p=camera.WorldToScreenPoint(pair.Value.figures[i].root.position+Vector3.up*.5f);
                        float d=((Vector2)p-pixel).sqrMagnitude;
                        if(p.z>0&&d<best&&d<144){best=d;nearest=pair.Key;}
                    }
            return nearest;
        }

        public bool Click(Vector2 pixel,bool additive)
        {
            var nearest=PickArmy(pixel);
            if(nearest!=null)
            {
                if(!SelectArmy(nearest,additive)&&!additive)Deselect();
                return true;
            }
            if(!additive)Deselect();
            return false;
        }

        string OrderAt(Vector2 pixel)
        {
            if(map.strategyCamera.OverUI(pixel))return "請避開介面";
            string target=PickArmy(pixel);
            if(target!=null&&current.opponent.GetArmy(target).HasValue)return IssueAttack(target);
            var ray=camera.ScreenPointToRay(pixel);
            float distance=float.PositiveInfinity;
            Vector3 point=default;
            foreach(var tile in Terrain.activeTerrains)
                if(tile.TryGetComponent<TerrainCollider>(out var c)&&c.Raycast(ray,out var hit,distance))
                {
                    distance=hit.distance;
                    point=hit.point;
                }
            return float.IsInfinity(distance)?"請指定地面":IssueMoveCommand(SliceSettings.HexAt(point));
        }

        public bool Pointer(bool blocked)
        {
            Sync();
            Advance(Time.deltaTime);
            if(!Drafting)
            {
#if UNITY_EDITOR
                if(profiling)ProfileFight(Time.deltaTime);
                else
#endif
                Fight(Time.deltaTime);
            }
            if(Drafting)return true;
            if(map.Placement.Placing)
            {
                pressed=boxing=right=false;
                Deselect();
                return false;
            }
            if(Input.GetKeyDown(KeyCode.Escape)){CancelCommand();Deselect();pressed=boxing=right=false;}
            Vector2 p=Input.mousePosition;
            if(Input.GetMouseButtonDown(0)){pressed=!blocked;start=p;boxing=false;}
            if(Input.GetMouseButtonDown(1)){right=!blocked && selected.Count>0;rightStart=p;rotated=false;}
            if(right && (rightStart-p).sqrMagnitude>25)rotated=true;
            if(pressed && (start-p).sqrMagnitude>25)boxing=true;
            if(Input.GetMouseButtonUp(1) && right)
            {
                right=false;
                if(!blocked&&!rotated)
                {
                    notice=OrderAt(p);
                }
            }
            if(!Input.GetMouseButtonUp(0))return false;
            bool select=pressed&&!blocked,drag=boxing;
            pressed=boxing=false;
            if(!select)return true;
            bool ctrl=Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl);
            if(drag){SelectBox(Box(start,p),ctrl);return true;}
            return Click(p,ctrl);
        }

        public string Summary()
        {
            if(Drafting)return "";
            var rows=Local.GetPlayerArmies().Where(a=>selected.Contains(a.ArmyID)).ToArray();
            if(rows.Length==0)return "";
            var a=rows[0];
            string title=rows.Length==1?a.ArmyName+" 軍":"已選 "+rows.Length+" 軍";
            string names=string.Join("、",rows.Select(x=>GeneralRoster.Name(x.GeneralID)));
            string state=string.Join("／",rows.Select(x=>States[(int)x.ArmyState]).Distinct());
            return $"{title} · {map.Placement.Territory.Name(a.FactionID)}\n指揮  {names}\n兵力  {rows.Sum(x=>x.SoldierCount):N0} / {rows.Length*ArmyManager.MaxSoldiers:N0}\n"+
                $"盾 {rows.Sum(x=>x.UnitComposition.shield)}    槍 {rows.Sum(x=>x.UnitComposition.spear)}\n"+
                $"弓 {rows.Sum(x=>x.UnitComposition.archer)}    騎 {rows.Sum(x=>x.UnitComposition.cavalry)}\n"+
                $"士氣 {rows.Average(x=>x.Morale):0.#}    糧食 {rows.Sum(x=>(long)x.Food)}\n{state}";
        }

        void Draft(float w,float h,Texture2D panel,GUIStyle label,GUIStyle button)
        {
            float x=(w-504)/2,y=(h-284)/2;
            GUI.DrawTexture(new Rect(x,y,504,284),panel);
            GUI.Label(new Rect(x+20,y+14,470,28),firstSide==null?"01  魏 · 玩家 A     選擇五將":"02  蜀 · 玩家 B     選擇五將",label);
            GUI.Label(new Rect(x+20,y+45,470,24),"前兩位出陣，各 1,500 人。四兵種須齊全。再按一次可移除。",label);
            for(int i=0;i<8;i++)
            {
                int g=(firstSide==null?1:9)+i;
                int index=picks.IndexOf(g);
                var rect=new Rect(x+20+i/2*117,y+80+i%2*42,111,36);
                var saved=GUI.backgroundColor;
                if(index>=0)GUI.backgroundColor=index<2?new Color(1,.78f,.34f):new Color(.35f,.8f,.7f);
                if(GUI.Button(rect,(index<0?"":(index+1)+" ")+Types[i/2]+" · "+GeneralRoster.Name(g),button))
                {
                    if(index>=0)picks.RemoveAt(index);
                    else if(picks.Count<5)picks.Add(g);
                    notice=null;
                }
                GUI.backgroundColor=saved;
            }
            GUI.Label(new Rect(x+20,y+174,470,28),notice??"本機部署  ·  代理模型  ·  不結算招募費用",label);
            if(GUI.Button(new Rect(x+20,y+218,148,38),"重新選擇",button)){firstSide=null;picks.Clear();notice=null;}
            if(GUI.Button(new Rect(x+180,y+218,304,38),firstSide==null?"確認魏軍，選擇蜀軍":"部署雙方軍團",button))
            {
                if(picks.Count!=5||picks.Select(GeneralRoster.Unit).Distinct().Count()!=4)
                    notice="請選擇五名武將並保留盾、槍、弓、騎";
                else if(firstSide==null){firstSide=picks.ToArray();picks.Clear();notice=null;}
                else notice=Deploy(firstSide,picks.ToArray());
            }
        }

        public void Draw(float scale,Texture2D panel,GUIStyle label,GUIStyle small)
        {
            float w=Screen.width/scale,h=Screen.height/scale;
            var button=new GUIStyle(GUI.skin.button){font=label.font,fontSize=13};
            if(Drafting){Draft(w,h,panel,label,button);return;}
            var tag=new GUIStyle(label){alignment=TextAnchor.MiddleCenter,fontSize=12};
            var saved=GUI.color;
            foreach(var a in Active(current))
            {
                var obj=Entity(a.ArmyID);
                if(!obj)continue;
                var p=camera.WorldToScreenPoint(obj.transform.position);
                if(p.z<=0)continue;
                float x=p.x/scale,y=h-p.y/scale;
                if(map.strategyCamera.OverUI(p))continue;
                bool own=a.PlayerID==profile.playerId;
                var r=new Rect(x-46,y-37,92,23);
                GUI.DrawTexture(r,panel);
                GUI.color=selected.Contains(a.ArmyID)?Color.yellow:own?Color.cyan:new Color(1,.57f,.5f);
                GUI.Label(r,(own?"我 ":"敵 ")+Types[(int)GeneralRoster.Unit(a.GeneralID)]+" "+a.ArmyName,tag);
                if(selected.Contains(a.ArmyID))GUI.Label(new Rect(x-16,y-13,32,28),"◎",tag);
                GUI.color=saved;
                var combat=current.combat;
                int loss=combat.Losses(a.ArmyID);
                if(loss>0||combat.Engaged(a.ArmyID))
                {
                    GUI.color=loss>0?new Color(1,.65f,.25f):Color.white;
                    GUI.Label(new Rect(x-65,y-58,130,22),(combat.Engaged(a.ArmyID)?"交戰 ":"")+
                        a.SoldierCount+(loss>0?"  −"+loss:""),tag);
                    GUI.color=saved;
                }
            }
            if(Time.time<transferUntil)GUI.Label(new Rect(w/2-145,112,290,24),transfer,tag);
            if(Time.time<deathUntil)GUI.Label(new Rect(w/2-120,86,240,24),fallen,tag);
            if(boxing)
            {
                Vector2 p=Input.mousePosition;
                GUI.color=new Color(.3f,.9f,1,.25f);
                GUI.DrawTexture(Box(new Vector2(start.x/scale,h-start.y/scale),new Vector2(p.x/scale,h-p.y/scale)),Texture2D.whiteTexture);
                GUI.color=saved;
            }
            if(current.group.Count>=2&&GUI.Button(new Rect(360,24,110,32),"選取編隊 "+current.group.Count,button))
                SelectGroup();
            if(selected.Count==0){confirm=null;return;}
            foreach(string id in selected)
            {
                if(!current.paths.TryGetValue(id,out var m)||m.paused)continue;
                var point=camera.WorldToScreenPoint(Node(m.goal));
                if(point.z<=0||map.strategyCamera.OverUI(point))continue;
                GUI.color=Color.cyan;
                GUI.Label(new Rect(point.x/scale-45,h-point.y/scale-12,90,24),"◎ "+m.goal,tag);
            }
            if(rejected.HasValue && Territory.At(rejected.Value)!=null)
            {
                var point=camera.WorldToScreenPoint(Node(rejected.Value));
                if(point.z>0&&!map.strategyCamera.OverUI(point))
                {
                    GUI.color=Color.red;
                    GUI.Label(new Rect(point.x/scale-24,h-point.y/scale-12,48,24),"×",tag);
                }
            }
            GUI.color=saved;
            float left=w-274;
            GUI.DrawTexture(new Rect(left,17,256,421),panel);
            GUI.Label(new Rect(left+14,25,232,25),FormationHeader(),label);
            GUI.Label(new Rect(left+14,52,233,136),Summary(),label);
            var target=Target(selected.First());
            string info=target.HasValue?"目標 "+target+" · 行軍中":"右鍵指定目標";
            if(selected.Any(id=>Target(id)!=target))info="多個目標";
            GUI.Label(new Rect(left+14,190,230,25),notice??BattleInfo()??info,small);
            if(GUI.Button(new Rect(left+12,218,112,30),"取消命令",button))CancelCommand();
            bool paused=selected.Any(id=>current.paths.TryGetValue(id,out var m)&&m.paused);
            if(GUI.Button(new Rect(left+132,218,112,30),paused?"繼續":"停止",button))
            {
                if(paused)ResumeCommand();else StopCommand();
            }
            if(GUI.Button(new Rect(left+12,257,112,30),"定位",button))Focus(Local.GetArmy(selected.First()).Value);
            if(selected.Count==1)
            {
                var id=selected.First();
                if(GUI.Button(new Rect(left+132,257,112,30),confirm==id?"確認解散":"解散",button))
                {
                    if(current.combat.Engaged(id)||current.combat.Losses(id)>0){notice="交戰中無法解散";confirm=null;}
                    else if(confirm==id){Local.DisbandArmy(id);Sync();confirm=null;}
                    else confirm=id;
                }
            }
            else confirm=null;
            GUI.Label(new Rect(left+14,292,230,23),FormationStatus(),small);
            for(int i=1;i<=4;i++)
                if(GUI.Button(new Rect(left+12+(i-1)*59,318,55,28),Shapes[i],button))
                    ChooseFormation((Formation)i);
            if(GUI.Button(new Rect(left+12,352,112,28),"編入所選",button))
                notice=GroupSelection()?null:"請選擇 2 至 5 軍";
            if(GUI.Button(new Rect(left+132,352,112,28),"解除編隊",button))Ungroup();
            GUI.Label(new Rect(left+14,385,232,22),FrontStatus(),small);
            GUI.Label(new Rect(left+14,405,232,22),"代理小隊 · 多選顯示平均士氣和總糧",small);
        }
    }
}
