using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace XunXun;

sealed class DailyBriefing : IDisposable
{
    private readonly PetWindow pet;
    private readonly TaskInbox inbox;
    private readonly Func<bool> canShow;
    private readonly Action openInbox;
    private readonly BriefingClient client;
    private readonly string optionsFile;
    private readonly string stateFile;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly CancellationTokenSource lifetime = new();
    private CancellationTokenSource? request;
    private BriefingOptions options;
    private BriefingState state;
    private Window? viewer;
    private StackPanel? sections;
    private Button? refreshButton;
    private TextBlock? status;
    private readonly List<ReminderPopup> popups = [];
    private Window? editor;
    private bool disposed;
    private bool newsBatchReady;

    public DailyBriefing(PetWindow pet, TaskInbox inbox, Func<bool> canShow, Action openInbox,
        BriefingClient? client = null, string? storageDirectory = null)
    {
        this.pet = pet;
        this.inbox = inbox;
        this.canShow = canShow;
        this.openInbox = openInbox;
        this.client = client ?? new BriefingClient();
        string folder = storageDirectory ?? HookRegistration.AppDataDirectory;
        optionsFile = Path.Combine(folder, "briefing-options.json");
        stateFile = Path.Combine(folder, "briefing-cache.json");
        options = (LocalState.Read<BriefingOptions>(optionsFile) ?? new()).Normalize();
        state = LocalState.Read<BriefingState>(stateFile) ?? new();
        timer.Tick += (_, _) =>
        {
            if (options.Enabled || options.Recap || options.HasWeather)
                Tick(DateTimeOffset.Now, DesktopActivity.IsActive());
        };
        timer.Start();
    }

    internal void Tick(DateTimeOffset now, bool active)
    {
        if (disposed) return;
        if (!active || !canShow())
        {
            SuspendPopup();
            return;
        }
        if (!pet.HasReminderSpace) return;

        var day = BriefingSchedule.Day(now);
        if (BriefingSchedule.IsDue(options.Recap, options.RecapTime, state.RecapDay, now))
        {
            var recap = TaskRecap.From(inbox.Entries, now);
            if (recap.HasWork && !Announce("今日任务小结", recap.Copy, "打开任务收件箱", openInbox, "#8FE5CD"))
                return;
            state = state with { RecapDay = day };
            SaveState();
        }

        if (request is not null || !pet.HasReminderSpace) return;
        if (BriefingSchedule.IsDue(options.HasWeather, BriefingSchedule.WeatherTime, state.WeatherDay, now))
        {
            if (state.WeatherFetchDay != day)
            {
                _ = Refresh(now, [BriefingSource.Weather], updated => updated with { WeatherFetchDay = day });
                return;
            }
            var weather = BriefingSchedule.BuildWeather(options, state, now);
            if (weather is not null && !Announce("出门天气", weather.Copy, "查看天气", Show, "#92D4FF",
                weather.Rain ? Play.Umbrella : Play.None)) return;
            state = state with { WeatherDay = day };
            SaveState();
        }

        if (!pet.HasReminderSpace) return;
        bool digestDue = BriefingSchedule.IsDue(options.Enabled, options.Time, state.ShownDay, now);
        bool newsDue = BriefingSchedule.IsDue(options.Enabled && options.News, options.Time, state.NewsDay, now);
        bool retryNews = newsDue && (state.NextNewsTry is null || now >= state.NextNewsTry);
        if (!digestDue && !(newsDue && (newsBatchReady || retryNews))) return;
        var sources = options.DigestSources().ToArray();
        if (sources.Length == 0) return;
        if (digestDue && state.FetchDay != day)
        {
            _ = Refresh(now, sources, updated => updated with { FetchDay = day });
            return;
        }
        if (retryNews && !newsBatchReady)
        {
            _ = Refresh(now, sources.Where(BriefingClient.IsNews).ToArray());
            return;
        }
        var note = BriefingSchedule.Build(options, state, now, digestDue, newsDue);
        if (note.Copy.Length > 0 && !Announce(digestDue ? "每日简报" : "中文 AI 资讯", note.Copy, "查看简报", Show,
            "#C5B6FF", Play.Newspaper, note.Lead)) return;
        state = state with
        {
            ShownDay = day, Seen = note.Seen, NewsDay = note.Lead.HasValue ? day : state.NewsDay,
            NextNewsTry = newsDue && !note.Lead.HasValue ? now.AddMinutes(30) : null
        };
        newsBatchReady = false;
        SaveState();
    }

    internal Task Refresh(DateTimeOffset now) => Refresh(now, options.Sources().ToArray());

    private async Task Refresh(DateTimeOffset now, BriefingSource[] sources,
        Func<BriefingState, BriefingState>? markFetched = null)
    {
        if (disposed || request is not null || sources.Length == 0) return;
        var current = options;
        using var next = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        request = next;
        Render();
        try
        {
            var results = await Task.WhenAll(sources.Select(source => client.Fetch(source, current, now, next.Token)));
            if (next.IsCancellationRequested || disposed) return;
            state = state.WithResults(results);
            if (sources.Any(BriefingClient.IsNews)) newsBatchReady = true;
            if (markFetched is not null) state = markFetched(state);
            SaveState();
        }
        catch (OperationCanceledException) when (next.IsCancellationRequested) { }
        finally
        {
            request = null;
            if (!disposed) Render();
        }
    }

    public void Show()
    {
        if (viewer is { IsVisible: true })
        {
            viewer.Activate();
            return;
        }
        var body = new StackPanel();
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        var configure = PetWindow.Action("订阅设置", false);
        configure.Click += (_, _) => Configure();
        actions.Children.Add(configure);
        refreshButton = PetWindow.Action("刷新", false);
        refreshButton.Margin = new Thickness(8, 0, 0, 0);
        refreshButton.Click += async (_, _) => await Refresh(DateTimeOffset.Now);
        actions.Children.Add(refreshButton);
        body.Children.Add(actions);
        status = PetWindow.Label("", 12, "#BCBAD3");
        status.TextWrapping = TextWrapping.Wrap;
        status.Margin = new Thickness(0, 0, 0, 8);
        body.Children.Add(status);
        sections = new StackPanel();
        body.Children.Add(new ScrollViewer { Content = sections, MaxHeight = 405,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var close = PetWindow.Action("关闭", true);
        var dialog = PetTheme.CreateWindow(pet, "巡巡 · 每日简报", "每日简报", null, body, close, width: 555, accent: "#C5B6FF");
        viewer = dialog;
        close.Click += (_, _) => dialog.Close();
        dialog.Closed += (_, _) => { viewer = null; sections = null; status = null; refreshButton = null; };
        Render();
        dialog.Show();
    }

    private void Configure()
    {
        if (viewer is null) return;
        if (editor is { IsVisible: true }) { editor.Activate(); return; }
        editor = BriefingSettingsWindow.Open(viewer, options, client, lifetime.Token, SaveOptions);
        editor.Closed += (_, _) => editor = null;
    }

    private void SaveOptions(BriefingOptions updated)
    {
        if (updated == options) return;
        bool changedWeather = options.HasWeather != updated.HasWeather
            || options.Key(BriefingSource.Weather) != updated.Key(BriefingSource.Weather);
        bool changedDigest = !options.DigestSources().Select(options.Key)
            .SequenceEqual(updated.DigestSources().Select(updated.Key));
        bool changedFilter = updated.Keywords != options.Keywords;
        options = updated;
        LocalState.Write(optionsFile, options);
        if (changedWeather || changedDigest || changedFilter)
        {
            request?.Cancel();
            if (changedWeather) state = state with { WeatherFetchDay = null };
            if (changedDigest) state = state with { FetchDay = null };
            if (changedDigest || changedFilter)
            {
                state = state with { NextNewsTry = null };
                newsBatchReady = false;
            }
            SaveState();
        }
        Render();
    }

    private void Render()
    {
        if (sections is null || status is null || refreshButton is null) return;
        var sources = options.Sources().ToArray();
        refreshButton.IsEnabled = request is null && sources.Length > 0;
        var schedules = new List<string>();
        if (options.HasWeather) schedules.Add($"天气提醒 {BriefingSchedule.WeatherTime}");
        if (options.Enabled && options.DigestSources().Any()) schedules.Add($"简报 {options.Time}");
        status.Text = request is not null ? "正在更新订阅…"
            : sources.Length == 0 ? "可在订阅设置中选择栏目。"
            : schedules.Count > 0 ? string.Join("  ·  ", schedules) : "可手动刷新";
        sections.Children.Clear();

        if (options.Weather)
        {
            var weather = Section("出门天气");
            if (options.City is null) Message(weather, "请在订阅设置中选择城市。");
            else AddSource(weather, BriefingSource.Weather);
        }
        if (options.Releases)
        {
            var releases = Section("工具正式版");
            AddSource(releases, BriefingSource.Claude);
            AddSource(releases, BriefingSource.Codex);
        }
        if (options.Github)
        {
            var repositories = Section($"GitHub · {options.Topic}");
            Message(repositories, "近 7 个 UTC 日新建，按累计星标排序 · 最多 3 个");
            AddSource(repositories, BriefingSource.Github);
        }
        if (!options.News) return;

        var news = Section("中文 AI 资讯");
        var feeds = sources.Where(BriefingClient.IsNews).ToArray();
        var snapshots = feeds.Select(source => state.Find(options, source)).OfType<BriefingSnapshot>().ToArray();
        var now = DateTimeOffset.Now;
        var articles = BriefingSchedule.News(snapshots, options.Keywords, now);
        if (snapshots.Length > 0)
            Message(news, $"最近抓取 {snapshots.Max(source => source.FetchedAt).ToLocalTime():MM-dd HH:mm}");
        foreach (var article in articles)
            Item(news, article.Source, article.Item, $"{BriefingClient.SourceName(article.Source)}  ·  {article.Item.Published:MM-dd}");
        foreach (var source in feeds)
        {
            if (state.Failure(options, source) is not { } failure) continue;
            var cache = state.Find(options, source);
            Message(news, $"{BriefingClient.SourceName(source)} · {failure.Message}" + (cache is null ? ""
                : $" · 缓存 {cache.FetchedAt.ToLocalTime():MM-dd HH:mm}"));
        }
        if (articles.Length == 0)
            Message(news, snapshots.Length == 0 ? "点击刷新，获取中文资讯。" : string.IsNullOrWhiteSpace(options.Keywords)
                ? "近 7 天暂无中文资讯。" : $"近 7 天没有匹配「{options.Keywords}」的中文资讯，可在订阅设置调整关键词。");
    }

    private StackPanel Section(string title)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        var heading = PetWindow.Label(title, 15, "#CFC0FF", true);
        heading.Margin = new Thickness(0, 0, 0, 4);
        panel.Children.Add(heading);
        sections!.Children.Add(panel);
        return panel;
    }

    private void AddSource(StackPanel section, BriefingSource source)
    {
        var cache = state.Find(options, source);
        var failure = state.Failure(options, source);
        string name = BriefingClient.SourceName(source);
        if (cache is null)
        {
            Message(section, $"{name} · {failure?.Message ?? "等待读取"}");
            return;
        }
        string heading = failure is null ? "更新" : $"{failure.Message}，显示缓存";
        Message(section, $"{name} · {heading} {cache.FetchedAt.ToLocalTime():MM-dd HH:mm}");
        var items = BriefingSchedule.Rows(cache).ToArray();
        foreach (var row in items) Item(section, row.Source, row.Item, null);
        if (items.Length == 0) Message(section, "暂无条目");
    }

    private void Item(StackPanel section, BriefingSource source, BriefingItem item, string? meta)
    {
        var body = new StackPanel();
        var title = PetWindow.Label(item.Title, 13, "#F1F0FF", true);
        title.TextWrapping = TextWrapping.Wrap;
        body.Children.Add(title);
        if (meta is not null) Message(body, meta);
        if (item.Detail.Length > 0) Message(body, item.Detail);
        var error = PetWindow.Label("", 11, "#FFC185");
        error.Visibility = Visibility.Collapsed;
        body.Children.Add(error);
        var open = PetWindow.Action(source == BriefingSource.Weather ? "来源 ↗" : "打开 ↗", false);
        open.VerticalAlignment = VerticalAlignment.Center;
        open.Margin = new Thickness(8, 0, 0, 0);
        open.Click += (_, _) =>
        {
            if (!OpenSource(source, item.Url)) { error.Text = "无法打开来源"; error.Visibility = Visibility.Visible; }
        };
        var layout = new DockPanel();
        DockPanel.SetDock(open, Dock.Right);
        layout.Children.Add(open);
        layout.Children.Add(body);
        section.Children.Add(PetTheme.Tile(layout));
    }

    private static void Message(Panel parent, string text)
    {
        var label = PetWindow.Label(text, 11, "#CBC9E0");
        label.TextWrapping = TextWrapping.Wrap;
        label.Margin = new Thickness(0, 3, 0, 2);
        parent.Children.Add(label);
    }

    private static bool OpenSource(BriefingSource source, string url)
    {
        if (!BriefingClient.CanOpen(source, url)) return false;
        try
        {
            using var process = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            return true;
        }
        catch (Win32Exception) { return false; }
    }

    private bool Announce(string title, string copy, string action, Action open, string accent, Play animation = Play.None,
        BriefingRow? article = null)
    {
        ReminderPopup? popup = null;
        var view = new ReminderView(accent, () => popup?.Close(), wrap: true);
        view.Category.Text = title == "出门天气" ? "天气提醒" : title;
        int lineBreak = title == "出门天气" ? copy.IndexOf('\n') : -1;
        view.Heading.Text = lineBreak >= 0 ? copy[..lineBreak] : title;
        view.Detail.Text = lineBreak >= 0 ? copy[(lineBreak + 1)..] : copy;
        var go = PetWindow.Action(action, true);
        go.Click += (_, _) => { popup?.Close(); open(); };
        view.Actions.Children.Add(go);
        if (article is { } lead)
        {
            var read = PetWindow.Action("读这篇原文", false);
            read.Margin = new Thickness(6, 0, 0, 0);
            read.Click += (_, _) =>
            {
                if (OpenSource(lead.Source, lead.Item.Url)) popup?.Close();
                else view.Detail.Text = "无法打开来源，可在简报中重试。";
            };
            view.Actions.Children.Add(read);
        }
        popup = pet.TryShowReminder(title + "提醒", view);
        if (popup is null) return false;
        popups.Add(popup);
        popup.Window.Closed += (_, _) => popups.Remove(popup);
        if (animation != Play.None) pet.PlayReminder(animation);
        return true;
    }

    public void SuspendPopup()
    {
        foreach (var popup in popups.ToArray()) popup.Close();
    }

    private void SaveState() => LocalState.Write(stateFile, state);

    public void Dispose()
    {
        disposed = true;
        timer.Stop();
        lifetime.Cancel();
        lifetime.Dispose();
    }
}
