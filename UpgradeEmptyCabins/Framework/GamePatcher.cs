using System;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Locations;
using StardewValley.Menus;
using StardewValley.Objects;

namespace UpgradeEmptyCabins.Framework
{
    /// <summary>Lets the player edit beds, paint cabins and open the starter gift in empty cabins (unchanged from the original mod).</summary>
    internal static class GamePatcher
    {
        private static IMonitor Monitor;

        public static void Apply(string modId, IMonitor monitor)
        {
            Monitor = monitor;
            Harmony harmony = new Harmony(modId);

            harmony.Patch(
                original: AccessTools.Method(typeof(BedFurniture), nameof(BedFurniture.CanModifyBed)),
                postfix: new HarmonyMethod(typeof(GamePatcher), nameof(After_BedFurniture_CanModifyBed))
            );

            harmony.Patch(
                original: AccessTools.Method(typeof(CarpenterMenu), nameof(CarpenterMenu.HasPermissionsToPaint)),
                postfix: new HarmonyMethod(typeof(GamePatcher), nameof(After_CarpenterMenu_HasPermissionToPaint))
            );

            harmony.Patch(
                original: AccessTools.Method(typeof(Chest), nameof(Chest.dumpContents)),
                prefix: new HarmonyMethod(typeof(GamePatcher), nameof(Before_Chest_DumpContents)),
                postfix: new HarmonyMethod(typeof(GamePatcher), nameof(After_Chest_DumpContents))
            );
        }

        private static void After_BedFurniture_CanModifyBed(Farmer who, ref bool __result)
        {
            try
            {
                if (!__result && who != null)
                    __result = who.currentLocation is FarmHouse house && !house.IsOwnerActivated;
            }
            catch (Exception ex)
            {
                Monitor.Log($"Failed in {nameof(After_BedFurniture_CanModifyBed)}:\n{ex}", LogLevel.Error);
            }
        }

        private static void After_CarpenterMenu_HasPermissionToPaint(Building b, ref bool __result)
        {
            try
            {
                if (!__result)
                    __result = b != null && b.isCabin && b.GetIndoors() is Cabin cabin && !cabin.IsOwnerActivated;
            }
            catch (Exception ex)
            {
                Monitor.Log($"Failed in {nameof(After_CarpenterMenu_HasPermissionToPaint)}:\n{ex}", LogLevel.Error);
            }
        }

        private static void Before_Chest_DumpContents(Chest __instance, out bool __state)
        {
            __state = false;
            try
            {
                if (__instance.giftbox.Value && __instance.giftboxIsStarterGift.Value && __instance.Location is Cabin cabin && !cabin.IsOwnerActivated)
                {
                    __instance.giftboxIsStarterGift.Value = false;
                    __state = true;
                }
            }
            catch (Exception ex)
            {
                Monitor.Log($"Failed in {nameof(Before_Chest_DumpContents)} patch:\n{ex}", LogLevel.Error);
            }
        }

        private static void After_Chest_DumpContents(Chest __instance, bool __state)
        {
            try
            {
                if (__state)
                    __instance.giftboxIsStarterGift.Value = true;
            }
            catch (Exception ex)
            {
                Monitor.Log($"Failed in {nameof(After_Chest_DumpContents)} patch:\n{ex}", LogLevel.Error);
            }
        }
    }
}
