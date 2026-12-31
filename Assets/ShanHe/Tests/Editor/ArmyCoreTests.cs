using System;
using System.Linq;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace ShanHe.ThreeD.Tests
{
    public class ArmyCoreTests
    {
        ArmyMatch match;
        ArmyManager a, b;
        static readonly int[] Wei = { 1,2,3,5,7 };
        static readonly int[] Shu = { 9,10,11,13,15 };
        static readonly Vector2Int Hex = new Vector2Int(-4,8);
        static UnitComposition Shield(int n) => new UnitComposition(n,0,0,0);
        string First => a.GetPlayerArmies().Single(x => x.GeneralID == 1).ArmyID;

        [SetUp]
        public void Setup()
        {
            match = new ArmyMatch();
            Assert.IsNull(match.Register(17,1,Wei,out a));
            Assert.IsNull(match.Register(22,2,Shu,out b));
        }

        static void Start(ArmyManager manager, int g)
        {
            Assert.IsNull(manager.AssignGeneral(0,g));
            Assert.IsNull(manager.AssignGeneral(1,g+2));
            Assert.IsNull(manager.StartDeployment(Hex,Vector2Int.zero));
        }

        [Test]
        public void Catalog()
        {
            for (int f=1; f<=4; f++)
            {
                var ids = Enumerable.Range(8*f-7,8);
                Assert.IsTrue(ids.All(i => GeneralRoster.Faction(i)==f));
                foreach (UnitType t in Enum.GetValues(typeof(UnitType)))
                    Assert.AreEqual(2,ids.Count(i => GeneralRoster.Unit(i)==t));
            }
            Assert.AreEqual(32,Enumerable.Range(1,32).Select(GeneralRoster.Name).Distinct().Count());
            Assert.AreEqual("劉備",GeneralRoster.Name(13));
            Assert.AreEqual("張郃",GeneralRoster.Name(27));
        }

        [Test]
        public void InvalidRegistration()
        {
            Assert.NotNull(match.Register(0,1,Wei,out _));
            Assert.NotNull(match.Register(17,2,Shu,out _));
            Assert.NotNull(match.Register(3,5,Wei,out _));
            Assert.NotNull(match.Register(3,1,Wei,out _));
            Assert.NotNull(match.Register(3,2,Wei,out _));
            Assert.NotNull(match.Register(3,1,new[]{1,1,3,5,7},out _));
            Assert.NotNull(match.Register(3,1,new[]{1,2,3,4,5},out _));
            Assert.NotNull(match.Register(3,1,new[]{1,3,5,7},out _));
            Assert.NotNull(match.Register(3,1,new[]{1,3,5,7,99},out _));
            Assert.NotNull(match.Load(0,"{}"));
        }

        [Test]
        public void DraftAndLock()
        {
            Assert.NotNull(a.AssignGeneral(0,9));
            Assert.NotNull(a.AssignGeneral(0,8));
            Assert.NotNull(a.AssignGeneral(0,99));
            Assert.IsNull(a.AssignGeneral(0,2));
            Assert.NotNull(a.AssignGeneral(1,2));
            Assert.NotNull(a.StartDeployment(Hex,Hex));
            Assert.IsEmpty(a.GetPlayerArmies());
            Assert.IsNull(a.RemoveGeneral(0));
            CollectionAssert.Contains(a.Reserves(),2);
            Start(a,1);
            Assert.NotNull(a.RemoveGeneral(0));
            Assert.NotNull(a.AssignGeneral(1,5));
            Assert.NotNull(a.StartDeployment(Hex,Hex));
            Assert.AreEqual(3,a.Reserves().Length);
            Assert.AreEqual(3000,a.GetPlayerArmies().Sum(x=>x.SoldierCount));
            var first = a.GetArmy(First).Value;
            Assert.AreEqual(1500,first.UnitComposition.shield);
            Assert.AreEqual(17,first.PlayerID);
            Assert.AreEqual(1,first.FactionID);
            Assert.AreEqual(100,first.Morale);
            Assert.AreEqual(Hex,first.Position);
            Assert.AreEqual(ArmyState.Idle,first.ArmyState);
            Assert.Greater(first.CreatedAt,0);
        }

        [Test]
        public void Isolation()
        {
            Start(a,1);
            Start(b,9);
            var before = match.Save(17);
            Assert.IsNull(b.GetArmy(First));
            Assert.IsEmpty(b.GetFactionArmies(1));
            Assert.AreEqual(2,b.GetFactionArmies(2).Length);
            Assert.NotNull(b.UpdateFood(First,1));
            Assert.NotNull(b.DisbandArmy(First));
            Assert.NotNull(b.CreateArmy(1,"x",Shield(1),Hex,out _));
            Assert.NotNull(match.Load(22,before));
            var copy = a.GetArmy(First).Value.UnitComposition;
            copy.shield = 0;
            Assert.AreEqual(before,match.Save(17));
        }

        [Test]
        public void FourTypesLimitAndRelease()
        {
            Start(a,1);
            Assert.NotNull(a.CreateArmy(1,"dup",Shield(1),Hex,out _));
            Assert.NotNull(a.CreateArmy(5,"wrong",Shield(1),Hex,out _));
            Assert.IsNull(a.CreateArmy(5,"弓",new UnitComposition(0,0,100,0),Hex,out var bow));
            Assert.IsNull(a.CreateArmy(7,"騎",new UnitComposition(0,0,0,200),Hex,out var horse));
            Assert.IsNull(a.CreateArmy(2,"盾",Shield(10),Hex,out _));
            Assert.AreEqual(100,a.GetArmy(bow).Value.UnitComposition.archer);
            Assert.AreEqual(200,a.GetArmy(horse).Value.UnitComposition.cavalry);
            Assert.AreEqual(1500,a.GetPlayerArmies().Single(x=>x.GeneralID==3).UnitComposition.spear);
            Assert.AreEqual(5,a.GetPlayerArmies().Select(x=>x.ArmyID).Distinct().Count());
            Assert.AreEqual("Five army limit",a.CreateArmy(2,"six",Shield(1),Hex,out _));
            Assert.IsNull(a.DisbandArmy(bow));
            Assert.AreEqual(ArmyState.Disbanded,a.GetArmy(bow).Value.ArmyState);
            Assert.NotNull(a.UpdateArmyState(bow,ArmyState.Idle));
            Assert.NotNull(a.DisbandArmy(bow));
            CollectionAssert.Contains(a.Reserves(),5);
            Assert.IsNull(a.CreateArmy(5,"弓",new UnitComposition(0,0,1,0),Hex,out var next));
            Assert.AreNotEqual(next,bow);
            Assert.AreEqual(5,a.GetPlayerArmies().Length);
        }

        [Test]
        public void AtomicUpdates()
        {
            Start(a,1);
            var id = First;
            Assert.IsNull(a.UpdateSoldiers(id,Shield(5000)));
            Assert.AreEqual(5000,a.GetArmy(id).Value.SoldierCount);
            Assert.IsNull(a.UpdateMorale(id,0));
            Assert.IsNull(a.UpdateFood(id,43));
            Assert.IsNull(a.UpdatePosition(id,Vector2Int.one));
            for (int i=0;i<6;i++) Assert.IsNull(a.UpdateArmyState(id,(ArmyState)i));
            var before = match.Save(17);
            Assert.NotNull(a.UpdateSoldiers(id,Shield(-1)));
            Assert.NotNull(a.UpdateSoldiers(id,Shield(5001)));
            Assert.NotNull(a.UpdateSoldiers(id,new UnitComposition(int.MaxValue,int.MaxValue,0,0)));
            Assert.NotNull(a.UpdateSoldiers(id,new UnitComposition(1,1,0,0)));
            Assert.NotNull(a.UpdateMorale(id,101));
            Assert.NotNull(a.UpdateMorale(id,-1));
            Assert.NotNull(a.UpdateFood(id,-1));
            Assert.NotNull(a.UpdateArmyState(id,(ArmyState)77));
            Assert.NotNull(a.UpdateArmyState(id,ArmyState.Disbanded));
            Assert.NotNull(a.UpdateArmy(id,"bad",Shield(2),5,-1,Hex,ArmyState.Idle));
            Assert.AreEqual(before,match.Save(17));
        }

        [Test]
        public void DiskRoundTrip()
        {
            Start(a,1);
            var id = First;
            Assert.IsNull(a.UpdateArmy(id,"前軍",Shield(88),72,66,Hex,ArmyState.Retreating));
            Assert.IsNull(a.DisbandArmy(a.GetPlayerArmies().Single(x=>x.GeneralID==3).ArmyID));
            var path = Path.GetTempFileName();
            try
            {
                File.WriteAllText(path,match.Save(17));
                var restored = new ArmyMatch();
                Assert.IsNull(restored.Register(17,1,Wei,out var p));
                Assert.IsNull(restored.Load(17,File.ReadAllText(path)));
                Assert.AreEqual(match.Save(17),restored.Save(17));
                Assert.AreEqual(88,p.GetArmy(id).Value.SoldierCount);
                Assert.IsNull(p.CreateArmy(3,"槍",new UnitComposition(0,2,0,0),Hex,out var next));
                Assert.IsNull(a.GetArmy(next));
            }
            finally { File.Delete(path); }
        }

        [Test]
        public void RejectCorruptSnapshot()
        {
            Start(a,1);
            Start(b,9);
            var s = match.Save(17);
            var ids = a.GetPlayerArmies().Select(x=>x.ArmyID).ToArray();
            foreach (var bad in new[]{ "", "{", "{}", s.Replace(ids[0],ids[1]),
                s.Replace(ids[0],b.GetPlayerArmies()[0].ArmyID),
                s.Replace("\"morale\":100","\"morale\":101"),
                s.Replace("\"shield\":1500","\"shield\":1.5"),
                s.Replace("\"general\":1","\"general\":9"),
                s.Replace("\"state\":0","\"state\":20"),
                s.Replace("\"food\":0","\"food\":0,\"soldierCount\":4") })
            {
                Assert.AreNotEqual(s,bad);
                Assert.NotNull(match.Load(17,bad),bad);
                Assert.AreEqual(s,match.Save(17));
            }
        }
    }
}
