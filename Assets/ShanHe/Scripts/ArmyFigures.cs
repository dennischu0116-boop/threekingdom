using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ShanHe.ThreeD
{
    // Replacement contract: Resources/ArmyUnits/<UnitType>, feet at origin, +Z forward.
    // Mount and rider must share the same root. No root motion or individual navigation.
    internal sealed class ArmyFigures
    {
        readonly Dictionary<UnitType,Mesh[]> meshes=new Dictionary<UnitType,Mesh[]>();
        readonly Dictionary<UnitType,GameObject> prefabs=new Dictionary<UnitType,GameObject>();
        readonly Material[] colors=new Material[2];

        Material Uniform(bool friendly)
        {
            int side=friendly?0:1;
            if(colors[side])return colors[side];
            var atlas=new Texture2D(8,1,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
            atlas.SetPixels(new[]{
                new Color(.095f,.095f,.1f),new Color(.27f,.29f,.31f),new Color(.64f,.45f,.2f),
                new Color(.77f,.55f,.39f),friendly?new Color(.12f,.43f,.82f):new Color(.8f,.16f,.09f),
                new Color(.29f,.14f,.075f),new Color(.67f,.67f,.62f),new Color(.87f,.75f,.49f)
            });
            atlas.Apply(false,true);
            colors[side]=new Material(Shader.Find("Standard")){mainTexture=atlas,enableInstancing=true};
            colors[side].SetFloat("_Glossiness",.22f);
            return colors[side];
        }

        // Original low-poly test geometry, never sourced from the reference images.
        sealed class Builder
        {
            readonly List<Vector3> vertices=new List<Vector3>();
            readonly List<Vector2> uv=new List<Vector2>();
            readonly List<int> indices=new List<int>();

            void Rod(int tint,Vector3 a,Vector3 b,float first,float last,float depth=1,int sides=8)
            {
                int start=vertices.Count;
                var axis=(b-a).normalized;
                var x=Vector3.Cross(axis,Vector3.forward);
                if(x.sqrMagnitude<.001f)x=Vector3.right;
                x.Normalize();
                var z=Vector3.Cross(axis,x)*depth;
                for(int i=0;i<sides;i++)
                {
                    float t=i*Mathf.PI*2/sides;
                    var v=x*Mathf.Cos(t)+z*Mathf.Sin(t);
                    vertices.Add(a+v*first);vertices.Add(b+v*last);
                    uv.Add(new Vector2((tint+.5f)/8,.5f));uv.Add(uv[uv.Count-1]);
                    int n=start+i*2,m=start+(i+1)%sides*2;
                    indices.AddRange(new[]{n,m,n+1,n+1,m,m+1});
                    if(i>0&&i<sides-1)indices.AddRange(new[]{start,m,n,start+1,n+1,m+1});
                }
            }

            void Part(int color,float y,float height,float bottom,float top,float depth=1,float x=0,float z=0)
                =>Rod(color,new Vector3(x,y,z),new Vector3(x,y+height,z),bottom,top,depth);

            public Mesh Body(UnitType type)
            {
                bool horse=type==UnitType.Cavalry;
                float y=horse ? .87f:.48f;
                if(horse)
                {
                    Rod(5,new Vector3(0,.54f,-.31f),new Vector3(0,.55f,.23f),.16f,.17f,1.1f);
                    Rod(5,new Vector3(0,.55f,.18f),new Vector3(0,.9f,.27f),.135f,.086f);
                    Rod(5,new Vector3(0,.9f,.26f),new Vector3(0,.8f,.415f),.09f,.047f);
                    Rod(0,new Vector3(0,.59f,-.28f),new Vector3(0,.22f,-.41f),.06f,.019f);
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        Part(0,.93f,.09f,.028f,.004f,1,.044f*sign,.27f);
                        Rod(2,new Vector3(sign*.07f,.87f,.32f),new Vector3(.11f*sign,y+.12f,.1f),.009f,.009f);
                        Part(4,.47f,.2f,.035f,.035f,4,sign*.157f,-.05f);
                        Part(0,.42f,.33f,.058f,.07f,1,.177f*sign);
                    }
                    Part(2,.66f,.065f,.18f,.16f);
                }
                Part(4,y-.13f,.25f,.185f,.125f,.79f);
                Part(1,y,.34f,.139f,.176f,.74f);
                for(int i=0;i<5;i++)Part(i==0?2:0,y+.065f*i,.018f,.148f+.007f*i,.15f+.007f*i,.78f);
                Part(3,y+.35f,.186f,.086f,.098f,1,0,.012f);
                Part(1,y+.46f,.11f,.13f,.074f,1.04f);
                Part(2,y+.456f,.021f,.137f,.132f);
                Rod(4,new Vector3(0,y+.56f,0),new Vector3(0,y+.71f,-.084f),.036f,.014f);
                for(int i=-1;i<=1;i+=2)
                {
                    var hand=new Vector3(i*.155f,y+.135f,.155f);
                    Rod(4,new Vector3(i*.17f,y+.28f,0),hand,.075f,.043f);
                    Part(1,y+.236f,.116f,.091f,.071f,1,i*.166f);
                    Rod(3,hand,hand+Vector3.up*.06f,.046f,.037f);
                }
                if(type==UnitType.ShieldInfantry)
                {
                    Rod(2,new Vector3(-.04f,y+.12f,.168f),new Vector3(-.04f,y+.12f,.19f),.227f,.226f);
                    Rod(4,new Vector3(-.04f,y+.12f,.19f),new Vector3(-.04f,y+.12f,.208f),.198f,.188f);
                    Rod(2,new Vector3(-.04f,y+.12f,.21f),new Vector3(-.04f,y+.12f,.25f),.07f,.03f);
                    Part(6,y+.16f,.42f,.023f,.01f,.6f,.182f,.16f);
                }
                else if(type==UnitType.Archer)
                {
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        var mid=new Vector3(-.16f,y+.16f,.18f);
                        var bend=mid+new Vector3(0,.25f*sign,.036f);
                        var tip=mid+new Vector3(0,.44f*sign,-.103f);
                        Rod(2,mid,bend,.019f,.014f);
                        Rod(5,bend,tip,.016f,.01f);
                        Rod(7,tip,mid-Vector3.forward*.1f,.004f,.004f);
                    }
                    Part(5,y,.35f,.05f,.065f,1,.076f,-.14f);
                    for(int i=0;i<3;i++)Part(7,y+.33f,.18f,.009f,.014f,1,.05f+i*.025f,-.15f);
                }
                else
                {
                    // Carry upright. Tip stays inside the assigned horizontal envelope through turns.
                    float tip=y+(horse ? .97f:1.23f);
                    Part(5,.12f,tip-.12f,.017f,.016f,1,.18f,.15f);
                    Part(4,tip-.085f,.09f,.048f,.015f,1,.18f,.15f);
                    Part(6,tip,.19f,.043f,.002f,.48f,.18f,.15f);
                }
                return Bake();
            }

            public Mesh Legs(bool mounted,int side)
            {
                if(mounted)
                {
                    for(int i=-1;i<=1;i+=2)
                    {
                        float x=.09f*side*i,z=.215f*i;
                        Part(5,-.43f,.43f,.032f,.061f,1,x,z);
                        Part(0,-.5f,.08f,.053f,.035f,1,x,z);
                    }
                }
                else
                {
                    Part(4,-.28f,.28f,.058f,.087f,1,.085f*side);
                    Part(0,-.46f,.24f,.052f,.066f,1,.085f*side);
                    Part(0,-.5f,.08f,.065f,.055f,1.55f,.085f*side,.035f);
                }
                return Bake();
            }

            Mesh Bake()
            {
                var mesh=new Mesh();
                mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);
                mesh.RecalculateNormals();mesh.RecalculateBounds();
                return mesh;
            }
        }

        public sealed class Figure
        {
            public Transform root,body,left,right;
            public Animator animator;
            public void Pose(float phase,bool walking,bool turning,bool changing)
            {
                if(animator)
                {
                    animator.SetBool("Walk",walking);
                    animator.SetBool("Turn",turning);
                    animator.SetBool("FormationChange",changing);
                    return;
                }
                if(!left)return;
                float swing=walking||turning||changing?Mathf.Sin(phase)*17:0;
                left.localRotation=Quaternion.Euler(swing,0,0);
                right.localRotation=Quaternion.Euler(-swing,0,0);
                body.localPosition=Vector3.up*(swing==0?Mathf.Sin(phase*.21f)*.009f:Mathf.Abs(swing)*.0014f);
            }
        }

        public Figure Create(UnitType type,Transform parent,bool friendly)
        {
            if(!prefabs.TryGetValue(type,out var prefab))
                prefabs[type]=prefab=Resources.Load<GameObject>("ArmyUnits/"+type);
            var f=new Figure();
            if(prefab)
            {
                f.root=Object.Instantiate(prefab,parent).transform;
                f.animator=f.root.GetComponentInChildren<Animator>();
                if(f.animator)f.animator.applyRootMotion=false;
                foreach(var c in f.root.GetComponentsInChildren<Collider>())c.enabled=false;
                return f;
            }
            f.root=new GameObject(type+" proxy").transform;
            f.root.SetParent(parent,false);
            if(!meshes.TryGetValue(type,out var parts))
            {
                bool horse=type==UnitType.Cavalry;
                meshes[type]=parts=new[]{new Builder().Body(type),new Builder().Legs(horse,-1),new Builder().Legs(horse,1)};
            }
            Transform Part(int i,string name)
            {
                var obj=new GameObject(name);
                obj.transform.SetParent(f.root,false);
                obj.AddComponent<MeshFilter>().sharedMesh=parts[i];
                obj.AddComponent<MeshRenderer>().sharedMaterial=Uniform(friendly);
                if(i>0)obj.transform.localPosition=Vector3.up*.5f;
                return obj.transform;
            }
            f.body=Part(0,type==UnitType.Cavalry?"Horse and rider":"Armour");
            f.left=Part(1,"Left stride");f.right=Part(2,"Right stride");
            return f;
        }

        public void Dispose()
        {
            foreach(var parts in meshes.Values)foreach(var mesh in parts)Object.Destroy(mesh);
            foreach(var m in colors)if(m){Object.Destroy(m.mainTexture);Object.Destroy(m);}
        }
    }
}
