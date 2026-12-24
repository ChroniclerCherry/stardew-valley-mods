using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Locations;

namespace UpgradeEmptyCabins.Framework
{
    /// <summary>Console commands (same as the original mod, plus upgrade progress in list_cabins).</summary>
    internal class CommandHandler
    {
        private static readonly string[] RenovationIds =
        {
            "renovation_bedroom_open", "renovation_southern_open", "renovation_corner_open", "renovation_extendedcorner_open",
            "renovation_dining_open", "renovation_diningroomwall_open", "renovation_cubby_open", "renovation_farupperroom_open"
        };

        private readonly IMonitor Monitor;
        private readonly Action AskForUpgrade;

        public CommandHandler(IMonitor monitor, Action askForUpgrade)
        {
            this.Monitor = monitor;
            this.AskForUpgrade = askForUpgrade;
        }

        public void Register(ICommandHelper commandHelper)
        {
            commandHelper.Add("upgrade_cabins", "If Robin is free, show the menu to upgrade cabins.\n\nUsage:\n    upgrade_cabins", this.HandleUpgradeCabins);
            commandHelper.Add("list_cabins", "List all empty cabins in the save. The number before each cabin can be used in other commands, like `renovate_cabin 1` to renovate the first one.\n\nUsage:\n    list_cabins", this.HandleListCabins);
            commandHelper.Add("list_renovations", "List the renovation names that can be used with the `toggle_renovation` command.\n\nUsage:\n    list_renovations", this.HandleListRenovations);
            commandHelper.Add("renovate_cabin", "Remove cribs and add all extra rooms in an empty cabin.\n\nUsage:\n    renovate_cabin <cabin number>\n\nEnter `list_cabins` to see a list of cabin numbers.", this.HandleRenovateCabin);
            commandHelper.Add("set_crib_style", "Set the crib style for an empty cabin.\n\nUsage:\n    set_crib_style <cabin number> <style>\n\nEnter `list_cabins` to see a list of cabin numbers. The crib style should usually be '0' (none) or '1' (added).", this.HandleSetCribStyle);
            commandHelper.Add("toggle_renovation", "Toggle a renovation for an empty cabin.\n\nUsage:\n    toggle_renovation <cabin number> <renovation ID>\n\nEnter `list_cabins` to see a list of cabin numbers, and `list_renovations` for a list of renovation IDs.", this.HandleToggleRenovation);
        }

        private void HandleUpgradeCabins(string commandName, string[] args)
        {
            if (!this.AssertSaveLoaded(out string error))
                this.LogCommandError(commandName, error);
            else
                this.AskForUpgrade();
        }

        private void HandleListCabins(string commandName, string[] args)
        {
            if (!this.AssertSaveLoaded(out string error))
            {
                this.LogCommandError(commandName, error);
                return;
            }

            var cabins = ModUtility.GetEmptyCabins().ToArray();
            if (cabins.Length == 0)
            {
                this.Monitor.Log("You don't have any empty cabins in this save.", LogLevel.Info);
                return;
            }

            StringBuilder summary = new StringBuilder();
            summary.AppendLine($"You have {cabins.Length} empty cabin{(cabins.Length > 1 ? "s" : "")} in this save:");
            for (int i = 0; i < cabins.Length; i++)
            {
                Building cabin = cabins[i].building;
                Cabin indoors = cabins[i].indoors;

                string level;
                switch (indoors.upgradeLevel)
                {
                    case 0: level = "not upgraded yet."; break;
                    case 1: level = "upgrade level 1 (kitchen)."; break;
                    case 2: level = "upgrade level 2 (kitchen + extra rooms)."; break;
                    case 3: level = "upgrade level 3 (kitchen + extra rooms + cellar)."; break;
                    default: level = $"upgrade level {indoors.upgradeLevel}."; break;
                }

                summary.Append($"  {i + 1}. {ModUtility.GetCabinDescription(cabin)}, {level}");
                if (ModUtility.TryGetPending(cabin, out int target, out int days))
                    summary.Append(" ").Append(I18n.List_Upgrading(target, days));
                if (Game1.player.currentLocation == indoors)
                    summary.Append(" You are here.");
                summary.AppendLine();
            }
            summary.AppendLine().AppendLine("You can use the cabin number in other commands, like `renovate_cabin 1` to renovate the first cabin above.");
            this.Monitor.Log(summary.ToString(), LogLevel.Info);
        }

        private void HandleListRenovations(string commandName, string[] args)
        {
            if (!this.AssertSaveLoaded(out string error))
                this.LogCommandError(commandName, error);
            else
                this.Monitor.Log(string.Join(", ", RenovationIds), LogLevel.Info);
        }

        private void HandleRenovateCabin(string commandName, string[] args)
        {
            if (!this.AssertSaveLoaded(out string error) || !this.TryGetCabinFromArg(args, 0, out Building cabin, out Cabin indoors, out error))
            {
                this.LogCommandError(commandName, error);
                return;
            }

            if (indoors.upgradeLevel < 2)
            {
                this.Monitor.Log($"Can't apply renovations to {ModUtility.GetCabinDescription(cabin)}: cabins need upgrade level 2 for renovations, but it only has upgrade level {indoors.upgradeLevel}. You can run `upgrade_cabins` to upgrade it.", LogLevel.Error);
                return;
            }

            StringBuilder summary = new StringBuilder();
            summary.AppendLine($"Adding all renovations to {ModUtility.GetCabinDescription(cabin)}...");

            ISet<string> mail = indoors.owner.mailReceived;
            foreach (string renovationId in RenovationIds)
            {
                if (mail.Contains(renovationId))
                {
                    summary.AppendLine($"  - {renovationId}: already applied.");
                    continue;
                }

                if (renovationId == "renovation_diningroomwall_open")
                    mail.Remove(renovationId);
                else
                    mail.Add(renovationId);
                summary.AppendLine($"  - {renovationId}: added.");
            }

            indoors.cribStyle.Set(0);
            summary.AppendLine("  - cribs: removed.");
            this.Monitor.Log(summary.ToString(), LogLevel.Info);
        }

        private void HandleSetCribStyle(string commandName, string[] args)
        {
            int cribStyle = 0;
            if (!this.AssertSaveLoaded(out string error)
                || !this.TryGetCabinFromArg(args, 0, out Building cabin, out Cabin indoors, out error)
                || !ArgUtility.TryGetInt(args, 1, out cribStyle, out error, "int cribStyle"))
            {
                this.LogCommandError(commandName, error);
                return;
            }

            indoors.cribStyle.Value = cribStyle;
            this.Monitor.Log($"Crib style {cribStyle} set for {ModUtility.GetCabinDescription(cabin)}.", LogLevel.Info);
        }

        private void HandleToggleRenovation(string commandName, string[] args)
        {
            string renovationId = null;
            if (!this.AssertSaveLoaded(out string error)
                || !this.TryGetCabinFromArg(args, 0, out Building cabin, out Cabin indoors, out error)
                || !ArgUtility.TryGet(args, 1, out renovationId, out error, allowBlank: false, name: "string renovationId"))
            {
                this.LogCommandError(commandName, error);
                return;
            }

            StringBuilder summary = new StringBuilder();
            summary.AppendLine($"Toggling renovation '{renovationId}' for {ModUtility.GetCabinDescription(cabin)}...");

            ISet<string> mail = indoors.owner.mailReceived;
            if (renovationId == "renovation_diningroomwall_open")
            {
                if (mail.Add("renovation_dining_open"))
                {
                    mail.Remove(renovationId);
                    summary.AppendLine($"  Added 'renovation_dining_open' and removed '{renovationId}'.");
                }
                else if (mail.Contains("renovation_dining_open") && !mail.Contains("renovation_diningroomwall_open"))
                {
                    mail.Add(renovationId);
                    summary.AppendLine($"  Added '{renovationId}'.");
                }
                else
                {
                    mail.Remove(renovationId);
                    summary.AppendLine($"  Removed '{renovationId}'.");
                }
            }
            else if (mail.Contains(renovationId))
            {
                if (renovationId == "renovation_corner_open")
                {
                    mail.Remove("renovation_extendedcorner_open");
                    summary.AppendLine("  Removed 'renovation_extendedcorner_open'.");
                }
                if (renovationId == "renovation_dining_open" && mail.Contains("renovation_diningroomwall_open"))
                {
                    mail.Remove("renovation_diningroomwall_open");
                    summary.AppendLine("  Removed 'renovation_diningroomwall_open'.");
                }
                mail.Remove(renovationId);
                summary.AppendLine($"  Removed '{renovationId}'.");
            }
            else
            {
                if (renovationId == "renovation_extendedcorner_open")
                {
                    mail.Add("renovation_corner_open");
                    summary.AppendLine("  Added 'renovation_corner_open'.");
                }
                mail.Add(renovationId);
                summary.AppendLine($"  Added '{renovationId}'.");
            }
            this.Monitor.Log(summary.ToString(), LogLevel.Info);
        }

        private void LogCommandError(string commandName, string error)
        {
            this.Monitor.Log($"The '{commandName}' command failed: {error}. You can enter `help {commandName}` for instructions.", LogLevel.Error);
        }

        private bool AssertSaveLoaded(out string error)
        {
            if (!Context.IsWorldReady)
            {
                error = "you must load a save to use this command";
                return false;
            }
            error = null;
            return true;
        }

        private bool TryGetCabinFromArg(string[] args, int index, out Building cabin, out Cabin indoors, out string error)
        {
            if (!ArgUtility.TryGetInt(args, index, out int cabinNumber, out error, "int cabinNumber"))
            {
                cabin = null;
                indoors = null;
                return false;
            }

            var match = ModUtility.GetEmptyCabins().Skip(cabinNumber - 1).FirstOrDefault();
            cabin = match.building;
            indoors = match.indoors;
            if (cabinNumber < 1 || cabin == null || indoors == null)
            {
                cabin = null;
                indoors = null;
                error = $"required index {index} (cabinNumber) has value {cabinNumber}, which doesn't match any cabin listed by the `list_cabins` command";
                return false;
            }

            error = null;
            return true;
        }
    }
}
