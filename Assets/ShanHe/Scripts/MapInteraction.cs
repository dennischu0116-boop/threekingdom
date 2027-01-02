using UnityEngine;

namespace ShanHe.ThreeD
{
    public sealed class MapInteraction : MonoBehaviour
    {
        public Terrain terrain;
        public GameObject hexGrid, forests, borders;
        public StrategyCamera strategyCamera;
        public Font font;
        public Material highlightMaterial;
        LineRenderer highlight;
        Vector2Int selectedHex;
        Vector3 selectedPoint;
        bool selectedCity=true;
        public Vector2Int SelectedCell=>Placement?.Selected?.cell??(selectedCity?SliceSettings.HexAt(selectedPoint):selectedHex);
        GUIStyle label,title,small;
        Texture2D panel;

        public ArmyControl Armies {get;private set;}
        public BuildingPlacement Placement {get;private set;}

        void Awake()
        {
            var obj=new GameObject("Selected hex outline");obj.transform.SetParent(transform);
            highlight=obj.AddComponent<LineRenderer>();highlight.sharedMaterial=highlightMaterial;
            highlight.useWorldSpace=true;highlight.widthMultiplier=.42f;
            highlight.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            highlight.receiveShadows=false;highlight.loop=true;highlight.positionCount=0;
            selectedPoint=SliceSettings.CityCenter;
            if(gameObject.scene.name=="RiverPass")
            {
                var settings=Resources.Load<PlacementProfile>("Placement/Local");
                if(settings)
                {
                    strategyCamera.Placement=Placement=new BuildingPlacement(this,settings);
                    strategyCamera.Armies=Armies=new ArmyControl(this, settings);
                }
            }
        }
        void OnDestroy(){Armies?.ReleaseModels();Placement?.Dispose();if(panel)Destroy(panel);}
        void LateUpdate()
        {
            if(Input.GetKeyDown(KeyCode.G))hexGrid.SetActive(!hexGrid.activeSelf);
            if(Input.GetKeyDown(KeyCode.F))strategyCamera.FocusCity();
            if(Input.GetKeyDown(KeyCode.Escape)){highlight.positionCount=0;selectedCity=true;selectedPoint=SliceSettings.CityCenter;}
            Vector3 p=Input.mousePosition;
            bool blocked=strategyCamera.OverUI();
            if(Placement!=null)
            {
                Placement.Tick(Time.deltaTime);
                if(Armies.Pointer(blocked))
                {
                    highlight.positionCount=0;
                    return;
                }
                bool click=Input.GetMouseButtonUp(0)&&!strategyCamera.WasDragging;
                Ray ray=!blocked&&(click||Placement.Placing)?Camera.main.ScreenPointToRay(p):default;
                if(Placement.Pointer(ray,Input.GetKeyDown(KeyCode.R),
                    click,Input.GetMouseButtonDown(1),
                    Input.GetKeyDown(KeyCode.Escape),blocked))
                {
                    highlight.positionCount=0;return;
                }
            }
            if(Input.GetMouseButtonUp(0)&&!strategyCamera.WasDragging&&!blocked)
            {
                RaycastHit hit;
                if(Physics.Raycast(Camera.main.ScreenPointToRay(p),out hit,1000))
                {
                    selectedPoint=hit.point;selectedCity=SliceSettings.InsideCity(hit.point.x,hit.point.z);
                    if(selectedCity)highlight.positionCount=0;
                    else
                    {
                        selectedHex=SliceSettings.HexAt(hit.point);Vector3 center=SliceSettings.HexCenter(selectedHex.x,selectedHex.y);
                        if(Placement!=null&&Placement.Territory.At(selectedHex)==null){highlight.positionCount=0;return;}
                        highlight.positionCount=36;
                        for(int side=0;side<6;side++)for(int step=0;step<6;step++)
                        {
                            Vector3 v=Vector3.Lerp(SliceSettings.HexCorner(center,side),SliceSettings.HexCorner(center,(side+1)%6),step/6f);
                            var tile=RiverPassTerrain.Tile(terrain,v);
                            if(tile)v.y=Mathf.Max(tile.SampleHeight(v)+tile.transform.position.y,SliceSettings.WaterLevel)+.19f;
                            highlight.SetPosition(side*6+step,v);
                        }
                    }
                }
            }
        }
        void Styles()
        {
            if(label!=null)return;
            label=new GUIStyle(GUI.skin.label){font=font,fontSize=14,normal={textColor=new Color(.9f,.9f,.79f)}};
            title=new GUIStyle(label){fontSize=24};small=new GUIStyle(label){fontSize=11,normal={textColor=new Color(.68f,.75f,.65f)}};
            panel=new Texture2D(1,1);panel.SetPixel(0,0,new Color(.10f,.16f,.14f,.92f));panel.Apply();
        }
        void Panel(Rect r){GUI.DrawTexture(r,panel);}
        bool Button(Rect r,string text)
        {
            var style=new GUIStyle(GUI.skin.button){font=font,fontSize=12};return GUI.Button(r,text,style);
        }
        void TerritoryInfo(float x)
        {
            var h=SelectedCell;
            var territory=Placement.Territory;
            var cell=territory.At(h);
            GUI.Label(new Rect(x,30,224,36),selectedCity&&Placement.Selected==null?"江畔城寨":"領土資訊",title);
            if(cell==null||cell.Terrain==Land.None)
            {
                GUI.Label(new Rect(x,71,224,24),$"格 {h.x}, {h.y}   無完整格網資料",label);
                return;
            }
            var site=new HexSite{land=cell.Terrain};
            GUI.Label(new Rect(x,70,224,23),$"格 {h.x}, {h.y}    {site.Description}    {territory.Name(cell.Owner)}",label);
            string state=cell.Claimant!=0?$"{territory.Name(cell.Claimant)} 佔領 {cell.Progress:F1}%  {cell.Remaining:F1} 秒"+(cell.Paused?"  暫停":""):
                !territory.Capturable(cell)?"主城或地形不可佔領":cell.HasBuilding?$"建築耐久 {cell.BuildingHealth}":"無佔領進度";
            GUI.Label(new Rect(x,97,224,22),state,small);
            string scores="";
            foreach(var team in territory.Rules.factions)scores+=$"{team.title} {territory.Score(team.id)}   ";
            GUI.Label(new Rect(x,126,226,23),scores,small);
        }
        void OnGUI()
        {
            Styles();
            var matrix=GUI.matrix;
            float scale=strategyCamera.HudScale;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            if(Armies?.Drafting==true)
            {
                Armies.Draw(scale,panel,label,small);
                GUI.matrix=matrix;
                return;
            }
            Panel(new Rect(18,17,330,66));
            GUI.Label(new Rect(34,23,300,33),"山河 · 江畔古城",title);
            GUI.Label(new Rect(35,58,300,20),"UNITY 3D  /  地圖樣區  /  320 × 270 公尺",small);
            float x=Screen.width/scale-274;
            if(Armies==null||Armies.SelectionCount==0)
            {
            Panel(new Rect(x,17,256,303));
            if(Placement!=null)TerritoryInfo(x+18);
            else
            {
                GUI.Label(new Rect(x+18,30,224,36),selectedCity?"江畔城寨":"地形格資訊",title);
                GUI.Label(new Rect(x+18,71,224,23),selectedCity?"城牆 · 城樓 · 街坊 · 演武場":"六角座標  "+selectedHex.x+", "+selectedHex.y,label);
                GUI.Label(new Rect(x+18,102,224,21),selectedCity?"一座城與周邊山林的 3D 美術原型":"高度  "+selectedPoint.y.ToString("F1")+" m",small);
                GUI.Label(new Rect(x+18,128,224,21),selectedCity?"真實地形高度、即時光照與陰影":"地形  "+(selectedPoint.y<4?"河道":selectedPoint.y>24?"山地":"平原"),small);
            }
            if(Button(new Rect(x+18,168,220,32),hexGrid.activeSelf?"隱藏六角格  [G]":"顯示六角格  [G]"))hexGrid.SetActive(!hexGrid.activeSelf);
            if(Button(new Rect(x+18,208,106,30),"定位城池 [F]"))strategyCamera.FocusCity();
            if(Button(new Rect(x+132,208,106,30),"重設視角"))strategyCamera.ResetView();
            if(Button(new Rect(x+18,248,106,30),forests.activeSelf?"隱藏樹林":"顯示樹林"))forests.SetActive(!forests.activeSelf);
            if(Button(new Rect(x+132,248,106,30),borders.activeSelf?"隱藏疆界":"顯示疆界"))borders.SetActive(!borders.activeSelf);
            }
            Panel(new Rect(0,Screen.height/scale-39,Screen.width/scale,39));
            GUI.Label(new Rect(20,Screen.height/scale-31,Screen.width/scale-40,26),"中鍵／WASD 平移  ·  左鍵框選  ·  Ctrl 加選  ·  右鍵下令／拖曳旋轉  ·  Esc 取消  ·  Home 全景",small);
            Vector3 marker=Camera.main.WorldToScreenPoint(SliceSettings.CityCenter+Vector3.up*16);
            if(marker.z>0)
            {
                Rect r=new Rect(marker.x/scale-37,Screen.height/scale-marker.y/scale-13,74,26);Panel(r);
                GUI.Label(new Rect(r.x+10,r.y+3,r.width-10,r.height),"江畔城",label);
            }
            Placement?.Draw(panel,font);
            Armies?.Draw(scale,panel,label,small);
            GUI.matrix=matrix;
        }
    }
}
