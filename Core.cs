using HarmonyLib;
using MelonLoader;
using SteamShelf;
using SteamShelf.Placeables;
using SteamShelf.PlayerTools;
using UnityEngine;

[assembly: MelonInfo(typeof(BoxroomSoundSquare.Core), "Sound Square", "1.0.0-beta.7", "MidgetBrony")]
[assembly: MelonGame("NestedLoop", "BOXROOM")]

namespace BoxroomSoundSquare;

public sealed class Core : MelonMod
{
    internal const string PlaceableId = "BoxroomSoundSquare_Trigger";
    internal static PlaceableData Data;
    internal static Sprite Icon;

    public override void OnInitializeMelon()
    {
        Data = ScriptableObject.CreateInstance<PlaceableData>();
        Data.ID = PlaceableId;
        Data.DisplayName = "Sound Square";
        Data.DisplayDescription = "Plays a sound when crossed. Visible while constructing; invisible in normal play.";
        Data.IsLoadedFromMod = true;
        Data.PlacementType = PlacementType.Prop;
        Data.ModScale = 1f;
        Data.SetToolType(EToolType.Placeable);
        Icon = SoundSquareArt.CreateIcon();

        RegisterLive();
        LoggerInstance.Msg("Registered Sound Square Beta 1.0 update 7 in BOXROOM's Mods catalogue.");
    }

    public override void OnDeinitializeMelon()
    {
        SoundSquareFmod.Shutdown();
        if (Icon != null)
        {
            Texture texture = Icon.texture;
            UnityEngine.Object.Destroy(Icon);
            if (texture != null) UnityEngine.Object.Destroy(texture);
        }
        if (Data != null) UnityEngine.Object.Destroy(Data);
        Icon = null;
        Data = null;
    }

    private static void RegisterLive()
    {
        if (Data == null || !Singleton<PlaceableManager>.HasInstance()) return;
        PlaceableManager manager = Singleton<PlaceableManager>.Instance;
        if (manager.AllPlaceables != null &&
            manager.AllPlaceables.All(item => item == null || item.ID != PlaceableId))
            manager.AllPlaceables.Insert(0, Data);

        var modPlaceables = AccessTools.Field(typeof(PlaceableManager), "modsPlaceables")
            ?.GetValue(manager) as List<PlaceableData>;
        if (modPlaceables != null && modPlaceables.All(item => item == null || item.ID != PlaceableId))
            modPlaceables.Insert(0, Data);
    }
}

[HarmonyPatch(typeof(ModsPlaceableLoader), nameof(ModsPlaceableLoader.LoadPlaceableData))]
internal static class LoadSoundSquarePatch
{
    private static void Postfix(ref Task<List<PlaceableData>> __result) => __result = Append(__result);

    private static async Task<List<PlaceableData>> Append(Task<List<PlaceableData>> original)
    {
        List<PlaceableData> result = await original ?? new List<PlaceableData>();
        if (Core.Data != null && result.All(item => item == null || item.ID != Core.PlaceableId))
            result.Add(Core.Data);
        return result;
    }
}

[HarmonyPatch(typeof(PlaceableManager), nameof(PlaceableManager.GetDataByID))]
internal static class ResolveSoundSquarePatch
{
    private static void Postfix(string id, ref PlaceableData __result)
    {
        if (__result == null && id == Core.PlaceableId) __result = Core.Data;
    }
}

[HarmonyPatch(typeof(PlaceableManager), nameof(PlaceableManager.InstantiatePlaceableAsync))]
internal static class InstantiateSoundSquarePatch
{
    private static bool Prefix(PlaceableData data, ref Task<GameObject> __result)
    {
        if (data == null || data.ID != Core.PlaceableId) return true;
        __result = Task.FromResult(SoundSquareFactory.Create(data));
        return false;
    }
}

[HarmonyPatch(typeof(PlaceableManager), nameof(PlaceableManager.GetSpriteAsync))]
internal static class SoundSquareSpritePatch
{
    private static bool Prefix(PlaceableData data, ref Task<Sprite> __result)
    {
        if (data == null || data.ID != Core.PlaceableId) return true;
        __result = Task.FromResult(Core.Icon);
        return false;
    }
}

// The controller owns BOXROOM's authoritative construction-tool transition.
// Drive every placed square from that transition, rather than relying only on
// per-frame type discovery (which can occur before a scene controller is ready).
[HarmonyPatch(typeof(PlayerToolController), nameof(PlayerToolController.SetActiveTool))]
internal static class ConstructionToolVisibilityPatch
{
    private static void Postfix(EToolType type) =>
        SoundSquareVisibility.SetConstructionMode(IsConstructionTool(type));

    private static bool IsConstructionTool(EToolType type) =>
        type == EToolType.RoomExpansion || type == EToolType.Placeable ||
        type == EToolType.Material || type == EToolType.Deletion ||
        type == EToolType.Skirting || type == EToolType.MoveTool;
}

// Sound regions are deliberately allowed to overlap furniture, walls, and one
// another. Keep the preview collider for selection, but remove only the overlap
// mask that ObjectPlacer uses to reject a commit.
[HarmonyPatch(typeof(ObjectPlacer), nameof(ObjectPlacer.Begin))]
internal static class NonBlockingSoundSquarePlacementPatch
{
    private static void Postfix(ObjectPlacer __instance, GameObject prefab)
    {
        if (prefab?.GetComponent<SoundSquarePlaceable>() == null) return;
        PlacedObject previewState = AccessTools.Field(typeof(ObjectPlacer), "placedObject")
            ?.GetValue(__instance) as PlacedObject;
        if (previewState != null) previewState.blockingMask = 0;
        MelonLogger.Msg("[Sound Square] Placement overlap blocking disabled.");
    }
}

