using UnityEngine;

namespace ShanHe.ThreeD
{
    [RequireComponent(typeof(Camera))]
    public sealed class StrategyCamera : MonoBehaviour
    {
        public Vector3 focus = new Vector3(172,8,143);
        public float distance = 292, yaw = -21, pitch = 49;
        public float minDistance = 85, maxDistance = 430;
        Vector3 smoothFocus;
        float smoothDistance, smoothYaw, smoothPitch;
        Camera view;
        public bool Dragging { get; private set; }
        public bool WasDragging { get; private set; }
        Vector3 pressPoint;

        void OnEnable()
        { view=GetComponent<Camera>(); smoothFocus=focus; smoothDistance=distance; smoothYaw=yaw; smoothPitch=pitch; Apply(); }
        public void ResetView()
        { focus=new Vector3(172,8,143);distance=292;yaw=-21;pitch=49; }
        public void FocusCity() { focus=SliceSettings.CityCenter;distance=150; }
        public void Snap()
        { smoothFocus=focus;smoothDistance=distance;smoothYaw=yaw;smoothPitch=pitch;Apply(); }
        internal BuildingPlacement Placement;
        internal ArmyControl Armies;
        bool cancelDrag, pressedUI;
        internal float HudScale=>Placement==null?1:Mathf.Min(1,Screen.height/488f,Screen.width/850f);
        internal bool OverUI()=>OverUI(Input.mousePosition);
        internal bool OverUI(Vector2 p)
        {
            float y=(Screen.height-p.y)/HudScale;
            return Armies?.Drafting==true||y<82||p.y<45||(p.x>Screen.width-284*HudScale&&y<(Armies?.SelectionCount>0?441:335))
                ||(Placement!=null&&Placement.OverUI(new Vector2(p.x/HudScale,y)));
        }
        void Update()
        {
            if(Input.GetMouseButtonDown(0)){pressPoint=Input.mousePosition;pressedUI=OverUI();WasDragging=pressedUI;}
            if(Input.GetMouseButton(0) && (Input.mousePosition-pressPoint).sqrMagnitude>25)WasDragging=true;
            Dragging=false;
            if(Input.GetMouseButtonDown(1))cancelDrag=OverUI()||(Placement!=null&&Placement.Placing);
            if(!OverUI())
            {
                float wheel=Input.mouseScrollDelta.y;
                distance=Mathf.Clamp(distance*Mathf.Pow(.9f,wheel),minDistance,maxDistance);
                if(Input.GetMouseButton(1)&&!cancelDrag)
                { yaw+=Input.GetAxis("Mouse X")*3;pitch=Mathf.Clamp(pitch-Input.GetAxis("Mouse Y")*2,28,72);Dragging=true; }
                if(Input.GetMouseButton(2) || (Armies==null&&Input.GetMouseButton(0)&&WasDragging&&!pressedUI))
                {
                    Vector3 right=Quaternion.Euler(0,yaw,0)*Vector3.right;
                    Vector3 forward=Quaternion.Euler(0,yaw,0)*Vector3.forward;
                    focus-=(right*Input.GetAxis("Mouse X")+forward*Input.GetAxis("Mouse Y"))*distance*.009f;
                    Dragging=true;
                }
            }
            float horizontal=(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow)?1:0);
            float vertical=(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow)?1:0)-(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow)?1:0);
            focus+=Quaternion.Euler(0,yaw,0)*new Vector3(horizontal,0,vertical)*distance*.35f*Time.unscaledDeltaTime;
            if(Input.GetKey(KeyCode.Q))yaw-=45*Time.unscaledDeltaTime;
            if(Input.GetKey(KeyCode.E))yaw+=45*Time.unscaledDeltaTime;
            if(Input.GetKeyDown(KeyCode.Home))ResetView();
            focus.x=Mathf.Clamp(focus.x,Placement==null?-20:-85,SliceSettings.Width+20);focus.z=Mathf.Clamp(focus.z,Placement==null?-15:-85,SliceSettings.Depth+15);
            focus.y=Mathf.Max(8,Ground(focus)*.25f);
            float blend=1-Mathf.Exp(-Time.unscaledDeltaTime*12);
            smoothFocus=Vector3.Lerp(smoothFocus,focus,blend);smoothDistance=Mathf.Lerp(smoothDistance,distance,blend);
            smoothYaw=Mathf.Lerp(smoothYaw,yaw,blend);smoothPitch=Mathf.Lerp(smoothPitch,pitch,blend);Apply();
        }
        readonly System.Collections.Generic.List<Terrain> terrains=new System.Collections.Generic.List<Terrain>();
        float Ground(Vector3 point)
        {
            if(point.x>=0 && point.x<=SliceSettings.Width && point.z>=0 && point.z<=SliceSettings.Depth)
                return SliceSettings.Elevation(point.x,point.z);
            Terrain.GetActiveTerrains(terrains);
            foreach(var terrain in terrains)
            {
                var local=point-terrain.transform.position;
                var size=terrain.terrainData.size;
                if(local.x>=0 && local.z>=0 && local.x<=size.x && local.z<=size.z)
                    return terrain.SampleHeight(point)+terrain.transform.position.y;
            }
            return 0;
        }
        void Apply()
        {
            Quaternion rotation=Quaternion.Euler(smoothPitch,smoothYaw,0);
            Vector3 position=smoothFocus-rotation*Vector3.forward*smoothDistance;
            if(position.x>=-100 && position.x<=SliceSettings.Width+40 && position.z>=-100 && position.z<=SliceSettings.Depth+30)
            {
                position.y=Mathf.Max(position.y,Ground(position)+8);
                rotation=Quaternion.LookRotation(smoothFocus-position);
            }
            transform.SetPositionAndRotation(position,rotation);
        }
    }
}
