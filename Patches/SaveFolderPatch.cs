using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BerryAP.Ap;
using HarmonyLib;

namespace BerryAP.Patches
{
    /// <summary>
    /// Every save path in the game is Path.Combine(persistentDataPath, "CloudSave", ...). This swaps the "CloudSave"
    /// text for <see cref="ApSaves.SubFolder"/> in each method that has it, so the game's own save code runs unchanged
    /// but on the AP folder. The NG+ unlock file (GlobalSaveData) moves too, so AP endings never touch the real one.
    /// </summary>
    [HarmonyPatch]
    public static class SaveFolderPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(SaveLoadManager), nameof(SaveLoadManager.SaveToSlot));
            yield return AccessTools.Method(typeof(SaveLoadManager), nameof(SaveLoadManager.SaveSlotInfoToSlot));
            yield return AccessTools.Method(typeof(SaveLoadManager), nameof(SaveLoadManager.LoadFromSlot));
            yield return AccessTools.Method(typeof(SaveLoadManager), nameof(SaveLoadManager.SaveGlobalSaveData));
            yield return AccessTools.Method(typeof(SaveLoadManager), nameof(SaveLoadManager.LoadGlobalSaveData));
            yield return AccessTools.Method(typeof(SaveSlotUI), nameof(SaveSlotUI.LoadInfoFromSlot));
            yield return AccessTools.Method(typeof(SaveSlot_DeleteButton), nameof(SaveSlot_DeleteButton.DeleteSaveSlot));
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
                                                                MethodBase original)
        {
            var subFolder = AccessTools.Method(typeof(ApSaves), nameof(ApSaves.SubFolder));
            int replaced = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Ldstr && (string)instruction.operand == "CloudSave")
                {
                    replaced++;
                    yield return new CodeInstruction(OpCodes.Call, subFolder).MoveLabelsFrom(instruction);
                }
                else
                {
                    yield return instruction;
                }
            }
            if (replaced == 0)
                Plugin.Logger.LogError($"[AP] Save redirect FAILED for {original.DeclaringType?.Name}.{original.Name}: " +
                                       "no \"CloudSave\" found (game update?). Vanilla saves may be at risk.");
        }
    }
}
