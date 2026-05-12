using System.IO;
using System.Net.Http;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using DesktopCalendar.App.Models;

namespace DesktopCalendar.App.Services;

public sealed class ChinaHolidayService
{
    private const string Embedded2026Source = "国务院办公厅关于2026年部分节假日安排的通知";
    private static readonly Uri ApiBaseUri = new("https://timor.tech/api/holiday/year/");
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _cachePath;
    private readonly HttpClient _httpClient;

    public ChinaHolidayService(string? cachePath = null, HttpClient? httpClient = null)
    {
        _cachePath = cachePath ?? GetDefaultCachePath();
        _httpClient = httpClient ?? new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(6)
        };
    }

    public static string GetDefaultCachePath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "DesktopCalendar", "china-holidays.json");
    }

    public async Task<IReadOnlyList<ChinaHoliday>> LoadCachedOrEmbeddedAsync(int year)
    {
        var cache = await LoadCacheAsync();
        return MergeHolidays(GetEmbeddedHolidays(year), cache.Holidays)
            .Where(holiday => holiday.Date.Year == year)
            .OrderBy(holiday => holiday.Date)
            .ToList();
    }

    public async Task<IReadOnlyList<ChinaHoliday>> LoadAndRefreshAsync(int year, CancellationToken cancellationToken = default)
    {
        var cache = await LoadCacheAsync();
        var fallback = MergeHolidays(GetEmbeddedHolidays(year), cache.Holidays)
            .Where(holiday => holiday.Date.Year == year)
            .OrderBy(holiday => holiday.Date)
            .ToList();

        try
        {
            var online = await FetchYearAsync(year, cancellationToken);
            if (online.Count == 0)
            {
                return fallback;
            }

            var updatedYear = MergeHolidays(GetEmbeddedHolidays(year), online)
                .Where(holiday => holiday.Date.Year == year)
                .OrderBy(holiday => holiday.Date)
                .ToList();
            var preservedYears = cache.Holidays.Where(holiday => holiday.Date.Year != year);
            var mergedCache = MergeHolidays(preservedYears, updatedYear);

            await SaveCacheAsync(new ChinaHolidayCache
            {
                Source = online[0].Source,
                UpdatedAt = DateTimeOffset.Now,
                Holidays = mergedCache
            });

            return updatedYear;
        }
        catch
        {
            return fallback;
        }
    }

    public async Task<ChinaHolidayCache> LoadCacheAsync()
    {
        if (!File.Exists(_cachePath))
        {
            return new ChinaHolidayCache();
        }

        try
        {
            await using var stream = File.OpenRead(_cachePath);
            return await JsonSerializer.DeserializeAsync<ChinaHolidayCache>(stream, JsonOptions) ?? new ChinaHolidayCache();
        }
        catch (IOException)
        {
            return new ChinaHolidayCache();
        }
        catch (JsonException)
        {
            return new ChinaHolidayCache();
        }
    }

    public async Task SaveCacheAsync(ChinaHolidayCache cache)
    {
        var directory = Path.GetDirectoryName(_cachePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var stream = File.Create(_cachePath);
        await JsonSerializer.SerializeAsync(stream, cache, JsonOptions);
    }

    public static IReadOnlyList<ChinaHoliday> GetEmbeddedHolidays(int year)
    {
        return year == 2026 ? BuildEmbedded2026() : [];
    }

    private async Task<List<ChinaHoliday>> FetchYearAsync(int year, CancellationToken cancellationToken)
    {
        using var response = await _httpClient.GetAsync(new Uri(ApiBaseUri, $"{year}/"), cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        if (!document.RootElement.TryGetProperty("code", out var codeElement) ||
            codeElement.GetInt32() != 0 ||
            !document.RootElement.TryGetProperty("holiday", out var holidayElement) ||
            holidayElement.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        var source = $"timor.tech/api/holiday/year/{year}";
        var updatedAt = DateTimeOffset.Now;
        var holidays = new List<ChinaHoliday>();

        foreach (var property in holidayElement.EnumerateObject())
        {
            if (property.Value.ValueKind != JsonValueKind.Object ||
                !property.Value.TryGetProperty("date", out var dateElement) ||
                !DateOnly.TryParse(dateElement.GetString(), out var date) ||
                date.Year != year)
            {
                continue;
            }

            var isHoliday = property.Value.TryGetProperty("holiday", out var holidayFlag) && holidayFlag.GetBoolean();
            var name = property.Value.TryGetProperty("name", out var nameElement)
                ? nameElement.GetString() ?? string.Empty
                : string.Empty;

            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            holidays.Add(new ChinaHoliday
            {
                Date = date,
                Name = name.Trim(),
                IsHoliday = isHoliday,
                IsMakeupWorkday = !isHoliday,
                Source = source,
                UpdatedAt = updatedAt
            });
        }

        return holidays.OrderBy(holiday => holiday.Date).ToList();
    }

    private static List<ChinaHoliday> MergeHolidays(params IEnumerable<ChinaHoliday>[] sources)
    {
        var byDate = new Dictionary<DateOnly, ChinaHoliday>();
        foreach (var source in sources)
        {
            foreach (var holiday in source)
            {
                byDate[holiday.Date] = holiday;
            }
        }

        return byDate.Values.OrderBy(holiday => holiday.Date).ToList();
    }

    private static List<ChinaHoliday> BuildEmbedded2026()
    {
        var updatedAt = new DateTimeOffset(2025, 11, 4, 0, 0, 0, TimeSpan.FromHours(8));
        return
        [
            Holiday(2026, 1, 1, "元旦", true, updatedAt),
            Holiday(2026, 1, 2, "元旦", true, updatedAt),
            Holiday(2026, 1, 3, "元旦", true, updatedAt),
            Holiday(2026, 1, 4, "元旦后补班", false, updatedAt),
            Holiday(2026, 2, 14, "春节前补班", false, updatedAt),
            Holiday(2026, 2, 15, "春节", true, updatedAt),
            Holiday(2026, 2, 16, "除夕", true, updatedAt),
            Holiday(2026, 2, 17, "初一", true, updatedAt),
            Holiday(2026, 2, 18, "初二", true, updatedAt),
            Holiday(2026, 2, 19, "初三", true, updatedAt),
            Holiday(2026, 2, 20, "初四", true, updatedAt),
            Holiday(2026, 2, 21, "初五", true, updatedAt),
            Holiday(2026, 2, 22, "初六", true, updatedAt),
            Holiday(2026, 2, 23, "初七", true, updatedAt),
            Holiday(2026, 2, 28, "春节后补班", false, updatedAt),
            Holiday(2026, 4, 4, "清明节", true, updatedAt),
            Holiday(2026, 4, 5, "清明节", true, updatedAt),
            Holiday(2026, 4, 6, "清明节", true, updatedAt),
            Holiday(2026, 5, 1, "劳动节", true, updatedAt),
            Holiday(2026, 5, 2, "劳动节", true, updatedAt),
            Holiday(2026, 5, 3, "劳动节", true, updatedAt),
            Holiday(2026, 5, 4, "劳动节", true, updatedAt),
            Holiday(2026, 5, 5, "劳动节", true, updatedAt),
            Holiday(2026, 5, 9, "劳动节后补班", false, updatedAt),
            Holiday(2026, 6, 19, "端午节", true, updatedAt),
            Holiday(2026, 6, 20, "端午节", true, updatedAt),
            Holiday(2026, 6, 21, "端午节", true, updatedAt),
            Holiday(2026, 9, 20, "中秋节前补班", false, updatedAt),
            Holiday(2026, 9, 25, "中秋节", true, updatedAt),
            Holiday(2026, 9, 26, "中秋节", true, updatedAt),
            Holiday(2026, 9, 27, "中秋节", true, updatedAt),
            Holiday(2026, 10, 1, "国庆节", true, updatedAt),
            Holiday(2026, 10, 2, "国庆节", true, updatedAt),
            Holiday(2026, 10, 3, "国庆节", true, updatedAt),
            Holiday(2026, 10, 4, "国庆节", true, updatedAt),
            Holiday(2026, 10, 5, "国庆节", true, updatedAt),
            Holiday(2026, 10, 6, "国庆节", true, updatedAt),
            Holiday(2026, 10, 7, "国庆节", true, updatedAt),
            Holiday(2026, 10, 10, "国庆节后补班", false, updatedAt)
        ];
    }

    private static ChinaHoliday Holiday(int year, int month, int day, string name, bool isHoliday, DateTimeOffset updatedAt)
    {
        return new ChinaHoliday
        {
            Date = new DateOnly(year, month, day),
            Name = name,
            IsHoliday = isHoliday,
            IsMakeupWorkday = !isHoliday,
            Source = Embedded2026Source,
            UpdatedAt = updatedAt
        };
    }
}
