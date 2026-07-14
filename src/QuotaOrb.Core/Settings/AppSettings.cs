namespace QuotaOrb.Core.Settings;

public sealed record AppSettings(
    double? Left = null,
    double? Top = null,
    string? MonitorDeviceName = null,
    bool StartWithWindows = true,
    bool HideInFullscreen = true,
    bool AnimationsEnabled = true,
    int SchemaVersion = 1);
