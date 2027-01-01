using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ShanHe.ThreeD
{
    // One trusted match owner. Give each player only the manager returned at registration.
    public sealed class ArmyMatch
    {
        readonly Dictionary<int, ArmyManager> players = new Dictionary<int, ArmyManager>();

        public string Register(int player, int faction, int[] selection, out ArmyManager manager)
        {
            manager = null;
            if (player <= 0 || players.ContainsKey(player)) return "Invalid or duplicate player";
            if (faction < 1 || faction > 4) return "Unknown faction";
            if (selection == null || selection.Length != ArmyManager.Limit ||
                selection.Distinct().Count() != ArmyManager.Limit) return "Select five distinct generals";
            if (selection.Any(g => !GeneralRoster.Exists(g) || GeneralRoster.Faction(g) != faction))
                return "Unknown general or wrong faction";
            if (selection.Select(GeneralRoster.Unit).Distinct().Count() != 4) return "Missing unit type";
            if (players.Values.Any(p => selection.Any(p.Owns))) return "General belongs to another player";
            manager = new ArmyManager(this, player, faction, selection);
            players.Add(player, manager);
            return null;
        }

        internal bool Used(string id) => players.Values.Any(p => p.GetArmy(id).HasValue);

        // Trusted local snapshots only. The roster comes from the match, never from the save.
        public string Save(int player) => players.TryGetValue(player, out var p) ? p.Save() : null;
        public string Load(int player, string json) => players.TryGetValue(player, out var p)
            ? p.Load(json, id => players.Values.Any(other => other != p && other.GetArmy(id).HasValue))
            : "Unknown player";
    }

    public sealed class ArmyManager
    {
        public const int Limit = 5, MaxSoldiers = 5000, InitialSoldiers = 1500, MaxMorale = 100;
        readonly ArmyMatch match;
        readonly int player, faction;
        readonly int[] selected;
        readonly int[] slots = new int[2];
        Dictionary<string, ArmyRecord> armies = new Dictionary<string, ArmyRecord>();
        bool started;
        HashSet<int> eliminated = new HashSet<int>();
        public int Revision { get; private set; }

        internal ArmyManager(ArmyMatch match, int player, int faction, int[] selection)
        {
            this.match = match;
            this.player = player;
            this.faction = faction;
            selected = selection.OrderBy(g => g).ToArray();
        }

        internal bool Owns(int general) => Array.IndexOf(selected, general) >= 0;
        public ArmyData? GetArmy(string id) => id != null && armies.TryGetValue(id, out var a)
            ? new ArmyData(a) : (ArmyData?)null;
        public ArmyData[] GetPlayerArmies() => armies.Values.Where(a => a.state != ArmyState.Disbanded)
            .Select(a => new ArmyData(a)).ToArray();
        public ArmyData[] GetFactionArmies(int id) => id == faction ? GetPlayerArmies() : Array.Empty<ArmyData>();
        public int[] Reserves() => selected.Where(g => started
            ? !eliminated.Contains(g) && !armies.Values.Any(a => a.general == g && a.state != ArmyState.Disbanded)
            : !slots.Contains(g)).ToArray();

        // Draft slots do not create commanderless armies.
        public string AssignGeneral(int slot, int general)
        {
            if (started) return "Commanders locked";
            if (slot < 0 || slot >= slots.Length || slots[slot] != 0) return "Invalid or occupied slot";
            if (!Owns(general)) return "General outside player roster";
            if (slots.Contains(general)) return "General already assigned";
            slots[slot] = general;
            return null;
        }

        public string RemoveGeneral(int slot)
        {
            if (started) return "Commanders locked";
            if (slot < 0 || slot >= slots.Length || slots[slot] == 0) return "No assigned general";
            slots[slot] = 0;
            return null;
        }

        public string StartDeployment(Vector2Int first, Vector2Int second)
        {
            if (started || slots.Contains(0)) return "Requires two draft commanders before start";
            var draft = new Dictionary<string, ArmyRecord>();
            for (int i = 0; i < slots.Length; i++)
            {
                int g = slots[i];
                var a = NewRecord(g, GeneralRoster.Name(g), UnitComposition.For(GeneralRoster.Unit(g), InitialSoldiers),
                    i == 0 ? first : second);
                string error = Validate(a, draft);
                if (error != null) return error;
                draft.Add(a.id, a);
            }
            armies = draft;
            started = true;
            return null;
        }

        ArmyRecord NewRecord(int general, string name, UnitComposition units, Vector2Int position)
        {
            string id;
            do id = Guid.NewGuid().ToString("N"); while (match.Used(id));
            return new ArmyRecord {
                id = id, player = player, faction = faction, general = general, name = name,
                units = units, morale = MaxMorale, q = position.x, r = position.y,
                createdAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                state = ArmyState.Idle, formation = Formation.Square, plan = FormationPlan.Default
            };
        }

        public string CreateArmy(int general, string name, UnitComposition units, Vector2Int position, out string id)
        {
            id = null;
            if (!started) return "Initial deployment required";
            if (eliminated.Contains(general)) return "Commander eliminated";
            var a = NewRecord(general, name, units, position);
            string error = Validate(a, armies);
            if (error != null) return error;
            armies.Add(a.id, a);
            Revision++;
            id = a.id;
            return null;
        }

        string Validate(ArmyRecord a, Dictionary<string, ArmyRecord> records, bool replacing = false)
        {
            if (a == null || !Guid.TryParseExact(a.id, "N", out var guid) || guid == Guid.Empty ||
                guid.ToString("N") != a.id || (!replacing && records.ContainsKey(a.id))) return "Invalid or duplicate army ID";
            if (a.player != player || a.faction != faction || !Owns(a.general)) return "Invalid player, faction or commander";
            if (string.IsNullOrWhiteSpace(a.name) || a.createdAt <= 0) return "Missing name or creation time";
            if (!Enum.IsDefined(typeof(ArmyState), a.state) || !a.plan.Valid || a.formation != a.plan.active) return "Invalid state or formation";
            if (a.morale < 0 || a.morale > MaxMorale) return "Morale outside 0-100";
            if (a.food < 0) return "Negative food";
            var u = a.units;
            if (u.shield < 0 || u.spear < 0 || u.archer < 0 || u.cavalry < 0 || u.Total > MaxSoldiers)
                return "Invalid soldier count";
            if (!u.Equals(UnitComposition.For(GeneralRoster.Unit(a.general), (int)u.Total)))
                return "Only commander's fixed unit allowed";
            if (a.state == ArmyState.Disbanded) return null;
            var others = records.Values.Where(b => b.state != ArmyState.Disbanded && b.id != a.id);
            if (others.Count() >= Limit) return "Five army limit";
            if (others.Any(b => b.general == a.general)) return "General already deployed";
            return null;
        }

        string Change(string id, Action<ArmyRecord> apply)
        {
            if (id == null || !armies.TryGetValue(id, out var old)) return "Army not found";
            if (old.state == ArmyState.Disbanded) return "Already disbanded";
            var next = old.Copy();
            apply(next);
            string error = Validate(next, armies, true);
            if (error == null) { armies[id] = next; Revision++; }
            return error;
        }

        public string UpdateArmy(string id, string name, UnitComposition units, int morale, int food,
            Vector2Int position, ArmyState state)
        {
            if (state == ArmyState.Disbanded) return "Use DisbandArmy";
            return Change(id, a => {
                a.name = name;
                a.units = units;
                a.morale = morale;
                a.food = food;
                a.q = position.x;
                a.r = position.y;
                a.state = state;
            });
        }

        public string SetFormation(string id, FormationPlan plan)
        {
            if (id == null || !armies.TryGetValue(id, out var record) || record.state == ArmyState.Disbanded)
                return "Army not active";
            if (!plan.Valid) return "Invalid formation";
            // Pose changes do not invalidate the hex or trigger a scene respawn.
            record.plan = plan;
            record.formation = plan.active;
            return null;
        }

        public string UpdateSoldiers(string id, UnitComposition units) => Change(id, a => a.units = units);
        public string UpdateMorale(string id, int value) => Change(id, a => a.morale = value);
        public string UpdateFood(string id, int value) => Change(id, a => a.food = value);
        public string UpdatePosition(string id, Vector2Int pos) => Change(id, a => { a.q = pos.x; a.r = pos.y; });
        public string UpdateArmyState(string id, ArmyState state) => state == ArmyState.Disbanded
            ? "Use DisbandArmy" : Change(id, a => a.state = state);
        public string DisbandArmy(string id) => Change(id, a => a.state = ArmyState.Disbanded);

        internal string ApplyLoss(string id,int amount)
        {
            if(!armies.TryGetValue(id,out var a)||amount<=0||amount>a.units.Total)return "Invalid losses";
            int count=(int)a.units.Total-amount;
            string error=Change(id,next=>{
                next.units=UnitComposition.For(GeneralRoster.Unit(next.general),count);
                if(count==0)next.state=ArmyState.Disbanded;
            });
            if(error==null&&count==0)eliminated.Add(a.general);
            return error;
        }

        public string EliminateArmy(string id)
        {
            var error = DisbandArmy(id);
            if (error == null) eliminated.Add(armies[id].general);
            return error;
        }

        [Serializable]
        class Snapshot
        {
            public int version, player, faction;
            public int[] selection;
            public ArmyRecord[] records;
        }

        [Serializable]
        class LossSnapshot : Snapshot
        {
            public int[] lost;
        }

        [Serializable]
        sealed class FormationSnapshot : LossSnapshot
        {
            public FormationPlan[] plans;
        }

        internal string Save()
        {
            if (!started) return null;
            var s = new FormationSnapshot { version = 3, lost = eliminated.OrderBy(g => g).ToArray() };
            s.player = player;
            s.faction = faction;
            s.selection = selected;
            s.records = armies.Values.OrderBy(a => a.id, StringComparer.Ordinal).ToArray();
            s.plans = s.records.Select(a => a.plan).ToArray();
            return JsonUtility.ToJson(s);
        }

        internal string Load(string json, Func<string,bool> usedElsewhere)
        {
            if (string.IsNullOrWhiteSpace(json)) return "Empty save";
            Snapshot s;
            try
            {
                s = JsonUtility.FromJson<Snapshot>(json);
                if (s?.version == 3) s = JsonUtility.FromJson<FormationSnapshot>(json);
                else if (s?.version == 2) s = JsonUtility.FromJson<LossSnapshot>(json);
            }
            catch (ArgumentException) { return "Malformed save"; }
            // Accept only our exact wire format. JsonUtility otherwise tolerates missing fields and coerces numbers.
            if (s == null || (s.version < 1 || s.version > 3) || s.player != player || s.faction != faction ||
                s.selection == null || !selected.SequenceEqual(s.selection) || s.records == null ||
                s.records.Length < slots.Length || JsonUtility.ToJson(s) != json) return "Invalid save format or roster";
            var draft = new Dictionary<string, ArmyRecord>();
            var plans = (s as FormationSnapshot)?.plans;
            if (s.version == 3 && plans?.Length != s.records.Length) return "Missing formation settings";
            for (int index = 0; index < s.records.Length; index++)
            {
                var a = s.records[index];
                if (a == null) return "Missing army";
                if (plans != null) a.plan = plans[index];
                else
                {
                    if (a.formation != Formation.Unspecified) return "Invalid legacy formation";
                    a.plan = FormationPlan.Default;
                    a.formation = a.plan.active;
                }
                string error = Validate(a, draft);
                if (error != null) return error;
                if (usedElsewhere(a.id)) return "Duplicate ID in match";
                draft.Add(a.id, a);
            }
            var lost = new HashSet<int>();
            if (s is LossSnapshot v2)
            {
                if (v2.lost == null || (s.version == 2 && v2.lost.Length == 0)) return "Missing eliminated commanders";
                foreach (int g in v2.lost)
                    if (!lost.Add(g) || !draft.Values.Any(a => a.general == g) ||
                        draft.Values.Any(a => a.general == g && a.state != ArmyState.Disbanded))
                        return "Invalid eliminated commander";
            }
            eliminated = lost;
            armies = draft;
            started = true;
            Revision++;
            return null;
        }
    }
}
