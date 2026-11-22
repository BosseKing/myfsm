using FsmHub.SharedKernel.Search;

namespace FsmHub.UnitTests.Search;

public sealed class SearchTextTests
{
    [Theory]
    [InlineData("  Électronique   NUMÉRIQUE ", "electronique numerique")]
    [InlineData("Nourhène", "nourhene")]
    [InlineData("", "")]
    public void Text_is_lowercased_without_accents_and_extra_spaces(string input, string expected) =>
        Assert.Equal(expected, SearchText.Normalize(input));

    [Fact]
    public void Text_is_cut_at_100_characters() => Assert.Equal(100, SearchText.Normalize(new string('a', 300)).Length);

    [Theory]
    [InlineData("Algèbre TD", "algebre & td:*")]
    [InlineData("robo", "robo:*")]
    [InlineData("C++ & (drop)", "c & drop:*")]
    [InlineData("!!!", null)]
    public void The_last_word_is_a_prefix_and_special_characters_are_removed(string input, string? expected) =>
        Assert.Equal(expected, SearchText.PrefixTsQuery(input));

    [Fact]
    public void Like_wildcards_typed_by_the_user_are_neutralized() =>
        Assert.Equal(@"%50\%\_x%", SearchText.ContainsPattern("50%_x"));

    [Fact]
    public void The_excerpt_is_taken_around_the_first_match_without_markdown()
    {
        var body = string.Concat(Enumerable.Repeat("Lorem ipsum dolor. ", 10)) + "Le **robot** suiveur de ligne avance.";
        var excerpt = SearchText.Excerpt(body, "ROBOT", 60)!;
        Assert.StartsWith("…", excerpt);
        Assert.Contains("robot suiveur", excerpt);
        Assert.DoesNotContain("**", excerpt);
    }

    [Fact]
    public void Markdown_links_and_bullets_are_reduced_to_their_text() =>
        Assert.Equal("Plan des salles sur le site de la fac.", SearchText.Excerpt("- Plan des salles sur [le site de la fac](https://www.fsm.rnu.tn).", "plan"));
}
