using System;
using UnityEngine;

namespace ShanHe.ThreeD
{
    public enum UnitType { ShieldInfantry, SpearInfantry, Archer, Cavalry }
    public enum ArmyState { Idle, Moving, Fighting, Retreating, Occupying, Defending, Disbanded, Supporting }
    public enum Formation { Unspecified, Line, Column, Square, Loose }

    // V1 roster order within each faction. Never derive IDs from display names.
    public static class GeneralRoster
    {
        static readonly string[] Names = {
            "曹仁","典韋","曹操","徐晃","夏侯淵","于禁","張遼","曹純",
            "魏延","關興","張飛","馬岱","劉備","黃忠","趙雲","馬超",
            "孫權","周泰","韓當","丁奉","太史慈","黃蓋","甘寧","凌統",
            "袁紹","淳于瓊","張郃","高覽","麴義","袁譚","顏良","文醜"
        };

        public static bool Exists(int id) => id >= 1 && id <= Names.Length;
        static int Index(int id) => Exists(id) ? id - 1 : throw new ArgumentOutOfRangeException(nameof(id));
        public static string Name(int id) => Names[Index(id)];
        public static int Faction(int id) => Index(id) / 8 + 1;
        public static UnitType Unit(int id) => (UnitType)(Index(id) % 8 / 2);
    }

    [Serializable]
    public struct UnitComposition
    {
        public int shield, spear, archer, cavalry;
        public long Total => (long)shield + spear + archer + cavalry;
        public UnitComposition(int shield, int spear, int archer, int cavalry)
        {
            this.shield = shield;
            this.spear = spear;
            this.archer = archer;
            this.cavalry = cavalry;
        }

        internal static UnitComposition For(UnitType type, int count) => type switch
        {
            UnitType.ShieldInfantry => new UnitComposition(count,0,0,0),
            UnitType.SpearInfantry => new UnitComposition(0,count,0,0),
            UnitType.Archer => new UnitComposition(0,0,count,0),
            UnitType.Cavalry => new UnitComposition(0,0,0,count),
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
    }

    // Wire record is internal. Consumers get detached value snapshots only.
    [Serializable]
    internal sealed class ArmyRecord
    {
        public string id, name;
        public int player, faction, general, morale, food, q, r;
        public long createdAt;
        public ArmyState state;
        public Formation formation;
        [NonSerialized] public FormationPlan plan;
        public UnitComposition units;
        public ArmyRecord Copy() => (ArmyRecord)MemberwiseClone();
    }

    public readonly struct ArmyData
    {
        public string ArmyID { get; }
        public int PlayerID { get; }
        public int FactionID { get; }
        public int GeneralID { get; }
        public string ArmyName { get; }
        public UnitComposition UnitComposition { get; }
        public int SoldierCount => checked((int)UnitComposition.Total);
        public int Morale { get; }
        public int Food { get; }
        public Vector2Int Position { get; }
        public ArmyState ArmyState { get; }
        public Formation Formation { get; }
        public FormationPlan Layout { get; }
        public long CreatedAt { get; }

        internal ArmyData(ArmyRecord a)
        {
            ArmyID = a.id;
            PlayerID = a.player;
            FactionID = a.faction;
            GeneralID = a.general;
            ArmyName = a.name;
            UnitComposition = a.units;
            Morale = a.morale;
            Food = a.food;
            Position = new Vector2Int(a.q, a.r);
            ArmyState = a.state;
            Formation = a.formation;
            Layout = a.plan;
            CreatedAt = a.createdAt;
        }
    }
}
