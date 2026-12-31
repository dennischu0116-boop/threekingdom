using System;
using UnityEngine;

namespace ShanHe.ThreeD
{
    [Serializable]
    public struct FormationPlan
    {
        public Formation battle, active;
        public int lineColumns, marchColumns, looseColumns;
        public float spacing, heading;
        public bool marching, narrow, adjusting;

        public static FormationPlan Default => new FormationPlan {
            battle=Formation.Square, active=Formation.Square,
            lineColumns=8, marchColumns=4, looseColumns=5, spacing=1
        };

        public bool Valid => (int)battle>=(int)Formation.Line && (int)battle<=(int)Formation.Loose &&
            active==(marching||narrow?Formation.Column:battle) &&
            lineColumns>=6 && lineColumns<=8 && marchColumns>=3 && marchColumns<=4 &&
            looseColumns>=4 && looseColumns<=5 && spacing>=1 && spacing<=1.06f &&
            heading>=0 && heading<=360;
    }

    public static class FormationSystem
    {
        // Tactical map scale. Each visible figure represents a contiguous range of troops.
        public const int Capacity=20;
        public static int Figures(int soldiers) => soldiers<=0?0:
            Mathf.Min(Capacity,Mathf.CeilToInt(Mathf.Sqrt(soldiers/6f)));
        public static float Radius(UnitType type) => type switch {
            UnitType.ShieldInfantry=>.31f, UnitType.SpearInfantry=>.32f,
            UnitType.Archer=>.34f, UnitType.Cavalry=>.46f,
            _=>throw new ArgumentOutOfRangeException(nameof(type))
        };

        public static int Columns(int count,FormationPlan plan)
        {
            int n=plan.active switch {
                Formation.Line=>plan.lineColumns,
                Formation.Column=>plan.narrow?3:plan.marchColumns,
                Formation.Square=>Mathf.CeilToInt(Mathf.Sqrt(count)),
                Formation.Loose=>plan.looseColumns,
                _=>throw new ArgumentException("Unknown formation")
            };
            return Mathf.Min(n,count);
        }

        // Full logical layout and representative slots use the same row/centroid calculation.
        public static void Layout(Vector2[] slots,int count,UnitType type,FormationPlan plan)
        {
            if(count<0 || count>slots.Length || !plan.Valid)throw new ArgumentException("Invalid slot layout");
            if(count==0)return;
            int cols=Columns(count,plan);
            float pitch=(Radius(type)*3.04f)*plan.spacing;
            if(plan.active==Formation.Loose)pitch*=1.23f;
            float depth=plan.active==Formation.Column?pitch*1.12f:pitch;
            Vector2 sum=default;
            for(int i=0;i<count;i++)
            {
                int row=i/cols;
                int length=Math.Min(cols,count-row*cols);
                slots[i]=new Vector2((i%cols-(length-1)*.5f)*pitch,-row*depth);
                sum+=slots[i];
            }
            var center=sum/count;
            for(int i=0;i<count;i++)slots[i]-=center;
        }

        // Minimum squared displacement assignment. Prevents slot crossings during shape changes.
        public sealed class Matching
        {
            readonly float[] u=new float[Capacity+1],v=new float[Capacity+1],min=new float[Capacity+1];
            readonly int[] p=new int[Capacity+1],way=new int[Capacity+1];
            readonly bool[] used=new bool[Capacity+1];

            public void Assign(Vector2[] from,Vector2[] target,Vector2[] result,int n)
            {
                Array.Clear(u,0,n+1);Array.Clear(v,0,n+1);Array.Clear(p,0,n+1);
                for(int i=1;i<=n;i++)
                {
                    p[0]=i;
                    int j=0;
                    Array.Clear(used,0,n+1);
                    for(int k=1;k<=n;k++)min[k]=float.PositiveInfinity;
                    do
                    {
                        used[j]=true;
                        int a=p[j],next=0;
                        float delta=float.PositiveInfinity;
                        for(int k=1;k<=n;k++)if(!used[k])
                        {
                            float cost=(from[a-1]-target[k-1]).sqrMagnitude-u[a]-v[k];
                            if(cost<min[k]){min[k]=cost;way[k]=j;}
                            if(min[k]<delta){delta=min[k];next=k;}
                        }
                        for(int k=0;k<=n;k++)
                            if(used[k]){u[p[k]]+=delta;v[k]-=delta;}
                            else min[k]-=delta;
                        j=next;
                    }while(p[j]!=0);
                    do
                    {
                        int prev=way[j];p[j]=p[prev];j=prev;
                    }while(j!=0);
                }
                for(int k=1;k<=n;k++)result[p[k]-1]=target[k-1];
            }
        }
    }
}
