using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Data;
using Extensions;
using Game.UI.Windows.Elements.ObjectInfoElements;
using Game.UI.Windows.Elements.PlanMissionElements;
using Game.UI.Windows.Elements.SpaceCraftConstructElements;
using HarmonyLib;
using Language;

namespace SolarExpanse.DryMassMatters
{
    /// <summary>
    /// Restores the spacecraft dry mass to the launch-vehicle payload check.
    ///
    /// Vanilla PMMissionParameter.CheckLV() calls SC.GetMass() and then throws
    /// the result away; the comparison only uses CargoAll.CargoCurrent. That
    /// lets a 42 t Falcon launch an 80 t Stratos as long as the cargo fits.
    /// The fuel calculation does include the dry mass, so the launch costs more
    /// than the advertised full-load price while the UI still reports 42 t of
    /// free capacity.
    ///
    /// The mod postfixes CheckLV() to require
    ///     cargo + spacecraft.GetMass() * spacecraftCount
    /// to fit in maxPayload * launchVehicleCount, and corrects the free-capacity
    /// line in the LV selection tooltip.
    /// </summary>
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "jason.solarexpanse.drymassmatters";
        public const string PluginName = "Dry Mass Matters";
        public const string PluginVersion = "1.1.0";

        internal static ManualLogSource Log;

        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<bool> Verbose;
        internal static ConfigEntry<bool> ShowDryMass;
        internal static ConfigEntry<bool> DetailedPayloadMessage;

        private void Awake()
        {
            Log = Logger;

            Enabled = Config.Bind(
                "General", "Enabled", true,
                "Include the spacecraft's dry mass in the launch-vehicle payload check.");

            ShowDryMass = Config.Bind(
                "Display", "ShowDryMass", true,
                "Show the spacecraft's dry mass in the cargo line and in the hover " +
                "card above cargo and propellant capacity.");

            DetailedPayloadMessage = Config.Bind(
                "Display", "DetailedPayloadMessage", true,
                "Replace the generic 'cannot lift this payload' Next-button tooltip with " +
                "the actual dry mass, cargo and lift capacity.");

            Verbose = Config.Bind(
                "Debug", "Verbose", false,
                "Log every payload check (mass, cargo, capacity) and over-mass blocks.");

            if (!Enabled.Value)
            {
                Log.LogInfo(PluginName + " loaded but disabled in the config.");
                return;
            }

            var harmony = new Harmony(PluginGuid);
            var applied = 0;

            var checkLv = AccessTools.Method(typeof(PMMissionParameter), "CheckLV");
            if (checkLv == null)
            {
                Log.LogWarning("PMMissionParameter.CheckLV not found; payload check not patched.");
            }
            else
            {
                harmony.Patch(
                    checkLv,
                    postfix: new HarmonyMethod(typeof(CheckLvPatch), nameof(CheckLvPatch.Postfix)));
                applied++;
            }

            var tooltipGetter = AccessTools.Method(typeof(PMTabSelectLV), "get_ArgsTooltip3");
            if (tooltipGetter == null)
            {
                Log.LogWarning("PMTabSelectLV.ArgsTooltip3 not found; capacity tooltip not patched.");
            }
            else
            {
                harmony.Patch(
                    tooltipGetter,
                    postfix: new HarmonyMethod(
                        typeof(CapacityTooltipPatch), nameof(CapacityTooltipPatch.Postfix)));
                applied++;
            }

            if (ShowDryMass.Value)
            {
                var constructRow = AccessTools.Method(
                    typeof(UISpacecraftConstructRow), "SetData");
                if (constructRow != null)
                {
                    harmony.Patch(
                        constructRow,
                        postfix: new HarmonyMethod(
                            typeof(DryMassRowPatches),
                            nameof(DryMassRowPatches.ConstructRowPostfix)));
                    applied++;
                }

                var rocketRow = AccessTools.Method(typeof(UIRowRocket), "SetData");
                if (rocketRow != null)
                {
                    harmony.Patch(
                        rocketRow,
                        postfix: new HarmonyMethod(
                            typeof(DryMassRowPatches),
                            nameof(DryMassRowPatches.RocketRowPostfix)));
                    applied++;
                }

                var constructTooltip = AccessTools.Method(
                    typeof(UISpacecraftConstructRow), "GetTooltip");
                if (constructTooltip == null)
                {
                    Log.LogWarning(
                        "UISpacecraftConstructRow.GetTooltip not found; build-row hover mass not patched.");
                }
                else
                {
                    harmony.Patch(
                        constructTooltip,
                        postfix: new HarmonyMethod(
                            typeof(DryMassRowPatches),
                            nameof(DryMassRowPatches.ConstructTooltipPostfix)));
                    applied++;
                }

                var rocketTooltip = AccessTools.Method(typeof(UIRowRocket), "GetTooltip");
                if (rocketTooltip == null)
                {
                    Log.LogWarning(
                        "UIRowRocket.GetTooltip not found; mission-row hover mass not patched.");
                }
                else
                {
                    harmony.Patch(
                        rocketTooltip,
                        postfix: new HarmonyMethod(
                            typeof(DryMassRowPatches),
                            nameof(DryMassRowPatches.RocketTooltipPostfix)));
                    applied++;
                }
            }

            if (DetailedPayloadMessage.Value)
            {
                var tabUpdate = AccessTools.Method(typeof(PMTab), "Update");
                if (tabUpdate == null)
                {
                    Log.LogWarning(
                        "PMTab.Update not found; detailed Next-button message not patched.");
                }
                else
                {
                    harmony.Patch(
                        tabUpdate,
                        postfix: new HarmonyMethod(
                            typeof(DryMassRowPatches),
                            nameof(DryMassRowPatches.NextTooltipPostfix)));
                    applied++;
                }
            }

            Log.LogInfo(PluginName + " " + PluginVersion + " loaded; " + applied +
                        " patch(es) applied.");
        }
    }

    /// <summary>
    /// Vanilla CheckLV() reaches its "can this LV lift it?" comparison with
    /// cargo only. After the vanilla call succeeds, enforce the missing term:
    /// the spacecraft dry mass (times the spacecraft count) must also fit.
    /// </summary>
    internal static class CheckLvPatch
    {
        internal static void Postfix(PMMissionParameter __instance, ref bool __result)
        {
            if (!__result || __instance == null)
                return;

            try
            {
                if (__instance.UseVirtualStorageForFuel)
                    return;

                var lv = __instance.LV;
                var sc = __instance.SC;
                var start = __instance.Start;
                if (lv == null || sc == null || start == null)
                    return;

                var spacecraftType = sc.GetTypeSpaceCraft();
                if (spacecraftType == null || spacecraftType.MagneticCatapult)
                    return;

                // Vanilla explicitly allows this cyclical-mission case without
                // an LV check (an orbit-only craft with no cargo); keep it.
                if (start.objectTypes != EObjectTypes.Orbit &&
                    start.objectTypes != EObjectTypes.Asteroid &&
                    start.objectTypes != EObjectTypes.Comet &&
                    __instance.ForCyclicalMission &&
                    spacecraftType.OrbitSC &&
                    (__instance.CargoAll == null ||
                     __instance.CargoAll.listCargo.Count == 0))
                    return;

                // Only the branches that actually compare payload against the
                // launch vehicle. The other CheckLV paths (no LV needed, orbit
                // starts, etc.) are left exactly as vanilla.
                if (!__instance.CheckLVFullListOrNone() && !__instance.NeedLvHermesCaseCargo())
                {
                    if (Plugin.Verbose.Value)
                    {
                        Plugin.Log.LogInfo(
                            "Payload check skipped: branch not applicable (start=" +
                            start.ObjectName + ", fullList=" +
                            __instance.CheckLVFullListOrNone() + ", hermes=" +
                            __instance.NeedLvHermesCaseCargo() + ").");
                    }
                    return;
                }

                var capacity = lv.GetLaunchVehicleType()
                                   .MaxPayloadOnThisObject(start, __instance.FlyCompany) *
                               __instance.LVCount;

                var cargo = __instance.CargoAll != null
                    ? __instance.CargoAll.CargoCurrent
                    : 0.0;
                var required = cargo + (double)sc.GetMass() * __instance.SCCount;

                // The Hermes branch also counts fuel that must be brought to
                // orbit; include it so the dry mass is added to the same base
                // the vanilla comparison uses.
                if (__instance.NeedLvHermesCaseCargo())
                {
                    var fuelNeed = __instance.FuelNeedToGetFuelToOrbit;
                    var available = __instance.StartHermesCaseDataCheckResources != null
                        ? __instance.StartHermesCaseDataCheckResources
                            .CheckResourcesInterface(__instance.FuelNeedToStart)
                        : 0.0;
                    required += fuelNeed - Math.Min(fuelNeed, available);
                }

                if (required <= capacity + 0.0001)
                {
                    if (Plugin.Verbose.Value)
                    {
                        Plugin.Log.LogInfo(
                            "Payload OK: " + sc.GetSpacecraftName() + " mass=" +
                            sc.GetMass().ToString("0.##") + " x" + __instance.SCCount +
                            ", cargo=" + cargo.ToString("0.##") + ", capacity=" +
                            capacity.ToString("0.##") + ", required=" +
                            required.ToString("0.##") + ".");
                    }
                    return;
                }

                __result = false;

                if (Plugin.Verbose.Value)
                {
                    Plugin.Log.LogInfo(
                        "Blocked over-mass launch: " +
                        required.ToString("0.##") + " t required (" +
                        cargo.ToString("0.##") + " t cargo + " +
                        ((double)sc.GetMass() * __instance.SCCount).ToString("0.##") +
                        " t spacecraft) vs " + capacity.ToString("0.##") +
                        " t capacity.");
                }
            }
            catch (Exception e)
            {
                // Never let the fix break the vanilla check; fall back to its
                // result if anything unexpected happens.
                Plugin.Log.LogDebug("Dry mass check failed: " + e.Message);
            }
        }
    }

    /// <summary>
    /// The LV selection tooltip computes free capacity as maxPayload - cargo,
    /// which is the same omission. Subtract the spacecraft dry mass too.
    /// </summary>
    internal static class CapacityTooltipPatch
    {
        internal static void Postfix(PMTabSelectLV __instance, ref object[] __result)
        {
            if (__result == null || __result.Length < 3 || __instance == null)
                return;

            try
            {
                var window = __instance.PlanMissionWindow;
                var parameter = window != null ? window.PMMissionParameter : null;
                if (parameter == null || parameter.LV == null ||
                    parameter.SC == null || parameter.Start == null)
                    return;

                var capacity = parameter.LV.GetLaunchVehicleType()
                                    .MaxPayloadOnThisObject(parameter.Start, parameter.FlyCompany) *
                                parameter.LVCount;

                var cargo = parameter.CargoAll != null
                    ? parameter.CargoAll.CargoCurrent
                    : 0.0;
                var used = cargo + (double)parameter.SC.GetMass() * parameter.SCCount;

                __result[2] = (capacity - used)
                    .ToPostfixString(LEManager.Get("UI.MassFormat"));
            }
            catch (Exception e)
            {
                Plugin.Log.LogDebug("Capacity tooltip fix failed: " + e.Message);
            }
        }
    }
}
