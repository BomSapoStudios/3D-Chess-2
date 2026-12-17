using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Screenshots of every screen at iPhone and iPad sizes, to check layouts fit on each.
/// Tools > Layout Shots > Run, or with the editor closed:
///   LAYOUT_TAG=after_ Unity -projectPath . -executeMethod LayoutShots.RunFromCommandLine
/// LAYOUT_SIZES=iphone,ipad13 limits the sizes (names below). Writes JPGs to ~/Desktop/layout-shots,
/// named {tag}{screen}_{size}.jpg. Each size also tells ScreenFit which device it stands for (pixels
/// per point, iPad or not), since the Game view itself is just a Mac window.
/// </summary>
public static class LayoutShots
{
    private struct Size { public string name; public int w, h; public float ppp; public bool pad; }

    private static readonly Size[] Sizes =
    {
        new Size { name = "iphone",  w = 2532, h = 1170, ppp = 3 },  // iPhone 13 Pro, landscape (the design size)
        new Size { name = "ipad13",  w = 2752, h = 2064, ppp = 2, pad = true },  // iPad Pro 13", 4:3
        new Size { name = "ipad11",  w = 2420, h = 1668, ppp = 2, pad = true },  // iPad Pro 11" / iPad Air
        new Size { name = "ipadmini",w = 2266, h = 1488, ppp = 2, pad = true },  // iPad mini
        new Size { name = "portrait",w = 2064, h = 2752, ppp = 2, pad = true },  // iPad Pro 13" held upright
        new Size { name = "window",  w = 1640, h = 1400, ppp = 2, pad = true },  // a Stage Manager / windowed-app window
        new Size { name = "tall",    w = 1100, h = 1640, ppp = 2, pad = true },  // a narrow window (Split View, small window)
    };

    private const string RunningKey = "LayoutShots.Running";
    private const string QuitKey = "LayoutShots.Quit";
    private static string OutputFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Desktop", "layout-shots");
    private static string tag = "";
    private static List<Size> sizes;

    [MenuItem("Tools/Layout Shots/Run")]
    public static void RunMenu() => Start();

    public static void RunFromCommandLine()
    {
        SessionState.SetBool(QuitKey, true);
        Start();
    }

    private static void Start()
    {
        if (EditorApplication.isPlaying || EditorApplication.isCompiling) { Debug.LogWarning("LAYOUT SHOTS: stop Play mode first"); return; }
        PlayerPrefs.SetInt("HowToPlaySeen", 1);
        PlayerPrefs.Save();
        Directory.CreateDirectory(OutputFolder);
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        SessionState.SetBool(RunningKey, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Hook()
    {
        EditorApplication.playModeStateChanged -= OnPlayMode;
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    private static void OnPlayMode(PlayModeStateChange change)
    {
        if (!SessionState.GetBool(RunningKey, false)) return;
        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            var host = new GameObject("Layout Shots");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<ThumbCapture>().StartCoroutine(Run());
        }
        else if (change == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.EraseBool(RunningKey);
            Simulate(0f, false);
            if (SessionState.GetBool(QuitKey, false)) { SessionState.EraseBool(QuitKey); EditorApplication.Exit(0); }
        }
    }

    // ───────── The run ─────────

    private static IEnumerator Run()
    {
        Application.runInBackground = true;
        tag = Environment.GetEnvironmentVariable("LAYOUT_TAG") ?? "";
        string only = Environment.GetEnvironmentVariable("LAYOUT_SIZES");
        sizes = string.IsNullOrEmpty(only) ? Sizes.ToList() : Sizes.Where(s => only.Split(',').Contains(s.name)).ToList();
        Debug.Log("LAYOUT SHOTS: started, tag '" + tag + "'");

        NeonMenu menu = null;
        yield return WaitForMenu(m => menu = m);
        if (menu == null) { EditorApplication.ExitPlaymode(); yield break; }

        // Menu screens
        var screens = new List<(string name, Action show)>
        {
            ("home",        () => Call(menu, "ShowMenu")),
            ("setup",       () => Call(menu, "ShowSetup")),
            ("sidepicker",  () => { Call(menu, "ShowMenu"); Call(menu, "ShowSidePicker"); }),
            ("cust-pieces", () => { Call(menu, "ShowCustomize"); SelectTab(menu, "Pieces"); }),
            ("cust-backdrop",() => { Call(menu, "ShowCustomize"); SelectTab(menu, "Backdrop"); }),
            ("cust-board",  () => { Call(menu, "ShowCustomize"); SelectTab(menu, "Board"); }),
            ("cust-effects",() => { Call(menu, "ShowCustomize"); SelectTab(menu, "Effects"); }),
            ("settings",    () => Call(menu, "ShowSettings")),
            ("access",      () => Call(menu, "ShowAccess")),
            ("sound",       () => Call(menu, "ShowSound")),
            ("online",      () => Call(menu, "ShowOnline")),
            ("friends",     () => Call(menu, "ShowFriends")),
            ("notify",      () => Call(menu, "ShowNotify")),
            ("leaderboard", () => Call(menu, "ShowLeaderboard")),
            ("blitz-packs", () => Call(menu, "ShowBlitzPicker")),
            ("blitz-puzzles",() => Call(menu, "ShowBlitzPuzzles", "starter", 0)),
            ("blitz-daily", () => Call(menu, "ShowBlitzDaily", 0)),
            ("zombies",     () => Call(menu, "ShowZombiePicker")),
        };
        GameObject splash = GameObject.Find("Studio Splash");   // shot on its own, then out of the way
        if (splash != null)
        {
            yield return new WaitForSecondsRealtime(1.5f);
            yield return CaptureAllSizes("splash");
            UnityEngine.Object.Destroy(splash);
        }
        yield return new WaitForSecondsRealtime(1f);
        foreach (var screen in screens)
        {
            try { Reset(menu); screen.show(); }
            catch (Exception e) { Debug.LogWarning("LAYOUT SHOTS: couldn't open " + screen.name + ": " + (e.InnerException?.Message ?? e.Message)); continue; }
            yield return new WaitForSecondsRealtime(1f);
            yield return CaptureAllSizes(screen.name);
        }
        Reset(menu);

        // A Quick Play game: setup, a piece picked up, playing, the in-game menu
        yield return Guard(QuickPlay());
        // Queen Blitz puzzle
        yield return Guard(Blitz());
        // Zombies!
        yield return Guard(Zombies());

        Debug.Log("LAYOUT SHOTS: done → " + OutputFolder);
        EditorApplication.ExitPlaymode();
    }

    private static IEnumerator QuickPlay()
    {
        SceneController.Instance.QuickStartHumanVsAI(PieceColor.White, AIDifficulty.Easy);
        yield return WaitForPieces();
        yield return new WaitForSecondsRealtime(1.5f);
        yield return CaptureAllSizes("game-setup");

        PieceTray tray = PieceTray.GetTrayForColor(PieceColor.White);
        ChessPiece pick = tray != null ? tray.GetComponentInChildren<ChessPiece>() : null;
        if (pick != null) PlacementManager.Instance.OnTrayPieceClicked(pick);
        yield return new WaitForSecondsRealtime(1f);
        yield return CaptureAllSizes("game-setup-picked");

        PlacementManager.Instance.AutoPlaceRemaining(PieceColor.White);
        yield return new WaitForSecondsRealtime(3f);
        PlacementManager.Instance.SetPlayerReady(PieceColor.White, true);
        float giveUp = Time.realtimeSinceStartup + 30f;
        while (GameStateManager.Instance != null && GameStateManager.Instance.CanPlacePieces() && Time.realtimeSinceStartup < giveUp) yield return null;
        yield return new WaitForSecondsRealtime(3f);
        yield return CaptureAllSizes("game-play");

        GameMenuUI gameMenu = UnityEngine.Object.FindFirstObjectByType<GameMenuUI>();
        if (gameMenu != null)
        {
            gameMenu.ShowMenu();
            yield return new WaitForSecondsRealtime(0.6f);
            yield return CaptureAllSizes("game-menu");
            gameMenu.HideMenu();
        }
        yield return BackToMenu();
    }

    private static IEnumerator Blitz()
    {
        NeonMenu menu = null;
        yield return WaitForMenu(m => menu = m);
        Call(menu, "ShowBlitzPicker");   // built the first time it opens
        yield return null;
        QueenBlitz.PackId = "starter";
        menu.DebugStartBlitz(5);   // puzzle 6: you place the queen yourself
        yield return WaitForPieces();
        yield return new WaitForSecondsRealtime(2f);
        yield return CaptureAllSizes("blitz-place");
        PlacementManager.Instance.AutoPlaceRemaining(PieceColor.White);
        yield return new WaitForSecondsRealtime(3f);
        yield return CaptureAllSizes("blitz-play");
        yield return BackToMenu();
    }

    private static IEnumerator Zombies()
    {
        NeonMenu menu = null;
        yield return WaitForMenu(m => menu = m);
        Call(menu, "ShowZombiePicker");  // built the first time it opens
        yield return null;
        Call(menu, "StartZombieRun", AIDifficulty.Easy);
        yield return WaitForPieces();
        yield return new WaitForSecondsRealtime(1.5f);
        yield return CaptureAllSizes("zombies-setup");
        PlacementManager.Instance.AutoPlaceRemaining(PieceColor.White);
        yield return new WaitForSecondsRealtime(4f);
        PlacementManager.Instance.SetPlayerReady(PieceColor.White, true);
        float giveUp = Time.realtimeSinceStartup + 30f;
        while (GameStateManager.Instance != null && GameStateManager.Instance.currentState != GameState.Playing && Time.realtimeSinceStartup < giveUp) yield return null;
        yield return new WaitForSecondsRealtime(3f);
        yield return CaptureAllSizes("zombies-play");
        yield return BackToMenu();
    }

    // ───────── Helpers ─────────

    private static IEnumerator Guard(IEnumerator step)
    {
        // A failing part logs and the run goes on to the next
        while (true)
        {
            object current;
            try
            {
                if (!step.MoveNext()) yield break;
                current = step.Current;
            }
            catch (Exception e) { Debug.LogError("LAYOUT SHOTS: step failed: " + e); yield break; }
            yield return current;
        }
    }

    private static IEnumerator WaitForMenu(Action<NeonMenu> found)
    {
        NeonMenu menu = null;
        float giveUp = Time.realtimeSinceStartup + 40f;
        while ((menu = UnityEngine.Object.FindFirstObjectByType<NeonMenu>()) == null && Time.realtimeSinceStartup < giveUp) yield return null;
        if (menu == null) Debug.LogError("LAYOUT SHOTS: no menu");
        yield return new WaitForSecondsRealtime(2.5f);
        found(menu);
    }

    private static IEnumerator WaitForPieces()
    {
        float giveUp = Time.realtimeSinceStartup + 40f;
        while ((PlacementManager.Instance == null || !PlacementManager.Instance.PiecesReady) && Time.realtimeSinceStartup < giveUp) yield return null;
        if (PlacementManager.Instance == null) throw new Exception("game never started");
    }

    private static IEnumerator BackToMenu()
    {
        Time.timeScale = 1f;
        SceneController.Instance.LoadMainMenu();
        yield return new WaitForSecondsRealtime(3f);
    }

    private static IEnumerator CaptureAllSizes(string screen)
    {
        foreach (Size s in sizes)
        {
            Simulate(s.ppp, s.pad);
            StoreImageRenderer.SetGameViewSize(s.w, s.h);
            // Let the canvases, the camera fit and the OnGUI layouts catch up with the new size
            for (int i = 0; i < 4; i++) yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            if (shot.width != s.w || shot.height != s.h) Debug.LogWarning($"LAYOUT SHOTS: {screen}_{s.name} came out {shot.width}x{shot.height}");
            string path = Path.Combine(OutputFolder, $"{tag}{screen}_{s.name}.jpg");
            File.WriteAllBytes(path, shot.EncodeToJPG(85));
            UnityEngine.Object.Destroy(shot);
        }
        Debug.Log("LAYOUT SHOTS: " + screen);
    }

    /// <summary>Tells ScreenFit (if this build has it) which device the Game view stands for</summary>
    private static void Simulate(float pixelsPerPoint, bool pad)
    {
        Type fit = Type.GetType("ScreenFit, Assembly-CSharp");
        fit?.GetProperty("SimulatedPixelsPerPoint", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, pixelsPerPoint);
        fit?.GetProperty("SimulatedPad", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, pad);
    }

    /// <summary>Back to the home screen with every pop-up closed, so each shot shows one screen</summary>
    private static void Reset(NeonMenu menu)
    {
        Call(menu, "ShowMenu");
        foreach (string popup in new[] { "sidePicker", "blitzPicker", "zombiePicker", "resumePicker", "deletePicker", "updatePicker" })
        {
            FieldInfo f = typeof(NeonMenu).GetField(popup, BindingFlags.Instance | BindingFlags.NonPublic);
            (f?.GetValue(menu) as GameObject)?.SetActive(false);
        }
    }

    private static void SelectTab(NeonMenu menu, string tab)
    {
        Type tabType = typeof(NeonMenu).GetNestedType("CustomizeTab", BindingFlags.NonPublic);
        Call(menu, "SelectTab", Enum.Parse(tabType, tab));
    }

    private static object Call(object target, string method, params object[] args)
    {
        MethodInfo m = target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            .First(x => x.Name == method && x.GetParameters().Length == args.Length);
        return m.Invoke(target, args);
    }
}
