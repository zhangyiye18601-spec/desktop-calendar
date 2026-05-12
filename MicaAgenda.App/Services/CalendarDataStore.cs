using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using DesktopCalendar.App.Models;

namespace DesktopCalendar.App.Services;

public sealed class CalendarDataStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _path;

    public CalendarDataStore(string? path = null)
    {
        _path = path ?? GetDefaultPath();
    }

    public static string GetDefaultPath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "DesktopCalendar", "calendar-data.json");
    }

    public async Task<CalendarData> LoadAsync()
    {
        if (!File.Exists(_path))
        {
            return new CalendarData();
        }

        await using var stream = File.OpenRead(_path);
        var data = await JsonSerializer.DeserializeAsync<CalendarData>(stream, JsonOptions) ?? new CalendarData();
        Normalize(data);
        return data;
    }

    public async Task SaveAsync(CalendarData data)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var stream = File.Create(_path);
        await JsonSerializer.SerializeAsync(stream, data, JsonOptions);
    }

    private static void Normalize(CalendarData data)
    {
        if (data.Settings.BackgroundMode == CalendarBackgroundMode.ClearBorder)
        {
            data.Settings.BackgroundMode = CalendarBackgroundMode.None;
        }
    }
}
