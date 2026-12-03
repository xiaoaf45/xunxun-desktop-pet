using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XunXun;

static class SelfTest
{
    internal static int Run(string directory)
    {
        directory = Path.GetFullPath(directory);
        Directory.CreateDirectory(directory);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var window = new PetWindow(preview: true);
        window.Loaded += async (_, _) =>
        {
            try
            {
                await CompanionSelfTest.Check(directory);
                await CheckRelay();
                CheckHookRegistration(directory);
                CheckRoaming();
                CheckRoamTricks();
                CheckDisplayCrossing();
                bool nativeCrossing = await CheckNativeCrossing(window);
                CheckT3Completion();
                CheckWellness(directory);
                CheckTaskInbox(directory);
                CheckWindowLayouts(window);
                await CheckReminderHold(directory);
                await BriefingSelfTest.Check(directory);
                CheckHighFivePointer();
                CheckCatWalk();
                SaveCatMotionPreview(directory);
                CheckCatPace();
                bool captured = await CheckCatActionAnchor();
                CheckCatPointer();
                CheckChaseToy(window);
                var iconBounds = await Task.Run(DesktopIcons.Read).WaitAsync(TimeSpan.FromSeconds(6));
                Require(!ReferenceEquals(PetCursors.Open, System.Windows.Input.Cursors.Hand)
                    && !ReferenceEquals(PetCursors.Pressed, System.Windows.Input.Cursors.Hand)
                    && !ReferenceEquals(PetCursors.Open, PetCursors.Pressed), "Custom cursors did not load");
                SavePreview(window, Path.Combine(directory, "xunxun-preview.png"));
                window.Receive(FixtureNotice("Codex CLI", Mood.Interrupted));
                window.SetAppearance(PetAppearances.Find("courier"));
                SavePlayPreview(window, Path.Combine(directory, "xunxun-play.png"));
                CheckPetAppearance(window, directory);
                var t3Notice = new Notice(T3Completion.Provider, "test-thread", Mood.Done,
                    "T3 completion test", 0, 0, 0, "https://app.t3.codes/threads/test-env/test-thread");
                window.Receive(t3Notice);
                Require(window.Current == t3Notice && window.OpenButton.IsEnabled, "T3 completion card could not open its thread");
                window.Receive(t3Notice with { Mood = Mood.Interrupted });
                var prompt = new Notice("Claude Code", "prompt-resolved-test", Mood.Approval, "",
                    0, 0, 0, Tool: "Bash");
                window.Receive(prompt);
                window.Receive(prompt with { Mood = Mood.PromptResolved, Tool = "Read" });
                Require(window.Current == prompt, "An unrelated tool cleared an approval reminder");
                window.Receive(prompt with { Mood = Mood.PromptResolved });
                Require(window.Current is null, "The completed tool left its approval reminder open");
                var target = new Window { Title = "XunXun self-test", Owner = window, Width = 180, Height = 80 };
                target.Show();
                target.Activate();
                var handle = new WindowInteropHelper(target).Handle;
                using var process = Process.GetCurrentProcess();
                var live = FixtureNotice("Claude Code", Mood.Approval) with { Window = handle.ToInt64(),
                    Pid = (uint)process.Id, Started = process.StartTime.ToUniversalTime().Ticks };
                window.Receive(live);
                window.StartPlay(Play.Nap);
                window.StartPlay(Play.Nap);
                Require(window.CurrentPlay == Play.Wake, "Sleep control did not wake the pet");
                Require(window.Current == live && window.OpenButton.IsEnabled, "Approval action missing");
                Require(!WindowsNative.BringForward(live with { Pid = live.Pid + 1 }), "Mismatched window owner accepted");
                await Task.Delay(250);
                bool activated = WindowsNative.GetForegroundWindow() == handle || WindowsNative.BringForward(live);
                if (activated)
                {
                    await Task.Delay(100);
                    Require(WindowsNative.GetForegroundWindow() == handle, "Wrong foreground window");
                    window.Receive(live);
                    window.OpenButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                    Require(window.Current is null, "Jumping to the bound task left its reminder visible");
                }
                target.Close();
                var stale = live with { Pid = live.Pid + 1 };
                window.Receive(stale);
                window.OpenButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                Require(window.Current == stale, "A failed jump discarded the reminder");
                File.WriteAllText(Path.Combine(directory, "self-test.txt"),
                    "PASS: relay mappings, CLI hook registration, T3 completion filtering and desktop links, task inbox, wellness schedules, five-reminder layout and panel placement, briefing sources and scheduling B01–B10, noon weather notices B16, both pet appearances, continuous four-paw gait, cat pace and in-place actions, pointer and petting behavior, appearance switching and settings, notice and play visuals, autonomous play cycle, cursor assets, high-five pointer, roaming, icon detour and sizing, cross-display pursuit and roaming, reminder during play, stale target guard. "
                    + (nativeCrossing ? "PASS: two physical displays crossed using replayed pointer positions. " : "")
                    + (captured ? "PASS: native mouse capture and pickup. " : "UNVERIFIED: Windows denied access to the input cursor. ")
                    + $"Desktop icon bounds read: {iconBounds.Length}. "
                    + (activated ? "PASS: native foreground." : "UNVERIFIED: Windows did not grant foreground to automated run."));
                app.Shutdown(0);
            }
            catch (Exception error)
            {
                File.WriteAllText(Path.Combine(directory, "self-test.txt"), error.ToString());
                app.Shutdown(1);
            }
        };
        window.Show();
        return app.Run();
    }

    private static void CheckHookRegistration(string directory)
    {
        string testRoot = Path.Combine(directory, "hook-fixtures-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(testRoot);
        string archiveCopy = Path.Combine(testRoot, "360zip$Temp", "360$0", "XunXun.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(archiveCopy)!);
        byte[] relayFixture = [1, 2, 3];
        File.WriteAllBytes(archiveCopy, relayFixture);
        string executable = Path.Combine(testRoot, "Local user's app data", "HookRelay", "XunXun.exe");
        HookRegistration.InstallRelay(archiveCopy, executable);
        var targets = new System.Collections.Generic.List<HookRegistration.Target>();
        foreach (var cli in new[] { "claude", "codex" })
        {
            string path = Path.Combine(testRoot, cli + ".json");
            var target = new HookRegistration.Target(cli, cli, path);
            targets.Add(target);
            Require(!HookRegistration.Registered(target, executable) && !File.Exists(path),
                "The startup check changed an unregistered configuration");
            const string baseConfig = """{"description":"existing","hooks":{"Stop":[{"matcher":"*","hooks":[{"type":"command","command":"existing command"}]}]}}""";
            string original = baseConfig;
            if (cli == "claude")
            {
                var fixture = System.Text.Json.Nodes.JsonNode.Parse(baseConfig)!;
                var stop = fixture["hooks"]!["Stop"]!.AsArray();
                foreach (bool retainedArgs in new[] { true, false, false })
                {
                    var legacy = new System.Text.Json.Nodes.JsonObject
                    {
                        ["type"] = "command", ["timeout"] = 3, ["command"] = archiveCopy
                    };
                    if (retainedArgs) legacy["args"] = new System.Text.Json.Nodes.JsonArray("--hook", "claude");
                    stop.Add(new System.Text.Json.Nodes.JsonObject
                    {
                        ["hooks"] = new System.Text.Json.Nodes.JsonArray(legacy)
                    });
                }
                original = fixture.ToJsonString();
            }
            File.WriteAllText(path, original);
            Require(HookRegistration.Register(target, executable) && HookRegistration.Registered(target, executable),
                "The hook installation did not complete");
            string written = File.ReadAllText(path);
            using var json = JsonDocument.Parse(written);
            var root = json.RootElement;
            var entries = root.GetProperty("hooks").GetProperty("Stop");
            Require(root.GetProperty("description").GetString() == "existing" && entries.GetArrayLength() == 2
                && entries[0].GetProperty("hooks")[0].GetProperty("command").GetString() == "existing command",
                "An existing setting or hook was overwritten");
            if (cli == "claude")
            {
                var observer = entries[1].GetProperty("hooks")[0];
                Require(!observer.TryGetProperty("args", out _)
                    && observer.GetProperty("command").GetString() == HookRegistration.ClaudeCommand,
                    "An older executable hook was duplicated or kept its legacy arguments");
            }
            var hooks = root.GetProperty("hooks");
            Require(hooks.GetProperty("PermissionRequest").GetArrayLength() == 1
                && (cli != "claude" || hooks.GetProperty("PreToolUse")[0].GetProperty("matcher").GetString()
                    == "^AskUserQuestion$"), "Registration is missing approval or question hooks");
            string backup = Directory.GetFiles(testRoot, cli + ".json.xunxun-*.bak").Single();
            Require(File.ReadAllText(backup) == original && !HookRegistration.Register(target, executable)
                && File.ReadAllText(path) == written, "Hook installation was not atomic and idempotent");

        }
        File.Delete(archiveCopy);
        Require(File.ReadAllBytes(executable).SequenceEqual(relayFixture)
            && targets.All(target => HookRegistration.Registered(target, executable)
                && !HookRegistration.Register(target, executable)),
            "Clearing the archive path broke an installed relay or triggered another registration");
        var broken = new HookRegistration.Target("Claude Code", "claude", Path.Combine(testRoot, "broken.json"));
        File.WriteAllText(broken.File, "{ invalid");
        try
        {
            HookRegistration.Register(broken, executable);
            Require(false, "An invalid configuration was overwritten");
        }
        catch (JsonException) { }
        Require(File.ReadAllText(broken.File) == "{ invalid", "An invalid configuration was changed");
    }

    private static void CheckHighFivePointer()
    {
        var pet = new PetArt();
        foreach (var appearance in PetAppearances.BuiltIn)
        {
            pet.Appearance = appearance;
            pet.FacingLeft = false;
            var rest = pet.HighFiveContact(0);
            var lift = pet.HighFiveContact(Play.HighFive.Duration() / 2);
            var pawRotation = Matrix.Identity;
            pawRotation.Rotate(-15);
            Require(rest.Y - lift.Y > 3, "The paw did not lift from the appearance's contact point");
            if (appearance is VectorPetAppearance vector)
                Require(rest == vector.RaisedPawOrigin + pawRotation.Transform(vector.PawPad),
                    "The vector paw did not start at its contact point");
            pet.FacingLeft = true;
            Require(Math.Abs(pet.HighFiveContact(Play.HighFive.Duration() / 2).X + lift.X - PetArt.CanvasWidth) < 0.01,
                "The pointer contact did not mirror with the paw");

            var press = new Point(90, 62);
            var gesture = new HighFivePointer(press, rest);
            Require(gesture.TryFollow(press, rest, 0, out var initial) && initial == press,
                "The pointer jumped at the start of the high five");
            Require(gesture.TryFollow(initial, lift, 0.575, out var moved) && (moved - lift).Length < 1,
                "The pointer did not follow the paw");
            Require(!gesture.TryFollow(moved + new Vector(10, 0), rest, 0.7, out _)
                && !gesture.TryFollow(moved, rest, Play.HighFive.Duration(), out _),
                "The animation kept moving the pointer after release");
        }
    }

    private static void CheckCatWalk()
    {
        var atlas = TabbyMotion.Assets.Value;
        Require(atlas.Stride > 20 && atlas.Stride < 25, "Unexpected projected walk stride");
        foreach (var clip in new[] { "Walk", "ShortWalk", "Drag" })
        {
            Require(atlas.Frame(clip, 0, true) == atlas.Frame(clip, 1, true)
                && atlas.Frame(clip, .25, true) != atlas.Frame(clip, .5, true),
                $"{clip} lost its loop or gait phases");
        }
        foreach (var clip in new[] { "Bat", "Kick", "Pet", "Fetch", "Rest", "Run", "Feed", "Focus", "Stretch", "Paw", "Sniff" })
            Require(atlas.Frame(clip, .5) != atlas.Frame(clip, 0)
                && atlas.Frame(clip, 1).PixelWidth == 272, $"{clip} is missing its action frames");
        for (int i = 0; i <= 11; i++)
        {
            var pad = atlas.Paw(i / 11d);
            var frame = atlas.Frame("Paw", i / 11d);
            var pixel = new byte[4];
            frame.CopyPixels(new Int32Rect((int)(2 * pad.X), (int)(2 * pad.Y), 1, 1), pixel, 4, 0);
            Require(pixel[3] > 127, "The high-five target left the rendered paw");
        }
        var attention = new CatAttention();
        var glance = attention.Step(new Vector(150, -130), true, 1, .033);
        Require(glance.Eyes.X > glance.Head.X && glance.Eyes.Y < glance.Head.Y,
            "The eyes did not acquire the cursor before the head");
        Require(attention.Step(default, false, 2.32, .033).Lid == 1 &&
            attention.Step(default, false, 2.38, .033).Lid == 2 &&
            attention.Step(default, false, 2.46, .033).Lid == 1 &&
            attention.Step(default, false, 2.55, .033).Lid == 0, "Blink order changed");
        var pet = new PetArt();
        pet.AdvanceWalk(new Vector(3, 4));
        pet.AdvanceWalk(default);
        Require(pet.WalkDistance == 5, "Idle time advanced the cat gait");
        pet.AdvanceWalk(new Vector(1, 0));
        Require(pet.WalkDistance == 6, "The cat skipped to another gait phase when resuming");
    }

    private static void SaveCatMotionPreview(string directory)
    {
        const int width = 272, height = 244, count = 32;
        var cat = new CatAppearance();
        var draw = new PetDrawing();
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            for (int i = 0; i < count; i++)
            {
                double phase = i / (double)count;
                for (int row = 0; row < 8; row++)
                {
                    var s = new PetScene(row == 2 ? Play.Pat : Play.None, phase,
                        phase * Play.Pat.Duration(), row == 1 ? new RoamPose(RoamTrick.Kick, phase) : default,
                        PointerPose.None, false, false, row == 0, phase * TabbyMotion.Assets.Value.Stride, 1, 1);
                    if (row == 3)
                    {
                        var aim = new Vector(.96 * Math.Sin(phase * Math.Tau), .95 * Math.Cos(phase * Math.Tau));
                        s = s with { Walking = true, WalkDistance = phase * TabbyMotion.Assets.Value.Stride,
                            Look = new CatLook(aim, aim, i == 13 ? 2 : i is 12 or 14 ? 1 : 0) };
                    }
                    if (row == 4) s = s with { Dragging = true, PlayTime = phase / 1.65 };
                    if (row == 5) s = s with { Walking = true, RunPhase = phase,
                        Look = new(new Vector(.79,.16), new Vector(.92,.12), 0) };
                    if (row == 6) s = s with { Activity = Play.Feed, PlayTime = phase * Play.Feed.Duration() };
                    if (row == 7) s = s with { Activity = Play.Nap, PlayTime = phase * 2 };
                    dc.PushTransform(new TranslateTransform(i % 8 * width, (row * 4 + i / 8) * height));
                    dc.PushTransform(new ScaleTransform(2, 2));
                    cat.DrawScene(dc, draw, s);
                    dc.Pop();
                    dc.Pop();
                }
            }
        }
        var image = new RenderTargetBitmap(8 * width, 32 * height, 96, 96, PixelFormats.Pbgra32);
        image.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var output = File.Create(Path.Combine(directory, "tabby-motion-preview.png"));
        encoder.Save(output);
    }

    private static void CheckCatPointer()
    {
        var pointer = new CatPointer();
        Require(pointer.Pose(0, 60 * 60, true, null) == PointerPose.None
            && pointer.Pose(.1, 60 * 60, false, null) == PointerPose.Sniff
            && pointer.Pose(.7, 60 * 60, false, null) == PointerPose.None
            && pointer.Pose(2, 60 * 60, false, null) == PointerPose.None,
            "The cat kept sniffing after reaching the pointer");
        Require(pointer.Pose(3, 160 * 160, false, null) == PointerPose.None
            && pointer.Pose(4, 80 * 80, false, null) == PointerPose.Sniff
            && pointer.Pose(6, 55 * 55, false, 1.6) == PointerPose.Paw,
            "Returning to the cat did not re-arm its pointer reaction");
        Require(CatPointer.HitsPaw(new Point(98, 69), new Point(99, 69))
            && !CatPointer.HitsPaw(new Point(90, 20), new Point(99, 69)),
            "A click on the cat's head would trigger a high five instead of petting");
        var pet = new PetArt();
        foreach (var skin in PetAppearances.BuiltIn)
        foreach (bool left in new[] { false, true })
        {
            pet.Appearance = skin;
            pet.FacingLeft = left;
            pet.Activity = Play.None;
            pet.PointerPose = PointerPose.Paw;
            var pad = pet.HighFiveContact(0);
            var head = new Point(left ? 56 : 80, 49);
            Require(pet.ClickAction(pad + new Vector(12, 0), .7) == Play.HighFive && !pet.CanRub(pad),
                "Reaching for the offered paw triggered a head stroke");
            Require(pet.ClickAction(head, .7) == Play.Pat && pet.CanRub(head), "Head gestures lost their hit area");
            if (skin is CatAppearance)
            {
                pet.Activity = Play.Rub;
                pet.PointerPose = PointerPose.None;
                var foot = TabbyMotion.Assets.Value.Paw(0);
                if (left) foot.X = PetArt.CanvasWidth - foot.X;
                Require(pet.ClickAction(foot, .35) == Play.HighFive, "An ongoing rub swallowed a deliberate paw tap");
            }
            pet.Activity = Play.HighFive;
            Require(!pet.CanRub(head) && pet.ClickAction(head, .7) == Play.None,
                "A head gesture interrupted the high five");
        }
    }

    private static void CheckChaseToy(Window owner)
    {
        Require(PetCursors.Yarn != System.Windows.Input.Cursors.Arrow, "Yarn cursor did not load");
        var active = WindowsNative.GetForegroundWindow();
        var screen = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
        var toy = new ChaseToy(owner);
        try
        {
            toy.Follow(new System.Drawing.Point(screen.Right - 2, screen.Bottom - 2), screen);
            var corner = toy.PointToScreen(default);
            var end = toy.PointToScreen(new Point(toy.ActualWidth, toy.ActualHeight));
            Require(toy.IsVisible && !toy.IsHitTestVisible && !toy.IsActive && WindowsNative.GetForegroundWindow() == active,
                "The cursor toy took focus");
            Require(Math.Abs(end.X - screen.Right) < 25 && Math.Abs(end.Y - screen.Bottom) < 25 &&
                corner.X >= screen.Left && corner.Y >= screen.Top, "The toy did not follow the pointer to the screen edge");
            var pixel = toy.PointToScreen(new Point(10, 10));
            var hotspot = new System.Drawing.Point((int)pixel.X, (int)pixel.Y);
            var hit = WindowFromPoint(hotspot);
            Require(hit != new WindowInteropHelper(toy).Handle, "The yarn intercepted native hit testing");
            toy.Hide();
            Require(!toy.IsVisible && hit == WindowFromPoint(hotspot), "The toy changed the underlying click target");
        }
        finally { toy.Close(); }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(System.Drawing.Point point);

    private static void CheckCatPace()
    {
        const double frame = 1 / 30d;
        var pace = new CatPace();
        var cruise = new Vector(CatPace.Route.Wander * frame, 0);
        bool facingLeft = false;
        var first = pace.Step(cruise, frame, 1, ref facingLeft);
        var second = pace.Step(cruise, frame, 1, ref facingLeft);
        Require(first.X > 0 && first.X < second.X && second.X < cruise.X, "The cat did not ease into its walk");
        for (int i = 0; i < 12; i++) pace.Step(cruise, frame, 1, ref facingLeft);
        Require(pace.Step(cruise, frame, 1, ref facingLeft) == cruise
            && pace.Step(cruise, frame, .5, ref facingLeft) == cruise * .5, "The cat ignored its pace or scale");

        Require(pace.Step(-cruise, frame, 1, ref facingLeft) == default && !facingLeft,
            "The cat flipped direction while still walking");
        for (int i = 0; i < 3; i++)
            Require(pace.Step(-cruise, frame, 1, ref facingLeft) == default, "The cat moved during its turn");
        Require(facingLeft && pace.Step(-cruise, frame, 1, ref facingLeft).X == -first.X,
            "The cat did not ease back in after turning");

        var roam = new DesktopRoam(new Random(3));
        var bounds = new Rect(0, 0, 800, 480);
        var position = new Point(100, 180);
        double normal = (roam.Step(position, bounds, 1, frame, new Point(540, 180), []) - position).Length;
        double far = (roam.Step(position, bounds, 1, frame, new Point(540, 180), [], pace: CatPace.Route) - position).Length;
        double near = (roam.Step(position, bounds, 1, frame, new Point(154, 180), [], pace: CatPace.Route) - position).Length;
        Require(near > 0 && near < far && far < normal, "The cat failed to slow down as it approached a target");
    }

    private static async Task<bool> CheckCatActionAnchor()
    {
        var window = new PetWindow(preview: true);
        window.SetAppearance(PetAppearances.Find("ginger-cat"));
        window.Show();
        try
        {
            var work = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
            var cursor = System.Windows.Forms.Cursor.Position;
            int x = cursor.X < work.Left + work.Width / 2 ? work.Right - work.Width / 4 : work.Left + work.Width / 4;
            window.PlaceAnchor(new Point(x, work.Top + work.Height / 2), 0);
            var target = new System.Drawing.Point(work.Left + 8, work.Top + 8);
            var pet = ((System.Windows.Controls.Canvas)window.Surface).Children.OfType<PetArt>().Single();
            var scale = (ScaleTransform)pet.RenderTransform;
            window.ResizePet(.55, 1);
            double time = 0;
            var location = (window.Left, window.Top);
            foreach (var activity in Enum.GetValues<Play>().Where(activity => activity != Play.None))
            {
                window.StartPlay(activity);
                for (int tick = 0; tick < 4; tick++)
                {
                    pet.PlayTime = (tick + 1) * .03;
                    window.AdvanceMotion(target, time += 0.03, 0.03);
                }
                Require((window.Left, window.Top) == location && pet.RunPhase < 0,
                    $"{activity} launched an unrequested chase");
                location = (window.Left, window.Top);
            }

            window.StartPlay(Play.None);
            foreach (var (trick, start, finish) in new[]
            {
                (RoamTrick.Dribble, 4.0, 6.6), (RoamTrick.Kick, 16.0, 17.8), (RoamTrick.Dribble, 27.0, 29.6)
            })
            {
                location = (window.Left, window.Top);
                double size = scale.ScaleX;
                window.AdvanceMotion(target, start, 0.03);
                window.AdvanceMotion(target, start + 0.3, 0.03);
                Require(pet.RoamPose.Trick == trick, $"Missing {trick}");
                Require(pet.RunPhase < 0 && (window.Left, window.Top) == location && scale.ScaleX == size,
                    $"{trick} triggered a sprint or drifted");
                window.AdvanceMotion(target, finish, 0.03);
            }
            // Replay cursor movement through the desktop conversion and tracker.
            // These positions are inputs to the window, not system cursor warps.
            foreach (int side in new[] { -1, 1 })
            {
                for (int tick = 0; tick < 20; tick++)
                {
                    var pixel = pet.PointToScreen(new Point(70 + side * (84 + tick), 73 - side * 58));
                    window.AdvanceMotion(new System.Drawing.Point((int)pixel.X, (int)pixel.Y),
                        35 + (side + 1) + tick / 30d, 1 / 30d);
                }
                Require(pet.CatLook.Head.X * side > .35 && pet.CatLook.Eyes.X * side > .35
                    && pet.CatLook.Head.Y * side < -.15, "The face failed to follow the desktop cursor");
            }
            window.PlaceAnchor(new Point(x, work.Top + work.Height / 2), 40);
            bool ran = false;
            for (int tick = 0; tick < 72; tick++)
            {
                var pixel = window.PointToScreen(new Point(288 + 171, 219 + 18 * Math.Sin(tick * .34)));
                window.AdvanceMotion(new System.Drawing.Point((int)pixel.X, (int)pixel.Y), 41 + tick / 30d, 1 / 30d);
                ran |= pet.RunPhase > 0;
            }
            Require(ran, "A moving distant cursor did not trigger the faster gait");
            var close = window.PointToScreen(new Point(288 + 68, 219));
            window.AdvanceMotion(new System.Drawing.Point((int)close.X,(int)close.Y),43.5,1/30d);
            Require(pet.RunPhase < 0, "The cat kept sprinting next to the cursor");
            // Allow the repositioned WPF test window to become an active input target.
            window.Activate();
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            if (!GetCursorPos(out _) && System.Runtime.InteropServices.Marshal.GetLastWin32Error() == 5)
                return false;
            Require(pet.CaptureMouse(), "Could not capture the pet for a pickup");
            window.UpdatePickup(time + 1, true, default);
            Require(pet.IsBeingDragged, "Holding the captured cat failed to start its struggle");
            window.ReleasePressAt(new System.Drawing.Point(work.Right - 2, work.Top + work.Height / 2));
            Require(!pet.IsBeingDragged && !pet.IsMouseCaptured && window.IsLounging && pet.Lounge is { Settle: 0 },
                "Captured pickup did not lower the cat after dropping it by a screen edge");
            return true;
        }
        finally { window.Close(); }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetCursorPos(out System.Drawing.Point point);

    private static void CheckPetAppearance(PetWindow window, string directory)
    {
        var appFile = Path.Combine(directory, $"pet-appearance-{Guid.NewGuid():N}.json");
        var cat = PetAppearances.Find("ginger-cat");
        var rabbit = PetAppearances.Find("courier");
        Require(cat is CatAppearance && cat == PetAppearances.Default && PetAppearancePreferences.Load(appFile) == PetAppearances.Default,
            "First launch did not select the default appearance");
        PetAppearancePreferences.Save(appFile, rabbit);
        Require(PetAppearancePreferences.Load(appFile) == rabbit, "The selected appearance was not restored");
        File.WriteAllText(appFile, """{"Id":"unknown-appearance"}""");
        Require(PetAppearancePreferences.Load(appFile) == PetAppearances.Default, "Unknown appearance did not fall back");
        File.WriteAllText(appFile, "{malformed");
        Require(PetAppearancePreferences.Load(appFile) == PetAppearances.Default, "Malformed appearance did not fall back");

        var pet = ((System.Windows.Controls.Canvas)window.Surface).Children.OfType<PetArt>().Single();
        var menu = pet.ContextMenu.Items.OfType<System.Windows.Controls.MenuItem>().Single(item => Equals(item.Header, "切换形象"));
        window.SetAppearance(rabbit);
        var selectCat = menu.Items.OfType<System.Windows.Controls.MenuItem>().Single(item => item.Tag == cat);
        var position = window.ScreenAnchor;
        window.StartPlay(Play.Drink);
        selectCat.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
        Require(pet.Appearance == cat && window.ScreenAnchor == position && window.CurrentPlay == Play.Drink,
            "Menu selection did not switch the drawing in place while preserving the current action");
        SavePlayPreview(window, Path.Combine(directory, "xunxun-cat.png"), includeReminderPoses: true);
        var scale = (ScaleTransform)pet.RenderTransform;
        window.ResizePet(1, 1);
        Require(scale.ScaleX == .70 && scale.ScaleY == .70, "The cat exceeded its normal desktop size");
        var paw = pet.HighFiveContact(.5);
        Require((pet.PointFromScreen(pet.PointToScreen(paw)) - paw).Length < 1.5,
            "The scaled paw lost its screen contact point");
        window.ResizePet(DesktopRoam.CompactScale, 1);
        Require(scale.ScaleX == .35 && scale.ScaleY == .35, "The compact cat lost its size ratio");
        window.SetAppearance(rabbit);
        Require(scale.ScaleX == DesktopRoam.CompactScale, "Switching skins lost the current terrain scale");
        window.ResizePet(1, 1);
        Require(scale.ScaleX == 1 && scale.ScaleY == 1, "The rabbit inherited the cat's size");
        Require(pet.Appearance == rabbit, "Switching back did not restore the original appearance");
    }

    private static void CheckRoaming()
    {
        var bounds = new Rect(0, 0, 620, 480);
        var walker = new DesktopRoam();
        var dropped = new Point(164, 155);
        var target = new Point(340, 155);
        var cluster = new[] { new Rect(80, 84, 76, 56), new Rect(156, 84, 76, 73),
            new Rect(80, 168, 76, 56), new Rect(156, 168, 76, 73) };
        walker.Reset(0);
        Require(!walker.TrackPointer(dropped, target, bounds.Contains(target), 0.4), "Drag release kicked off a chase");
        var roaming = dropped;
        for (int frame = 0; frame < 90; frame++)
        {
            var next = walker.Step(roaming, bounds, frame / 30d, 1 / 30d, null, cluster);
            Require(bounds.Contains(next) && (next - roaming).Length <= 2.3, "Roaming sprinted after a drop");
            roaming = next;
        }
        Require((roaming - dropped).Length > 1, "Pet remained at the drop");
        Require(!walker.TrackPointer(dropped, new Point(540, 155), true, 1.0)
            && walker.TrackPointer(dropped, target, true, 1.15), "Nearby mouse movement failed to start pursuit");
        var chasing = dropped;
        for (int frame = 0; frame < 36; frame++)
            chasing = walker.Step(chasing, bounds, 1.15 + frame / 30d, 1 / 30d, target, cluster);
        Require(Math.Abs(chasing.X - 295) < 0.01 && chasing.Y == dropped.Y,
            "Pursuit failed to cross the area and stop short of the cursor");
        Require(!walker.TrackPointer(chasing, target, true, 3.5), "Pursuit did not expire after the mouse stopped");
        Require(DesktopRoam.ScaleFor(dropped, dropped, cluster) == DesktopRoam.CompactScale
            && DesktopRoam.ScaleFor(new Point(350, 155), new Point(352, 155), cluster) == 1,
            "Pet did not shrink near the icon cluster and restore its size after it");
        var beforeIcon = new Point(102, 150);
        var detour = DesktopRoam.WanderToward(beforeIcon, new Point(350, 150), bounds, 2,
            [new Rect(188, 128, 60, 44)]);
        Require(detour.X > beforeIcon.X && Math.Abs(detour.Y - beforeIcon.Y) > 0.8,
            "Pet did not detour around the isolated icon");
    }

    private static void CheckRoamTricks()
    {
        var tricks = new RoamTricks(new Random(1));
        Require(tricks.Update(0, true).Trick == RoamTrick.None
            && tricks.Update(3.5, true).Trick == RoamTrick.Hop
            && tricks.Update(4, true).Progress > 0
            && tricks.Update(6, true).Trick == RoamTrick.None,
            "Roaming did not start and finish the hopping action");
        Require(tricks.Update(14, true).Trick == RoamTrick.Dribble
            && tricks.Update(15, false).Trick == RoamTrick.None
            && tricks.Update(24, true).Trick == RoamTrick.Kick,
            "Roaming did not rotate ball actions or yield to user interaction");
    }

    private static void CheckDisplayCrossing()
    {
        var left = new Rect(-1920, 0, 1920, 1080);
        var right = new Rect(0, 0, 1920, 1080);
        var leftWalk = new Rect(-1855, 71, 1790, 877);
        var rightWalk = new Rect(65, 71, 1790, 877);
        var leftDisplay = new DesktopRoam.Display("left", left, leftWalk);
        var rightDisplay = new DesktopRoam.Display("right", right, rightWalk);
        DesktopRoam.Display[] displays = [leftDisplay, rightDisplay];
        foreach (int direction in new[] { 1, -1 })
        {
            var walker = new DesktopRoam();
            var position = new Point(-100 * direction, 400);
            var pointer = new Point(110 * direction, 400);
            Require(!walker.TrackPointer(position, new Point(-185 * direction, 400), true, 0)
                && walker.TrackPointer(position, pointer, true, 0.1), "Pointer lost across the seam");
            for (int tick = 0; tick < 55; tick++)
            {
                bool onLeft = position.X < 0;
                var crossing = onLeft != (pointer.X < 0)
                    ? DesktopRoam.FindCrossing(position, onLeft ? left : right, onLeft ? right : left,
                        onLeft ? leftWalk : rightWalk, onLeft ? rightWalk : leftWalk)
                    : null;
                var next = walker.Step(position, onLeft ? leftWalk : rightWalk,
                    tick / 30d, 1 / 30d, pointer, [], crossing);
                Require((next.X - position.X) * direction >= -0.001 && (next - position).Length <= 5.01,
                    "Pet jumped or walked backwards during a screen crossing");
                position = next;
            }
            Require(position.X * direction >= 64.9, "Pet stopped at the display seam");

            walker = new DesktopRoam(new Random(1));
            position = new Point(-100 * direction, 400);
            for (int tick = 0; tick < 160; tick++)
            {
                var active = position.X < 0 ? leftDisplay : rightDisplay;
                var next = walker.Step(position, active.Walk, tick / 30d, 1 / 30d, null, [],
                    currentDisplay: active, displays: displays);
                Require((next - position).Length <= 2.3, "Cross-display roaming teleported or sprinted");
                position = next;
            }
            Require(position.X * direction >= 65, "Roaming never reached the adjacent screen without a pointer");
        }

        var offset = new Rect(0, 380, 1920, 1080);
        var offsetWalk = new Rect(65, 451, 1790, 877);
        var start = new Point(-100, 320);
        var route = DesktopRoam.FindCrossing(start, left, offset, leftWalk, offsetWalk);
        Require(route is { } path && path.Aim(start).Y == 451 && path.Aim(path.Entrance) == path.Exit,
            "Offset displays did not route through the overlapping edge");
        Require(DesktopRoam.FindCrossing(start, left, new Rect(50, 0, 1920, 1080), leftWalk, rightWalk) is null,
            "Pet routed across a gap with no monitor");
    }

    private static void CheckT3Completion()
    {
        var clock = DateTimeOffset.Parse("2026-11-26T00:00:00Z");
        const string link = "https://app.t3.codes/threads/test-env/test-thread";
        var thread = new T3Completion.ThreadState("test-thread", "Test", link, "completed", "run1",
            clock.AddMinutes(-1), null, [], false);
        var tracker = new T3Completion.Tracker();
        Require(!tracker.Observe([thread], clock).Any(), "Historical T3 task emitted a notice");
        var running = thread with { Status = "running", LatestRunId = "run2" };
        Require(!tracker.Observe([running], clock.AddSeconds(1)).Any(), "Running T3 task emitted a notice");
        var pending = new JsonElement[1];
        Require(!tracker.Observe(
            [running with { Status = "completed", PendingBackgroundTasks = pending }], clock.AddSeconds(2)).Any(),
            "T3 task emitted before its background work finished");
        var finished = running with { Status = "completed" };
        var received = tracker.Observe([finished], clock.AddSeconds(3)).Single();
        Require(received is { Provider: T3Completion.Provider, Mood: Mood.Done, Link: link }
            && !tracker.Observe([finished], clock.AddSeconds(4)).Any(),
            "T3 completion did not emit once with its thread link");
        Require(T3Completion.ThreadLink(link) is { } webLink
            && T3Completion.DesktopThreadLink(webLink).AbsoluteUri == "t3code://threads/test-env/test-thread",
            "T3 desktop link changed the thread address");
        foreach (var invalid in new[] { link + "/extra", link + "?prompt=unexpected",
            "https://app.t3.codes/threads/test-env/", "https://app.t3.codes/threads/test-env/%2f",
            "https://example.com/threads/test-env/test-thread" })
            Require(T3Completion.ThreadLink(invalid) is null, "Invalid T3 thread link was accepted");
    }

    private static void CheckWellness(string directory)
    {
        var today = new DateOnly(2026, 11, 27);
        var schedule = new WellnessSchedule(WellnessSettings.Defaults, today);
        Require(schedule.Advance(TimeSpan.FromMinutes(44), today) is null, "Hydration appeared before 45 minutes");
        Require(schedule.Advance(WellnessReminders.ActiveElapsed(TimeSpan.FromHours(1), true, false), today) is null
            && WellnessReminders.ActiveElapsed(TimeSpan.FromSeconds(1), false, true) == TimeSpan.Zero
            && WellnessReminders.ActiveElapsed(TimeSpan.FromMinutes(5), true, true) == TimeSpan.Zero,
            "Inactivity, resumption, or suspension advanced the reminder clock");
        Require(schedule.Advance(TimeSpan.FromMinutes(1), today) == Habit.Water, "45-minute water reminder missing");
        schedule.Resolve(Habit.Water, HabitAction.Snooze, today);
        Require(schedule.Advance(TimeSpan.FromMinutes(9), today) is null
            && schedule.Advance(TimeSpan.FromMinutes(1), today) == Habit.Water, "Ten-minute snooze did not expire correctly");
        schedule.Resolve(Habit.Water, HabitAction.SkipToday, today);
        Require(schedule.Advance(TimeSpan.FromMinutes(5), today) == Habit.Move, "Water skip affected the independent move reminder");
        schedule.Resolve(Habit.Move, HabitAction.Complete, today);
        string file = Path.Combine(directory, "wellness-fixture.json");
        LocalState.Write(file, schedule.Snapshot());
        schedule = new WellnessSchedule(LocalState.Read<WellnessSettings>(file)!, today);
        Require(schedule.Advance(TimeSpan.FromMinutes(50), today) is null, "Skip or completed interval did not survive restart");
        Require(schedule.Advance(TimeSpan.FromMinutes(10), today) == Habit.Move, "Completed move interval did not restart");
        schedule.Configure(Habit.Move, false, 60);
        var nextDay = today.AddDays(1);
        Require(schedule.Advance(TimeSpan.FromMinutes(44), nextDay) is null
            && schedule.Advance(TimeSpan.FromMinutes(1), nextDay) == Habit.Water, "Daily skip did not reset on the next day");
        schedule.Resolve(Habit.Water, HabitAction.Complete, nextDay);
        schedule.Configure(Habit.Water, true, 2);
        Require(schedule.Advance(TimeSpan.FromMinutes(2), nextDay) == Habit.Water, "Updated reminder interval was ignored");
    }

    private static void CheckTaskInbox(string directory)
    {
        string file = Path.Combine(directory, $"inbox-fixture-{Guid.NewGuid():N}.json");
        var inbox = new TaskInbox(file);
        var now = DateTimeOffset.UtcNow;
        var approval = new Notice("Claude Code", "approval", Mood.Approval, "项目", 0, 0, 0, Tool: "Bash");
        var question = approval with { Session = "question", Mood = Mood.Question, Tool = "AskUserQuestion" };
        var done = approval with { Provider = T3Completion.Provider, Session = "done", Mood = Mood.Done,
            Link = "https://app.t3.codes/threads/test-env/done" };
        inbox.Observe(done, now);
        inbox.Observe(approval, now.AddSeconds(1));
        inbox.Observe(question, now.AddSeconds(2));
        inbox.Observe(FixtureNotice("Codex CLI", Mood.Done) with { Demo = true }, now.AddSeconds(3));
        inbox = new TaskInbox(file);
        Require(inbox.Entries.Select(row => row.Item).SequenceEqual([approval, question, done]),
            "Inbox lost records, included a demo, or put completed work ahead of pending prompts");
        inbox.Observe(approval with { Mood = Mood.PromptResolved, Tool = "Read" }, now.AddSeconds(4));
        Require(inbox.Entries.Length == 3, "An unrelated tool removed a pending inbox record");
        inbox.Observe(approval with { Mood = Mood.PromptResolved }, now.AddSeconds(5));
        inbox.Observe(question with { Mood = Mood.Done }, now.AddSeconds(6));
        inbox.Observe(done with { Mood = Mood.Ended }, now.AddSeconds(7));
        inbox = new TaskInbox(file);
        Require(inbox.Entries.Length == 2 && inbox.Entries.All(row => row.Item.Mood == Mood.Done)
            && inbox.Entries.Any(row => row.Item == done), "Inbox did not resolve pending entries or retain completed work");
    }

    private static async Task<bool> CheckNativeCrossing(PetWindow window)
    {
        var pair = System.Windows.Forms.Screen.AllScreens.OrderBy(screen => screen.Bounds.Left).ToArray();
        if (pair.Length != 2 || pair[0].Bounds.Right != pair[1].Bounds.Left) return false;
        int top = Math.Max(pair[0].WorkingArea.Top, pair[1].WorkingArea.Top);
        int bottom = Math.Min(pair[0].WorkingArea.Bottom, pair[1].WorkingArea.Bottom);
        if (bottom - top < 320) return false;

        var previous = window.ScreenAnchor;
        int seam = pair[0].Bounds.Right;
        var mouse = System.Windows.Forms.Cursor.Position;
        int y = Math.Abs(mouse.Y - (top + 144)) > 150 ? top + 144 : bottom - 144;
        try
        {
            foreach (int direction in new[] { 1, -1 })
            {
                double time = direction == 1 ? 1 : 5;
                window.PlaceAnchor(new Point(seam - 125 * direction, y), time);
                await System.Windows.Threading.Dispatcher.Yield();
                window.AdvanceMotion(new System.Drawing.Point(seam - 310 * direction, y), time + 0.9, 0);
                // Keep the pointer moving while the cat accelerates, turns or passes icons at half scale.
                for (int tick = 0; tick < 135 && (window.ScreenAnchor.X - seam) * direction < 20; tick++)
                {
                    int reach = 70 + (int)(12 * Math.Sin(tick * .31));
                    var target = new System.Drawing.Point(seam + reach * direction, y);
                    window.AdvanceMotion(target, time + 1.02 + tick / 30d, 1 / 30d);
                    await System.Windows.Threading.Dispatcher.Yield();
                }
                Require((window.ScreenAnchor.X - seam) * direction >= 20,
                    "The native window did not follow the replayed pointer across the physical display seam");
            }
            return true;
        }
        finally { window.PlaceAnchor(previous, 10); }
    }

    private static async Task CheckRelay()
    {
        using var stop = new CancellationTokenSource();
        string pipeName = Relay.Name + "-check-" + Guid.NewGuid().ToString("N");
        var received = System.Threading.Channels.Channel.CreateUnbounded<Notice>();
        var listener = Relay.Listen(item => received.Writer.TryWrite(item), pipeName, stop.Token);
        try
        {
            foreach (var (provider, hook, tool, mood) in new[]
            {
                ("Claude Code", "UserPromptSubmit", "", Mood.Interrupted),
                ("Claude Code", "PermissionRequest", "Bash", Mood.Approval),
                ("Claude Code", "PermissionRequest", "AskUserQuestion", Mood.Question),
                ("Claude Code", "PreToolUse", "AskUserQuestion", Mood.Question),
                ("Claude Code", "PostToolUse", "AskUserQuestion", Mood.PromptResolved),
                ("Claude Code", "Elicitation", "", Mood.Question),
                ("Claude Code", "ElicitationResult", "", Mood.PromptResolved),
                ("Codex CLI", "PermissionRequest", "apply_patch", Mood.Approval),
                ("Codex CLI", "Stop", "", Mood.Done),
                ("Codex CLI", "Interrupt", "", Mood.Interrupted),
            })
            {
                using var invalid = new MemoryStream(Encoding.UTF8.GetBytes("malformed"));
                Relay.FromHook(provider, invalid, pipeName);
                string body = System.Text.Json.JsonSerializer.Serialize(new
                    { session_id = "fixture", hook_event_name = hook, tool_name = tool, cwd = @"C:\projects\example" });
                await Task.Run(() =>
                {
                    using var payload = new MemoryStream(Encoding.UTF8.GetBytes(body));
                    Relay.FromHook(provider, payload, pipeName);
                });
                using var timeout = new CancellationTokenSource(2500);
                var item = await received.Reader.ReadAsync(timeout.Token);
                Require(item is { Session: "fixture", Project: "example", Demo: false }
                    && item.Mood == mood && item.Provider == provider, $"Incorrect relay mapping for {hook}");
            }
        }
        finally
        {
            stop.Cancel();
            await listener;
        }
    }

    private static async Task CheckReminderHold(string directory)
    {
        var window = new PetWindow(preview: true);
        window.Show();
        try
        {
            var pet = ((System.Windows.Controls.Canvas)window.Surface).Children.OfType<PetArt>().Single();
            window.SetAppearance(PetAppearances.Find("ginger-cat"));
            var work = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
            var cursor = System.Windows.Forms.Cursor.Position;
            window.PlaceAnchor(new Point(cursor.X < work.Left + work.Width / 2
                ? work.Right - work.Width / 4 : work.Left + work.Width / 4, work.Top + work.Height / 2), 0);
            double time = 0;
            void Step()
            {
                var target = window.PointToScreen(new Point(450 + 12 * Math.Sin(time * 9), 219));
                window.AdvanceMotion(new System.Drawing.Point((int)target.X, (int)target.Y), time += .033, .033);
            }
            for (int i = 0; i < 90 && !pet.Walking; i++) Step();
            Require(pet.Walking, "Test pet did not start walking");
            var position = window.ScreenAnchor;

            async Task<(ReminderPopup Popup, long Rendered)> Show(string title)
            {
                var rendered = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
                ReminderPopup? item = null;
                var view = new ReminderView("#FFC395", () => item?.Close());
                view.Category.Text = title;
                var popup = item = window.TryShowReminder(title, view, null)!;
                popup.Window.ContentRendered += (_, _) => rendered.TrySetResult(Stopwatch.GetTimestamp());
                popup.Tick(Stopwatch.GetTimestamp() + 60 * Stopwatch.Frequency);
                Require(!popup.IsClosed, "The deadline was armed before first paint");
                return (popup, await rendered.Task.WaitAsync(TimeSpan.FromSeconds(5)));
            }
            var first = await Show("First");
            Step();
            Require(!pet.Walking && pet.HoldingNotice && window.ScreenAnchor == position,
                "A moving pet did not stop for the reminder");
            var poses = new DrawingVisual();
            using (var dc = poses.RenderOpen())
            {
                for (int row = 0; row < PetAppearances.BuiltIn.Count; row++)
                {
                    var model = new PetArt { Appearance = PetAppearances.BuiltIn[row], HoldingNotice = true };
                    model.Measure(new Size(136, 122));
                    model.Arrange(new Rect(0, 0, 136, 122));
                    for (int i = 0; i < 32; i++)
                    {
                        model.Time = i / 18d;
                        model.InvalidateVisual();
                        model.UpdateLayout();
                        var image = new RenderTargetBitmap(272, 244, 192, 192, PixelFormats.Pbgra32);
                        image.Render(model);
                        dc.DrawImage(image, new Rect(i % 8 * 272, (row * 4 + i / 8) * 244, 272, 244));
                    }
                }
            }
            SaveBitmap(poses, 8 * 272, 8 * 244, Path.Combine(directory, "notice-poses.png"));
            await Task.Delay(1000);
            var second = await Show("Second");
            ReminderPopup? manual = null;
            var thirdView = new ReminderView("#FFC395", () => manual!.Close());
            thirdView.Category.Text = new string('测', 100);
            manual = window.TryShowReminder("Manual close", thirdView)!;
            manual.Window.UpdateLayout();
            var bounds = thirdView.CloseButton.TransformToAncestor(thirdView.Frame)
                .TransformBounds(new Rect(thirdView.CloseButton.RenderSize));
            Require(thirdView.CloseButton.IsVisible && bounds.Width >= 52 && bounds.Height >= 28
                && new Rect(thirdView.Frame.RenderSize).Contains(bounds), "Close button clipped or hidden");
            thirdView.CloseButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Require(manual.IsClosed && !first.Popup.IsClosed && !second.Popup.IsClosed, "Close dismissed the wrong reminder");
            foreach (var entry in new[] { first, second })
            {
                while (!entry.Popup.IsClosed)
                {
                    Step();
                    Require(window.ScreenAnchor == position && pet.HoldingNotice && !pet.Walking,
                        "The pet moved before the last popup closed");
                    long now = Stopwatch.GetTimestamp();
                    entry.Popup.Tick(now);
                    double seconds = Stopwatch.GetElapsedTime(entry.Rendered, now).TotalSeconds;
                    Require(!entry.Popup.IsClosed || seconds >= 9.99, "A rendered reminder expired early");
                    Require(seconds < 15, "A rendered reminder failed to expire");
                    await Task.Delay(35);
                }
            }
            for (int i = 0; i < 240 && !pet.Walking; i++) Step();
            Require(!pet.HoldingNotice && pet.Walking, $"Pet failed to resume after the last popup (hold={pet.HoldingNotice}, hover={pet.IsMouseOver}, play={pet.Activity}, trick={pet.RoamPose.Trick})");
        }
        finally { window.Close(); }
    }

    private static void CheckWindowLayouts(PetWindow window)
    {
        var workArea = new Rect(-1200, 26, 1200, 516);
        var sizes = new[] { 138, 107, 145, 117, 102 }.Select(height => new Size(328, height)).ToArray();
        var pet = new Rect(-770, 236, 96, 85);
        Require(ReminderStack.TryLayout(workArea, pet, sizes, out var slots) && slots.Length == ReminderStack.Capacity
            && slots.All(workArea.Contains) && slots[0].Left != slots[^1].Left
            && slots.Select((slot, index) => slots.Skip(index + 1).All(other => !slot.IntersectsWith(other))).All(clear => clear),
            "Reminder stack overlapped or escaped a short secondary display");
        Require(!ReminderStack.TryLayout(new Rect(0, 0, 350, 250), pet, sizes, out _),
            "Reminder stack accepted more cards than fit");
        foreach (var edge in new[] { new Rect(-1198, 28, 96, 85), new Rect(-99, 455, 96, 85), pet })
        {
            Require(ReminderStack.TryLayout(workArea, edge, [sizes[0]], out var single)
                && workArea.Contains(single[0]) && !single[0].IntersectsWith(edge)
                && Math.Min(Math.Abs(single[0].Right - edge.Left), Math.Abs(single[0].Left - edge.Right)) <= 9,
                "A reminder did not stay beside the pet at the screen edge");
        }
        Require(ReminderStack.TryLayout(new Rect(0, 0, 400, 800), new Rect(142, 340, 96, 85),
            [sizes[0]], out var vertical) && vertical[0].Bottom <= 340, "Narrow screen did not use the space above the pet");
        var original = window.ScreenAnchor;
        using (var stack = new ReminderStack(window))
        {
            ReminderPopup? firstPopup = null;
            try
            {
                foreach (var screen in System.Windows.Forms.Screen.AllScreens)
                {
                    var area = screen.WorkingArea;
                    var cursor = System.Windows.Forms.Cursor.Position;
                    int quarter = cursor.X < area.Left + area.Width / 2 ? 3 : 1;
                    var anchor = new Point(area.Left + area.Width * quarter / 4, area.Top + area.Height / 2);
                    window.PlaceAnchor(anchor, 0);
                    stack.Tick(Stopwatch.GetTimestamp());
                    if (firstPopup is not null)
                        Require(window.ReminderWorkArea().Contains(new Rect(firstPopup.Window.Left, firstPopup.Window.Top,
                            firstPopup.Size.Width, firstPopup.Size.Height)), "An existing reminder stayed on the old monitor");
                    ReminderPopup? item = null;
                    var popup = item = stack.TryShow("Follow test", new ReminderView("#FFC395", () => item?.Close()), null);
                    Require(popup != null, "The reminder did not open");
                    firstPopup ??= popup;
                    var previousTop = popup!.Window.Top;
                    window.PlaceAnchor(anchor + new Vector(0, 44), 0);
                    stack.Tick(Stopwatch.GetTimestamp());
                    Require(popup.Window.Top > previousTop + 5, "Open reminder did not move with the pet");
                    // Keep earlier cards open while crossing to the next monitor.
                    Require(window.ReminderWorkArea().Contains(new Rect(popup.Window.Left, popup.Window.Top,
                        popup.Size.Width, popup.Size.Height)), "Reminder escaped the pet's monitor");
                }
            }
            finally { window.PlaceAnchor(original, 0); }
        }
        var wide = new Rect(0, 0, 1366, 720);
        var first = new Rect(PetTheme.PanelPosition(wide, new Size(555, 530), []), new Size(555, 530));
        var second = new Rect(PetTheme.PanelPosition(wide, new Size(514, 490), [first]), new Size(514, 490));
        Require(wide.Contains(first) && wide.Contains(second) && !first.IntersectsWith(second),
            "Two panels that fit beside each other were stacked");
    }

    private static Notice FixtureNotice(string provider, Mood mood) =>
        new(provider, "self-test", mood, "测试工作区", 0, 0, 0);

    private static void SavePreview(PetWindow window, string path)
    {
        const int width = 1172;
        const int height = 396;
        var composed = new DrawingVisual();
        using (var dc = composed.RenderOpen())
        {
            dc.DrawRectangle(PetWindow.ColorBrush("#191A2C"), null, new Rect(0, 0, width, height));
            PreviewText(dc, "巡巡", 27, "#FFF4D9", 28, 19);
            PreviewText(dc, "AI 桌宠  /  Windows 原型", 14, "#C3BFDA", 99, 30);
            var moods = new[] { Mood.Approval, Mood.Question, Mood.Done };
            var names = new[] { "审批提醒", "提问提醒", "完成提醒" };
            for (int i = 0; i < moods.Length; i++)
            {
                double x = 20 + i * 382;
                dc.DrawRoundedRectangle(PetWindow.ColorBrush("#30304B"), null,
                    new Rect(x, 72, 368, 304), 20, 20);
                PreviewText(dc, names[i], 13, "#E1DDF3", x + 17, 87);
                if (i > 0) window.Receive(FixtureNotice("Claude Code", Mood.Interrupted));
                window.Receive(FixtureNotice(i == 0 ? "Claude Code" : "Codex CLI", moods[i]));
                window.PreviewPose(0.34 + i * 0.11);
                window.Surface.UpdateLayout();
                var frame = new RenderTargetBitmap(364, 268, 96, 96, PixelFormats.Pbgra32);
                frame.Render(window.Surface);
                dc.DrawImage(frame, new Rect(x + 2, 113, 364, 268));
            }
        }
        SaveBitmap(composed, width, height, path);
    }

    private static void SavePlayPreview(PetWindow window, string path, bool includeReminderPoses = false)
    {
        const int width = 1040;
        int height = includeReminderPoses ? 974 : 748;
        const int columns = 5;
        var composed = new DrawingVisual();
        using (var dc = composed.RenderOpen())
        {
            dc.DrawRectangle(PetWindow.ColorBrush("#191A2C"), null, new Rect(0, 0, width, height));
            PreviewText(dc, includeReminderPoses ? "和橘猫玩" : "和巡巡玩", 24, "#FFF4D9", 24, 16);
            PreviewText(dc, "点击摸头，轻轻来回挠痒，停一会儿可以击掌", 13, "#C3BFDA", 149, 25);
            var actions = new[]
            {
                (Play.Pat, 0.37, PointerPose.None, default(RoamPose), false, "抚摸"),
                (Play.Feed, 0.20, PointerPose.None, default(RoamPose), false, "喂胡萝卜"),
                (Play.Fetch, 0.97, PointerPose.None, default(RoamPose), false, "抛球"),
                (Play.Dance, 0.15, PointerPose.None, default(RoamPose), false, "跳舞"),
                (Play.Nap, 0.92, PointerPose.None, default(RoamPose), false, "小睡"),
                (Play.None, 0.0, PointerPose.Sniff, default(RoamPose), false, "凑近闻闻"),
                (Play.Rub, 0.56, PointerPose.None, default(RoamPose), false, "挠痒"),
                (Play.None, 0.0, PointerPose.Paw, default(RoamPose), false, "邀请击掌"),
                (Play.HighFive, 0.53, PointerPose.None, default(RoamPose), false, "击掌"),
                (Play.None, 0.0, PointerPose.None, default(RoamPose), true, "拖动挣扎"),
                (Play.None, 0.0, PointerPose.None, new RoamPose(RoamTrick.Hop, 0.16), false, "小跳"),
                (Play.None, 0.0, PointerPose.None, new RoamPose(RoamTrick.Dribble, 0.125), false, "拍球运球"),
                (Play.None, 0.0, PointerPose.None, new RoamPose(RoamTrick.Kick, 0.48), false, "踢球")
            };
            if (includeReminderPoses)
                actions = [(Play.None, 0, PointerPose.None, default(RoamPose), false, "待机"),
                    .. actions.Where(action => action.Item4.Trick != RoamTrick.Hop && action.Item1 != Play.Dance),
                    (Play.Wake, 0.34, PointerPose.None, default(RoamPose), false, "睡醒"),
                    (Play.Drink, 0.9, PointerPose.None, default(RoamPose), false, "喝水"),
                    (Play.Stretch, 0.9, PointerPose.None, default(RoamPose), false, "伸懒腰"),
                    (Play.Newspaper, 0.9, PointerPose.None, default(RoamPose), false, "送简报"),
                    (Play.Umbrella, 1.2, PointerPose.None, default(RoamPose), false, "撑伞")];
            for (var i = 0; i < actions.Length; i++)
            {
                var (activity, time, pointer, performance, grabbed, label) = actions[i];
                if (includeReminderPoses)
                    (time, label) = activity switch
                    {
                        Play.Feed => (.95, "吃零食"),
                        Play.Fetch => (.98, "扑球"),
                        Play.Stretch => (1.42, "伸懒腰"),
                        Play.Umbrella => (2.03, "躲到伞下"),
                        _ when performance.Trick == RoamTrick.Dribble => (time, "拨球"),
                        _ when performance.Trick == RoamTrick.Kick => (time, "挥爪踢球"),
                        _ => (time, label)
                    };
                double x = 20 + i % columns * 202;
                double y = i / columns * 226;
                dc.DrawRoundedRectangle(PetWindow.ColorBrush("#30304B"), null,
                    new Rect(x, y + 62, 192, 214), 18, 18);
                PreviewText(dc, label, 13, "#E1DDF3", x + 13, y + 74);
                window.StartPlay(activity);
                window.PreviewPose(0.7, time, pointer, performance, grabbed);
                window.Surface.UpdateLayout();
                var frame = new RenderTargetBitmap(364, 302, 96, 96, PixelFormats.Pbgra32);
                frame.Render(window.Surface);
                var crop = new CroppedBitmap(frame, new Int32Rect(191, 119, 173, 181));
                dc.DrawImage(crop, new Rect(x + 10, y + 88, 172, 180));
            }
        }
        // Restore the idle pose so preview generation does not affect later checks.
        window.StartPlay(Play.None);
        window.PreviewPose(0);
        SaveBitmap(composed, width, height, path);
    }

    private static void SaveBitmap(DrawingVisual composed, int width, int height, string path)
    {
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(composed);
        using var file = File.Create(path);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        encoder.Save(file);
    }

    private static void PreviewText(DrawingContext context, string text, double size, string color, double x, double y)
    {
        var type = new Typeface("Microsoft YaHei UI");
        var formatted = new FormattedText(text, System.Globalization.CultureInfo.GetCultureInfo("zh-CN"),
            FlowDirection.LeftToRight, type, size, PetWindow.ColorBrush(color), 1);
        context.DrawText(formatted, new Point(x, y));
    }

    private static void Require(bool expected, string message)
    {
        if (!expected) throw new InvalidOperationException(message);
    }
}
