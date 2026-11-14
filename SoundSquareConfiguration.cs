using HarmonyLib;
using MelonLoader;
using MelonLoader.Utils;
using ModsPanel;
using SFB;
using SteamShelf.Input;
using SteamShelf.PlayerTools;
using UnityEngine;

namespace BoxroomSoundSquare;

[HarmonyPatch(typeof(PlayerToolController), nameof(PlayerToolController.ReceiveInput))]
internal static class SoundSquareConfigurationInputPatch
{
    private static void Postfix(PlayerToolController __instance, InputContext inputContext)
    {
        if (inputContext is not PlayerInputContext playerInput ||
            !playerInput.SecondaryPressedThisFrame ||
            !SoundSquareVisibility.IsConstructionMode ||
            ModsUi.IsMenuOpen)
            return;

        Camera camera = __instance?.CharacterController?.playerCamera ?? Camera.main;
        if (camera == null) return;
        Ray ray = new(camera.transform.position, camera.transform.forward);
        RaycastHit[] hits = Physics.RaycastAll(ray, 6f, ~0, QueryTriggerInteraction.Collide);
        foreach (RaycastHit hit in hits.OrderBy(value => value.distance))
        {
            SoundSquarePlaceable square = hit.collider?.GetComponentInParent<SoundSquarePlaceable>();
            // ObjectPlacer clones the component for its live placement preview.
            // Editing that clone looks successful in the menu but it is discarded,
            // so only a committed object with a linked save state is configurable.
            if (square == null || !square.IsCommittedSquare) continue;
            // The same frame is later delivered to the active construction tool.
            // Consume secondary here so opening the menu cannot cancel a move.
            playerInput.SecondaryPressedThisFrame = false;
            SoundSquareConfiguration.Show(square);
            return;
        }
    }
}

internal static class SoundSquareConfiguration
{
    private const string OwnerId = "MidgetBrony.SoundSquare.Configuration";
    private static readonly HashSet<string> SupportedExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".mp3", ".wav", ".flac", ".ogg" };
    private static string AudioDirectory =>
        Path.Combine(MelonEnvironment.UserDataDirectory, "SoundSquare", "Audio");

    internal static string ResolveAudioPath(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return "";
        return Path.Combine(AudioDirectory, Path.GetFileName(fileName));
    }

    internal static void Show(SoundSquarePlaceable square)
    {
        if (square == null) return;
        SoundSquareRegion region = square.GetComponent<SoundSquareRegion>();
        ModMenu menu = ModsUi.CreateMenu(OwnerId, "SOUND SQUARE", AudioLabel(square.Settings));
        menu.Eyebrow = "REGION AUDIO";
        MelonLogger.Msg($"[Sound Square] Opening configuration: {JsonUtility.ToJson(square.Settings)}");
        menu.AddButton("Choose sound file", () => ChooseAudio(square), AudioLabel(square.Settings))
            .AddButton("Open audio cache folder", OpenAudioDirectory, AudioDirectory)
            .AddToggle("Loop while inside", () => square.Settings.Loop,
                value => square.ChangeSettings(settings => settings.Loop = value))
            .AddSlider("Volume", () => square.Settings.Volume,
                value => square.ChangeSettings(settings => settings.Volume = value),
                0f, 1f, false, value => $"{Mathf.RoundToInt(value * 100f)}%")
            .AddToggle("Play on enter", () => square.Settings.PlayOnEnter,
                value => square.ChangeSettings(settings => settings.PlayOnEnter = value))
            .AddToggle("Play on exit", () => square.Settings.PlayOnExit,
                value => square.ChangeSettings(settings => settings.PlayOnExit = value))
            .AddHeading("Spatial sound")
            .AddSlider("Full-volume distance", () => square.Settings.FullVolumeDistance,
                value => square.ChangeSettings(settings => settings.FullVolumeDistance = value),
                0.1f, 10f, false, value => $"{value:0.0} m")
            .AddSlider("Audible distance", () => square.Settings.MaxDistance,
                value => square.ChangeSettings(settings => settings.MaxDistance = value),
                1f, 50f, false, value => $"{value:0} m")
            .AddToggle("Natural distance falloff", () => square.Settings.NaturalFalloff,
                value => square.ChangeSettings(settings => settings.NaturalFalloff = value))
            .AddButton("Test sound", () => region?.PreviewSound())
            .AddButton("Use built-in chime", () =>
            {
                square.ChangeSettings(settings => settings.AudioFile = "");
                ModsUi.ShowToast("Sound Square now uses the built-in chime.");
                Show(square);
            });
        menu.Show();
    }

    private static void OpenAudioDirectory()
    {
        try
        {
            Directory.CreateDirectory(AudioDirectory);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                "explorer.exe", AudioDirectory) { UseShellExecute = true });
            MelonLogger.Msg($"[Sound Square] Opened audio cache: {AudioDirectory}");
        }
        catch (Exception exception)
        {
            MelonLogger.Error($"[Sound Square] Could not open audio cache: {exception}");
            ModsUi.ShowToast("The Sound Square audio cache could not be opened.");
        }
    }

    private static void ChooseAudio(SoundSquarePlaceable square)
    {
        try
        {
            MelonLogger.Msg("[Sound Square] Opening audio file picker.");
            Directory.CreateDirectory(AudioDirectory);
            string[] files = StandaloneFileBrowser.OpenFilePanel(
                "Choose Sound Square Audio", "",
                new[] { new ExtensionFilter("Audio", "mp3", "wav", "flac", "ogg") }, false);
            if (files == null || files.Length == 0 || string.IsNullOrWhiteSpace(files[0])) return;
            string source = files[0];
            string extension = Path.GetExtension(source).ToLowerInvariant();
            if (!File.Exists(source) || !SupportedExtensions.Contains(extension))
            {
                ModsUi.ShowToast("Choose an MP3, WAV, FLAC, or OGG file.");
                return;
            }

            string safeStem = Sanitize(Path.GetFileNameWithoutExtension(source));
            string fileName = $"{safeStem}-{Guid.NewGuid():N}{extension}";
            File.Copy(source, Path.Combine(AudioDirectory, fileName), false);
            MelonLogger.Msg($"[Sound Square] Copied audio to user data as '{fileName}'.");
            square.ChangeSettings(settings => settings.AudioFile = fileName);
            ModsUi.ShowToast($"Sound Square loaded {Path.GetFileName(source)}.");
            Show(square);
        }
        catch (Exception exception)
        {
            MelonLogger.Error($"[Sound Square] Audio selection failed: {exception}");
            ModsUi.ShowToast("The audio file could not be loaded.");
        }
    }

    private static string AudioLabel(SoundSquareSettings settings)
    {
        if (settings == null || string.IsNullOrWhiteSpace(settings.AudioFile)) return "Built-in chime";
        string path = ResolveAudioPath(settings.AudioFile);
        string name = Path.GetFileName(settings.AudioFile);
        string extension = Path.GetExtension(name);
        string stem = Path.GetFileNameWithoutExtension(name);
        int separator = stem.LastIndexOf('-');
        if (separator > 0) name = stem.Substring(0, separator) + extension;
        return File.Exists(path) ? name : name + " (missing)";
    }

    private static string Sanitize(string value)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        string cleaned = new(value.Where(character => !invalid.Contains(character)).ToArray());
        cleaned = cleaned.Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? "sound" : cleaned;
    }
}
