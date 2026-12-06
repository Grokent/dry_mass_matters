using System;
using System.Collections.Generic;
using System.Reflection;
using Data.ScriptableObject;
using Extensions;
using Game;
using Game.UI.Windows.Elements.ObjectInfoElements;
using Game.UI.Windows.Elements.PlanMissionElements;
using Game.UI.Windows.Elements.SpaceCraftConstructElements;
using HarmonyLib;
using Language;
using Manager;
using TMPro;
using UnityEngine.UI;

namespace SolarExpanse.DryMassMatters
{
    internal static class DryMassRowPatches
    {
        private static readonly FieldInfo ConstructCapacityField =
            AccessTools.Field(typeof(UISpacecraftConstructRow), "capacity");

        internal static void ConstructRowPostfix(UISpacecraftConstructRow __instance)
        {
            try
            {
                var data = __instance != null ? __instance.SpacecraftConstructRowData : null;
                var type = data != null ? data.SpacecraftType : null;
                if (type == null)
                    return;

                var capacity = ConstructCapacityField.GetValue(__instance) as TMP_Text;
                ShowInline(capacity, type,
                    MonoBehaviourSingleton<GameManager>.Instance.Player);
            }
            catch (Exception e)
            {
                Plugin.Log.LogDebug("Construct-row inline mass failed: " + e.Message);
            }
        }

        internal static void RocketRowPostfix(UIRowRocket __instance)
        {
            try
            {
                var data = __instance != null ? __instance.CurrentRowRocketData : null;
                var info = data != null ? data.GetSpacecraftInfo() : null;
                var type = info != null ? info.GetTypeSpaceCraft() : null;
                if (type == null)
                    return;

                ShowInline(__instance.capacityTextMeshPro, type, info.GetCompany());
            }
            catch (Exception e)
            {
                Plugin.Log.LogDebug("Rocket-row inline mass failed: " + e.Message);
            }
        }

        internal static void ConstructTooltipPostfix(
            UISpacecraftConstructRow __instance,
            ref (string, List<(string, string)>, string) __result)
        {
            try
            {
                var data = __instance != null ? __instance.SpacecraftConstructRowData : null;
                var type = data != null ? data.SpacecraftType : null;
                if (type == null)
                    return;

                AddMass(__result.Item2, type,
                    MonoBehaviourSingleton<GameManager>.Instance.Player);
            }
            catch (Exception e)
            {
                Plugin.Log.LogDebug("Construct-row mass tooltip failed: " + e.Message);
            }
        }

        internal static void RocketTooltipPostfix(
            UIRowRocket __instance,
            ref (string, List<(string, string)>, string) __result)
        {
            try
            {
                var data = __instance != null ? __instance.CurrentRowRocketData : null;
                var info = data != null ? data.GetSpacecraftInfo() : null;
                var type = info != null ? info.GetTypeSpaceCraft() : null;
                if (type == null)
                    return;

                AddMass(__result.Item2, type, info.GetCompany());
            }
            catch (Exception e)
            {
                Plugin.Log.LogDebug("Rocket-row mass tooltip failed: " + e.Message);
            }
        }

        internal static void NextTooltipPostfix(PMTab __instance)
        {
            DryMassUi.ApplyNextTooltip(__instance);
        }

        private static void ShowInline(
            TMP_Text capacity,
            SpacecraftType type,
            Company company)
        {
            if (capacity == null || string.IsNullOrEmpty(capacity.text))
                return;

            var format = LEManager.Get("UI.MassFormat");
            var mass = ((long)Math.Round(type.GetMass(company)))
                .ToPostfixString(format);

            // Keep the vanilla cargo value and its <sprite name=capacity> icon.
            capacity.text = "Mass " + mass + "  " + capacity.text;
        }

        private static void AddMass(
            List<(string, string)> stats,
            SpacecraftType type,
            Company company)
        {
            if (stats == null)
                return;

            var mass = ((long)Math.Round(type.GetMass(company)))
                .ToPostfixString(LEManager.Get("UI.MassFormat"));

            stats.Insert(0, ("UI.WindowSpacecraftInfo.Mass", mass));
        }
    }

    /// <summary>
    /// Replaces the generic payload tooltip with the actual numbers.
    /// </summary>
    internal static class DryMassUi
    {
        private static readonly FieldInfo NextButtonField =
            AccessTools.Field(typeof(PMTab), "buttonNext");

        private static readonly FieldInfo NextTooltipField =
            AccessTools.Field(typeof(PMTab), "buttonNextShowToolTip");

        internal static void ApplyNextTooltip(PMTab tab)
        {
            try
            {
                if (!(tab is PMTabSelectLV))
                    return;

                var button = NextButtonField.GetValue(tab) as Button;
                var tooltip = NextTooltipField.GetValue(tab) as ShowToolTip;
                if (button == null || tooltip == null || button.interactable)
                    return;

                var parameter = ((PMTabSelectLV)tab).PlanMissionWindow != null
                    ? ((PMTabSelectLV)tab).PlanMissionWindow.PMMissionParameter
                    : null;
                if (parameter == null || parameter.LV == null ||
                    parameter.SC == null || parameter.Start == null)
                    return;

                var spacecraftType = parameter.SC.GetTypeSpaceCraft();
                if (spacecraftType == null || spacecraftType.MagneticCatapult)
                    return;

                var capacity = parameter.LV.GetLaunchVehicleType()
                                   .MaxPayloadOnThisObject(parameter.Start, parameter.FlyCompany) *
                               parameter.LVCount;
                var cargo = parameter.CargoAll != null
                    ? parameter.CargoAll.CargoCurrent
                    : 0.0;
                var mass = (double)parameter.SC.GetMass() * parameter.SCCount;

                if (mass + cargo <= capacity + 0.0001)
                    return;

                var massText = ((long)Math.Round(mass)).ToString();
                var cargoText = ((long)Math.Round(cargo)).ToString();
                var capacityText = ((long)Math.Round(capacity)).ToString();

                tooltip.enabled = true;
                tooltip.CustomTextFromCode =
                    "Dry mass " + massText + "T plus cargo " + cargoText +
                    "T exceeds lift capacity of " + capacityText + "T";
            }
            catch (Exception e)
            {
                Plugin.Log.LogDebug("Next-button payload tooltip failed: " + e.Message);
            }
        }
    }
}
