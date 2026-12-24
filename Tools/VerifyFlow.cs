// Copy to Assets/Editor in a test project and run Unity with
// -batchmode -executeMethod VerifyFlow.Run [-flowFPS 30|60|120] [-nographics].
// Do not specify -quit. This test exits after Play Mode finishes.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

public static class VerifyFlow
{
    const string Pending = "FlowTest.pending", Result = "FlowTest.result", Deadline = "FlowTest.deadline";
    static SoulBreakerPlayer hero;
    static SpriteRenderer visual;
    static Rigidbody2D body;
    static Keyboard keyboard;
    static IEnumerator<Key> sequence;
    static int fps, tick, entered, lastEntered, lastFrame, lastChange, lastSpriteChange;
    static Sprite lastSprite;
    static string previous;
    static bool finished;
    static MediaEncoder video;
    static Texture2D videoFrame;
    static string State => hero.StateName;
    static int Frame => hero.FrameIndex;
    static int Ticks(float seconds) => Mathf.CeilToInt(seconds * fps);

    [InitializeOnLoadMethod]
    static void Register()
    {
        if (!SessionState.GetBool(Pending, false)) return;
        EditorApplication.playModeStateChanged -= OnPlayMode;
        EditorApplication.playModeStateChanged += OnPlayMode;
        EditorApplication.update -= Watchdog;
        EditorApplication.update += Watchdog;
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool(Pending, true);
        SessionState.SetInt(Result, 1);
        SessionState.SetFloat(Deadline, (float)EditorApplication.timeSinceStartup + 120);
        Register();
        EditorApplication.EnterPlaymode();
    }

    static void Watchdog()
    {
        if (EditorApplication.timeSinceStartup < SessionState.GetFloat(Deadline, 0)) return;
        Debug.LogError($"[Flow] Timeout at tick {tick}, state {previous}");
        SessionState.SetBool(Pending, false);
        EditorApplication.Exit(2);
    }

    static void OnPlayMode(PlayModeStateChange mode)
    {
        if (mode == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Pending, false);
            EditorApplication.update -= Watchdog;
            EditorApplication.delayCall += () => EditorApplication.Exit(SessionState.GetInt(Result, 1));
            return;
        }
        if (mode != PlayModeStateChange.EnteredPlayMode) return;
        try
        {
            hero = Object.FindFirstObjectByType<SoulBreakerPlayer>();
            Check(hero && hero.isActiveAndEnabled, "Missing active player");
            body = hero.GetComponent<Rigidbody2D>();
            visual = hero.GetComponent<SpriteRenderer>();
            Check(body && visual && hero.GetComponent<SoulBreakerCombat>(), "Missing player component");
            var settings = Object.Instantiate(InputSystem.settings);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            keyboard = InputSystem.AddDevice<Keyboard>();
            keyboard.MakeCurrent();
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-flowFPS");
            fps = at < 0 ? 60 : int.Parse(args[at + 1]);
            Check(fps == 30 || fps == 60 || fps == 120, "Expected -flowFPS 30, 60 or 120");
            Time.captureFramerate = fps;
            int movie = Array.IndexOf(args, "-flowVideo");
            if (movie >= 0)
            {
                video = new MediaEncoder(args[movie+1], new VideoTrackAttributes {
                    width = 1024, height = 576, frameRate = new MediaRational(fps), includeAlpha = false
                });
                videoFrame = new Texture2D(1024,576,TextureFormat.RGBA32,false);
            }
            sequence = Exercise().GetEnumerator();
            InputSystem.onBeforeUpdate += Step;
            Debug.Log($"[Flow] Testing at {fps} simulation ticks/s");
        }
        catch (Exception error) { Finish(error); }
    }

    static void Step()
    {
        if (finished || InputState.currentUpdateType != InputUpdateType.Dynamic) return;
        try
        {
            tick++;
            if (video != null && tick > Ticks(1.3f)) Capture(null);
            if (tick > 5)
            {
                Check(visual && visual.enabled && visual.sprite, "Missing player sprite");
                if (State != previous)
                {
                    Debug.Log($"[Flow] {tick}: {previous} ended on {lastFrame} after {tick-entered} ticks. " +
                              $"{State}[{Frame}], x={body.position.x:F2}, y={body.position.y:F2}");
                    previous = State;
                    lastEntered = entered;
                    entered = lastChange = lastSpriteChange = tick;
                }
                if (Frame != lastFrame || hero.InHitStop) lastChange = tick;
                if (visual.sprite != lastSprite || hero.InHitStop) lastSpriteChange = tick;
                if (State.StartsWith("Light") || State == "Heavy")
                {
                    Check(tick - lastChange < Ticks(.085f), "Stalled attack frame");
                    Check(tick - lastSpriteChange < Ticks(.085f), "Stalled attack sprite");
                }
                lastFrame = Frame;
                lastSprite = visual.sprite;
            }
            if (!sequence.MoveNext()) { Finish(null); return; }
            var keys = new KeyboardState();
            if (sequence.Current != Key.None) keys.Press(sequence.Current);
            InputSystem.QueueStateEvent(keyboard, keys);
        }
        catch (Exception error) { Finish(error); }
    }

    static IEnumerable<Key> WaitFor(string wanted, string onlyFrom = null, Key hold = Key.None)
    {
        int until = tick + Ticks(1.6f);
        while (State != wanted)
        {
            Check(tick < until, $"Stuck waiting for {wanted}");
            Check(onlyFrom == null || State == onlyFrom, $"Unexpected transition {onlyFrom} -> {State} -> {wanted}");
            yield return hold;
        }
    }

    static IEnumerable<Key> Through(string move, int frame)
    {
        int until = tick + Ticks(1.2f);
        while (Frame < frame)
        {
            Check(tick < until && State == move, $"Never reached {move}[{frame}]");
            yield return Key.None;
        }
        Check(State == move, $"Left {move} before frame {frame}");
    }

    static IEnumerable<Key> Hold(Key key, float seconds)
    {
        for (int i = 0; i < Ticks(seconds); i++) yield return key;
    }

    static IEnumerable<Key> Exercise()
    {
        foreach (var key in Hold(Key.None, .4f)) yield return key;
        Check(State == "Idle", "Failed to settle on stage");
        float ground = body.position.y, origin = body.position.x;
        Capture("Idle");
        bool wrapped = false;
        int f = Frame;
        foreach (var key in Hold(Key.None, 1.6f))
        {
            Check(State == "Idle" && Mathf.Abs(body.position.x - origin) < .02f, "Idle drift");
            if (Frame < f) wrapped = true;
            f = Frame;
            yield return key;
        }
        Check(wrapped, "Idle did not loop");
        foreach (var key in Hold(Key.D, .32f)) yield return key;
        Check(State == "Run" && !visual.flipX && body.position.x > origin + 1, "Right run failed");
        Capture("Run");
        foreach (var key in Hold(Key.A, .56f)) yield return key;
        Check(State == "Run" && visual.flipX && body.position.x < origin - .35f, "Left run failed");
        foreach (var key in WaitFor("Idle")) yield return key;
        yield return Key.Space;
        foreach (var key in WaitFor("Jump")) yield return key;
        foreach (var key in Hold(Key.None, .15f)) yield return key;
        Capture("Jump");
        foreach (var key in WaitFor("Fall", "Jump")) yield return key;
        Check(body.position.y > ground + 1, "Jump had insufficient height");
        Capture("Fall");
        foreach (var key in WaitFor("Idle")) yield return key;
        Check(Mathf.Abs(body.position.y - ground) < .06f, "Landing height changed");

        // A single press before each link window must survive startup, then
        // advance without an idle frame or waiting out the full recovery.
        yield return Key.J;
        foreach (var key in WaitFor("Light1", "Idle")) yield return key;
        foreach (var key in Through("Light1", 9)) yield return key;
        Capture("Light1");
        yield return Key.J;
        foreach (var key in Link("Light1", "Light2", 12, 20)) yield return key;
        foreach (var key in Through("Light2", 9)) yield return key;
        Capture("Light2");
        yield return Key.J;
        foreach (var key in Link("Light2", "Light3", 13, 22)) yield return key;
        foreach (var key in Through("Light3", 13)) yield return key;
        Capture("Light3");
        foreach (var key in WaitFor("Run", "Light3", Key.D)) yield return key;
        float x = body.position.x;
        foreach (var key in Hold(Key.D, .16f)) yield return key;
        Check(body.position.x > x + .25f, "Holding D did not carry into run");
        foreach (var key in WaitFor("Idle")) yield return key;

        yield return Key.K;
        foreach (var key in WaitFor("Heavy", "Idle")) yield return key;
        foreach (var key in Through("Heavy", 21)) yield return key;
        Capture("Heavy");
        foreach (var key in WaitFor("Idle", "Heavy")) yield return key;
        foreach (var key in Cancel(Key.LeftShift, "Dodge")) yield return key;
        foreach (var key in Cancel(Key.L, "Parry")) yield return key;

        // A newly entered state renders into a temporary in-between texture.
        foreach (var key in Hold(Key.None, .1f)) yield return key;
        var original = visual.sprite.texture;
        yield return Key.Tab;
        foreach (var key in Hold(Key.None, .1f)) yield return key;
        Check(visual.sprite.texture != original, "Tab did not change the skin");
        Capture("OtherSkin");
        yield return Key.J;
        foreach (var key in WaitFor("Light1", "Idle")) yield return key;
        foreach (var key in Through("Light1", 8)) yield return key;
        Capture("OtherAttack");
        foreach (var key in WaitFor("Idle", "Light1")) yield return key;
        yield return Key.Tab;
        foreach (var key in Hold(Key.None, .1f)) yield return key;
        Check(visual.sprite.texture == original, "Second Tab did not restore the skin");

        var target = new GameObject("Flow test target");
        target.transform.position = body.position + new Vector2(visual.flipX ? -1 : 1, .8f);
        var box = target.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(.65f, 1.5f);
        int hits = 0, stopped = 0;
        target.AddComponent<SoulBreakerCombat>().Damaged += _ => ++hits;
        Physics2D.SyncTransforms();
        yield return Key.J;
        foreach (var key in WaitFor("Light1", "Idle")) yield return key;
        foreach (var key in WaitFor("Idle", "Light1"))
        {
            if (hero.InHitStop) stopped++;
            yield return key;
        }
        Object.Destroy(target);
        float stopMs = stopped * 1000f / fps;
        Debug.Log($"[Flow] Trigger hits={hits}, observed stop={stopMs:F1} ms");
        Check(hits == 1, "One swing must damage one target exactly once");
        Check(stopped > 0 && stopMs >= 50 - 1000f / fps && stopMs <= 90 + 1000f / fps, "Unexpected hit-stop duration");
    }

    static IEnumerable<Key> Link(string first, string next, int earliest, int end)
    {
        // At 30 Hz the queued press and the state transition can occur in one tick.
        int start = State == next ? lastEntered : entered;
        foreach (var key in WaitFor(next, first))
        {
            Check(!hero.InHitStop, "Unconfirmed hit-stop");
            yield return key;
        }
        float frames = 60f * (tick - start) / fps;
        Check(frames >= earliest - 60f / fps - 1 && frames < end, $"Incorrect {first} exit at {frames:F1}");
    }

    static IEnumerable<Key> Cancel(Key button, string move)
    {
        yield return Key.J;
        foreach (var key in WaitFor("Light1", "Idle")) yield return key;
        foreach (var key in Through("Light1", 7)) yield return key;
        yield return button;
        foreach (var key in Link("Light1", move, 11, 20)) yield return key;
        bool window = false;
        foreach (var key in WaitFor("Idle", move))
        {
            if (!window && (move == "Dodge" ? hero.IsInvulnerable : hero.IsParrying))
            {
                window = true;
                Capture(move);
            }
            yield return key;
        }
        Check(window && !hero.IsInvulnerable && !hero.IsParrying, $"Incorrect {move} window");
    }

    static void Capture(string name)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
        var project = Directory.GetParent(Application.dataPath);
        string folder = project.Name == "HeroTestProject" ? project.Parent.FullName : Application.temporaryCachePath;
        var cam = Camera.main;
        var old = cam.targetTexture;
        var active = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(1024, 576, 24, RenderTextureFormat.ARGB32);
        var tex = name == null ? videoFrame : new Texture2D(1024, 576, TextureFormat.RGB24, false);
        try
        {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 1024, 576), 0, 0);
            tex.Apply();
            if (name==null) Check(video.AddFrame(tex),"Could not encode frame");
            else File.WriteAllBytes(Path.Combine(folder, $"Flow-{name}.png"), tex.EncodeToPNG());
        }
        finally
        {
            cam.targetTexture = old;
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(rt);
            if (name!=null) Object.Destroy(tex);
        }
    }

    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    static void Finish(Exception error)
    {
        finished = true;
        video?.Dispose();
        if (videoFrame) Object.Destroy(videoFrame);
        SessionState.SetInt(Result, error == null ? 0 : 1);
        if (error == null) Debug.Log("[Flow] PASS");
        else Debug.LogError($"[Flow] FAIL tick {tick}, {previous}[{lastFrame}]: {error}");
        EditorApplication.delayCall += () =>
        {
            InputSystem.onBeforeUpdate -= Step;
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            Time.captureFramerate = 0;
            EditorApplication.ExitPlaymode();
        };
    }
}
