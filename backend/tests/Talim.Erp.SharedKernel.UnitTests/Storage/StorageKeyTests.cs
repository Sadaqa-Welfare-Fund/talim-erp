using System.Text.RegularExpressions;
using Talim.Erp.SharedKernel.Storage;

namespace Talim.Erp.SharedKernel.UnitTests.Storage;

/// <summary>
/// The storage key is the whole traversal defence. Because no part of it derives from client input, a crafted
/// file name cannot address another blob — there is nothing to sanitise and nothing to parse on the way back.
/// These assert the shape rather than merely that a crafted name did not survive: "contains no <c>..</c>" would
/// also pass for a key that quietly embedded some other client-supplied fragment.
/// </summary>
public class StorageKeyTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 29, 13, 45, 0, TimeSpan.Zero);

    /// <summary>Four-digit year, two-digit month, then 32 lowercase hex characters and nothing else.</summary>
    private static readonly Regex KeyShape = new(@"^\d{4}/\d{2}/[0-9a-f]{32}$", RegexOptions.Compiled);

    [Fact]
    public void The_key_is_year_month_and_a_bare_guid()
    {
        var key = AzureBlobStorageService.NewStorageKey(new FakeTimeProvider(Now));

        Assert.Matches(KeyShape, key);
    }

    /// <summary>
    /// There is no file name to pass in — the parameter does not exist. This states the consequence: whatever a
    /// caller was holding, the key cannot carry it, because the only input is the clock.
    /// </summary>
    [Fact]
    public void The_key_takes_nothing_but_the_clock()
    {
        var key = AzureBlobStorageService.NewStorageKey(new FakeTimeProvider(Now));

        Assert.DoesNotContain("..", key, StringComparison.Ordinal);
        Assert.DoesNotContain("\\", key, StringComparison.Ordinal);
        Assert.DoesNotContain('\0', key);
        // And positively: everything after the date prefix is hex, so no fragment of any name could hide there.
        Assert.Matches(KeyShape, key);
    }

    [Fact]
    public void Two_keys_are_never_the_same()
    {
        var clock = new FakeTimeProvider(Now);

        var first = AzureBlobStorageService.NewStorageKey(clock);
        var second = AzureBlobStorageService.NewStorageKey(clock);

        Assert.NotEqual(first, second);
    }

    /// <summary>The prefix comes from the injected clock, not the wall clock — which is what makes it
    /// deterministic here and what keeps infrastructure off <c>DateTimeOffset.UtcNow</c>.</summary>
    [Fact]
    public void The_prefix_comes_from_the_injected_clock()
    {
        var key = AzureBlobStorageService.NewStorageKey(
            new FakeTimeProvider(new DateTimeOffset(2019, 3, 4, 0, 0, 0, TimeSpan.Zero)));

        Assert.StartsWith("2019/03/", key, StringComparison.Ordinal);
    }

    /// <summary>A single-digit month is padded, so keys sort lexicographically in chronological order.</summary>
    [Fact]
    public void A_single_digit_month_is_zero_padded()
    {
        var key = AzureBlobStorageService.NewStorageKey(
            new FakeTimeProvider(new DateTimeOffset(2026, 1, 9, 0, 0, 0, TimeSpan.Zero)));

        Assert.StartsWith("2026/01/", key, StringComparison.Ordinal);
    }

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
