using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;

namespace XunXun;

static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args is ["--claude-hook-command"])
        {
            using var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false));
            output.WriteLine(HookRegistration.ManualClaudeCommand(Environment.ProcessPath!));
            return 0;
        }
        if (args is ["--hook", "claude" or "codex"])
        {
            Relay.FromHook(args[1] == "claude" ? "Claude Code" : "Codex CLI", Console.OpenStandardInput());
            return 0;
        }

        if (args is ["--self-test", var directory])
            return SelfTest.Run(directory);

        using var single = new Mutex(true, @"Local\" + Relay.Name, out bool first);
        if (!first) return 0;
        using var shutdown = new CancellationTokenSource();
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var window = new PetWindow();
        _ = Relay.Listen(item => window.Dispatcher.InvokeAsync(() => window.Receive(item)), Relay.Name, shutdown.Token);
        _ = T3Completion.Watch(item => window.Dispatcher.InvokeAsync(() => window.Receive(item)), shutdown.Token);
        app.Exit += (_, _) => shutdown.Cancel();
        window.Show();
        if (Array.IndexOf(args, "--demo") >= 0) window.StartDemo();
        window.Dispatcher.InvokeAsync(() => HookRegistration.Offer(window),
            System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        return app.Run();
    }
}
