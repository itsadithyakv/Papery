using System.Text.Json.Serialization;
using Papery.Core.Viewing;

namespace Papery.Core.Storage;

public enum AppTheme
{
    System,
    Light,
    Dark,
}

/// <summary>Colour treatment of page content (separate from the app's own light/dark theme).</summary>
public enum ReadingMode
{
    Light,
    Dark,
    Sepia,
}

/// <summary>The user's preferences. Saved to settings.json in Papery's local data folder.</summary>
public sealed class AppSettings
{
    public AppTheme Theme { get; set; } = AppTheme.System;

    public ReadingMode ReadingMode { get; set; } = ReadingMode.Light;

    public ViewMode DefaultViewMode { get; set; } = ViewMode.Continuous;

    public bool SidebarOpen { get; set; } = true;

    /// <summary>The tools pane on the right of a document (closes itself when the window is narrow).</summary>
    public bool ToolsPaneOpen { get; set; } = true;

    public bool RememberPosition { get; set; } = true;

    /// <summary>Reopen the PDFs that were open last time, like a browser picking up where it left off.</summary>
    public bool ReopenLastSession { get; set; } = true;

    /// <summary>Stamp wording the user typed, newest first.</summary>
    public List<string> CustomStamps { get; set; } = [];

    /// <summary>Never change an original: the first change in a tab asks where to save a copy.</summary>
    public bool AlwaysSaveCopy { get; set; }

    /// <summary>The "Getting started" tips card on the home screen (the user can hide it).</summary>
    public bool ShowGettingStarted { get; set; } = true;

    /// <summary>The one-time "Take a tour" note in the first document has been shown.</summary>
    public bool ViewerTourOffered { get; set; }

    /// <summary>Developer builds only: pretend Free / Pro. Release builds never read this.</summary>
    public Licensing.DebugLicenseMode DebugLicenseMode { get; set; }

    /// <summary>Window size in physical pixels when last closed (0 = never saved).</summary>
    public int WindowWidth { get; set; }

    public int WindowHeight { get; set; }

    public bool OpenMaximized { get; set; } = true;

    // ---- Two gentle asks (see Nudges.NudgePolicy): a Store rating after real successes, and being the default PDF app.

    /// <summary>When Papery first ran with these settings (set on first use).</summary>
    public DateTimeOffset? FirstUsed { get; set; }

    /// <summary>Files saved or made (signed, merged, exported...): the moments someone got what they came for.</summary>
    public int Successes { get; set; }

    public int RatingAsks { get; set; }

    public DateTimeOffset? RatingAskedAt { get; set; }

    /// <summary>The person rated Papery (or the Store said so): never ask again.</summary>
    public bool Rated { get; set; }

    /// <summary>PDFs opened in Papery.</summary>
    public int PdfOpens { get; set; }

    public int DefaultAppOffers { get; set; }

    public DateTimeOffset? DefaultAppOfferedAt { get; set; }
}

/// <summary>How a file was last viewed, so it reopens at the same page and zoom.</summary>
public sealed class FileViewState
{
    public int Page { get; set; }

    /// <summary>Zoom factor, or 0 for "fit width".</summary>
    public double Zoom { get; set; }

    public ViewMode? ViewMode { get; set; }

    public DateTimeOffset LastOpened { get; set; }
}

/// <summary>Recent files and per-file positions. Saved to state.json.</summary>
public sealed class ViewStateData
{
    public List<string> RecentFiles { get; set; } = [];

    public Dictionary<string, FileViewState> Files { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The PDFs open when Papery was last used, in tab order, to reopen next time.</summary>
    public List<string> OpenFiles { get; set; } = [];

    /// <summary>Which of <see cref="OpenFiles"/> was in front.</summary>
    public string? SelectedFile { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(ViewStateData))]
internal sealed partial class StateJsonContext : JsonSerializerContext;
