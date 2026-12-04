using System.Diagnostics;
using System.Numerics;
using System.Reflection;
using Engine2D.Core;
using Platformer.Graphics;
using Platformer.Runtime.Windows;
using CoreCamera2D = Engine2D.Core.Camera2D;
using GraphicsCamera2D = Platformer.Graphics.Camera2D;

namespace Engine2D.Runtime;

/// <summary>Entry points for validating, simulating, and running a standalone Engine2D workspace.</summary>
public static class Engine2DGame
{
    private static readonly (GameKey2D Key, int VirtualKey)[] KeyMap =
    [
        (GameKey2D.Left, 0x25), (GameKey2D.Up, 0x26),
        (GameKey2D.Right, 0x27), (GameKey2D.Down, 0x28),
        (GameKey2D.Space, 0x20), (GameKey2D.Enter, 0x0D),
        (GameKey2D.Escape, 0x1B), (GameKey2D.Tab, 0x09),
        (GameKey2D.Backspace, 0x08), (GameKey2D.Shift, 0x10),
        (GameKey2D.Control, 0x11), (GameKey2D.Alt, 0x12),
        (GameKey2D.LeftShift, 0xA0), (GameKey2D.RightShift, 0xA1),
        (GameKey2D.LeftControl, 0xA2), (GameKey2D.RightControl, 0xA3),
        (GameKey2D.LeftAlt, 0xA4), (GameKey2D.RightAlt, 0xA5),
        (GameKey2D.LeftWindows, 0x5B), (GameKey2D.RightWindows, 0x5C),
        (GameKey2D.Applications, 0x5D),
        (GameKey2D.A, 0x41), (GameKey2D.B, 0x42), (GameKey2D.C, 0x43),
        (GameKey2D.D, 0x44), (GameKey2D.E, 0x45), (GameKey2D.F, 0x46),
        (GameKey2D.G, 0x47), (GameKey2D.H, 0x48), (GameKey2D.I, 0x49),
        (GameKey2D.J, 0x4A), (GameKey2D.K, 0x4B), (GameKey2D.L, 0x4C),
        (GameKey2D.M, 0x4D), (GameKey2D.N, 0x4E), (GameKey2D.O, 0x4F),
        (GameKey2D.P, 0x50), (GameKey2D.Q, 0x51), (GameKey2D.R, 0x52),
        (GameKey2D.S, 0x53), (GameKey2D.T, 0x54), (GameKey2D.U, 0x55),
        (GameKey2D.V, 0x56), (GameKey2D.W, 0x57), (GameKey2D.X, 0x58),
        (GameKey2D.Y, 0x59), (GameKey2D.Z, 0x5A),
        (GameKey2D.Digit0, 0x30), (GameKey2D.Digit1, 0x31),
        (GameKey2D.Digit2, 0x32), (GameKey2D.Digit3, 0x33),
        (GameKey2D.Digit4, 0x34), (GameKey2D.Digit5, 0x35),
        (GameKey2D.Digit6, 0x36), (GameKey2D.Digit7, 0x37),
        (GameKey2D.Digit8, 0x38), (GameKey2D.Digit9, 0x39),
        (GameKey2D.Home, 0x24), (GameKey2D.End, 0x23),
        (GameKey2D.PageUp, 0x21), (GameKey2D.PageDown, 0x22),
        (GameKey2D.Insert, 0x2D), (GameKey2D.Delete, 0x2E),
        (GameKey2D.PrintScreen, 0x2C), (GameKey2D.Pause, 0x13),
        (GameKey2D.CapsLock, 0x14), (GameKey2D.NumLock, 0x90),
        (GameKey2D.ScrollLock, 0x91),
        (GameKey2D.Numpad0, 0x60), (GameKey2D.Numpad1, 0x61),
        (GameKey2D.Numpad2, 0x62), (GameKey2D.Numpad3, 0x63),
        (GameKey2D.Numpad4, 0x64), (GameKey2D.Numpad5, 0x65),
        (GameKey2D.Numpad6, 0x66), (GameKey2D.Numpad7, 0x67),
        (GameKey2D.Numpad8, 0x68), (GameKey2D.Numpad9, 0x69),
        (GameKey2D.NumpadMultiply, 0x6A), (GameKey2D.NumpadAdd, 0x6B),
        (GameKey2D.NumpadSeparator, 0x6C), (GameKey2D.NumpadSubtract, 0x6D),
        (GameKey2D.NumpadDecimal, 0x6E), (GameKey2D.NumpadDivide, 0x6F),
        (GameKey2D.OemSemicolon, 0xBA), (GameKey2D.OemPlus, 0xBB),
        (GameKey2D.OemComma, 0xBC), (GameKey2D.OemMinus, 0xBD),
        (GameKey2D.OemPeriod, 0xBE), (GameKey2D.OemSlash, 0xBF),
        (GameKey2D.OemTilde, 0xC0), (GameKey2D.OemOpenBrackets, 0xDB),
        (GameKey2D.OemBackslash, 0xDC), (GameKey2D.OemCloseBrackets, 0xDD),
        (GameKey2D.OemQuotes, 0xDE), (GameKey2D.Oem8, 0xDF),
        (GameKey2D.Oem102, 0xE2),
        (GameKey2D.F1, 0x70), (GameKey2D.F2, 0x71), (GameKey2D.F3, 0x72),
        (GameKey2D.F4, 0x73), (GameKey2D.F5, 0x74), (GameKey2D.F6, 0x75),
        (GameKey2D.F7, 0x76), (GameKey2D.F8, 0x77), (GameKey2D.F9, 0x78),
        (GameKey2D.F10, 0x79), (GameKey2D.F11, 0x7A), (GameKey2D.F12, 0x7B),
        (GameKey2D.F13, 0x7C), (GameKey2D.F14, 0x7D), (GameKey2D.F15, 0x7E),
        (GameKey2D.F16, 0x7F), (GameKey2D.F17, 0x80), (GameKey2D.F18, 0x81),
        (GameKey2D.F19, 0x82), (GameKey2D.F20, 0x83), (GameKey2D.F21, 0x84),
        (GameKey2D.F22, 0x85), (GameKey2D.F23, 0x86), (GameKey2D.F24, 0x87)
    ];

    /// <summary>Checks each catalog scene and verifies every script binding and sprite asset without opening a window or advancing simulation.</summary>
    public static WorkspaceValidationResult ValidateContent(
        Engine2DWorkspace workspace,
        IReadOnlyDictionary<string, Func<IGameScript>>? scriptFactories = null,
        Assembly? scriptAssembly = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        List<string> errors = [.. workspace.Validate().Errors];
        if (errors.Count != 0) return new WorkspaceValidationResult(errors);

        IReadOnlyDictionary<string, Func<IGameScript>> factories;
        try { factories = ResolveFactories(scriptFactories, scriptAssembly); }
        catch (Exception exception) when (exception is InvalidOperationException or ReflectionTypeLoadException or ArgumentException)
        {
            errors.Add($"Game scripts could not be discovered: {exception.Message}");
            return new WorkspaceValidationResult(errors);
        }

        foreach (Engine2DSceneEntry entry in workspace.Settings.Scenes)
        {
            Scene2D scene = Scene2D.Load(workspace.GetScenePath(entry.Id));
            foreach (Entity2D entity in scene.Entities.Where(entity => entity.Script is not null))
            {
                string typeId = entity.Script!.TypeId;
                if (!factories.TryGetValue(typeId, out Func<IGameScript>? factory))
                {
                    errors.Add($"Scene '{entry.Id}' entity '{entity.Name}' refers to unregistered script '{typeId}'.");
                    continue;
                }
                try
                {
                    IGameScript instance = factory();
                    foreach (string error in ScriptPropertyBinder.Validate(instance.GetType(), entity.Script.Properties))
                        errors.Add($"Scene '{entry.Id}' entity '{entity.Name}' script '{typeId}': {error}");
                }
                catch (Exception exception)
                {
                    errors.Add($"Scene '{entry.Id}' entity '{entity.Name}' script '{typeId}' could not be constructed: {exception.Message}");
                }
            }
        }
        return new WorkspaceValidationResult(errors);
    }

    /// <summary>Creates a CPU-only session for deterministic headless use. This does not create a window or graphics device.</summary>
    public static GameSession2D CreateSession(
        Engine2DWorkspace workspace,
        string? sceneId = null,
        IReadOnlyDictionary<string, Func<IGameScript>>? scriptFactories = null,
        Assembly? scriptAssembly = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        WorkspaceValidationResult validation = ValidateContent(workspace, scriptFactories, scriptAssembly);
        if (!validation.IsValid)
            throw new InvalidDataException("Workspace validation failed:\n- " + string.Join("\n- ", validation.Errors));
        string selectedScene = sceneId ?? workspace.Settings.StartupScene;
        Scene2D scene = Scene2D.Load(workspace.GetScenePath(selectedScene));
        IReadOnlyDictionary<string, Func<IGameScript>> factories = ResolveFactories(scriptFactories, scriptAssembly);
        return new GameSession2D(scene, factories, workspace.CreateInputActionMap());
    }

    /// <summary>Runs a project in its own native Win32 game window and selected GPU backend.</summary>
    public static int Run(
        Engine2DWorkspace workspace,
        string? sceneId = null,
        IReadOnlyDictionary<string, Func<IGameScript>>? scriptFactories = null,
        Assembly? scriptAssembly = null,
        Func<string?>? statusText = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        WorkspaceValidationResult validation = ValidateContent(workspace, scriptFactories, scriptAssembly);
        if (!validation.IsValid)
            throw new InvalidDataException("Workspace validation failed:\n- " + string.Join("\n- ", validation.Errors));

        string selectedScene = sceneId ?? workspace.Settings.StartupScene;
        Scene2D authoredScene = Scene2D.Load(workspace.GetScenePath(selectedScene));
        IReadOnlyDictionary<string, Func<IGameScript>> factories = ResolveFactories(scriptFactories, scriptAssembly);
        using var session = new GameSession2D(authoredScene, factories, workspace.CreateInputActionMap());
        Engine2DGraphicsSettings graphics = workspace.Settings.Graphics;
        Platformer.Graphics.RendererBackend backend = graphics.Backend switch
        {
            nameof(Platformer.Graphics.RendererBackend.Direct3D11) => Platformer.Graphics.RendererBackend.Direct3D11,
            nameof(Platformer.Graphics.RendererBackend.OpenGL) => Platformer.Graphics.RendererBackend.OpenGL,
            _ => throw new InvalidDataException($"Unknown graphics backend '{graphics.Backend}'.")
        };
        float[] rgba = graphics.ClearColor ?? throw new InvalidDataException("graphics.clearColor is required.");
        Vector4 clearColor = new(rgba[0], rgba[1], rgba[2], rgba[3]);

        // Reverse using-disposal order ensures GPU child HWND and renderer are released before the parent window.
        using var window = new GameWindow(workspace.Settings.Window.Title,
            workspace.Settings.Window.Width, workspace.Settings.Window.Height, workspace.Settings.Window.CloseOnEscape);
        (int Width, int Height) size = window.ClientSize;
        using var viewport = new GraphicsViewport(window.Handle, backend, size.Width, size.Height)
        {
            ClearColor = clearColor
        };
        using var pointerInput = new PointerInputCollector2D(window, viewport);

        Dictionary<string, TextureHandle> textures = LoadSceneTextures(workspace, session.RuntimeScene, viewport);
        string? displayedStatus = null;
        try
        {
            RenderFrame();
            window.Show();
            var timer = Stopwatch.StartNew();
            long previousTimestamp = timer.ElapsedTicks;
            while (true)
            {
                pointerInput.BeginFrame();
                if (!window.PumpEvents()) break;
                long timestamp = timer.ElapsedTicks;
                float elapsed = (float)Math.Clamp((timestamp - previousTimestamp) / (double)Stopwatch.Frequency, 0, 0.25);
                previousTimestamp = timestamp;
                (int width, int height) = window.ClientSize;
                if (window.IsMinimized || width <= 0 || height <= 0)
                {
                    pointerInput.Capture(ResolveCamera(session.RuntimeScene));
                    window.ClearKeyTransitions();
                    Thread.Sleep(15);
                    previousTimestamp = timer.ElapsedTicks;
                    continue;
                }
                if (viewport.Width != width || viewport.Height != height)
                    viewport.Resize(width, height);

                PointerSnapshot2D pointer = pointerInput.Capture(ResolveCamera(session.RuntimeScene));
                InputSnapshot input = CaptureInput(window, pointer);
                try { session.Advance(elapsed, input); }
                finally { window.ClearKeyTransitions(); }
                RenderFrame();
                long remainingTicks = Stopwatch.Frequency / 60 - (timer.ElapsedTicks - timestamp);
                if (remainingTicks > 0)
                    Thread.Sleep(Math.Max(1, (int)(remainingTicks * 1000 / Stopwatch.Frequency)));
            }
        }
        finally
        {
            foreach (TextureHandle texture in textures.Values) viewport.DestroyTexture(texture);
        }
        return 0;

        void RenderFrame()
        {
            string? status = statusText?.Invoke();
            if (!string.Equals(displayedStatus, status, StringComparison.Ordinal))
            {
                window.SetTitle(string.IsNullOrWhiteSpace(status)
                    ? workspace.Settings.Window.Title
                    : $"{workspace.Settings.Window.Title} - {status}");
                displayedStatus = status;
            }
            GraphicsCamera2D camera = ResolveCamera(session.RuntimeScene);
            SpriteDraw[] draws = BuildDrawList(workspace, session.RuntimeScene, textures, viewport);
            viewport.Render(camera, draws);
        }
    }

    private static IReadOnlyDictionary<string, Func<IGameScript>> ResolveFactories(
        IReadOnlyDictionary<string, Func<IGameScript>>? supplied,
        Assembly? scriptAssembly)
    {
        var factories = new Dictionary<string, Func<IGameScript>>(StringComparer.Ordinal);
        if (supplied is not null) return supplied;
        Assembly? assembly = scriptAssembly ?? Assembly.GetEntryAssembly();
        if (assembly is not null)
            foreach ((string id, Func<IGameScript> factory) in ScriptRegistry.FromAssembly(assembly).Factories)
                factories.Add(id, factory);
        return factories;
    }

    private static Dictionary<string, TextureHandle> LoadSceneTextures(
        Engine2DWorkspace workspace, Scene2D scene, GraphicsViewport viewport)
    {
        var textures = new Dictionary<string, TextureHandle>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (string assetPath in scene.Entities.Where(entity => entity.Enabled && entity.Sprite is not null)
                         .Select(entity => entity.Sprite!.AssetPath).Where(path => !string.IsNullOrWhiteSpace(path))
                         .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string fullPath = workspace.ResolveAssetPath(assetPath);
                textures.Add(assetPath, viewport.CreateTexture(PngTextureLoader.Load(fullPath)));
            }
            return textures;
        }
        catch
        {
            foreach (TextureHandle texture in textures.Values) viewport.DestroyTexture(texture);
            throw;
        }
    }

    private static SpriteDraw[] BuildDrawList(Engine2DWorkspace workspace, Scene2D scene,
        Dictionary<string, TextureHandle> textures, GraphicsViewport viewport)
    {
        return scene.Entities
            .Select((entity, order) => (entity, order))
            .Where(pair => pair.entity.Enabled && pair.entity.Sprite is not null)
            .OrderBy(pair => pair.entity.Sprite!.Layer)
            .ThenBy(pair => pair.order)
            .Select(pair =>
            {
                Entity2D entity = pair.entity;
                Sprite2D sprite = entity.Sprite!;
                TextureHandle texture = viewport.WhiteTexture;
                if (!string.IsNullOrWhiteSpace(sprite.AssetPath) &&
                    !textures.TryGetValue(sprite.AssetPath, out texture))
                {
                    string path = workspace.ResolveAssetPath(sprite.AssetPath);
                    texture = viewport.CreateTexture(PngTextureLoader.Load(path));
                    textures.Add(sprite.AssetPath, texture);
                }
                return new SpriteDraw(texture, entity.Position, entity.Size, entity.RotationRadians,
                    sprite.Tint, new Vector4(0, 0, 1, 1));
            }).ToArray();
    }

    private static GraphicsCamera2D ResolveCamera(Scene2D scene)
    {
        Entity2D? cameraEntity = scene.ActiveCameraEntityId is null ? null :
            scene.Entities.FirstOrDefault(entity => entity.Enabled && entity.Id == scene.ActiveCameraEntityId && entity.Camera is not null);
        return cameraEntity?.Camera is CoreCamera2D cameraSettings
            ? new GraphicsCamera2D(cameraEntity.Position, cameraSettings.Zoom)
            : new GraphicsCamera2D(scene.Size * 0.5f, 1);
    }

    private static InputSnapshot CaptureInput(GameWindow window, PointerSnapshot2D pointer)
    {
        ReadOnlySpan<bool> keyStates = window.KeyStates;
        ReadOnlySpan<bool> pressedStates = window.PressedKeys;
        ReadOnlySpan<bool> releasedStates = window.ReleasedKeys;
        List<GameKey2D> keys = [];
        List<GameKey2D> pressed = [];
        List<GameKey2D> released = [];
        List<int> virtualKeys = [];
        List<int> virtualKeysPressed = [];
        List<int> virtualKeysReleased = [];

        for (int virtualKey = 1; virtualKey < keyStates.Length; virtualKey++)
            if (keyStates[virtualKey]) virtualKeys.Add(virtualKey);
        for (int virtualKey = 1; virtualKey < pressedStates.Length; virtualKey++)
            if (pressedStates[virtualKey]) virtualKeysPressed.Add(virtualKey);
        for (int virtualKey = 1; virtualKey < releasedStates.Length; virtualKey++)
            if (releasedStates[virtualKey]) virtualKeysReleased.Add(virtualKey);

        foreach ((GameKey2D key, int virtualKey) in KeyMap)
        {
            if (IsVirtualKeyDown(keyStates, virtualKey)) keys.Add(key);
            if (IsVirtualKeyDown(pressedStates, virtualKey)) pressed.Add(key);
            if (IsVirtualKeyDown(releasedStates, virtualKey)) released.Add(key);
        }

        return new InputSnapshot(keys, pointer, virtualKeys, virtualKeysPressed,
            virtualKeysReleased, pressed, released);
    }

    private static bool IsVirtualKeyDown(ReadOnlySpan<bool> states, int virtualKey) =>
        (uint)virtualKey < (uint)states.Length && states[virtualKey];

}
