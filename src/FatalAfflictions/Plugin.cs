using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Peak.Afflictions;
using Photon.Pun;
using UnityEngine;
using Vector3 = UnityEngine.Vector3;

namespace FatalAfflictions;

[BepInAutoPlugin]
public partial class Plugin : BaseUnityPlugin {
    internal static ManualLogSource Log { get; private set; } = null!;
        
    internal static ConfigEntry<bool> EnablePoison { get; private set; } = null!;
    internal static ConfigEntry<bool> EnableInjury { get; private set; } = null!;
    internal static ConfigEntry<bool> EnableThorns { get; private set; } = null!;
    internal static ConfigEntry<bool> EnableCold { get; private set; } = null!;
    internal static ConfigEntry<bool> EnableCurse { get; private set; } = null!;
    internal static ConfigEntry<bool> EnableDrowsy { get; private set; } = null!;
    internal static ConfigEntry<bool> EnableWeight { get; private set; } = null!;
    internal static ConfigEntry<bool> EnableHot { get; private set; } = null!;
    
    private void Awake() {
        Log = Logger;
        Log.LogInfo($"Plugin {Name} is loaded!");
        
        EnablePoison = Config.Bind("Fatal Status Effects", "EnablePoison", true, "Enable instant death for Poison status (default)");
        EnableInjury = Config.Bind("Fatal Status Effects", "EnableInjury", true, "Enable instant death for Injury status (default)");
        EnableThorns = Config.Bind("Fatal Status Effects", "EnableThorns", true, "Enable instant death for Thorns status (default)");
        EnableCold = Config.Bind("Fatal Status Effects", "EnableCold", false, "Enable instant death for Cold status");
        EnableCurse = Config.Bind("Fatal Status Effects", "EnableCurse", false, "Enable instant death for Curse status");
        EnableDrowsy = Config.Bind("Fatal Status Effects", "EnableDrowsy", false, "Enable instant death for Drowsy status");
        EnableWeight = Config.Bind("Fatal Status Effects", "EnableWeight", false, "Enable instant death for Weight status");
        EnableHot = Config.Bind("Fatal Status Effects", "EnableHot", false, "Enable instant death for Hot status");
        
        Harmony harmony = new("com.github.Ryocery.FatalAfflictionsMod");
        
        try {
            harmony.PatchAll();
        } catch (System.Exception ex) {
            Log.LogError($"Mod failed to load: {ex}");
        }
    }
}

[HarmonyPatch(typeof(CharacterAfflictions))]
public class FatalAfflictionsPatch {
    private static readonly HashSet<Character> charactersBeingKilled = new();

    [HarmonyPrefix]
    [HarmonyPatch("AddStatus", typeof(CharacterAfflictions.STATUSTYPE), typeof(float), typeof(bool))]
    public static bool AddStatusPrefix(CharacterAfflictions __instance, CharacterAfflictions.STATUSTYPE statusType,
        float amount, bool fromRPC = false) {
        return CheckForFatalAfflictions(__instance, statusType, amount);
    }

    [HarmonyPrefix]
    [HarmonyPatch("SetStatus", typeof(CharacterAfflictions.STATUSTYPE), typeof(float))]
    public static bool SetStatusPrefix(CharacterAfflictions __instance, CharacterAfflictions.STATUSTYPE statusType,
        float amount) {
        return CheckForFatalAfflictions(__instance, statusType, amount);
    }

    private static bool CheckForFatalAfflictions(CharacterAfflictions __instance,
        CharacterAfflictions.STATUSTYPE statusType, float amount) {
        try {
            if (amount <= 0) return true;

            if (!PhotonNetwork.IsMasterClient) {
                return true;
            }

            if (__instance.character.data.dead ||
                __instance.character.warping ||
                __instance.physicalThorns == null ||
                __instance.physicalThorns.Any(t => t == null) ||
                charactersBeingKilled.Contains(__instance.character) ||
                __instance.HasAfflictionType(Affliction.AfflictionType.BingBongShield, out _)) {
                return true;
            }

            List<CharacterAfflictions.STATUSTYPE> forbiddenStatuses = [];

            if (Plugin.EnablePoison.Value) forbiddenStatuses.Add(CharacterAfflictions.STATUSTYPE.Poison);
            if (Plugin.EnableInjury.Value) forbiddenStatuses.Add(CharacterAfflictions.STATUSTYPE.Injury);
            if (Plugin.EnableThorns.Value) forbiddenStatuses.Add(CharacterAfflictions.STATUSTYPE.Thorns);
            if (Plugin.EnableCold.Value) forbiddenStatuses.Add(CharacterAfflictions.STATUSTYPE.Cold);
            if (Plugin.EnableCurse.Value) forbiddenStatuses.Add(CharacterAfflictions.STATUSTYPE.Curse);
            if (Plugin.EnableDrowsy.Value) forbiddenStatuses.Add(CharacterAfflictions.STATUSTYPE.Drowsy);
            if (Plugin.EnableWeight.Value) forbiddenStatuses.Add(CharacterAfflictions.STATUSTYPE.Weight);
            if (Plugin.EnableHot.Value) forbiddenStatuses.Add(CharacterAfflictions.STATUSTYPE.Hot);

            if (forbiddenStatuses.Contains(statusType)) {
                Plugin.Log.LogInfo($"Forbidden status type detected: {statusType}, attempting instant kill.");
                charactersBeingKilled.Add(__instance.character);
                __instance.character.StartCoroutine(CleanupAfterDeath(__instance.character));
                Vector3 deathPosition = __instance.character.Center;
                __instance.character.refs.view.RPC("RPCA_Die", RpcTarget.All, deathPosition);
                return false;
            }

            return true;
        }
        catch (System.Exception ex) {
            Plugin.Log.LogError($"Exception in status patch: {ex}");
            return true;
        }
    }

    private static System.Collections.IEnumerator CleanupAfterDeath(Character character) {
        yield return new WaitForSeconds(2f);
        charactersBeingKilled.Remove(character);
    }
}
    