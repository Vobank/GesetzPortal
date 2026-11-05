using GesetzPortal.Core.Laws;

namespace GesetzPortal.Tests.Core;

/// <summary>
/// Якоря абзацев на странице нормы уникальны, даже если номер абзаца в официальном тексте повторяется (05.11.2026):
/// § 31 AsylG на gesetze-im-internet.de содержит два абзаца «(3)»; в приложениях (Anlage) нумерация начинается заново
/// (416 повторов в 109 нормах). Первый абзац с номером — «abs-3» (на него ведут ссылки «§ 31 Abs. 3»), следующие —
/// «abs-3-2», «abs-3-3».
/// </summary>
public class SubsectionAnchorsTests
{
    [Fact]
    public void Repeated_numbers_get_unique_anchors_first_keeps_the_plain_one() =>
        Assert.Equal(["abs-1", "abs-2", "abs-3", "abs-3-2", "abs-4", null],
            SubsectionAnchors.For(["1", "2", "3", "3", "4", null]));

    [Fact]
    public void Annex_with_restarting_numbering() =>
        Assert.Equal(["abs-1", "abs-2", "abs-1-2", "abs-2-2", "abs-1-3"],
            SubsectionAnchors.For(["1", "2", "1", "2", "1"]));

    [Fact]
    public void Anchor_matches_citation_link() =>
        Assert.EndsWith("#" + SubsectionAnchors.For(["3"])[0], Citation.UrlFor("de", "asylg", "31", "3"));
}
