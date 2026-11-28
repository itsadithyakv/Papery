using Papery.Core.Storage;

namespace Papery.Core.Nudges;

/// <summary>
/// When Papery may ask for something: a Store rating, or to become the default PDF app.
/// Both are asked rarely, only after Papery has proved useful, and never twice in a short time,
/// so they read as a polite question rather than nagging. Pure rules, so they can be tested.
/// </summary>
public static class NudgePolicy
{
    /// <summary>Successes before the first rating ask: by then Papery has done real work for this person.</summary>
    public const int SuccessesBeforeRating = 3;

    /// <summary>Not in the first days: a rating means more once someone has lived with the app.</summary>
    public static readonly TimeSpan RatingMinimumAge = TimeSpan.FromDays(2);

    public static readonly TimeSpan RatingAgain = TimeSpan.FromDays(120);

    public const int MaxRatingAsks = 2;

    /// <summary>Opening a third PDF in Papery suggests they'd like PDFs to open here.</summary>
    public const int OpensBeforeDefaultOffer = 3;

    public static readonly TimeSpan DefaultOfferAgain = TimeSpan.FromDays(21);

    public const int MaxDefaultOffers = 2;

    public static bool ShouldAskForRating(AppSettings s, DateTimeOffset now) =>
        !s.Rated
        && s.Successes >= SuccessesBeforeRating
        && s.FirstUsed is { } first && now - first >= RatingMinimumAge
        && s.RatingAsks < MaxRatingAsks
        && (s.RatingAskedAt is not { } asked || now - asked >= RatingAgain);

    /// <param name="isDefault">True if Papery already opens PDFs; null if Windows couldn't say (then don't ask).</param>
    public static bool ShouldOfferDefaultApp(AppSettings s, DateTimeOffset now, bool? isDefault) =>
        isDefault == false
        && s.PdfOpens >= OpensBeforeDefaultOffer
        && s.DefaultAppOffers < MaxDefaultOffers
        && (s.DefaultAppOfferedAt is not { } offered || now - offered >= DefaultOfferAgain);
}
