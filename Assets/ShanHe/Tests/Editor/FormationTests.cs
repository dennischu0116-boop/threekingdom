using NUnit.Framework;
using UnityEngine;
using System.Linq;
using System.Text.RegularExpressions;

namespace ShanHe.ThreeD.Tests
{
    public class FormationTests
    {
        [TestCase(Formation.Line)]
        [TestCase(Formation.Column)]
        [TestCase(Formation.Square)]
        [TestCase(Formation.Loose)]
        public void CountsAndCenter(Formation shape)
        {
            var plan=FormationPlan.Default;
            plan.battle=plan.active=shape;
            foreach(int count in new[]{0,1,2,9,15,16,499,1500,4999,5000})
            {
                var slots=new Vector2[count];
                FormationSystem.Layout(slots,count,UnitType.Cavalry,plan);
                Assert.AreEqual(count,slots.Distinct().Count());
                if(count>0)Assert.Less(slots.Aggregate(Vector2.zero,(s,x)=>s+x).magnitude/count,.015f);
                if(count>=8)Assert.Greater(Vector2.Distance(slots[0],slots[1]),2*FormationSystem.Radius(UnitType.Cavalry));
            }
        }

        [Test]
        public void TransitionsAndSpacing()
        {
            var matching=new FormationSystem.Matching();
            for(int n=1;n<=FormationSystem.Capacity;n++)
            foreach(UnitType type in System.Enum.GetValues(typeof(UnitType)))
            {
                var a=new Vector2[n];var b=new Vector2[n];var c=new Vector2[n];
                var p=FormationPlan.Default;
                FormationSystem.Layout(a,n,type,p);
                foreach(var f in new[]{Formation.Line,Formation.Column,Formation.Loose,Formation.Square})
                {
                    p.active=p.battle=f;
                    FormationSystem.Layout(b,n,type,p);
                    matching.Assign(a,b,c,n);
                    CollectionAssert.AreEquivalent(b,c);
                    for(int i=0;i<n;i++)
                    for(int j=0;j<i;j++)
                        if(Vector2.Distance((a[i]+c[i])/2,(a[j]+c[j])/2)<2*FormationSystem.Radius(type))
                            Assert.Fail("Midpoint overlap");
                    System.Array.Copy(c,a,n);
                }
            }
        }

        [Test]
        public void LayoutPersistence()
        {
            var match=new ArmyMatch();
            Assert.IsNull(match.Register(1,1,new[]{1,2,3,5,7},out var army));
            army.AssignGeneral(0,1);army.AssignGeneral(1,7);
            army.StartDeployment(Vector2Int.zero,Vector2Int.one);
            string id=army.GetPlayerArmies()[0].ArmyID;
            var p=FormationPlan.Default;
            p.battle=Formation.Loose;p.marching=true;p.active=Formation.Column;
            p.heading=270;p.adjusting=true;p.spacing=1.04f;
            Assert.IsNull(army.SetFormation(id,p));
            var saved=match.Save(1);
            Assert.IsNull(match.Load(1,saved));
            Assert.AreEqual(p,army.GetArmy(id).Value.Layout);
            Assert.AreEqual(saved,match.Save(1));
            p.spacing=-1;
            Assert.NotNull(army.SetFormation(id,p));
            Assert.NotNull(match.Load(1,saved.Replace("\"heading\":270","\"heading\":999")));
            Assert.AreEqual(saved,match.Save(1));
            var old=Regex.Replace(saved,",?\"plans\":\\[.*?\\]","").Replace(",\"lost\":[]","")
                .Replace("{\"lost\":[],","{").Replace("{,","{").Replace("\"version\":3","\"version\":1");
            old=Regex.Replace(old,"\"formation\":[0-9]","\"formation\":0");
            Assert.IsNull(match.Load(1,old));
            Assert.AreEqual(Formation.Square,army.GetArmy(id).Value.Formation);
        }
    }
}