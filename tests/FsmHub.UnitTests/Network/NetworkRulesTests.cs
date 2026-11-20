using FsmHub.Modules.Network.Domain;

namespace FsmHub.UnitTests.Network;

public sealed class NetworkRulesTests
{
    [Fact]
    public void A_pair_is_always_stored_in_the_same_order()
    {
        var a = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var b = Guid.Parse("00000000-0000-0000-0000-000000000002");
        Assert.Equal(NetworkRules.Pair(a, b), NetworkRules.Pair(b, a));
        Assert.Equal((a, b), NetworkRules.Pair(b, a));
    }

    [Theory]
    [InlineData(ConnectionsVisibility.TousLesComptes, false, false, true)]
    [InlineData(ConnectionsVisibility.MesConnexions, false, false, false)]
    [InlineData(ConnectionsVisibility.MesConnexions, false, true, true)]
    [InlineData(ConnectionsVisibility.MoiSeul, false, true, false)]
    [InlineData(ConnectionsVisibility.MoiSeul, true, false, true)]
    public void The_connection_list_follows_the_privacy_setting(ConnectionsVisibility visibility, bool self, bool connected, bool expected) =>
        Assert.Equal(expected, NetworkRules.CanSeeConnections(visibility, self, connected));

    [Theory]
    [InlineData("Yasmine", "Vérifiée", "yasmine-verifiee")]
    [InlineData("Anas", "Ben Ali", "anas-ben-ali")]
    [InlineData(" Éléonore", "D'Arc", "eleonore-d-arc")]
    [InlineData("", "", "membre")]
    public void The_profile_address_is_generated_from_the_name(string first, string last, string handle) =>
        Assert.Equal(handle, NetworkRules.HandleBase(first, last));

    [Fact]
    public void Tags_are_trimmed_deduplicated_and_limited_to_fifteen()
    {
        var tags = NetworkRules.NormalizeTags(["  Python ", "python", "Machine   learning", ""], out var error);
        Assert.Null(error);
        Assert.Equal(["Python", "Machine learning"], tags);

        Assert.Null(NetworkRules.NormalizeTags(Enumerable.Range(1, 16).Select(i => $"Tag {i}"), out error));
        Assert.NotNull(error);
        Assert.Null(NetworkRules.NormalizeTags([new string('x', 31)], out error));
        Assert.NotNull(NetworkRules.NormalizeTags(Enumerable.Range(1, 15).Select(i => $"Tag {i}"), out _));
    }

    [Theory]
    [InlineData("https://www.linkedin.com/in/yasmine", LinkKind.LinkedIn, true)]
    [InlineData("https://tn.linkedin.com/in/yasmine", LinkKind.LinkedIn, true)]
    [InlineData("http://www.linkedin.com/in/yasmine", LinkKind.LinkedIn, false)]
    [InlineData("https://linkedin.com.evil.tn/in/yasmine", LinkKind.LinkedIn, false)]
    [InlineData("https://github.com/yasmine", LinkKind.GitHub, true)]
    [InlineData("https://gitlab.com/yasmine", LinkKind.GitHub, false)]
    [InlineData("https://yasmine.dev", LinkKind.Website, true)]
    [InlineData("http://yasmine.dev", LinkKind.Website, false)]
    [InlineData("javascript:alert(1)", LinkKind.Website, false)]
    [InlineData("https://user:pass@yasmine.dev", LinkKind.Website, false)]
    [InlineData("https://yasmine.dev:8443/", LinkKind.Website, false)]
    [InlineData("", LinkKind.Website, true)]
    public void Profile_links_are_https_only_and_on_the_right_domain(string url, LinkKind kind, bool ok) =>
        Assert.Equal(ok, NetworkRules.TryNormalizeLink(url, kind, out _));

    [Theory]
    [InlineData("LEEA", 1, "LEEA · 1re année")]
    [InlineData("LSI", 3, "LSI · 3e année")]
    [InlineData(null, null, null)]
    public void The_class_label_shows_program_and_level_only(string? program, int? level, string? label) =>
        Assert.Equal(label, NetworkRules.ClassLabel(program, level));

    [Fact]
    public void An_account_verified_less_than_24_hours_ago_is_new()
    {
        var now = new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);
        Assert.True(NetworkRules.IsNewAccount(now.AddHours(-23), now));
        Assert.False(NetworkRules.IsNewAccount(now.AddHours(-25), now));
        Assert.False(NetworkRules.IsNewAccount(null, now));
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "YouTube", "dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ", "YouTube", "dQw4w9WgXcQ")]
    [InlineData("https://fb.watch/abc123/", "Facebook", "https://fb.watch/abc123/")]
    public void Video_links_are_youtube_or_facebook(string url, string source, string reference)
    {
        var parsed = VideoLinks.Parse(url);
        Assert.Equal((source, reference), parsed);
        Assert.Null(VideoLinks.Parse("https://vimeo.com/123"));
    }
}
