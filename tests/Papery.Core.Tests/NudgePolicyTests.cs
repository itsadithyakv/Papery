using Papery.Core.Nudges;
using Papery.Core.Storage;

namespace Papery.Core.Tests;

public sealed class NudgePolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    private static AppSettings Settled() => new() { FirstUsed = Now.AddDays(-10), Successes = 3 };

    [Fact]
    public void Rating_is_asked_after_three_successes_once_the_app_has_been_used_a_few_days()
    {
        Assert.True(NudgePolicy.ShouldAskForRating(Settled(), Now));
    }

    [Fact]
    public void Rating_is_not_asked_too_early()
    {
        Assert.False(NudgePolicy.ShouldAskForRating(new AppSettings { FirstUsed = Now.AddDays(-10), Successes = 2 }, Now));
        Assert.False(NudgePolicy.ShouldAskForRating(new AppSettings { FirstUsed = Now.AddHours(-5), Successes = 9 }, Now));
        Assert.False(NudgePolicy.ShouldAskForRating(new AppSettings { FirstUsed = null, Successes = 9 }, Now));
    }

    [Fact]
    public void Rating_is_never_asked_again_after_rating_and_at_most_twice_months_apart()
    {
        var s = Settled();
        s.Rated = true;
        Assert.False(NudgePolicy.ShouldAskForRating(s, Now));

        s = Settled();
        s.RatingAsks = 1;
        s.RatingAskedAt = Now.AddDays(-30);
        Assert.False(NudgePolicy.ShouldAskForRating(s, Now));
        Assert.True(NudgePolicy.ShouldAskForRating(s, Now.AddDays(100)));

        s.RatingAsks = 2;
        Assert.False(NudgePolicy.ShouldAskForRating(s, Now.AddYears(2)));
    }

    [Fact]
    public void Default_app_is_offered_only_when_papery_is_not_the_default_and_windows_could_tell()
    {
        var s = new AppSettings { PdfOpens = 3 };
        Assert.True(NudgePolicy.ShouldOfferDefaultApp(s, Now, isDefault: false));
        Assert.False(NudgePolicy.ShouldOfferDefaultApp(s, Now, isDefault: true));
        Assert.False(NudgePolicy.ShouldOfferDefaultApp(s, Now, isDefault: null));
        Assert.False(NudgePolicy.ShouldOfferDefaultApp(new AppSettings { PdfOpens = 2 }, Now, isDefault: false));
    }

    [Fact]
    public void Default_app_offer_waits_three_weeks_and_stops_after_two()
    {
        var s = new AppSettings { PdfOpens = 9, DefaultAppOffers = 1, DefaultAppOfferedAt = Now.AddDays(-5) };
        Assert.False(NudgePolicy.ShouldOfferDefaultApp(s, Now, isDefault: false));
        Assert.True(NudgePolicy.ShouldOfferDefaultApp(s, Now.AddDays(20), isDefault: false));

        s.DefaultAppOffers = 2;
        Assert.False(NudgePolicy.ShouldOfferDefaultApp(s, Now.AddYears(1), isDefault: false));
    }
}
