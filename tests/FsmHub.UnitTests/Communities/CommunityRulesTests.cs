using FsmHub.Modules.Communities.Domain;

namespace FsmHub.UnitTests.Communities;

public sealed class CommunityRulesTests
{
    [Theory]
    [InlineData("Club Échecs", "club echecs")]
    [InlineData("  CLUB   échecs !! ", "club echecs")]
    [InlineData("Club d'Électronique & Robotique", "club d electronique robotique")]
    public void Name_key_ignores_case_accents_and_punctuation(string name, string key) =>
        Assert.Equal(key, CommunityNames.Key(name));

    [Fact]
    public void Slug_is_readable() => Assert.Equal("club-d-electronique-robotique", CommunityNames.Slug("Club d'Électronique & Robotique"));

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "YouTube", "dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ?t=42", "YouTube", "dQw4w9WgXcQ")]
    [InlineData("https://m.youtube.com/shorts/dQw4w9WgXcQ", "YouTube", "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/embed/dQw4w9WgXcQ", "YouTube", "dQw4w9WgXcQ")]
    [InlineData("https://www.facebook.com/fsm.monastir/videos/123456789/", "Facebook", "https://www.facebook.com/fsm.monastir/videos/123456789/")]
    [InlineData("https://fb.watch/abc123XYZ/", "Facebook", "https://fb.watch/abc123XYZ/")]
    [InlineData("https://www.facebook.com/watch/?v=987654321", "Facebook", "https://www.facebook.com/watch/?v=987654321")]
    [InlineData("https://facebook.com/reel/555", "Facebook", "https://www.facebook.com/reel/555/")]
    public void Official_video_links_are_accepted(string url, string provider, string reference)
    {
        var parsed = VideoLinks.Parse(url);
        Assert.NotNull(parsed);
        Assert.Equal(provider, parsed.Value.Provider.ToString());
        Assert.Equal(reference, parsed.Value.Ref);
    }

    [Theory]
    [InlineData("https://youtube.com.evil.example/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://evil.example/youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/watch?v=abc")]                 // identifiant invalide
    [InlineData("https://www.youtube.com/channel/UCabcdefghijklmn")]    // pas une vidéo
    [InlineData("javascript:alert(1)")]
    [InlineData("https://user@www.youtube.com/watch?v=dQw4w9WgXcQ")]   // identifiants dans l'URL
    [InlineData("https://www.youtube.com:8443/watch?v=dQw4w9WgXcQ")]   // port non standard
    [InlineData("https://www.facebook.com/fsm.monastir/posts/1")]       // pas une vidéo
    [InlineData("https://vimeo.com/123456")]
    [InlineData("")]
    public void Other_links_are_refused(string url) => Assert.Null(VideoLinks.Parse(url));

    [Fact]
    public void Club_team_publishes_group_members_publish_and_group_content_is_members_only()
    {
        Assert.True(CommunityPolicy.CanPublish(CommunityKind.Club, CommunityRole.Redacteur, Membership.Aucun));
        Assert.False(CommunityPolicy.CanPublish(CommunityKind.Club, CommunityRole.Aucun, Membership.Confirme)); // membre du club, pas rédacteur
        Assert.True(CommunityPolicy.CanPublish(CommunityKind.Groupe, CommunityRole.Aucun, Membership.Confirme));
        Assert.False(CommunityPolicy.CanPublish(CommunityKind.Groupe, CommunityRole.Aucun, Membership.Demande));
        Assert.True(CommunityPolicy.CanSeeContent(CommunityKind.Club, Membership.Aucun));
        Assert.False(CommunityPolicy.CanSeeContent(CommunityKind.Groupe, Membership.Invite));
        Assert.True(CommunityPolicy.CanManage(CommunityRole.Admin));
        Assert.False(CommunityPolicy.CanManage(CommunityRole.Redacteur));
    }

    [Theory]
    [InlineData(CommunityRole.Responsable, 3, true)]   // le responsable transfère toujours avant de partir
    [InlineData(CommunityRole.Admin, 0, true)]         // dernier administrateur
    [InlineData(CommunityRole.Admin, 1, false)]
    [InlineData(CommunityRole.Redacteur, 0, false)]
    [InlineData(CommunityRole.Aucun, 0, false)]
    public void Owner_and_last_admin_must_transfer_before_leaving(CommunityRole role, int otherManagers, bool mustTransfer) =>
        Assert.Equal(mustTransfer, CommunityPolicy.MustTransferBeforeLeaving(role, otherManagers));
}
