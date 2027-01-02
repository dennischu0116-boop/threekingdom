using System.Collections.Generic;
using UnityEngine;

namespace ShanHe.ThreeD
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class BuildingPlacement
    {
        static LocalTerritory matchLand;
        static Dictionary<int,ResourceStock> accounts;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetMatch(){matchLand=null;accounts=null;}
#if UNITY_EDITOR
        public static void ResetPlacementFixture()=>ResetMatch();
#endif
        readonly PlacementProfile profile;
        readonly BuildingView view;
        readonly GameObject groves;
        readonly Dictionary<string,GameObject> models=new Dictionary<string,GameObject>();
        readonly List<TerrainCollider> surfaces=new List<TerrainCollider>();
        readonly IHexTerrain terrain;
        public readonly BuildingManager Manager;
        public readonly LocalTerritory Territory;
        readonly TerritoryOverlay overlay;
        public BuildingRecord Selected {get;private set;}
        public GameObject Preview=>view.Ghost;
        readonly PontoonPlacement bridge;
        public IPontoonService Bridges=>bridge.Service;
        public bool Placing=>choice!=null||bridge.Placing;
        public string Reason {get;private set;}
        BuildingData choice;
        int step;
        string hover,notice;
        static readonly string[] Phases={"建造中","運作中","受損","修復中","已摧毀","重建中"};

        public BuildingPlacement(MapInteraction map,PlacementProfile settings)
        {
            profile=settings;
            groves=Object.Instantiate(Resources.Load<GameObject>("Placement/ExpansionGroves"),map.forests.transform,true);
            terrain=new RiverPassTerrain(profile,map.terrain);
            Territory=matchLand??=new LocalTerritory(profile,terrain);
            overlay=new TerritoryOverlay(map,Territory);
            Manager=new BuildingManager(profile,terrain,Territory,Territory.Occupancy,
                accounts??=new Dictionary<int,ResourceStock>());
            Territory.OwnerChanged+=Manager.Receive;
            Manager.Bridges=new LocalPontoons(Resources.Load<PontoonSettings>("Placement/Pontoon"),profile,map.terrain,Territory,Manager);
            bridge=new PontoonPlacement(Manager.Bridges,map.highlightMaterial);
            foreach(var t in Terrain.activeTerrains)
                if(t.TryGetComponent<TerrainCollider>(out var c))surfaces.Add(c);
            Manager.Destroyed+=RemoveModel;
            view=new BuildingView(map,profile.soil);
            foreach(var b in Manager.Occupancy.Active)
                models.Add(b.instanceId,view.Place(Manager.Data(b),terrain.At(b.cell).center,b.rotationStep));
        }

        public void Choose(BuildingData data)
        {
            bridge.Cancel();choice=data;step=0;Selected=null;hover=Reason=notice=null;
            view.Start(data);
        }
        void Cancel(){choice=null;view.Clear();Reason=hover=notice=null;}
        void Confirm(string id,Vector2Int cell,int angle,string previous=null)
        {
            notice=Manager.Build(id,cell,angle,out var record,previous);
            if(notice!=null){Reason=notice;return;}
            Cancel();Selected=record;
            models.Add(record.instanceId,view.Place(Manager.Data(record),terrain.At(cell).center,angle));
        }
        public bool Pointer(Ray ray,bool rotate,bool click,bool right,bool escape,bool blocked)
        {
            if(escape||(Placing&&right)){Selected=null;Cancel();bridge.Cancel();return true;}
            if(bridge.Placing&&rotate)bridge.Rotate();
            if(bridge.Placing&&blocked){bridge.LeaveMap();return true;}
            if(choice&&rotate)step=(step+1)%6;
            if(blocked||(!Placing&&!click))
            {
                if(Placing){view.Hide();Reason=hover=null;}
                return Placing;
            }
            float distance=float.PositiveInfinity;
            Vector3 hit=default;
            foreach(var surface in surfaces)
                if(surface.Raycast(ray,out var info,distance)){distance=info.distance;hit=info.point;}
            if(float.IsInfinity(distance)){bridge.Hide();view.Hide();hover=Reason=null;return Placing;}
            var cell=SliceSettings.HexAt(hit);
            if(bridge.Placing){bridge.Point(cell,hit,click);return true;}
            if(!choice&&click&&bridge.Select(ray,hit)){Selected=null;return true;}
            if(!Placing)
            {
                Selected=Manager.Occupancy.At(cell);notice=null;
                return Selected!=null;
            }
            var site=terrain.At(cell);
            var center=site.center;
            if(site.land==Land.None)center.y=hit.y+.15f;
            hover=$"格 {cell.x}, {cell.y}    {site.Description}   {site.slope:F1}°";
            Reason=Manager.Validate(choice.id,cell,step);
            view.Show(center,step,Reason==null);
            if(click&&Reason==null)Confirm(choice.id,cell,step);
            return true;
        }

        public void Tick(float dt)
        {
            Manager.Tick(dt);bridge.Tick(dt);
            overlay.Refresh();
        }
        void RemoveModel(BuildingRecord record)
        {
            if(models.Remove(record.instanceId,out var obj))
            {
                view.Remove(obj);
            }
        }
        public void Dispose()
        {
            Object.Destroy(groves);
            Territory.OwnerChanged-=Manager.Receive;
            Manager.Destroyed-=RemoveModel;
            foreach(var obj in models.Values)view.Remove(obj);
            bridge.Dispose();view.Dispose();overlay.Dispose();
        }

        public bool OverUI(Vector2 p)=>new Rect(18,94,252,339).Contains(p);
        GUIStyle heading,text,button;
        static readonly Color Cream=new Color(1,.87f,.58f),Mint=new Color(.52f,1,.69f),Red=new Color(1,.53f,.42f);
        void Label(float y,string value,Color color)
        {
            text.normal.textColor=color;
            GUI.Label(new Rect(34,y,225,23),value,text);
        }
        bool Button(int col,float y,string value,bool wide=false)
        {
            return GUI.Button(new Rect(33+col*114,y,wide?222:108,28),value,button);
        }
        public void Draw(Texture2D panel,Font font)
        {
            if(text==null)
            {
                text=new GUIStyle(GUI.skin.label){font=font,fontSize=13};
                heading=new GUIStyle(text){fontSize=18,normal={textColor=Cream}};
                button=new GUIStyle(GUI.skin.button){font=font,fontSize=13};
            }
            var stock=Manager.Stock;
            GUI.DrawTexture(new Rect(18,94,252,339),panel);
            GUI.Label(new Rect(34,105,223,28),"城外營建   ·   單機測試",heading);
            Label(138,$"金 {stock.Gold}    木 {(int)stock.Wood}    糧 {(int)stock.Food}/{stock.Capacity}",Color.white);
            for(int i=0;i<profile.buildings.Length;i++)
            {
                var d=profile.buildings[i];
                GUI.backgroundColor=d==choice?Mint:Color.white;
                if(Button(i%2,168+34*(i/2),d.displayName))Choose(d);
            }
            GUI.backgroundColor=Color.white;
            if(bridge.Placing||bridge.Selected!=null)bridge.Draw(text,button);
            else if(Placing)
            {
                Label(241,$"{choice.displayName}    {Manager.Cost(choice)}    {choice.buildSeconds} 秒",Cream);
                Label(267,hover??"移至藍色疆界內選格",Color.white);
                Label(294,Reason??(hover==null?"等待選格":"可建造  ·  左鍵確認"),Reason==null?Mint:Red);
                Label(326,$"R 旋轉   {step*60}°     右鍵 / Esc 取消",Color.white);
                Label(351,choice.kind==OutdoorKind.LumberCamp?"森林、森林邊緣":choice.kind==OutdoorKind.MilitaryCamp?"平原、丘陵":"平原、緩坡",Cream);
                if(Button(0,389,"取消建造",true))Cancel();
            }
            else if(Selected!=null)Details(Selected);
            else
            {
                if(Button(0,239,"特殊建造  ·  浮橋",true))bridge.Begin();
                Label(277,"軍寨    平原、丘陵",Color.white);
                Label(301,"糧倉與田地    平原、緩坡",Color.white);
                Label(325,"林場    森林、森林邊緣",Color.white);
                Label(369,"點選建築格查看進度及測試受損",Mint);
                Label(393,"G 顯示格線    F 回到主城",Color.white);
            }
        }
        void Details(BuildingRecord b)
        {
            var d=Manager.Data(b);
            Label(237,$"{Territory.Name(b.owner)} · {d.displayName}   {Phases[(int)b.phase]}  "+(b.Working?$"{b.remaining:F1} 秒":$"格 {b.cell.x}, {b.cell.y}"),Cream);
            Label(259,$"耐久 {b.hp}/{d.maxHealth}   修復 金 {d.repairGold} 木 {d.repairWood}",Color.white);
            string effect="完工後啟用";
            if(b.Finished)
            {
                if(b.kind==OutdoorKind.MilitaryCamp)effect=$"視野 {Manager.Vision(b)} m   防禦 +{Manager.Defense(b)*100:F0}%";
                else if(b.kind==OutdoorKind.Granary)effect=$"本倉糧食 {b.storedFood:F0} / {b.capacity}";
                else effect=(b.kind==OutdoorKind.Farmland?"糧":"木")+$" +{d.productionPerSecond}/秒    累計入庫 {b.produced:F1}";
            }
            if(b.phase==BuildingPhase.Destroyed)
            {
                Label(282,"已釋放格子    "+Manager.Cost(d),Cream);
                if(Button(0,324,"原格重建",true))Confirm(b.dataId,b.cell,b.rotationStep,b.instanceId);
            }
            else
            {
                Label(282,effect,Mint);
                if(b.owner!=profile.playerId){Label(310,"非己方建築",Cream);return;}
                if(Button(0,310,"測試受擊")){Manager.Damage(b,profile.testDamage);notice=null;}
                if(Button(1,310,"測試摧毀")){Manager.Damage(b,int.MaxValue/2);notice=null;}
                if(b.phase==BuildingPhase.Damaged&&Button(0,345,"修復"))notice=Manager.Repair(b);
                if(b.kind==OutdoorKind.MilitaryCamp&&b.Finished&&Button(1,345,b.garrisonId==null?"測試駐軍":"撤出駐軍"))
                    Manager.SetGarrison(b,b.garrisonId==null?"local-"+b.instanceId:null);
            }
            Label(390,notice??"Esc 取消選取",notice==null?Color.white:Red);
        }
    }
}
