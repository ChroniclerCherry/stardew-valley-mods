using System.Collections.Generic;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Locations;
using UpgradeEmptyCabins.Framework;

namespace UpgradeEmptyCabins
{
    /// <summary>
    /// Upgrade Empty Cabins 1.3.1 (by Cherry), modified so that:
    ///   1. an upgrade takes 3 days (counted on the host at the start of each day, skipping festival days like the vanilla counters),
    ///   2. a level-3 cabin gets a cellar number and a correct cellar door (the original leaves the door pointing at the host's cellar).
    /// Install on the host only.
    /// </summary>
    internal class ModEntry : Mod
    {
        private const int UpgradeDays = 3;

        private CommandHandler CommandHandler;

        public override void Entry(IModHelper helper)
        {
            I18n.Init(helper.Translation);
            GamePatcher.Apply(this.ModManifest.UniqueID, this.Monitor);
            this.CommandHandler = new CommandHandler(this.Monitor, this.AskForUpgrade);
            this.CommandHandler.Register(helper.ConsoleCommands);

            helper.Events.Input.ButtonPressed += this.OnButtonPressed;
            helper.Events.GameLoop.DayStarted += this.OnDayStarted;
            helper.Events.Multiplayer.PeerDisconnected += this.OnPeerDisconnected;
            helper.Events.Player.Warped += this.OnWarped;
        }

        /*********
        ** Events
        *********/
        private void OnButtonPressed(object sender, ButtonPressedEventArgs e)
        {
            if (!Context.CanPlayerMove)
                return;

            // same input check as the original mod (0 = Android, 1000 = SButton.MouseLeft)
            if ((int)Constants.TargetPlatform == 0)
            {
                if ((int)e.Button != 1000 || e.Cursor.GrabTile != e.Cursor.Tile)
                    return;
            }
            else if (!e.Button.IsActionButton())
                return;

            // the corner of Robin's counter
            if (Game1.currentLocation.Name != "ScienceHouse" || this.Helper.Input.GetCursorPosition().GrabTile != new Vector2(6, 19))
                return;

            this.AskForUpgrade();
        }

        private void OnDayStarted(object sender, DayStartedEventArgs e)
        {
            if (!Context.IsMainPlayer)
                return;

            // same rule as Building.dayUpdate: no counting on festival days (or in green rain in year 1)
            bool countsToday = !Utility.isFestivalDay(Game1.dayOfMonth, Game1.season) && (!Game1.isGreenRain || Game1.year > 1);
            this.ProcessPending(countDay: countsToday, announce: true);
            this.FixCabins();
        }

        private void OnPeerDisconnected(object sender, PeerDisconnectedEventArgs e)
        {
            // an owner who was blocking a finished upgrade may have just left
            if (Context.IsMainPlayer && Context.IsWorldReady)
                this.ProcessPending(countDay: false, announce: false);
        }

        private void OnWarped(object sender, WarpedEventArgs e)
        {
            // when the host walks into a cabin, make sure its cellar door is right
            if (e.IsLocalPlayer && e.NewLocation is Cabin)
                this.FixCabins();
        }

        /*********
        ** Ordering an upgrade
        *********/
        private void AskForUpgrade()
        {
            if (!Context.IsWorldReady)
                return;

            // the day counters only run on the host
            if (!Context.IsMainPlayer)
            {
                Game1.drawObjectDialogue(I18n.Robin_HostOnly());
                return;
            }

            if (Game1.netWorldState.Value.GetBuilderData("Robin") != null)
            {
                Game1.drawObjectDialogue(I18n.Robin_Busy());
                return;
            }

            // one upgrade at a time
            foreach (var pending in ModUtility.GetPending())
            {
                Game1.drawObjectDialogue(I18n.Robin_AlreadyUpgrading(ModUtility.GetCabinDescription(pending.building), pending.days));
                return;
            }

            List<Response> choices = new List<Response>();
            foreach (var emptyCabin in ModUtility.GetEmptyCabins())
            {
                string materials;
                switch (emptyCabin.indoors.upgradeLevel)
                {
                    case 0: materials = I18n.Robin_Hu1Materials(); break;
                    case 1: materials = I18n.Robin_Hu2Materials(); break;
                    case 2: materials = I18n.Robin_Hu3Materials(); break;
                    default: materials = null; break;
                }

                if (materials != null)
                    choices.Add(new Response(emptyCabin.building.GetIndoorsName(), ModUtility.GetCabinDescription(emptyCabin.building) + ": " + materials + "."));
            }

            if (choices.Count > 0)
            {
                choices.Add(new Response("Cancel", I18n.Menu_CancelOption()));
                Game1.currentLocation.createQuestionDialogue(I18n.Robin_WhichCabinQuestion(), choices.ToArray(), (Farmer _, string answer) =>
                {
                    Game1.activeClickableMenu = null;
                    this.OnSelectedHouseUpgrade(ModUtility.GetEmptyCabin(answer)?.building);
                });
            }
        }

        private void OnSelectedHouseUpgrade(Building cabin)
        {
            Game1.activeClickableMenu = null;
            Game1.player.canMove = true;

            if (cabin == null || !(cabin.GetIndoors() is Cabin indoors))
            {
                Game1.playSound("smallSelect");
                return;
            }

            // re-check: the menu may have been open for a while
            if (!Context.IsMainPlayer || indoors.IsOwnerActivated || ModUtility.TryGetPending(cabin, out _, out _))
            {
                Game1.playSound("smallSelect");
                return;
            }

            int level = indoors.upgradeLevel;
            ModUtility.UpgradeCost cost = ModUtility.GetCost(level);
            if (cost == null)
            {
                Game1.playSound("smallSelect");
                return;
            }

            if (Game1.player.Money < cost.Money)
            {
                Game1.drawObjectDialogue(Game1.content.LoadString("Strings\\UI:NotEnoughMoney3"));
                return;
            }

            if (cost.ItemId != null && !Game1.player.Items.ContainsId(cost.ItemId, cost.ItemCount))
            {
                string key = level == 0
                    ? "Strings\\Locations:ScienceHouse_Carpenter_NotEnoughWood"
                    : "Strings\\Locations:ScienceHouse_Carpenter_NotEnoughHardwood";
                Game1.drawObjectDialogue(Game1.content.LoadString(key, cost.ItemCount));
                return;
            }

            Game1.player.Money -= cost.Money;
            if (cost.ItemId != null)
                Game1.player.Items.ReduceId(cost.ItemId, cost.ItemCount);

            ModUtility.SetPending(cabin, level + 1, UpgradeDays);

            NPC robin = Game1.RequireCharacter("Robin");
            Game1.DrawDialogue(robin, "Data\\ExtraDialogue:Robin_HouseUpgrade_Accepted");
        }

        /*********
        ** Counting days and finishing
        *********/
        /// <summary>Advance and finish the upgrades in progress (host only).</summary>
        /// <param name="countDay">Whether this call counts as a new day.</param>
        /// <param name="announce">Whether to show on-screen messages.</param>
        private void ProcessPending(bool countDay, bool announce)
        {
            if (!Context.IsMainPlayer || !Context.IsWorldReady)
                return;

            foreach (var pending in ModUtility.GetPending())
            {
                Building building = pending.building;
                Cabin indoors = pending.indoors;
                int target = pending.target;
                int days = pending.days;
                string description = ModUtility.GetCabinDescription(building);

                // the level changed behind our back (for example the owner upgraded it themselves): give the payment back
                if (indoors.upgradeLevel != target - 1)
                {
                    this.CancelAndRefund(building, target, description);
                    continue;
                }

                if (countDay && days > 0)
                {
                    days--;
                    building.modData[ModUtility.KeyDays] = days.ToString();
                }

                if (days > 0)
                    continue;

                // the owner's own client owns their farmer data; changing it from the host while they are online would desync
                if (indoors.IsOwnerActivated)
                {
                    if (announce)
                        Game1.addHUDMessage(new HUDMessage(I18n.Hud_WaitingOwner(description)));
                    continue;
                }

                this.CompleteUpgrade(building, indoors, target, description);
            }
        }

        private void CompleteUpgrade(Building building, Cabin indoors, int target, string description)
        {
            // same steps as the original mod (and the vanilla Farmer.dayupdate)
            indoors.moveObjectsForHouseUpgrade(indoors.upgradeLevel + 1);
            indoors.upgradeLevel = indoors.upgradeLevel + 1;
            indoors.setMapForUpgradeLevel(indoors.upgradeLevel);
            ModUtility.ClearPending(building);

            if (indoors.upgradeLevel >= 3)
            {
                bool updated = false;
                ModUtility.FixCellar(indoors, this.Monitor, ref updated);
            }

            this.Monitor.Log($"Upgrade finished: {description} is now level {indoors.upgradeLevel}.", LogLevel.Info);
            Game1.addHUDMessage(new HUDMessage(I18n.Hud_UpgradeDone(description, indoors.upgradeLevel)));
        }

        private void CancelAndRefund(Building building, int target, string description)
        {
            ModUtility.UpgradeCost cost = ModUtility.GetCost(target - 1);
            if (cost != null)
            {
                Game1.player.Money += cost.Money;
                if (cost.ItemId != null)
                    Utility.CollectOrDrop(ItemRegistry.Create(cost.ItemId, cost.ItemCount));
            }

            ModUtility.ClearPending(building);
            this.Monitor.Log($"Upgrade of {description} to level {target} was cancelled (its level changed) and the cost was refunded.", LogLevel.Warn);
            Game1.addHUDMessage(new HUDMessage(I18n.Hud_Cancelled(description)));
        }

        /*********
        ** Cellar fix
        *********/
        private void FixCabins()
        {
            if (!Context.IsWorldReady || !Context.IsMainPlayer)
                return;

            bool assignmentsUpdated = false;
            foreach (GameLocation location in Game1.locations)
            {
                foreach (Building building in location.buildings)
                {
                    if (building.isCabin && building.GetIndoors() is Cabin cabin)
                        ModUtility.FixCellar(cabin, this.Monitor, ref assignmentsUpdated);
                }
            }
        }
    }
}
