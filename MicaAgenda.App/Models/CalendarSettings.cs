namespace DesktopCalendar.App.Models;

public enum CalendarViewMode
{
    Year,
    Month,
    Week
}

public enum CalendarBackgroundMode
{
    Glass,
    Transparent,
    Solid,
    None,
    ClearBorder,
    FrostedWhite,
    FrostedGray,
    FrostedDark,
    AcrylicBlue,
    AcrylicMint,
    PaperLight,
    Graphite
}

public sealed class CalendarSettings
{
    public CalendarViewMode ViewMode { get; set; } = CalendarViewMode.Month;
    public CalendarBackgroundMode BackgroundMode { get; set; } = CalendarBackgroundMode.Glass;
    public double Opacity { get; set; } = 0.86;
    public double CellScale { get; set; } = 1.0;
    public double CellHeight { get; set; } = 74;
    public bool AlwaysOnTop { get; set; }
    public bool AutoStart { get; set; }
    public WindowBounds WindowBounds { get; set; } = new(120, 90, 980, 680);
    public WindowBounds? MonthWindowBounds { get; set; }
    public WindowBounds? WeekWindowBounds { get; set; }
    public WindowBounds? YearWindowBounds { get; set; }
}
