namespace DesktopCalendar.App.Models;

public sealed class ChinaHolidayCache
{
    public string Source { get; set; } = string.Empty;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.Now;
    public List<ChinaHoliday> Holidays { get; set; } = [];
}
