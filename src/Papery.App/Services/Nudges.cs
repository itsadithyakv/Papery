using System.Runtime.InteropServices;
using Papery.Core.Nudges;

namespace Papery.Services;

/// <summary>
/// Papery's two gentle asks, both rare and both after it has proved useful (the rules are in
/// <see cref="NudgePolicy"/>): Windows' own Store rating dialog after a file was saved or made,
/// and an offer to open PDFs with Papery by default. Without the second, Edge keeps opening every
/// PDF someone double-clicks, and Papery is forgotten after the first day.
/// </summary>
internal static partial class Nudges
{
    // Long enough for the "Saved" message to be read before the rating dialog appears.
    private static readonly TimeSpan RatingDelay = TimeSpan.FromSeconds(1.8);

    private static bool _askingNow;

    /// <summary>Remembers when Papery was first used (once), so the rating is never asked on day one.</summary>
    public static void NoteFirstUse()
    {
        if (AppServices.Settings.Current.FirstUsed == null)
        {
            AppServices.Settings.Update(s => s.FirstUsed = DateTimeOffset.Now);
        }
    }

    /// <summary>
    /// Call when a file was saved or made: signed, merged, exported, split. That's the moment
    /// someone got what they came for, and the only moment a rating is asked for.
    /// </summary>
    public static async void Succeeded(nint ownerWindow)
    {
        try
        {
            AppServices.Settings.Update(s => s.Successes++);
            var settings = AppServices.Settings.Current;
            if (_askingNow || ownerWindow == 0 || !NudgePolicy.ShouldAskForRating(settings, DateTimeOffset.Now))
            {
                return;
            }

            _askingNow = true;
            AppServices.Settings.Update(s =>
            {
                s.RatingAsks++;
                s.RatingAskedAt = DateTimeOffset.Now;
            });
            await Task.Delay(RatingDelay);
            if (await AppServices.Store.RequestRatingAsync(ownerWindow))
            {
                AppServices.Settings.Update(s => s.Rated = true);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Log.Error("Asking for a rating failed", ex);
        }
        finally
        {
            _askingNow = false;
        }
    }

    /// <summary>Counts a PDF opened in Papery, and says whether now is the moment to offer being the default.</summary>
    public static bool PdfOpenedShouldOfferDefault()
    {
        AppServices.Settings.Update(s => s.PdfOpens++);
        return NudgePolicy.ShouldOfferDefaultApp(AppServices.Settings.Current, DateTimeOffset.Now, IsDefaultPdfApp());
    }

    /// <summary>The offer was shown: it isn't shown again for a few weeks, and at most twice.</summary>
    public static void DefaultAppOffered() => AppServices.Settings.Update(s =>
    {
        s.DefaultAppOffers++;
        s.DefaultAppOfferedAt = DateTimeOffset.Now;
    });

    /// <summary>
    /// Windows' Default apps page, opened at Papery where Windows supports it (Windows 11 22H2 and later).
    /// Apps can't make themselves the default: Windows rightly leaves that to the person.
    /// </summary>
    public static async Task OpenDefaultAppsSettingsAsync()
    {
        string? aumid = OwnAppUserModelId();
        var page = aumid != null
            ? new Uri("ms-settings:defaultapps?registeredAUMID=" + Uri.EscapeDataString(aumid))
            : new Uri("ms-settings:defaultapps");
        if (!await Windows.System.Launcher.LaunchUriAsync(page))
        {
            await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:defaultapps"));
        }
    }

    /// <summary>
    /// True if Papery opens PDFs on double-click, false if something else does, null if Windows couldn't say.
    /// Packaged apps are registered by their app ID, so Papery is the default exactly when ".pdf" names it.
    /// </summary>
    public static bool? IsDefaultPdfApp()
    {
        string? own = OwnAppUserModelId();
        if (own == null)
        {
            return null; // not running as a package (never the case for real installs)
        }

        try
        {
            uint size = 512;
            var buffer = new char[size];
            int hr = AssocQueryStringW(AssocFInitIgnoreUnknown, AssocStrAppId, ".pdf", null, buffer, ref size);
            if (hr != 0)
            {
                return false; // the default has no app ID, so it is a classic desktop app such as Edge: not Papery
            }

            string appId = new string(buffer, 0, (int)Math.Max(0, size - 1));
            return string.Equals(appId, own, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Log.Error("Couldn't ask Windows which app opens PDFs", ex);
            return null;
        }
    }

    private static string? OwnAppUserModelId()
    {
        try
        {
            return Windows.ApplicationModel.AppInfo.Current.AppUserModelId;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    private const uint AssocFInitIgnoreUnknown = 0x400;
    private const int AssocStrAppId = 21;

    [LibraryImport("shlwapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int AssocQueryStringW(uint flags, int str, string assoc, string? extra, [Out] char[] output, ref uint outputSize);
}
