using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace ShanHe.ThreeD.Tests
{
    public class CombatTests : CombatManager.Arena
    {
        ArmyMatch match;
        ArmyManager a,b;
        CombatManager c;
        string left,right;
        float distance;
        bool blocked;
        readonly List<CombatEntry> log=new List<CombatEntry>();
        public Vector3 Center(string id)=>id==left?Vector3.zero:Vector3.forward*distance;
        public bool Clear(Vector3 from,Vector3 to,bool shot)=>!blocked;
        public void Notify(CombatEntry e)=>log.Add(e);

        static UnitComposition Units(int i,int n)=>new UnitComposition(i==0?n:0,i==1?n:0,i==2?n:0,i==3?n:0);

        void Duel(int i,int j,int x=1500,int y=1500,bool turn=true)
        {
            c=new CombatManager();log.Clear();blocked=false;distance=20;
            match=new ArmyMatch();
            Assert.IsNull(match.Register(1,1,new[]{1,2,3,5,7},out a));
            Assert.IsNull(match.Register(2,2,new[]{9,10,11,13,15},out b));
            string Make(ArmyManager m,int k,int offset,int n)
            {
                m.AssignGeneral(0,offset+1+k*2);m.AssignGeneral(1,offset+2);
                Assert.IsNull(m.StartDeployment(Vector2Int.zero,Vector2Int.one));
                var rows=m.GetPlayerArmies();
                m.DisbandArmy(rows[1].ArmyID);
                string id=rows[0].ArmyID;
                Assert.IsNull(m.UpdateSoldiers(id,Units(k,n)));
                var p=FormationPlan.Default;
                if(offset>0&&turn)p.heading=180;
                m.SetFormation(id,p);
                return id;
            }
            left=Make(a,i,0,x);right=Make(b,j,8,y);
        }
        int X=>a.GetArmy(left).Value.SoldierCount;
        int Y=>b.GetArmy(right).Value.SoldierCount;
        void Step(double t=1)=>c.Advance(t,a,b,this);

        [Test]
        public void Matrix()
        {
            for(int i=0;i<4;i++)
            for(int j=0;j<4;j++)
            foreach(var counts in new[]{(1500,1500),(2100,1200),(75,110)})
            {
                Duel(i,j,counts.Item1,counts.Item2);
                int k=0;
                while(X>0&&Y>0&&k++<2000)Step();
                Assert.IsTrue(X==0||Y==0);
                Assert.AreEqual((X==0?1:0)+(Y==0?1:0),log.Count(e=>e.kind==CombatEvent.Destroyed));
                Assert.AreEqual(counts.Item1+counts.Item2-X-Y,log.Where(e=>e.kind==CombatEvent.Loss).Sum(e=>e.amount));
                Assert.IsFalse(c.Engaged(left)||c.Engaged(right));
                long old=c.Attacks;Step(5);Assert.AreEqual(old,c.Attacks);
                Debug.Log($"DUEL,{(UnitType)i},{(UnitType)j},{counts.Item1},{counts.Item2},{(X==Y?"draw":X>Y?"A":"B")},{k},{counts.Item1-X},{counts.Item2-Y}");
            }
        }

        [Test]
        public void RangeSightAndInterval()
        {
            Duel(2,0);
            distance=49;Step();Assert.Zero(c.Attacks);
            distance=36;blocked=true;Step();Assert.Zero(c.Attacks);
            blocked=false;Step();Assert.AreEqual(1,c.Attacks);
            Assert.IsTrue(log.Any(e=>e.shot));
            Step();Assert.AreEqual(1,c.Attacks);
            Step();Assert.AreEqual(2,c.Attacks);
            distance=60;Step();Assert.IsNull(c.Target(left));
            distance=15;Step();Assert.IsFalse(log.Last(e=>e.actor==left&&e.kind==CombatEvent.Attack).shot);
            b.EliminateArmy(right);Step();Assert.IsNull(c.Target(left));
            Assert.AreEqual(ArmyState.Idle,a.GetArmy(left).Value.ArmyState);
        }

        [Test]
        public void FixedClock()
        {
            Duel(1,3);Step(8);var result=(X,Y,c.Attacks);
            Duel(1,3);for(int i=0;i<480;i++)Step(1d/60);
            Assert.AreEqual(result,(X,Y,c.Attacks));
            Duel(1,3);c.rules.tick=.25;Step(8);
            Assert.AreEqual(32,c.Ticks);Assert.AreEqual(result,(X,Y,c.Attacks));
            Assert.IsTrue(log.Where(e=>e.kind==CombatEvent.Attack).GroupBy(e=>(e.actor,e.tick)).All(g=>g.Count()==1));
        }

        [Test]
        public void DeathAndSave()
        {
            Duel(3,0,5000,1);Step();
            Assert.AreEqual(0,Y);Assert.IsEmpty(b.GetPlayerArmies());
            Assert.IsFalse(b.Reserves().Contains(9));
            Assert.IsNull(match.Load(2,match.Save(2)));
            Assert.AreEqual(ArmyState.Disbanded,b.GetArmy(right).Value.ArmyState);
            Assert.NotNull(b.CreateArmy(9,"lost",Units(0,50),Vector2Int.one,out _));
            Assert.IsNull(b.CreateArmy(11,"reserve",Units(1,50),Vector2Int.one,out _));
            Assert.IsTrue(X>0&&X<5000);
        }

        [Test]
        public void DirectionAndPressure()
        {
            Duel(1,3);Step();int front=Y;
            Duel(1,3,1500,1500,false);Step();Assert.Less(Y,front);
            Duel(1,3);
            var side=FormationPlan.Default;side.heading=90;
            b.SetFormation(right,side);Step();
            Assert.Less(Y,front);
            Duel(2,0);distance=34;b.UpdateArmyState(right,ArmyState.Supporting);Step();
            Assert.AreEqual(ArmyState.Supporting,b.GetArmy(right).Value.ArmyState);
            Duel(1,3);b.UpdateArmyState(right,ArmyState.Retreating);Step();
            Assert.AreEqual(1500,X);Assert.Less(Y,1500);
            Duel(0,1,1,5000);Step();Assert.AreEqual(4998,Y);
        }

        [Test]
        public void AlliedUnitsNeverAttack()
        {
            Duel(0,0);
            Assert.IsNull(a.CreateArmy(3,"ally",Units(1,500),Vector2Int.one,out _));
            b.EliminateArmy(right);Step(3);
            Assert.Zero(c.Attacks);
        }
    }
}
