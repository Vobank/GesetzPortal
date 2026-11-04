using System.Xml.Linq;
using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Gii;
using GesetzPortal.Infrastructure.Import;

namespace GesetzPortal.Tests.Gii;

/// <summary>
/// Разбор ссылок на фрагментах настоящих файлов gesetze-im-internet.de (папка Gii/Real, элементы
/// &lt;norm&gt; скачаны 01.11.2026). Случаи взяты из ложных связей, найденных после шага 3b.
/// </summary>
public class RealReferenceTests
{
    private static IReadOnlyList<GiiReference> RefsOf(string fixture)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Gii", "Real", fixture + ".xml");
        var norm = XElement.Load(path, LoadOptions.PreserveWhitespace);
        var content = norm.Descendants("Content").First();
        return ContentRenderer.Render(content).SelectMany(s => s.References).ToList();
    }

    /// <summary>
    /// Ссылки с этим номером, текст которых начинается с <paramref name="raw"/> (хотя бы одна).
    /// Одна и та же норма может упоминаться в нескольких абзацах — проверяются все упоминания.
    /// </summary>
    private static IReadOnlyList<GiiReference> Find(IReadOnlyList<GiiReference> refs, string raw, string number)
    {
        var found = refs.Where(r => r.RawText.StartsWith(raw, StringComparison.Ordinal) && r.NormNumber == number).ToList();
        Assert.NotEmpty(found);
        return found;
    }

    private static void AssertName(IReadOnlyList<GiiReference> refs, string raw, string number, string lawName) =>
        Assert.All(Find(refs, raw, number), r =>
        {
            Assert.Equal(lawName, r.LawName);
            Assert.Null(r.LawAbbreviation);
            Assert.False(r.IsExternal);
        });

    private static void AssertInternal(IReadOnlyList<GiiReference> refs, string raw, string number) =>
        Assert.All(Find(refs, raw, number), r => Assert.True(r.IsInternal));

    private static void AssertNotInternal(IReadOnlyList<GiiReference> refs, string raw, string number) =>
        Assert.All(Find(refs, raw, number), r => Assert.False(r.IsInternal));

    // ---------- Закон назван в конце цепочки ----------

    [Fact]
    public void Law_at_end_of_chain_applies_to_whole_chain_bgb_571()
    {
        // "… nach § 721 oder § 794a der Zivilprozessordnung …"
        var refs = RefsOf("bgb-571");
        AssertName(refs, "§ 721", "721", "Zivilprozessordnung");
        AssertName(refs, "§ 794a", "794a", "Zivilprozessordnung");
    }

    [Fact]
    public void Chain_with_articles_and_commas_bgb_2250()
    {
        // "… die Vorschriften des § 6 Abs. 1 Nr. 1 bis 3, der §§ 7, 26 Abs. 2 Nr. 2 bis 5 und des § 27 des Beurkundungsgesetzes"
        var refs = RefsOf("bgb-2250");
        AssertName(refs, "§ 6", "6", "Beurkundungsgesetzes");
        AssertName(refs, "§§ 7", "7", "Beurkundungsgesetzes");
        AssertName(refs, "§§ 7", "26", "Beurkundungsgesetzes");
        AssertName(refs, "§ 27", "27", "Beurkundungsgesetzes");
        // "§ 13 Abs. 1, 3 Satz 1, §§ 23, 28 des Beurkundungsgesetzes"
        AssertName(refs, "§ 13", "13", "Beurkundungsgesetzes");
    }

    [Fact]
    public void Chain_with_sowie_die_aufenthg_14a()
    {
        // "§ 69 Absatz 2 Satz 1 und 4 bis 6 sowie die §§ 70 und 70a des Asylgesetzes" — § 69 AsylG (Asylverfahrenshaft)
        var refs = RefsOf("aufenthg_2004-14a");
        AssertName(refs, "§ 69", "69", "Asylgesetzes");
        AssertName(refs, "§§ 70", "70a", "Asylgesetzes");
    }

    [Fact]
    public void Comma_chains_stpo_443()
    {
        var refs = RefsOf("stpo-443");
        // "§ 330 Abs. 2, § 330a Abs. 1, 2 des Strafgesetzbuches"
        AssertName(refs, "§ 330 ", "330", "Strafgesetzbuches");
        // "den §§ 51, 52 Abs. 1 Nr. 1, 2 Buchstabe c und d, Abs. 5, 6 des Waffengesetzes"
        AssertName(refs, "§§ 51", "51", "Waffengesetzes");
        AssertName(refs, "§§ 51", "52", "Waffengesetzes");
        // "§ 21, oder § 22a Abs. 1 bis 3 des Gesetzes über die Kontrolle von Kriegswaffen" — общее название, но не свой закон
        AssertNotInternal(refs, "§ 21", "21");
    }

    [Fact]
    public void Law_name_after_list_of_paragraph_groups_hgb_10a()
    {
        // "§§ 393 bis 395 und §§ 397 bis 399 des Gesetzes über das Verfahren in Familiensachen …"
        var refs = RefsOf("hgb-10a");
        AssertNotInternal(refs, "§§ 393", "393");
        AssertNotInternal(refs, "§§ 393", "395");
    }

    // ---------- Уточнения, продолжающиеся после "und"/"oder"/"," ----------

    [Fact]
    public void Qualifier_continues_after_und_asylg_70b()
    {
        // "§ 62 Absatz 3 Satz 1 Nummer 4 und Absatz 3a des Aufenthaltsgesetzes"
        var r = Assert.Single(Find(RefsOf("asylvfg_1992-70b"), "§ 62 Absatz 3 Satz", "62"));
        Assert.Equal("Aufenthaltsgesetzes", r.LawName);
        Assert.Equal("3", r.SubsectionNumber);
    }

    [Fact]
    public void Qualifier_continues_after_oder_stpo_463a() =>
        // "§ 68b Abs. 1 Satz 1 Nr. 7 oder Nr. 11 des Strafgesetzbuchs"
        AssertName(RefsOf("stpo-463a"), "§ 68b Abs. 1 Satz 1 Nr. 7", "68b", "Strafgesetzbuchs");

    [Fact]
    public void Qualifier_continues_after_comma_zpo_729() =>
        // "§ 25 Abs. 1 Satz 1, Abs. 2 des Handelsgesetzbuchs"
        AssertName(RefsOf("zpo-729"), "§ 25", "25", "Handelsgesetzbuchs");

    [Fact]
    public void Catalog_items_of_stgb_127()
    {
        var refs = RefsOf("stgb-127");
        // В файле "ü" записано как "u" + U+0308 — после нормализации название распознаётся
        AssertName(refs, "§ 19", "19", "Grundstoffüberwachungsgesetzes");
        // "§ 29 Absatz 1 Satz 1 Nummer 1, auch in Verbindung mit Absatz 6, sowie Absatz 2 und 3 des Betäubungsmittelgesetzes"
        AssertName(refs, "§ 29", "29", "Betäubungsmittelgesetzes");
        // "§ 52 Absatz 1 Nummer 1 und 2 Buchstabe b und c, Absatz 2 und 3 Nummer 1 und 7 sowie Absatz 5 und 6 des Waffengesetzes"
        AssertName(refs, "§ 52", "52", "Waffengesetzes");
        // Собственные нормы StGB остаются внутренними
        AssertInternal(refs, "§§ 86", "86a");
        AssertInternal(refs, "§§ 263", "303b");
    }

    [Fact]
    public void Buchstaben_with_plural_burlg_12() =>
        // "§ 1 Abs. 2 Buchstaben a bis c des Heimarbeitsgesetzes"
        AssertName(RefsOf("burlg-12"), "§ 1 Abs. 2 Buchstaben", "1", "Heimarbeitsgesetzes");

    [Fact]
    public void Ff_after_number_estg_86() =>
        // "nach den §§ 52 ff. des Bundesbesoldungsgesetzes"
        AssertName(RefsOf("estg-86"), "§§ 52 ff.", "52", "Bundesbesoldungsgesetzes");

    [Fact]
    public void Law_name_starting_with_lowercase_zpo_130c() =>
        // "§ 12 des eID-Karte-Gesetzes oder § 78 Absatz 5 des Aufenthaltsgesetzes"
        AssertName(RefsOf("zpo-130c"), "§ 12", "12", "eID-Karte-Gesetzes");

    // ---------- Каталоги "1. aus dem Strafgesetzbuch:" ----------

    [Fact]
    public void Catalog_headers_name_the_law_stpo_100a()
    {
        var refs = RefsOf("stpo-100a");
        // "1. aus dem Strafgesetzbuch: a) … nach den §§ 80a bis 82 …"
        AssertName(refs, "§§ 80a", "80a", "Strafgesetzbuch");
        // "2. aus der Abgabenordnung: a) Steuerhinterziehung unter den in § 370 Absatz 3 Satz 2 Nummer 5 genannten …"
        AssertName(refs, "§ 370", "370", "Abgabenordnung");
        // Номер пункта "2." после "§§ 332 und 334," — не ссылка на § 2
        Assert.DoesNotContain(refs, r => r.NormNumber == "2" && r.RawText.Contains("334"));
        Assert.All(refs.Where(r => r.RawText.Contains("332 und 334")), r => Assert.Equal("Strafgesetzbuch", r.LawName));
    }

    [Fact]
    public void Catalog_aus_diesem_Gesetz_stays_internal_stgb_76a()
    {
        var refs = RefsOf("stgb-76a");
        // "1. aus diesem Gesetz: … § 261 Absatz 1 und 2," — собственный StGB; "2. aus der Abgabenordnung: … § 370"
        Assert.Contains(refs, r => r.NormNumber == "261" && r.IsInternal);
        Assert.Contains(refs, r => r.NormNumber == "370" && r.LawName == "Abgabenordnung");
        Assert.DoesNotContain(refs, r => r.NormNumber == "2" && r.RawText.Contains('\n'));
    }

    // ---------- Книги SGB без слова "Sozialgesetzbuch" ----------

    [Fact]
    public void Book_without_sozialgesetzbuch_is_kept_as_name_sgb_2_16()
    {
        // "§ 47 des Dritten Buches" в SGB II — это SGB III; закон определяет ReferenceResolver
        var r = Find(RefsOf("sgb_2-16"), "§ 47", "47")[0];
        Assert.Equal("Dritten Buches", r.LawName);
        Assert.Equal(3, ReferenceExtractor.SgbBookNumber(r.LawName!));
    }

    [Theory]
    [InlineData("Dritten Buches", 3)]
    [InlineData("Zehnten Buches", 10)]
    [InlineData("Ersten Buchs", 1)]
    public void Recognizes_sgb_book_names(string name, int book) =>
        Assert.Equal(book, ReferenceExtractor.SgbBookNumber(name));

    [Fact]
    public void Ordinary_law_name_is_not_a_book() =>
        Assert.Null(ReferenceExtractor.SgbBookNumber("Strafgesetzbuches"));

    // ---------- Внутренние ссылки, которые должны остаться внутренними ----------

    [Fact]
    public void Chain_breaks_at_other_words_zpo_802d()
    {
        // "nach § 802c dieses Gesetzes oder nach § 284 der Abgabenordnung"
        var refs = RefsOf("zpo-802d");
        AssertInternal(refs, "§ 802c", "802c");
        AssertName(refs, "§ 284", "284", "Abgabenordnung");
    }

    /// <summary>
    /// «Beiträge nach § 168 Absatz 1 Nummer 1b oder 1c oder nach § 172 Absatz 3 oder 3a des Sechsten Buches
    /// Sozialgesetzbuch» (§ 10 Abs. 1 EStG): закон следующего звена (союз + предлог) — запасной закон для первой ссылки
    /// (D34). Разбор её закона не меняет: в ZPO § 802d тот же оборот, а § 802c — своя норма; выбирает распознаватель —
    /// своего номера нет (в EStG нет § 168) → закон следующего звена.
    /// </summary>
    [Fact]
    public void Law_of_following_chain_link_is_a_fallback_estg_10()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Gii", "Real", "estg-10.xml");
        var content = XElement.Load(path, LoadOptions.PreserveWhitespace).Descendants("Content").First();
        var text = string.Join("\n", ContentRenderer.Render(content).Select(s => s.Text));
        const string raw = "§ 168 Absatz 1 Nummer 1b oder 1c";
        var at = text.IndexOf(raw, StringComparison.Ordinal);
        Assert.True(at >= 0);
        Assert.Equal(("SGB 6", (string?)null), ReferenceExtractor.LawOfFollowingChain(text[(at + raw.Length)..]));
        // Сама ссылка остаётся «без закона» — как и в ZPO § 802d
        Assert.Contains(RefsOf("estg-10"), r => r.NormNumber == "168" && r.IsInternal);
    }

    [Theory]
    [InlineData(" oder nach § 284 der Abgabenordnung nicht verpflichtet", null, "Abgabenordnung")]
    [InlineData(", nach § 15b des Berlinförderungsgesetzes", null, null)]     // запятая + предлог — не цепочка
    [InlineData(" dieses Gesetzes oder nach § 284 der Abgabenordnung", null, null)]
    public void Following_chain_needs_conjunction_and_preposition(string after, string? abbreviation, string? name) =>
        Assert.Equal(abbreviation is null && name is null ? null : (abbreviation, name), ReferenceExtractor.LawOfFollowingChain(after));

    // Вводные формулы постановлений (D34, 04.11.2026, вечер): закон назван в конце длинной цепочки «in Verbindung mit … mit
    // … und mit …». Тексты — из настоящих вводных формул (marketfachwbaprofv, hzazustv, tsevorsorgv, agrarfrostbeih2024v)
    [Theory]
    [InlineData(" in Verbindung mit Absatz 2, mit § 53a Absatz 1 Nummer 2 und mit § 53c des Berufsbildungsgesetzes in der Fassung der Bekanntmachung vom 4. Mai 2020",
        "Berufsbildungsgesetzes")]
    [InlineData(" und mit § 53c des Berufsbildungsgesetzes in der Fassung", "Berufsbildungsgesetzes")]
    [InlineData(" sowie des § 409 Satz 2 in Verbindung mit § 387 Absatz 2 Satz 1 bis 3 der Abgabenordnung in der Fassung", "Abgabenordnung")]
    [InlineData(" und des § 79a Abs. 2 Nr. 6 in Verbindung mit § 78 Nr. 1 Buchstabe a, jeweils auch in Verbindung mit § 79a Abs. 1 Satz 1 und § 79b, des Tierseuchengesetzes in der Fassung",
        "Tierseuchengesetzes")]
    [InlineData(" in Verbindung mit Absatz 4 Satz 1 und Satz 3 Nummer 1 und Absatz 5 Satz 2 sowie mit § 31 Absatz 2 Satz 1 Nummer 2 des Marktorganisationsgesetzes, von denen",
        "Marktorganisationsgesetzes")]
    public void Law_at_the_end_of_an_enabling_chain(string after, string name) =>
        Assert.Equal(((string?)null, (string?)name), ReferenceExtractor.LawOfFollowingChain(after));

    [Theory]
    [InlineData(", nach § 15b des Berlinförderungsgesetzes")]                    // запятая + предлог — новое предложение
    [InlineData(" zuletzt geändert durch Artikel 1 Nr. 13 des Gesetzes vom 1. Dezember 2003")] // поправка, не цепочка
    [InlineData(" in Verbindung mit der Verordnung über …")]                        // дальше не ссылка на §
    public void Enabling_chain_stops_at_other_words(string after) =>
        Assert.Null(ReferenceExtractor.LawOfFollowingChain(after));

    [Fact]
    public void Chain_breaks_at_preposition_estg_39a()
    {
        // "§§ 10e, 10f, 10g, 10h, 10i, nach § 15b des Berlinförderungsgesetzes"
        var refs = RefsOf("estg-39a");
        AssertInternal(refs, "§§ 10e", "10e");
        AssertInternal(refs, "§§ 10e", "10i");
        AssertName(refs, "§ 15b", "15b", "Berlinförderungsgesetzes");
    }

    [Fact]
    public void Gesetzliche_is_not_a_law_name_sgb_12_52()
    {
        // "§§ 47 bis 51 entsprechen den Leistungen der gesetzlichen Krankenversicherung"
        var refs = RefsOf("sgb_12-52");
        AssertInternal(refs, "§§ 47", "47");
        AssertInternal(refs, "§§ 47", "51");
    }

    [Fact]
    public void Eu_act_at_end_of_chain_does_not_make_section_external()
    {
        var refs = ReferenceExtractor.Extract("nach § 5 und Artikel 3 der Verordnung (EU) 2020/1784");
        Assert.True(refs.Single(r => r.NormNumber == "5").IsInternal);
        Assert.True(refs.Single(r => r.NormNumber == "3").IsExternal);
    }

    [Fact]
    public void Abbreviation_at_end_of_chain_applies_to_whole_chain()
    {
        var refs = ReferenceExtractor.Extract("§ 280 Abs. 1 und § 241 Abs. 2 BGB");
        Assert.All(refs, r => Assert.Equal("BGB", r.LawAbbreviation));
        Assert.Equal(2, refs.Count);
    }

    [Fact]
    public void Kind_of_reference_is_kept_in_catalog()
    {
        var refs = RefsOf("stpo-100a");
        Assert.All(refs.Where(r => r.RawText.StartsWith('§')), r => Assert.Equal(NormKind.Section, r.Kind));
    }
}

public class ReferenceRangeTests
{
    [Fact]
    public void Marks_the_end_of_a_range_with_its_start()
    {
        var refs = ReferenceExtractor.Extract("die §§ 535 bis 548 sowie §§ 80a bis 82, 84");
        Assert.Null(refs.Single(r => r.NormNumber == "535").RangeStart);
        Assert.Equal("535", refs.Single(r => r.NormNumber == "548").RangeStart);
        Assert.Equal("80a", refs.Single(r => r.NormNumber == "82").RangeStart);
        Assert.Null(refs.Single(r => r.NormNumber == "84").RangeStart);
    }

    [Fact]
    public void Range_of_subsections_is_not_a_range_of_norms() =>
        Assert.Null(Assert.Single(ReferenceExtractor.Extract("§ 5 Abs. 1 bis 3")).RangeStart);

}

/// <summary>
/// Ссылки по полному названию, которые до 02.11.2026 не распознавались (из-за них занижен «вес» закона, S11):
/// название с дефисом и «und» и название вида «Gesetz über …». Фрагменты StVG § 24, SGB VI § 41, TKG § 163 — 02.11.2026.
/// </summary>
public class LawNameReferenceTests
{
    private static IReadOnlyList<GiiReference> RefsOf(string fixture)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Gii", "Real", fixture + ".xml");
        var content = XElement.Load(path, LoadOptions.PreserveWhitespace).Descendants("Content").First();
        return ContentRenderer.Render(content).SelectMany(s => s.References).ToList();
    }

    [Fact]
    public void Name_with_hyphen_and_und_sgb_6_41()
    {
        var refs = RefsOf("sgb_6-41").Where(r => r.NormNumber == "14").ToList();
        Assert.NotEmpty(refs);
        Assert.All(refs, r => Assert.Equal("Teilzeit- und Befristungsgesetzes", r.LawName));
    }

    [Fact]
    public void Gesetz_ueber_takes_the_following_words_stvg_24()
    {
        // Где кончается название, решает ReferenceResolver: самое длинное начало, совпавшее с названием закона в базе
        var r = Assert.Single(RefsOf("stvg-24"), r => r.NormNumber == "30");
        Assert.StartsWith("Gesetzes über Ordnungswidrigkeiten", r.LawName);
        Assert.Null(r.LawAbbreviation);
    }

    [Fact]
    public void Gesetz_gegen_applies_to_the_whole_chain_tkg_2021_163()
    {
        var refs = RefsOf("tkg_2021-163").Where(r => r.NormNumber is "36" or "38").ToList();
        Assert.Equal(2, refs.Count);
        Assert.All(refs, r => Assert.StartsWith("Gesetzes gegen Wettbewerbsbeschränkungen", r.LawName));
    }

    [Theory]
    [InlineData("§ 2 des Bundeselterngeld- und Elternzeitgesetzes gilt", "Bundeselterngeld- und Elternzeitgesetzes")]
    [InlineData("nach § 15 der Verordnung über die Arbeitszeit der Beamtinnen und Beamten des Bundes", "Verordnung über die Arbeitszeit der Beamtinnen und Beamten des Bundes")]
    [InlineData("§ 5 des Gesetzes vom 12. Mai 2026", "Gesetzes")] // изменяющий закон по дате — не название
    public void Name_examples(string text, string name) =>
        Assert.Equal(name, ReferenceExtractor.Extract(text).First().LawName);

    [Fact]
    public void Eu_regulation_stays_external() =>
        Assert.True(ReferenceExtractor.Extract("Artikel 4 der Verordnung (EU) 2020/1784").Single().IsExternal);
}

public class LawNamePrefixTests
{
    private static readonly Dictionary<string, int> Names = new()
    {
        [ReferenceExtractor.LawNameKey("Gesetz über Ordnungswidrigkeiten")] = 1,
        [ReferenceExtractor.LawNameKey("Gesetz gegen Wettbewerbsbeschränkungen")] = 2,
        [ReferenceExtractor.LawNameKey("Gesetz über das Verfahren in Familiensachen und in den Angelegenheiten der freiwilligen Gerichtsbarkeit")] = 3,
    };

    [Theory]
    [InlineData("Gesetzes über Ordnungswidrigkeiten anzuwenden", 1, "Gesetzes über Ordnungswidrigkeiten")]
    [InlineData("Gesetzes gegen Wettbewerbsbeschränkungen entsprechend", 2, "Gesetzes gegen Wettbewerbsbeschränkungen")]
    [InlineData("Gesetzes über das Verfahren in Familiensachen und in den Angelegenheiten der freiwilligen Gerichtsbarkeit gilt", 3,
        "Gesetzes über das Verfahren in Familiensachen und in den Angelegenheiten der freiwilligen Gerichtsbarkeit")]
    public void Longest_known_title_wins(string name, int lawId, string matched)
    {
        var m = ReferenceResolver.MatchNamePrefix(name, Names);
        Assert.Equal((lawId, matched), m);
    }

    [Theory]
    [InlineData("Gesetzes über die Statistik der Bundesfernstraßen")] // такого закона нет
    [InlineData("Gesetzes über")]
    public void Unknown_name_is_not_matched(string name) =>
        Assert.Null(ReferenceResolver.MatchNamePrefix(name, Names));
}
