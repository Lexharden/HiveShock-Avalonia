using HiveShock.Localization;
using HiveShock.Logging;

namespace HiveShock.Avalonia.Services;

/// <summary>
/// Texto del panel de actividad: lo que el registro (siempre en español) cuenta con un <see cref="ActivityEvent"/>,
/// dicho en el idioma elegido. Las líneas sin evento son solo técnicas y no salen en el panel.
/// </summary>
public static class ActivityCopy
{
    public static string? ToViewerLine(LogEntry entry) =>
        entry.Activity is { } activity ? ToViewerLine(activity) : null;

    public static string ToViewerLine(ActivityEvent activity) =>
        Loc.T(activity.TextKey, activity.Args.ToArray());

    /// <summary>Línea con la hora, como se ve en el panel.</summary>
    public static string ToPanelLine(DateTime timestamp, ActivityEvent activity) =>
        $"{timestamp:HH:mm}  {ToViewerLine(activity)}";
}
