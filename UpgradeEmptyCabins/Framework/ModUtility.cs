using System.Collections.Generic;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Locations;

namespace UpgradeEmptyCabins.Framework
{
    internal static class ModUtility
    {
        /*********
        ** Pending upgrades are kept in the cabin building's modData (saved with the game).
        ** We deliberately do NOT use Building.daysUntilUpgrade: if that is > 0 with no upgradeName,
        ** the game turns the building into a Well when the counter ends.
        *********/
        public const string KeyTarget = "Cherry.UpgradeEmptyCabins/TargetLevel";
        public const string KeyDays = "Cherry.UpgradeEmptyCabins/DaysLeft";

        /// <summary>Cabins whose owner is not currently online (no owner, unclaimed, or an offline farmhand).</summary>
        public static IEnumerable<(Building building, Cabin indoors)> GetEmptyCabins()
        {
            foreach (GameLocation location in Game1.locations)
            {
                foreach (Building building in location.buildings)
                {
                    if (building.isCabin && building.GetIndoors() is Cabin indoors && !indoors.IsOwnerActivated)
                        yield return (building, indoors);
                }
            }
        }

        public static (Building building, Cabin indoors)? GetEmptyCabin(string name)
        {
            foreach (var pair in GetEmptyCabins())
            {
                if (pair.building.GetIndoorsName() == name)
                    return pair;
            }
            return null;
        }

        public static string GetCabinDescription(Building cabin)
        {
            string skin = cabin.skinId.Value;
            string cabinName = string.IsNullOrEmpty(skin) ? "Stone Cabin" : skin;
            GameLocation parent = cabin.GetParentLocation();
            return $"{cabinName} at {parent.DisplayName} tile position {cabin.tileX.Value + 2} {cabin.tileY.Value + 1}";
        }

        /*********
        ** Pending upgrades
        *********/
        public static bool TryGetPending(Building building, out int targetLevel, out int daysLeft)
        {
            targetLevel = 0;
            daysLeft = 0;
            return building.modData.TryGetValue(KeyTarget, out string target)
                && int.TryParse(target, out targetLevel)
                && building.modData.TryGetValue(KeyDays, out string days)
                && int.TryParse(days, out daysLeft);
        }

        public static void SetPending(Building building, int targetLevel, int daysLeft)
        {
            building.modData[KeyTarget] = targetLevel.ToString();
            building.modData[KeyDays] = daysLeft.ToString();
        }

        public static void ClearPending(Building building)
        {
            building.modData.Remove(KeyTarget);
            building.modData.Remove(KeyDays);
        }

        /// <summary>All cabins with an upgrade in progress.</summary>
        public static List<(Building building, Cabin indoors, int target, int days)> GetPending()
        {
            var list = new List<(Building, Cabin, int, int)>();
            foreach (GameLocation location in Game1.locations)
            {
                foreach (Building building in location.buildings)
                {
                    if (building.isCabin && building.GetIndoors() is Cabin indoors && TryGetPending(building, out int target, out int days))
                        list.Add((building, indoors, target, days));
                }
            }
            return list;
        }

        /*********
        ** Costs (same as the vanilla house upgrade)
        *********/
        public sealed class UpgradeCost
        {
            public int Money;
            public string ItemId;
            public int ItemCount;
        }

        /// <summary>The cost of upgrading a cabin that is currently at the given level, or null if it is already at the maximum.</summary>
        public static UpgradeCost GetCost(int currentLevel)
        {
            switch (currentLevel)
            {
                case 0: return new UpgradeCost { Money = 10000, ItemId = "(O)388", ItemCount = 450 };   // wood
                case 1: return new UpgradeCost { Money = 65000, ItemId = "(O)709", ItemCount = 100 };   // hardwood
                case 2: return new UpgradeCost { Money = 100000, ItemId = null, ItemCount = 0 };
                default: return null;
            }
        }

        /*********
        ** Cellar fix
        *********/
        /// <summary>
        /// Make sure a level-3 cabin has a cellar number and that its cellar door points to it.
        /// Without this, the door keeps pointing at the host's cellar, and leaving that cellar drops you in the main farmhouse.
        /// Host only. Returns false if there was no free cellar.
        /// </summary>
        public static bool FixCellar(Cabin cabin, IMonitor monitor, ref bool assignmentsUpdated)
        {
            if (!Context.IsMainPlayer || !cabin.HasOwner || cabin.upgradeLevel < 3)
                return true;

            bool wasMissing = cabin.GetCellarName() == null;
            if (wasMissing && !assignmentsUpdated)
            {
                Game1.updateCellarAssignments();
                assignmentsUpdated = true;
            }

            string name = cabin.GetCellarName();
            if (name == null)
            {
                monitor.LogOnce($"No free cellar for {cabin.NameOrUniqueName}: there are more players/cabins than cellars. Its cellar door cannot be fixed.", LogLevel.Warn);
                return false;
            }

            // idempotent: rewrites the door to the right cellar, harmless if it was already correct
            cabin.createCellarWarps();
            if (wasMissing)
                monitor.Log($"Assigned {name} to {cabin.NameOrUniqueName} and rewrote its cellar door.", LogLevel.Info);
            return true;
        }
    }
}
