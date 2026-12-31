using NUnit.Framework;
using UnityEngine;

namespace ShanHe.ThreeD.Tests
{
    public class ArmyLossTests
    {
        [Test]
        public void LossIsPermanentAcrossSave()
        {
            var match=new ArmyMatch();
            Assert.IsNull(match.Register(1,1,new[]{1,2,3,5,7},out var manager));
            Assert.IsNull(manager.AssignGeneral(0,1));
            Assert.IsNull(manager.AssignGeneral(1,3));
            Assert.IsNull(manager.StartDeployment(Vector2Int.zero,Vector2Int.one));
            var a=manager.GetPlayerArmies()[0];
            Assert.IsNull(manager.EliminateArmy(a.ArmyID));
            Assert.AreEqual(1,manager.GetPlayerArmies().Length);
            var restored=new ArmyMatch();
            Assert.IsNull(restored.Register(1,1,new[]{1,2,3,5,7},out var other));
            Assert.IsNull(restored.Load(1,match.Save(1)));
            CollectionAssert.DoesNotContain(other.Reserves(),a.GeneralID);
            Assert.NotNull(other.CreateArmy(a.GeneralID,"lost",a.UnitComposition,a.Position,out _));
            Assert.IsNull(other.CreateArmy(2,"reserve",new UnitComposition(100,0,0,0),a.Position,out _));
        }
    }
}
