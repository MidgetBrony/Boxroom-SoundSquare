using FMOD;
using FMOD.Studio;
using FMODUnity;
using SteamShelf.Placeables;
using SteamShelf.PlayerTools;
using SteamShelf.Save;
using UnityEngine;

namespace BoxroomSoundSquare;

internal static class SoundSquareFactory
{
    internal static GameObject Create(PlaceableData data)
    {
        GameObject root = new("Sound Square");
        root.SetActive(false);
        int propLayer = LayerMask.NameToLayer("Prop");
        root.layer = propLayer;

        PlacementTag tag = root.AddComponent<PlacementTag>();
        tag.PlaceableData = data;

        // Keep the save owner before PlaceablePainter: BOXROOM resolves the first
        // IPlaceable on the root when linking a newly committed object.
        root.AddComponent<SoundSquarePlaceable>();

        BoxCollider selection = root.AddComponent<BoxCollider>();
        selection.center = new Vector3(0f, 0.05f, 0f);
        selection.size = new Vector3(1f, 0.1f, 1f);
        selection.isTrigger = true;

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.name = "Construction visual";
        visual.transform.SetParent(root.transform, false);
        visual.transform.localPosition = new Vector3(0f, 0.022f, 0f);
        visual.transform.localScale = new Vector3(1f, 0.044f, 1f);
        visual.layer = propLayer;
        UnityEngine.Object.Destroy(visual.GetComponent<Collider>());
        visual.GetComponent<Renderer>().material = SoundSquareArt.CreateConstructionMaterial();

        PlaceablePainter painter = root.AddComponent<PlaceablePainter>();
        painter.InitializeMaterials();
        painter.SetupAsForcedPlaceable();

        SoundSquareRegion region = root.AddComponent<SoundSquareRegion>();
        region.Initialize(visual);
        root.SetActive(true);
        return root;
    }
}

internal sealed class SoundSquarePlaceable : MonoBehaviour, IPlaceable
{
    private PlaceableSaveState state;
    private SoundSquareSettings settings = new();
    public PlaceableSaveState SaveState => state;
    internal SoundSquareSettings Settings => settings;
    internal bool IsCommittedSquare
    {
        get
        {
            PlacementTag tag = GetComponent<PlacementTag>();
            return state != null && tag != null && !tag.IsPreview;
        }
    }

    public void PopulateFromLoad(PlaceableSaveState saveState) => ApplyState(saveState);
    public void LinkSaveState(PlaceableSaveState saveState) => ApplyState(saveState);
    public void RefreshSaveStateReference(PlaceableSaveState newState) => ApplyState(newState);
    public void OnPlaced() => SaveSettings();
    public void OnPickedUp() { }
    public void OnDeleted() { }

    private void ApplyState(PlaceableSaveState saveState)
    {
        state = saveState;
        settings = SoundSquareSettings.FromJson(saveState?.CustomData);
        GetComponent<SoundSquareRegion>()?.ApplySettings(settings);
    }

    internal void ChangeSettings(Action<SoundSquareSettings> change)
    {
        change?.Invoke(settings);
        settings.Normalize();
        SaveSettings();
        GetComponent<SoundSquareRegion>()?.ApplySettings(settings);
        MelonLoader.MelonLogger.Msg(
            $"[Sound Square] Settings applied (linked={state != null}): {JsonUtility.ToJson(settings)}");
    }

    internal void SaveSettings()
    {
        if (state != null) state.CustomData = JsonUtility.ToJson(settings);
    }
}

internal sealed class SoundSquareRegion : MonoBehaviour
{
    private GameObject constructionVisual;
    private AudioSource audioSource;
    private AudioClip defaultChime;
    private FMOD.Sound importedSound;
    private FMOD.Channel importedChannel;
    private string loadedAudioFile = "";
    private SoundSquareSettings settings = new();
    private bool playerInside;
    private bool lastConstructionVisible;
    private int nextModeCheckFrame;

    internal void Initialize(GameObject visual) => constructionVisual = visual;

    private void Awake()
    {
        SoundSquareVisibility.Register(this);
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 1f;
        audioSource.rolloffMode = AudioRolloffMode.Logarithmic;
        audioSource.minDistance = 0.7f;
        audioSource.maxDistance = 12f;
        audioSource.volume = 0.72f;
        defaultChime = SoundSquareAudio.CreateChime();
        audioSource.clip = defaultChime;
    }

    private void Start()
    {
        if (constructionVisual == null)
        {
            Transform found = transform.Find("Construction visual");
            if (found != null) constructionVisual = found.gameObject;
        }
        SoundSquarePlaceable owner = GetComponent<SoundSquarePlaceable>();
        ApplySettings(owner?.Settings ?? new SoundSquareSettings());
        RefreshConstructionVisibility(true);
    }

    private void Update()
    {
        if (Time.frameCount >= nextModeCheckFrame)
        {
            nextModeCheckFrame = Time.frameCount + 5;
            RefreshConstructionVisibility(false);
        }

        PlacementTag tag = GetComponent<PlacementTag>();
        if (tag != null && tag.IsPreview) return;
        if (!Singleton<PlayerToolController>.HasInstance()) return;

        FirstPersonController player = Singleton<PlayerToolController>.Instance.CharacterController;
        if (player == null) return;
        Vector3 local = transform.InverseTransformPoint(player.transform.position);
        bool nowInside = Mathf.Abs(local.x) <= 0.5f && Mathf.Abs(local.z) <= 0.5f &&
                         local.y >= -0.75f && local.y <= 2.5f;

        if (nowInside && !playerInside && settings.PlayOnEnter)
            PlayConfigured(settings.Loop);
        else if (!nowInside && playerInside)
        {
            if (settings.Loop) StopPlayback();
            if (settings.PlayOnExit) PlayConfigured(false);
        }
        UpdateFmodPosition();
        playerInside = nowInside;
    }

    private void RefreshConstructionVisibility(bool force)
    {
        bool visible = SoundSquareVisibility.IsConstructionMode || IsConstructionMode();
        PlacementTag tag = GetComponent<PlacementTag>();
        if (tag != null && tag.IsPreview) visible = true;
        if (!force && visible == lastConstructionVisible) return;
        lastConstructionVisible = visible;
        if (constructionVisual != null) constructionVisual.SetActive(visible);
        if (tag != null && !tag.IsPreview)
            MelonLoader.MelonLogger.Msg($"[Sound Square] Construction visual {(visible ? "shown" : "hidden")}.");
    }

    private static bool IsConstructionMode()
    {
        if (!Singleton<PlayerToolController>.HasInstance()) return false;
        PlayerToolController tools = Singleton<PlayerToolController>.Instance;
        return tools.TryGetCurrentToolAsType<ObjectPlacementTool>(out _) ||
               tools.TryGetCurrentToolAsType<FurnitureMoveTool>(out _) ||
               tools.TryGetCurrentToolAsType<DeletionTool>(out _) ||
               tools.TryGetCurrentToolAsType<MaterialSwapper>(out _) ||
               tools.TryGetCurrentToolAsType<SkirtingSwapper>(out _) ||
               tools.TryGetCurrentToolAsType<PlayerRoomExpansion>(out _);
    }

    private void OnDestroy()
    {
        SoundSquareVisibility.Unregister(this);
        if (defaultChime != null) UnityEngine.Object.Destroy(defaultChime);
        ReleaseImportedSound();
    }

    internal void ApplyConstructionVisibility(bool visible)
    {
        PlacementTag tag = GetComponent<PlacementTag>();
        if (tag != null && tag.IsPreview) visible = true;
        lastConstructionVisible = visible;
        if (constructionVisual != null) constructionVisual.SetActive(visible);
    }

    internal void ApplySettings(SoundSquareSettings next)
    {
        settings = next ?? new SoundSquareSettings();
        settings.Normalize();
        if (audioSource == null) return;
        audioSource.volume = settings.Volume;
        audioSource.minDistance = settings.FullVolumeDistance;
        audioSource.maxDistance = settings.MaxDistance;
        audioSource.rolloffMode = settings.NaturalFalloff
            ? AudioRolloffMode.Logarithmic
            : AudioRolloffMode.Linear;
        audioSource.loop = settings.Loop;
        if (!string.Equals(loadedAudioFile, settings.AudioFile, StringComparison.Ordinal))
            ReloadImportedSound();
        ApplyFmodSettings();
    }

    internal void PreviewSound() => PlayConfigured(false);

    private void PlayConfigured(bool loop)
    {
        if (importedSound.hasHandle())
        {
            if (importedChannel.hasHandle()) importedChannel.stop();
            MODE soundMode = MODE._3D | MODE._3D_WORLDRELATIVE |
                (settings.NaturalFalloff ? MODE._3D_INVERSEROLLOFF : MODE._3D_LINEARROLLOFF) |
                (loop ? MODE.LOOP_NORMAL : MODE.LOOP_OFF);
            importedSound.setMode(soundMode);
            if (!SoundSquareFmod.TryGetSfxGroup(out FMOD.ChannelGroup sfxGroup))
            {
                MelonLoader.MelonLogger.Warning("[Sound Square] BOXROOM SFX bus is unavailable.");
                return;
            }
            RESULT result = RuntimeManager.CoreSystem.playSound(
                importedSound, sfxGroup, true, out importedChannel);
            if (result != RESULT.OK || !importedChannel.hasHandle())
            {
                MelonLoader.MelonLogger.Warning($"[Sound Square] FMOD playSound failed: {result}");
                return;
            }
            ApplyFmodSettings();
            UpdateFmodPosition();
            importedChannel.setPaused(false);
            MelonLoader.MelonLogger.Msg(
                $"[Sound Square] FMOD playback started (loop={loop}, volume={settings.Volume:0.00}, " +
                $"distance={settings.FullVolumeDistance:0.0}-{settings.MaxDistance:0.0}m).");
            return;
        }
        if (audioSource == null || audioSource.clip == null) return;
        audioSource.loop = loop;
        audioSource.volume = settings.Volume;
        audioSource.Play();
    }

    private void ReloadImportedSound()
    {
        ReleaseImportedSound();
        loadedAudioFile = settings.AudioFile ?? "";
        audioSource.Stop();
        audioSource.clip = defaultChime;
        string path = SoundSquareConfiguration.ResolveAudioPath(settings.AudioFile);
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
        MODE mode = MODE._3D | MODE._3D_WORLDRELATIVE | MODE.CREATESTREAM |
            (settings.NaturalFalloff ? MODE._3D_INVERSEROLLOFF : MODE._3D_LINEARROLLOFF);
        RESULT result = RuntimeManager.CoreSystem.createSound(path, mode, out importedSound);
        if (result != RESULT.OK || !importedSound.hasHandle())
        {
            MelonLoader.MelonLogger.Warning($"[Sound Square] FMOD could not load '{Path.GetFileName(path)}': {result}");
            importedSound.clearHandle();
        }
        else
        {
            MelonLoader.MelonLogger.Msg($"[Sound Square] FMOD loaded '{Path.GetFileName(path)}'.");
        }
    }

    private void ApplyFmodSettings()
    {
        if (!importedChannel.hasHandle()) return;
        importedChannel.setMode(
            MODE._3D | MODE._3D_WORLDRELATIVE |
            (settings.NaturalFalloff ? MODE._3D_INVERSEROLLOFF : MODE._3D_LINEARROLLOFF) |
            (settings.Loop ? MODE.LOOP_NORMAL : MODE.LOOP_OFF));
        importedChannel.setVolume(settings.Volume);
        importedChannel.set3DMinMaxDistance(settings.FullVolumeDistance, settings.MaxDistance);
    }

    private void StopPlayback()
    {
        if (audioSource != null) audioSource.Stop();
        if (importedChannel.hasHandle()) importedChannel.stop();
    }

    private void UpdateFmodPosition()
    {
        if (!importedChannel.hasHandle()) return;
        FMOD.VECTOR position = transform.position.ToFMODVector();
        FMOD.VECTOR velocity = Vector3.zero.ToFMODVector();
        importedChannel.set3DAttributes(ref position, ref velocity);
    }

    private void ReleaseImportedSound()
    {
        if (importedChannel.hasHandle())
        {
            importedChannel.stop();
            importedChannel.clearHandle();
        }
        if (importedSound.hasHandle())
        {
            importedSound.release();
            importedSound.clearHandle();
        }
    }
}

internal static class SoundSquareFmod
{
    private const string SfxBusPath = "bus:/SFX";
    private static Bus sfxBus;
    private static bool locked;

    internal static bool TryGetSfxGroup(out FMOD.ChannelGroup group)
    {
        group = default;
        if (!sfxBus.isValid())
        {
            try { sfxBus = RuntimeManager.GetBus(SfxBusPath); }
            catch (BusNotFoundException) { return false; }
        }
        if (!locked)
        {
            RESULT result = sfxBus.lockChannelGroup();
            if (result != RESULT.OK) return false;
            locked = true;
            RuntimeManager.StudioSystem.flushCommands();
        }
        return sfxBus.getChannelGroup(out group) == RESULT.OK && group.hasHandle();
    }

    internal static void Shutdown()
    {
        if (locked && sfxBus.isValid()) sfxBus.unlockChannelGroup();
        locked = false;
        sfxBus.clearHandle();
    }
}

[Serializable]
internal sealed class SoundSquareSettings
{
    public string AudioFile = "";
    public bool Loop;
    public float Volume = 0.72f;
    public bool PlayOnEnter = true;
    public bool PlayOnExit;
    public float FullVolumeDistance = 0.7f;
    public float MaxDistance = 12f;
    public bool NaturalFalloff = true;

    internal void Normalize()
    {
        AudioFile ??= "";
        Volume = Mathf.Clamp01(Volume);
        FullVolumeDistance = Mathf.Clamp(FullVolumeDistance, 0.1f, 10f);
        MaxDistance = Mathf.Clamp(MaxDistance, FullVolumeDistance, 50f);
    }

    internal static SoundSquareSettings FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new SoundSquareSettings();
        try
        {
            SoundSquareSettings value = JsonUtility.FromJson<SoundSquareSettings>(json) ?? new SoundSquareSettings();
            value.Normalize();
            return value;
        }
        catch (Exception exception)
        {
            MelonLoader.MelonLogger.Warning($"[Sound Square] Invalid saved settings; using defaults: {exception.Message}");
            return new SoundSquareSettings();
        }
    }
}

internal static class SoundSquareVisibility
{
    private static readonly List<SoundSquareRegion> Regions = new();
    internal static bool IsConstructionMode { get; private set; }

    internal static void Register(SoundSquareRegion region)
    {
        if (region != null && !Regions.Contains(region)) Regions.Add(region);
    }

    internal static void Unregister(SoundSquareRegion region) => Regions.Remove(region);

    internal static void SetConstructionMode(bool visible)
    {
        IsConstructionMode = visible;
        for (int i = Regions.Count - 1; i >= 0; i--)
        {
            SoundSquareRegion region = Regions[i];
            if (region == null) Regions.RemoveAt(i);
            else region.ApplyConstructionVisibility(visible);
        }
        MelonLoader.MelonLogger.Msg($"[Sound Square] Tool mode changed; construction visuals {(visible ? "enabled" : "disabled")} for {Regions.Count} region(s).");
    }
}

internal static class SoundSquareAudio
{
    internal static AudioClip CreateChime()
    {
        const int rate = 44100;
        const float duration = 0.72f;
        int count = Mathf.CeilToInt(rate * duration);
        float[] samples = new float[count];
        float[] notes = { 523.25f, 659.25f, 783.99f };

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / rate;
            float sample = 0f;
            for (int note = 0; note < notes.Length; note++)
            {
                float start = note * 0.105f;
                float age = t - start;
                if (age < 0f) continue;
                float envelope = Mathf.Exp(-5.7f * age) * Mathf.Min(1f, age * 90f);
                float phase = 2f * Mathf.PI * notes[note] * age;
                sample += Mathf.Sin(phase) * envelope * 0.18f;
                sample += Mathf.Sin(phase * 2.01f) * envelope * 0.035f;
            }
            samples[i] = Mathf.Clamp(sample, -0.8f, 0.8f);
        }

        AudioClip clip = AudioClip.Create("Sound Square Chime", count, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}

internal static class SoundSquareArt
{
    private static readonly Color Cyan = new(0.08f, 0.88f, 1f, 0.68f);

    internal static Material CreateConstructionMaterial()
    {
        Shader shader = Shader.Find("Unlit/Color") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
        // Opaque on purpose. BOXROOM's placement preview materials prove the
        // geometry is valid, while the old transparent runtime material could
        // disappear after the preview override was removed.
        Material material = new(shader) { color = new Color(Cyan.r, Cyan.g, Cyan.b, 1f) };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", material.color);
        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", new Color(0.03f, 0.38f, 0.48f, 1f));
        }
        return material;
    }

    internal static Sprite CreateIcon()
    {
        const int size = 128;
        Texture2D texture = new(size, size, TextureFormat.RGBA32, false);
        Color32 background = new(9, 27, 34, 255);
        Color32 grid = new(21, 101, 117, 255);
        Color32 ink = new(63, 230, 246, 255);
        Color32[] pixels = Enumerable.Repeat(background, size * size).ToArray();

        void Pixel(int x, int y, Color32 color)
        {
            if (x >= 0 && x < size && y >= 0 && y < size) pixels[y * size + x] = color;
        }
        void Rect(int x, int y, int width, int height, Color32 color)
        {
            for (int py = y; py < y + height; py++)
                for (int px = x; px < x + width; px++) Pixel(px, py, color);
        }

        for (int line = 18; line < 112; line += 15)
        {
            Rect(line, 16, 2, 96, grid);
            Rect(16, line, 96, 2, grid);
        }
        Rect(14, 14, 100, 4, ink); Rect(14, 110, 100, 4, ink);
        Rect(14, 14, 4, 100, ink); Rect(110, 14, 4, 100, ink);

        // Speaker cone and three radiating sound bars.
        Rect(34, 52, 15, 24, ink);
        for (int x = 49; x < 67; x++)
        {
            int half = 5 + (x - 49);
            for (int y = 64 - half; y <= 64 + half; y++) Pixel(x, y, ink);
        }
        for (int ring = 0; ring < 3; ring++)
        {
            float radius = 15f + ring * 10f;
            for (int degree = -48; degree <= 48; degree++)
            {
                float radians = degree * Mathf.Deg2Rad;
                int x = Mathf.RoundToInt(65 + Mathf.Cos(radians) * radius);
                int y = Mathf.RoundToInt(64 + Mathf.Sin(radians) * radius);
                Pixel(x, y, ink); Pixel(x, y + 1, ink);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}

