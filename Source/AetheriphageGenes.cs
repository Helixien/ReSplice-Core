using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace ReSpliceCore
{
    public class Gene_CarnovoraexStomach : Gene
    {
        public override void Notify_IngestedThing(Thing thing, int numTaken)
        {
            base.Notify_IngestedThing(thing, numTaken);
            if (Active && ContainsMeat(thing))
            {
                FoodUtility.AddFoodPoisoningHediff(pawn, thing, FoodPoisonCause.DangerousFoodType);
            }
        }

        internal static bool ContainsMeat(Thing food)
        {
            return food is Building_NutrientPasteDispenser dispenser
                ? NextServingContainsMeat(dispenser)
                : FoodUtility.GetFoodKind(food) == FoodKind.Meat;
        }

        private static bool NextServingContainsMeat(Building_NutrientPasteDispenser dispenser)
        {
            Map map = dispenser.Map;
            if (map == null)
            {
                return false;
            }

            float needed = dispenser.def.building.nutritionCostPerDispense - 0.0001f;
            foreach (IntVec3 cell in dispenser.AdjCellsCardinalInBounds)
            {
                var things = cell.GetThingList(map);
                if (!things.Exists(thing => thing.IsHopper()))
                {
                    continue;
                }

                for (int i = things.Count - 1; i >= 0; i--)
                {
                    Thing feed = things[i];
                    if (!Building_NutrientPasteDispenser.IsAcceptableFeedstock(feed.def))
                    {
                        continue;
                    }

                    float nutrition = feed.stackCount * feed.GetStatValue(StatDefOf.Nutrition);
                    if (nutrition <= 0f)
                    {
                        continue;
                    }

                    if (FoodUtility.GetFoodKind(feed.def) == FoodKind.Meat)
                    {
                        return true;
                    }

                    needed -= nutrition;
                    if (needed <= 0f)
                    {
                        return false;
                    }
                }
            }
            return false;
        }
    }

    [HarmonyPatch]
    public static class CarnovaraexFoodSearch
    {
        [ThreadStatic] private static Pawn safeFoodOnly;
        [ThreadStatic] private static Pawn currentSearch;

        private readonly struct SafeFoodSearch : IDisposable
        {
            private readonly Pawn previous;

            public SafeFoodSearch(Pawn eater)
            {
                previous = safeFoodOnly;
                safeFoodOnly = eater;
            }

            public void Dispose()
            {
                safeFoodOnly = previous;
            }
        }

        internal static bool HasActiveGene(Pawn eater)
        {
            return eater?.genes?.GetGene(RS_DefOf.RS_CarnovoraexStomach)?.Active == true;
        }

        private static bool NeedsAlternative(Pawn eater, Thing food)
        {
            return food != null && eater != safeFoodOnly && HasActiveGene(eater)
                && Gene_CarnovoraexStomach.ContainsMeat(food);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(FoodUtility), nameof(FoodUtility.TryFindBestFoodSourceFor))]
        public static void BeginSearch(Pawn eater, out Pawn __state)
        {
            __state = currentSearch;
            currentSearch = eater;
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(FoodUtility), nameof(FoodUtility.TryFindBestFoodSourceFor))]
        public static void EndSearch(Pawn __state)
        {
            currentSearch = __state;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(FoodUtility), nameof(FoodUtility.TryFindBestFoodSourceFor))]
        public static void PreferSafeFood(Pawn getter, Pawn eater, bool desperate, ref Thing foodSource,
            ref ThingDef foodDef, bool canRefillDispenser, bool canUseInventory, bool canUsePackAnimalInventory,
            bool allowForbidden, bool allowCorpse, bool allowSociallyImproper, bool allowHarvest,
            bool forceScanWholeMap, bool ignoreReservations, bool calculateWantedStackCount, bool allowVenerated,
            FoodPreferability minPrefOverride, bool __result, Pawn __state)
        {
            if (!__result || __state == eater || !NeedsAlternative(eater, foodSource))
            {
                return;
            }

            using (new SafeFoodSearch(eater))
            {
                if (FoodUtility.TryFindBestFoodSourceFor(getter, eater, desperate, out Thing alternative,
                    out ThingDef alternativeDef, canRefillDispenser, canUseInventory, canUsePackAnimalInventory,
                    allowForbidden, allowCorpse, allowSociallyImproper, allowHarvest, forceScanWholeMap,
                    ignoreReservations, calculateWantedStackCount, allowVenerated, minPrefOverride))
                {
                    foodSource = alternative;
                    foodDef = alternativeDef;
                }
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(FoodUtility), nameof(FoodUtility.BestFoodInInventory))]
        public static void PreferSafeInventoryFood(Pawn holder, Pawn eater, FoodPreferability minFoodPref,
            FoodPreferability maxFoodPref, float minStackNutrition, bool allowDrug, bool allowVenerated, ref Thing __result)
        {
            eater ??= holder;
            if (currentSearch == eater || !NeedsAlternative(eater, __result))
            {
                return;
            }

            using (new SafeFoodSearch(eater))
            {
                __result = FoodUtility.BestFoodInInventory(holder, eater, minFoodPref, maxFoodPref,
                    minStackNutrition, allowDrug, allowVenerated) ?? __result;
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(FoodUtility), nameof(FoodUtility.BestFoodSourceOnMap))]
        public static void PreferSafeMapFood(Pawn getter, Pawn eater, bool desperate, ref ThingDef foodDef,
            FoodPreferability maxPref, bool allowPlant, bool allowDrug, bool allowCorpse, bool allowDispenserFull,
            bool allowDispenserEmpty, bool allowForbidden, bool allowSociallyImproper, bool allowHarvest,
            bool forceScanWholeMap, bool ignoreReservations, bool calculateWantedStackCount,
            FoodPreferability minPrefOverride, float? minNutrition, bool allowVenerated, ref Thing __result)
        {
            if (currentSearch == eater || !NeedsAlternative(eater, __result))
            {
                return;
            }

            using (new SafeFoodSearch(eater))
            {
                Thing alternative = FoodUtility.BestFoodSourceOnMap(getter, eater, desperate, out ThingDef alternativeDef,
                    maxPref, allowPlant, allowDrug, allowCorpse, allowDispenserFull, allowDispenserEmpty,
                    allowForbidden, allowSociallyImproper, allowHarvest, forceScanWholeMap, ignoreReservations,
                    calculateWantedStackCount, minPrefOverride, minNutrition, allowVenerated);
                if (alternative != null)
                {
                    __result = alternative;
                    foodDef = alternativeDef;
                }
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(FoodUtility), nameof(FoodUtility.WillEat), typeof(Pawn), typeof(Thing),
            typeof(Pawn), typeof(bool), typeof(bool))]
        public static void FilterFood(Pawn p, Thing food, ref bool __result)
        {
            if (__result && safeFoodOnly != null && p == safeFoodOnly && Gene_CarnovoraexStomach.ContainsMeat(food))
            {
                __result = false;
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(FoodUtility), "IsFoodSourceOnMapSociallyProper")]
        public static void FilterDispenser(Thing t, Pawn eater, ref bool __result)
        {
            if (__result && safeFoodOnly != null && eater == safeFoodOnly && t is Building_NutrientPasteDispenser
                && Gene_CarnovoraexStomach.ContainsMeat(t))
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch]
    public static class CarnovaraexFoodPacking
    {
        [ThreadStatic] private static Pawn carrier;

        [HarmonyPrefix]
        [HarmonyPatch(typeof(JobGiver_PackFood), "TryGiveJob")]
        public static void BeginPacking(Pawn pawn, out Pawn __state)
        {
            __state = carrier;
            carrier = CarnovaraexFoodSearch.HasActiveGene(pawn) ? pawn : null;
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(JobGiver_PackFood), "TryGiveJob")]
        public static void EndPacking(Pawn __state)
        {
            carrier = __state;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(FoodUtility), nameof(FoodUtility.FoodOptimality))]
        public static void PreferSafeMeal(Pawn eater, Thing foodSource, ref float __result)
        {
            if (carrier != null && eater == carrier && Gene_CarnovoraexStomach.ContainsMeat(foodSource))
            {
                __result -= 500f;
            }
        }
    }
}
