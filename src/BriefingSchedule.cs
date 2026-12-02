using System;
using System.Collections.Generic;
using System.Linq;

namespace XunXun;

sealed record BriefingFailure(BriefingSource Source, string Key, string Message);

sealed record BriefingState(DateOnly? FetchDay = null, DateOnly? ShownDay = null, DateOnly? RecapDay = null,
    BriefingSnapshot[]? Cache = null, BriefingFailure[]? Failures = null, string[]? Seen = null,
    DateOnly? WeatherFetchDay = null, DateOnly? WeatherDay = null,
    DateOnly? NewsDay = null, DateTimeOffset? NextNewsTry = null)
{
    public BriefingSnapshot? Find(BriefingOptions options, BriefingSource source) =>
        (Cache ?? []).FirstOrDefault(row => row?.Source == source && row.Key == options.Key(source)
            && row.Items is not null);

    public BriefingFailure? Failure(BriefingOptions options, BriefingSource source) =>
        (Failures ?? []).FirstOrDefault(row => row?.Source == source && row.Key == options.Key(source));

    public BriefingState WithResults(IEnumerable<BriefingResult> results)
    {
        var cache = (Cache ?? []).Where(row => row is not null && row.Items is not null)
            .DistinctBy(row => row.Source).ToDictionary(row => row.Source);
        var failures = (Failures ?? []).Where(row => row is not null)
            .DistinctBy(row => row.Source).ToDictionary(row => row.Source);
        foreach (var result in results)
        {
            if (result.Snapshot is { } snapshot)
            {
                cache[result.Source] = snapshot;
                failures.Remove(result.Source);
            }
            else failures[result.Source] = new(result.Source, result.Key, result.Error ?? "来源暂不可用");
        }
        return this with { Cache = cache.Values.ToArray(), Failures = failures.Values.ToArray() };
    }
}

readonly record struct BriefingRow(BriefingSource Source, BriefingItem Item);

sealed record BriefingNotice(string Copy, string[] Seen, BriefingRow? Lead);

readonly record struct WeatherHour(int Hour, double? Temperature, int? RainChance, bool Rain);

sealed record WeatherForecast(DateOnly Date, int UtcOffsetSeconds, WeatherHour[] Hours)
{
    public const int FirstHour = 12;

    public WeatherHour[] Remaining(DateTimeOffset now)
    {
        var cityTime = now.UtcDateTime.AddSeconds(UtcOffsetSeconds);
        return DateOnly.FromDateTime(cityTime) == Date
            ? (Hours ?? []).Where(hour => hour.Hour >= Math.Max(FirstHour, cityTime.Hour)).ToArray()
            : [];
    }
}

sealed record WeatherNotice(string Copy, bool Rain);

static class BriefingSchedule
{
    public const string WeatherTime = "11:50";
    private static readonly char[] KeywordSeparators = [',', '，', ';', '；', '、'];

    public static DateOnly Day(DateTimeOffset now) => DateOnly.FromDateTime(now.LocalDateTime);

    public static bool IsDue(bool enabled, string time, DateOnly? shownDay, DateTimeOffset now) =>
        enabled && shownDay != Day(now) && BriefingOptions.TryTime(time, out var scheduled)
        && TimeOnly.FromDateTime(now.LocalDateTime) >= scheduled;

    public static WeatherNotice? BuildWeather(BriefingOptions options, BriefingState state, DateTimeOffset now)
    {
        if (!options.HasWeather || state.Failure(options, BriefingSource.Weather) is not null
            || state.Find(options, BriefingSource.Weather) is not { } snapshot || Day(snapshot.FetchedAt) != Day(now)) return null;

        var weather = Rows(snapshot).FirstOrDefault().Item;
        if (weather?.Forecast is not { } forecast) return null;
        var hours = forecast.Remaining(now);
        int? chance = hours.Max(hour => hour.RainChance);
        double? low = hours.Min(hour => hour.Temperature);
        double? high = hours.Max(hour => hour.Temperature);
        bool rain = chance >= 50 || hours.Any(hour => hour.Rain);
        var tips = new List<string>();
        if (rain) tips.Add(chance >= 50 ? $"最高降水概率 {chance}%，出门记得带伞。" : "预报有雨，出门记得带伞。");
        if (low <= 15) tips.Add($"预计最低 {low:0.#} °C，出门带件外套。");
        if (high >= 35) tips.Add($"预计最高 {high:0.#} °C，高温时注意防晒和补水。");
        return tips.Count == 0 ? null : new($"{weather.Title} · 今天余下时段\n{string.Join("\n", tips)}", rain);
    }

    public static BriefingRow[] News(IEnumerable<BriefingSnapshot> sources, string keywords, DateTimeOffset now,
        IReadOnlySet<string>? seen = null)
    {
        var words = keywords.Split(KeywordSeparators, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var rows = sources.Where(source => BriefingClient.IsNews(source.Source))
            .SelectMany(source => Rows(source))
            .Where(row => row.Item.Published is { } date && date >= now.AddDays(-7) && date <= now.AddMinutes(10)
                && seen?.Contains(row.Item.Id) != true);
        if (words.Length > 0)
            rows = rows.Where(row => words.Any(word =>
                row.Item.Title.Contains(word, StringComparison.OrdinalIgnoreCase)
                || row.Item.Detail.Contains(word, StringComparison.OrdinalIgnoreCase)));
        return rows.OrderByDescending(row => row.Item.Published)
            .DistinctBy(row => row.Item.Id).Take(3).ToArray();
    }

    public static IEnumerable<BriefingRow> Rows(BriefingSnapshot source) =>
        source.Items.Where(item => item is { Id.Length: > 0, Title.Length: > 0, Detail: not null }
            && BriefingClient.CanOpen(source.Source, item.Url))
            .Select(item => new BriefingRow(source.Source, item));

    public static BriefingNotice Build(BriefingOptions options, BriefingState state, DateTimeOffset now,
        bool includeDigest = true, bool includeNews = true)
    {
        var known = (state.Seen ?? []).Where(id => !string.IsNullOrWhiteSpace(id)).ToArray();
        var seen = new HashSet<string>(known, StringComparer.Ordinal);
        var snapshots = options.DigestSources().Where(source => BriefingClient.IsNews(source) ? includeNews : includeDigest)
            .Where(source => state.Failure(options, source) is null)
            .Select(source => state.Find(options, source))
            .OfType<BriefingSnapshot>().Where(source => Day(source.FetchedAt) == Day(now)).ToArray();
        var items = snapshots.SelectMany(Rows).ToArray();
        var releases = items.Where(row => row.Source is BriefingSource.Claude or BriefingSource.Codex).ToArray();
        int updates = releases.Count(row => !seen.Contains(row.Item.Id) && known.Any(id =>
            id.StartsWith($"release/{row.Source}/", StringComparison.Ordinal)));
        var repos = items.Where(row => row.Source == BriefingSource.Github && !seen.Contains(row.Item.Id)).ToArray();
        var news = News(snapshots, options.Keywords, now, seen);
        var summary = new List<string>();
        if (updates > 0) summary.Add($"{updates} 个工具有新正式版");
        if (repos.Length > 0) summary.Add($"{repos.Length} 个新项目");
        if (news.Length > 0) summary.Add($"{news.Length} 条中文 AI 资讯");
        string[] latest = releases.Concat(repos).Concat(news).Select(row => row.Item.Id).Concat(known)
            .Distinct(StringComparer.Ordinal).Take(300).ToArray();
        string copy = string.Join("  ·  ", summary);
        if (news.Length > 0) copy += $"\n{news[0].Item.Title}";
        return new(copy, latest, news.Length > 0 ? news[0] : null);
    }
}

readonly record struct TaskRecap(int Done, int Approvals, int Questions)
{
    public bool HasWork => Done + Approvals + Questions != 0;

    public string Copy => $"今天 {Done} 条完成记录  ·  {Approvals} 条待审批  ·  {Questions} 条待回答";

    public static TaskRecap From(IEnumerable<TaskInbox.Entry> entries, DateTimeOffset now)
    {
        var rows = entries.ToArray();
        return new(rows.Count(row => row.Item.Mood == Mood.Done && BriefingSchedule.Day(row.ReceivedAt) == BriefingSchedule.Day(now)),
            rows.Count(row => row.Item.Mood == Mood.Approval), rows.Count(row => row.Item.Mood == Mood.Question));
    }
}
