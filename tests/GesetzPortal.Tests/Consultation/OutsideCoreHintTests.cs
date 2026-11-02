using GesetzPortal.Ai.Consultation;
using GesetzPortal.Infrastructure.Search;

namespace GesetzPortal.Tests.Consultation;

/// <summary>Подсказка при отказе консультации (Q19): какие нормы вне ядра предлагаются.</summary>
public class OutsideCoreHintTests
{
    private static SearchHit Hit(string law, string number, bool meaning = true, bool synonym = false, double distance = 0.3) =>
        new(law, law.ToUpperInvariant(), law, $"§ {number}", null, number, null, "", ByText: !meaning, ByMeaning: meaning,
            ByCitation: false, NormId: number.GetHashCode(), BySynonym: synonym, MeaningDistance: meaning ? distance : null);

    private static readonly IReadOnlySet<string> Core = new HashSet<string> { "bgb", "zpo" };

    [Fact]
    public void Only_laws_outside_the_core_found_by_meaning_at_most_three()
    {
        var hints = ConsultationService.SelectHints(
        [
            Hit("bgb", "611"),                 // ядро — по нему консультация уже отказала
            Hit("milog", "1"),
            Hit("milov4", "1"),
            Hit("arbzg", "3", meaning: false), // только по словам — не берём
            Hit("aentg", "2", synonym: true),  // только из словаря — не берём
            Hit("pkhb", "1", distance: 0.48),  // далеко по смыслу — не берём
            Hit("muschg", "3"),
            Hit("juschg", "9"),                // четвёртая — лишняя
        ], Core);
        Assert.Equal(["milog", "milov4", "muschg"], hints.Select(h => h.LawSlug));
        Assert.Equal(ConsultationService.MaxOutsideCoreHints, hints.Count);
    }

    [Fact]
    public void No_hints_when_everything_is_in_the_core() =>
        Assert.Empty(ConsultationService.SelectHints([Hit("bgb", "535"), Hit("zpo", "517")], Core));
}
