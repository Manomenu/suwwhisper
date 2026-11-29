using Suwwhisper.Settings;

namespace Suwwhisper.Tests;

public sealed class PromptTests
{
    private static readonly string Prompt = new CleanupPrompt(new AppPaths("/nonexistent", "/nonexistent", "/nonexistent")).Render("other");

    [Fact]
    [Trait("criterion", "AC-dyktowanie-3")]
    public void AC_dyktowanie_3_the_prompt_removes_fillers_and_shows_it()
    {
        Assert.Contains("Remove fillers and false starts", Prompt, StringComparison.Ordinal);
        Assert.Contains(
            "<transcript>yyy hej będę o, znaczy, koło siódmej, weź piwo</transcript>\nHej, będę koło siódmej, weź piwo",
            Prompt,
            StringComparison.Ordinal
        );
    }

    [Fact]
    [Trait("criterion", "AC-dyktowanie-4")]
    public void AC_dyktowanie_4_the_prompt_keeps_only_the_final_version_of_a_self_correction() =>
        Assert.Contains(
            "\"jutro, znaczy w środę, nie, w czwartek\" becomes \"w czwartek\"",
            Prompt.ReplaceLineEndings(" ").Replace("   ", " ", StringComparison.Ordinal),
            StringComparison.Ordinal
        );

    [Fact]
    [Trait("criterion", "AC-dyktowanie-5")]
    public void AC_dyktowanie_5_the_prompt_lists_three_or_more_items_and_keeps_two_inline()
    {
        Assert.Contains("three or more items", Prompt, StringComparison.Ordinal);
        Assert.Contains("Two items stay inline", Prompt, StringComparison.Ordinal);
        Assert.Contains("Trzeba kupić:\n- mleko\n- chleb\n- masło\n- jajka", Prompt, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("criterion", "AC-dyktowanie-6")]
    public void AC_dyktowanie_6_the_prompt_never_answers_and_shows_a_request_kept_as_text()
    {
        Assert.Contains("Never add content", Prompt, StringComparison.Ordinal);
        Assert.Contains("Napisz mi maila do szefa, że jutro mnie nie będzie, bo idę do lekarza.", Prompt, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("criterion", "AC-dyktowanie-7")]
    public void AC_dyktowanie_7_the_prompt_keeps_the_language_and_polish_letters()
    {
        Assert.Contains("Do not translate", Prompt, StringComparison.Ordinal);
        Assert.Contains("Polish diacritics", Prompt, StringComparison.Ordinal);
        Assert.Contains("The deploy is moved to Monday", Prompt, StringComparison.Ordinal);
    }
}
