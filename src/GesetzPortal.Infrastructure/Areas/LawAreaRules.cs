using System.Text.RegularExpressions;
using GesetzPortal.Core.Laws;

namespace GesetzPortal.Infrastructure.Areas;

/// <summary>
/// Отрасль по явным признакам в названии закона (Q18, шаг 1 из «правила + модель + проверка»). Короткий список
/// однозначных слов: где слово может значить разное («Verfahren», «Wahl», «Versicherung»), правила нет — решает модель.
/// Правила проверяются по порядку, первое совпавшее решает: «Sozialversicherung» — Sozialrecht раньше, чем «Versicherung».
/// </summary>
public static partial class LawAreaRules
{
    private static readonly (Regex Pattern, LegalArea Area)[] Rules =
    [
        (R(@"sozialgesetzbuch|sozialversicherung|rentenversicherung|krankenversicherung|pflegeversicherung|unfallversicherung|arbeitslosenversicherung|bürgergeld|sozialhilfe|kindergeld|elterngeld|wohngeld|ausbildungsförderung"), LegalArea.Social),
        // «Steuerung» (управление) — не налоги, но «Besteuerung» — налоги
        (R(@"steuer(?!ung)|besteuerung|versteuerung|\bzoll"), LegalArea.Tax),
        // Служебное право ведомств раньше их предмета: «Beamtenverhältnis … Bundeseisenbahnvermögen» — не транспорт
        (R(@"beamtenverhältnis|beamtinnen und beamte|besoldung|beamtenversorgung"), LegalArea.Administrative),
        (R(@"bundesnetzagentur"), LegalArea.Economy),
        (R(@"ausbildungsverordnung|berufsausbildung|ausbildung (zum|zur)|ausbildungsordnung|fortbildungsprüfung|fortbildungsabschluss|hochschul"), LegalArea.Education),
        (R(@"tarifvertrag|arbeitsschutz|arbeitszeit|mindestlohn|kündigungsschutz|betriebsverfassung|mutterschutz"), LegalArea.Labour),
        (R(@"approbationsordnung|arzneimittel|apotheke|infektionsschutz|medizinprodukt|krankenhaus|lebensmittel|betäubungsmittel-(verschreibung|außenhandel)"), LegalArea.Health),
        (R(@"münze|münzen|münzgesetz|kreditwesen|wertpapier|börse|versicherungsaufsicht|zahlungsdienste"), LegalArea.Finance),
        (R(@"soldat|bundeswehr|wehrpflicht|wehrsold|wehrdienst|streitkräfte"), LegalArea.Defence),
        (R(@"straßenverkehr|eisenbahn|luftverkehr|luftfahrt|binnenschiff|seeschiff|schifffahrt|fahrerlaubnis|kraftfahrzeug|personenbeförderung"), LegalArea.Transport),
        (R(@"aufenthalt|asyl|staatsangehörigkeit|freizügigkeit"), LegalArea.Migration),
        (R(@"immissionsschutz|naturschutz|tierschutz|pflanzenschutz|düngemittel|tierseuchen|kreislaufwirtschaft|wasserhaushalt|bodenschutz|saatgut"), LegalArea.Environment),
        (R(@"handwerk|meisterprüfung|gewerbeordnung|energiewirtschaft|telekommunikation"), LegalArea.Economy),
    ];

    private static Regex R(string pattern) => new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>Отрасль по названию (полному и краткому); null — явного признака нет.</summary>
    public static LegalArea? AreaFromTitle(string title, string? shortTitle = null)
    {
        var text = shortTitle is null ? title : title + " " + shortTitle;
        foreach (var (pattern, area) in Rules)
            if (pattern.IsMatch(text)) return area;
        return null;
    }

    /// <summary>Законы, которые упоминаются в Eingangsformel по служебной причине и не говорят об отрасли постановления.</summary>
    /// <remarks>ZustAnpG — «in Verbindung mit § 1 des Zuständigkeitsanpassungsgesetzes» (смена названий министерств);
    /// OWiG — «§ 36 Abs. 1 Nr. 1 des Gesetzes über Ordnungswidrigkeiten» (кто преследует нарушения), с 02.11.2026 распознаётся (R10).
    /// BGebG (общий закон о сборах) сюда не входит: без него модель относит «Besondere Gebührenverordnungen» к налогам,
    /// а с ним они — Verwaltung, единообразно (выборка 02.11.2026).</remarks>
    public static readonly IReadOnlySet<string> GenericParentSlugs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "zustanpg", "owig" };
}
