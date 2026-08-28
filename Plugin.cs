using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using PotionCraft.ManagersSystem;
using PotionCraft.ObjectBased.RecipeMap.RecipeMapItem.PathMapItem;
using PotionCraft.ObjectBased.Stack;
using PotionCraft.ObjectBased.Stack.StackItem;
using UnityEngine.InputSystem;

namespace PotionCraftGrindOnDemand
{
    [BepInPlugin(Guid, "Grind And Stir On Demand", "1.1.0")]
    [BepInProcess("Potion Craft.exe")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.msy.potioncraft.grindondemand";

        // Safety cap: each pass destroys or advances every leaf, so a handful of
        // passes is plenty. This only stops a pathological ingredient looping forever.
        private const int MaxGrindPasses = 200;

        private static ConfigEntry<Key> GrindKey;
        private static ConfigEntry<Key> StirKey;
        private static ConfigEntry<bool> GrindLeaves;
        private static ConfigEntry<bool> ShowLogMessages;

        private void Awake()
        {
            GrindKey = Config.Bind("Hotkeys", "GrindToMaxKey", Key.V,
                "Hotkey that instantly grinds the ingredient in the mortar to maximum.");
            StirKey = Config.Bind("Hotkeys", "StirToEndKey", Key.X,
                "Hotkey that stirs the potion to the end of the current ingredient path.");
            GrindLeaves = Config.Bind("General", "GrindLeaves", true,
                "Also break down the whole leaves, not just the powder pile. " +
                "Leave this on for a true full grind - turning it off can make the mortar " +
                "show whole leaves that the game already counts as ground.");
            ShowLogMessages = Config.Bind("General", "ShowLogMessages", false,
                "Log what happened on each keypress to the BepInEx console.");

            Logger.LogInfo($"Plugin {Guid} is loaded!");
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard[GrindKey.Value].wasPressedThisFrame) GrindContainedStackToMax();
            if (keyboard[StirKey.Value].wasPressedThisFrame) StirToEndOfPath();
        }

        // Hands the remaining path length to the game's own stirring accumulator.
        // IndicatorMapItem.DeleteSegmentsFromPath_FixedUpdate drains it a slice per
        // physics tick, exactly as a real stir does, so the movement stays animated
        // and the recipe's spoon marks are recorded at normal per-tick magnitudes.
        private void StirToEndOfPath()
        {
            var recipeMap = Managers.RecipeMap;
            if (recipeMap == null) return;

            // The game refuses to stir while philosopher's salt is settling; match that.
            if (recipeMap.philosophersSaltInCauldron.Count > 0)
            {
                if (ShowLogMessages.Value) Logger.LogInfo("Salt still in the cauldron - not stirring.");
                return;
            }

            PathMapItem path = recipeMap.path;
            var indicator = recipeMap.indicator;
            if (path == null || indicator == null) return;

            var remaining = path.GetFixedPathLength();
            if (remaining <= 0.001f)
            {
                if (ShowLogMessages.Value) Logger.LogInfo("No path left to stir along.");
                return;
            }

            indicator.lengthToDeleteFromPath = remaining;

            if (ShowLogMessages.Value) Logger.LogInfo($"Stirring to end of path (length {remaining:F2}).");
        }

        private void GrindContainedStackToMax()
        {
            var mortar = Managers.Ingredient?.mortar;
            if (mortar == null) return;

            var stack = mortar.ContainedStack;
            if (stack == null)
            {
                if (ShowLogMessages.Value) Logger.LogInfo("Nothing in the mortar to grind.");
                return;
            }

            if (GrindLeaves.Value) GrindAllLeaves(stack);

            // Max out the powder pile. Setting CurrentGrindStatus runs the game's own
            // UpdateOverallGrindStatus, which is what moves the potion on the map.
            var grinding = stack.substanceGrinding;
            var traverse = Traverse.Create(grinding);
            var ticksToFullGrind = traverse.Property<int>("GrindTicksToFullGrind").Value;
            traverse.Field<float>("grindTicksPerformed").Value = ticksToFullGrind;
            grinding.CurrentGrindStatus = 1f;

            stack.UpdateOverallGrindStatus();
            stack.UpdateGrindedSubstance();

            if (ShowLogMessages.Value)
                Logger.LogInfo($"Ground to max. overallGrindStatus = {stack.overallGrindStatus:F2}");
        }

        // Drives the game's own grind transition until every leaf is gone. Each
        // TryToGrind advances one leaf a stage or destroys it, and reports the change
        // back through IncreaseLeavesGrindStatus, so leavesGrindStatus stays honest.
        private static void GrindAllLeaves(Stack stack)
        {
            for (var pass = 0; pass < MaxGrindPasses; pass++)
            {
                var remaining = GetLiveLeaves(stack);
                if (remaining.Count == 0) return;

                foreach (var leaf in remaining)
                {
                    if (leaf == null || leaf.IsDestroyed) continue;
                    leaf.TryToGrind();
                }
            }
        }

        private static List<IngredientFromStack> GetLiveLeaves(Stack stack)
        {
            return stack.itemsFromThisStack
                        .OfType<IngredientFromStack>()
                        .Where(leaf => leaf != null && !leaf.IsDestroyed)
                        .ToList();
        }
    }
}
