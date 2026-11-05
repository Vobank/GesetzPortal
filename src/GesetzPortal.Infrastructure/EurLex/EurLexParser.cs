using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Gii;

namespace GesetzPortal.Infrastructure.EurLex;

/// <summary>
/// Разбор акта ЕС в формате XHTML Бюро публикаций ЕС (тот же текст, что на EUR-Lex; решение владельца 05.11.2026 — проба
/// импорта регламентов об убежище, D45). Результат — те же промежуточные данные, что у gesetze-im-internet.de
/// (<see cref="GiiLaw"/>), чтобы импортёр, страницы и поиск работали без изменений.
/// <list type="bullet">
/// <item>Статья («Artikel 36», <c>div.eli-subdivision#art_36</c>) — норма вида Article, обозначение «Art. 36», номер «36».</item>
/// <item>Пронумерованный абзац («(1)», <c>div#036.001</c>) — абзац с номером «1» («004.003A» → «3a»); текст до первого
/// пронумерованного абзаца и статьи без нумерации — абзац без номера.</item>
/// <item>Перечни (таблица «a) | текст») — список <c>dl.gp-list</c>, как у немецких законов.</item>
/// <item>Части, главы, разделы (<c>prt_</c>, <c>cpt_</c>, <c>sct_</c>) — оглавление.</item>
/// <item>Не берутся (проба): вступительная часть и соображения (Erwägungsgründe), приложения, сноски.</item>
/// </list>
/// </summary>
public static partial class EurLexParser
{
    private static readonly XNamespace X = "http://www.w3.org/1999/xhtml";

    /// <summary>
    /// Разбор приложения (D45c): сноски не убираются, а нумеруются — их текст встаёт в конец приложения (официальная сноска
    /// к «Kosovo» в списке безопасных стран — часть текста закона); таблицы — таблицами; картинки — пометкой «[Abbildung]».
    /// </summary>
    [ThreadStatic] private static List<string>? _annexNotes;

    public static GiiLaw Parse(Stream xhtml) => ParseDocument(xhtml).Law;

    public static GiiLaw Parse(XDocument document) => ParseDocument(document).Law;

    public static EurLexDocument ParseDocument(Stream xhtml)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        using var reader = XmlReader.Create(xhtml, settings);
        return ParseDocument(XDocument.Load(reader, LoadOptions.None));
    }

    /// <summary>
    /// Разбор документа: исходная публикация в Официальном журнале (классы <c>oj-…</c>) или сводная редакция Бюро публикаций
    /// («konsolidierte Fassung», классы <c>title-article-norm</c>, <c>no-parag</c>, <c>grid-list</c>; D45b) — в ней уже
    /// учтены изменения (►M1 …) и исправления (►C1 …), список — в шапке.
    /// </summary>
    public static EurLexDocument ParseDocument(XDocument document)
    {
        var body = document.Root!.Element(X + "body") ?? throw new FormatException("В документе ЕС нет <body>.");
        var consolidated = body.Descendants(X + "p").Any(p => HasClass(p, "title-doc-first"));
        var docTitles = consolidated
            ? body.Descendants(X + "p").Where(p => HasClass(p, "title-doc-first")).Select(TextOf).Where(t => t.Length > 0).Distinct()
                .Concat(body.Descendants(X + "p").Where(p => HasClass(p, "title-doc-last")).Select(TextOf).Where(t => t.Length > 0).Take(1)).ToList()
            : body.Descendants(X + "p").Where(p => HasClass(p, "oj-doc-ti")).Select(TextOf).Where(t => t.Length > 0).ToList();
        if (docTitles.Count < 2) throw new FormatException("В документе ЕС нет заголовка акта (oj-doc-ti / title-doc-first).");
        var number = ActNumberRegex().Match(docTitles[0]) is { Success: true } m ? m.Value : throw new FormatException($"Не найден номер акта: «{docTitles[0]}».");
        var actType = ActTypeName(docTitles[0]);
        var sourcePrefix = $"{actType.Abbreviation.Replace(' ', '-')}-EU-{number.Replace('/', '-')}";
        var title = string.Join(" ", docTitles.TakeWhile(t => !t.StartsWith("ANHANG", StringComparison.Ordinal)).Take(3).Select(NormalizeCase));

        var header = (string cls) => body.Descendants(X + "p").FirstOrDefault(p => HasClass(p, cls)) is { } p ? TextOf(p) : null;
        var publication = header("oj-hd-coll") is { } coll && header("oj-hd-uniq") is { } uniq && header("oj-hd-date") is { } date
            ? $"ABl. {coll.Replace("Reihe ", "")}, {uniq}, {date}"
            : header("title-doc-oj-reference") is { } reference && OjReferenceRegex().Match(reference) is { Success: true } r
                ? $"ABl. L, {number}, {r.Groups[1].Value}"
                : null;
        // Сводная редакция: дата («02024R1348 — DE — 27.02.2026 — 001.001») и изменения/исправления из шапки (►M1, ►C1)
        string? consolidationDate = null;
        var modifiers = new List<EurLexModifier>();
        if (consolidated)
        {
            consolidationDate = ConsolidationDateRegex().Match(body.Value) is { Success: true } cd ? cd.Groups[1].Value : null;
            foreach (var a in body.Descendants(X + "p").Where(p => HasClass(p, "arrow")).SelectMany(p => p.Elements(X + "a")))
            {
                var marker = Tidy(a.Value).TrimStart('►', '▼');
                var celex = (string?)a.Attribute("title");
                // Только изменения и исправления («M1», «C1», «A1»); «B» — сам акт
                if (celex is null || marker.Length < 2 || !char.IsAsciiLetterUpper(marker[0]) || !marker[1..].All(char.IsAsciiDigit)
                    || modifiers.Any(x => x.Marker == marker)) continue;
                modifiers.Add(new EurLexModifier(marker, celex));
            }
        }

        var structure = new List<GiiStructureNode>();
        var norms = new List<GiiNorm>();
        var codes = new Dictionary<XElement, string>();
        var counters = new Dictionary<string, int>();
        foreach (var div in body.Descendants(X + "div"))
        {
            var id = (string?)div.Attribute("id");
            if (id is null) continue;
            if (StructureIdRegex().IsMatch(id) && !HasClass(div, "eli-title"))
            {
                var parentCode = div.Ancestors(X + "div").Select(a => codes.GetValueOrDefault(a)).FirstOrDefault(c => c is not null) ?? "";
                var n = counters[parentCode] = counters.GetValueOrDefault(parentCode) + 1;
                var code = parentCode + n.ToString("000", CultureInfo.InvariantCulture);
                codes[div] = code;
                var designation = div.Elements(X + "p").FirstOrDefault(p => HasClass(p, "oj-ti-section-1") || HasClass(p, "title-division-1")) is { } d
                    ? NormalizeCase(TextOf(d)) : id;
                var heading = div.Elements(X + "div").FirstOrDefault(e => HasClass(e, "eli-title")) is { } t ? NormalizeCase(TextOf(t))
                    : div.Elements(X + "p").FirstOrDefault(p => HasClass(p, "title-division-2")) is { } t2 ? NormalizeCase(TextOf(t2)) : null;
                structure.Add(new GiiStructureNode(code, designation, heading, structure.Count + 1));
                continue;
            }
            if (!HasClass(div, "eli-subdivision") || ArticleIdRegex().Match(id) is not { Success: true } art) continue;

            var articleNumber = art.Groups[1].Value.Trim();
            var articleTitle = div.Elements(X + "div").FirstOrDefault(e => HasClass(e, "eli-title")) is { } at ? TextOf(at) : null;
            var structureCode = div.Ancestors(X + "div").Select(a => codes.GetValueOrDefault(a)).FirstOrDefault(c => c is not null);
            norms.Add(new GiiNorm(
                // Номер источника нормы уникален во всей базе: «art_36» есть в каждом акте ЕС → «VO-EU-2024-1348/art_36»
                SourceId: $"{sourcePrefix}/{id}",
                Kind: NormKind.Article,
                Designation: $"Art. {articleNumber}",
                Number: articleNumber,
                Title: articleTitle,
                Order: norms.Count + 1,
                StructureCode: structureCode,
                IsRepealed: false,
                Subsections: Subsections(div)));
        }

        // Приложения (D45c): только текст, после статей
        foreach (var div in body.Descendants(X + "div"))
        {
            if ((string?)div.Attribute("id") is not { } aid || AnnexIdRegex().Match(aid.Replace('\u00a0', ' ')) is not { Success: true }) continue;
            if (Annex(div, body, $"{sourcePrefix}/{aid.Replace('\u00a0', '_')}", norms.Count + 1) is { } annex) norms.Add(annex);
        }
        LinkAnnexReferences(norms);

        var law = new GiiLaw(
            Abbreviation: $"{actType.Abbreviation} (EU) {number}",
            OfficialAbbreviation: null,
            Title: title,
            ShortTitle: null,
            EnactedOn: EnactedOn(docTitles),
            PublicationReference: publication,
            StatusNote: consolidated
                ? EurLexDocument.ConsolidatedNote(consolidationDate, modifiers, [])
                : "Ursprüngliche Fassung aus dem Amtsblatt der EU (Quelle: EUR-Lex); spätere Änderungen sind nicht eingearbeitet.",
            StructureNodes: structure,
            Norms: norms);
        return new EurLexDocument(law, consolidated, consolidationDate, modifiers);
    }

    /// <summary>Приложение: «ANHANG II» → норма вида Annex «Anhang II», номер «anhang-ii», весь текст — один абзац без номера.</summary>
    private static GiiNorm? Annex(XElement div, XElement body, string sourceId, int order)
    {
        var heads = div.Descendants(X + "p").Where(p => HasClass(p, "title-annex-1") || HasClass(p, "oj-doc-ti")).ToList();
        if (heads.Count == 0 || !TextOf(heads[0]).StartsWith("ANHANG", StringComparison.OrdinalIgnoreCase)) return null;
        var designation = NormalizeCase(TextOf(heads[0]));
        var titleParts = div.Descendants(X + "p").Where(p => HasClass(p, "title-annex-2") || (HasClass(p, "oj-doc-ti") && p != heads[0]))
            .Select(TextOf).Where(t => t.Length > 0).ToList();
        var skip = heads.Concat(div.Descendants(X + "p").Where(p => HasClass(p, "title-annex-2") || HasClass(p, "oj-doc-ti"))).ToHashSet();
        var blocks = div.Elements().Where(e => !skip.Contains(e)).ToList();

        _annexNotes = [];
        try
        {
            var built = Build(null, blocks);
            var text = new StringBuilder(built.Text);
            var html = new StringBuilder(built.Html);
            for (var i = 0; i < _annexNotes.Count; i++)
            {
                // Сноска: <p class="footnote">(<a id="E0004">…</a>) Diese Bestimmung …</p> (журнал — <p class="oj-note"> с id="ntr…")
                var id = _annexNotes[i];
                var note = body.Descendants(X + "p").FirstOrDefault(p => (HasClass(p, "footnote") || HasClass(p, "oj-note"))
                    && p.Descendants(X + "a").Any(a => (string?)a.Attribute("id") == id));
                if (note is null) continue;
                var saved = _annexNotes;
                _annexNotes = null;
                var noteText = Inline(note);
                _annexNotes = saved;
                text.Append($"\n({i + 1}) {noteText.Text}");
                html.Append($"<p class=\"gp-note\">({i + 1}) {noteText.Html}</p>");
            }
            var plain = text.ToString();
            return new GiiNorm(sourceId, NormKind.Annex, designation, GiiXmlParser.Slugify(designation),
                titleParts.Count > 0 ? NormalizeCase(string.Join(" ", titleParts)) : null, order, null, false,
                [new GiiSubsection(null, plain, html.ToString(), ReferenceExtractor.Extract(plain))]);
        }
        finally { _annexNotes = null; }
    }

    /// <summary>
    /// Ссылки «Anhang II» из статей на приложения своего акта (D45c). Не связываются: ссылки на приложения других актов
    /// («Anhang III der Verordnung (EU) 2021/1060», «Anhang V Teil B … der Verordnung …») и ссылки в статьях, которые
    /// изменяют другие акты («Änderung der Verordnung …»: «In Anhang II Nummer 1 wird … angefügt»).
    /// </summary>
    private static void LinkAnnexReferences(List<GiiNorm> norms)
    {
        var annexes = norms.Where(n => n.Kind == NormKind.Annex).Select(n => n.Number).OfType<string>().ToHashSet(StringComparer.Ordinal);
        if (annexes.Count == 0) return;
        for (var i = 0; i < norms.Count; i++)
        {
            var norm = norms[i];
            if (norm.Kind != NormKind.Article || norm.Title?.StartsWith("Änderung", StringComparison.Ordinal) == true) continue;
            var subsections = norm.Subsections.Select(s =>
            {
                var added = new List<GiiReference>();
                foreach (Match m in AnnexReferenceRegex().Matches(s.Text))
                {
                    if (OtherActAfterRegex().IsMatch(s.Text[(m.Index + m.Length)..])) continue;
                    var number = GiiXmlParser.Slugify("Anhang " + m.Groups[1].Value);
                    if (number is null || !annexes.Contains(number) || added.Any(r => r.NormNumber == number)) continue;
                    added.Add(new GiiReference(m.Value, NormKind.Annex, number, null));
                }
                return added.Count == 0 ? s : s with { References = [.. s.References, .. added] };
            }).ToList();
            norms[i] = norm with { Subsections = subsections };
        }
    }

    /// <summary>Абзацы статьи: «(1)» → номер «1»; текст без номера (вступление, статья без абзацев) — абзац без номера.</summary>
    private static IReadOnlyList<GiiSubsection> Subsections(XElement article)
    {
        var result = new List<GiiSubsection>();
        var loose = new List<XElement>();
        // Открытый пронумерованный абзац: в сводной редакции его второй и следующие подабзацы — соседние <p class="norm">
        (string Number, List<XElement> Blocks, string? Label)? open = null;
        void Close()
        {
            if (open is { } o) result.Add(Build(o.Number, o.Blocks, o.Label));
            open = null;
        }
        foreach (var child in article.Elements())
        {
            var id = (string?)child.Attribute("id");
            if (HasClass(child, "eli-title") || HasClass(child, "oj-ti-art") || HasClass(child, "title-article-norm") || Skipped(child)) continue;
            if (child.Name == X + "div" && id is not null && ParagraphIdRegex().Match(id) is { Success: true } pm)
            {
                Close();
                if (loose.Count > 0) { result.Add(Build(null, loose)); loose = []; }
                var number = int.Parse(pm.Groups[1].Value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture)
                    + pm.Groups[2].Value.ToLowerInvariant();
                open = (number, child.Elements().ToList(), null);
            }
            // Сводная редакция: <div class="norm"><span class="no-parag">(1)</span><div class="norm inline-element">…</div>…</div>
            else if (child.Name == X + "div" && HasClass(child, "norm")
                && child.Elements(X + "span").FirstOrDefault(sp => HasClass(sp, "no-parag")) is { } np
                && ParagraphLabelRegex().Match(Tidy(np.Value)) is { Success: true } lm)
            {
                Close();
                if (loose.Count > 0) { result.Add(Build(null, loose)); loose = []; }
                open = (lm.Groups[1].Value.ToLowerInvariant(), [.. child.Elements().Where(e => e != np)], $"({lm.Groups[1].Value}) ");
            }
            else if (open is { } o) o.Blocks.Add(child);
            else loose.Add(child);
        }
        Close();
        if (loose.Count > 0) result.Add(Build(null, loose));
        return result;
    }

    private static GiiSubsection Build(string? number, IReadOnlyList<XElement> blocks, string? label = null)
    {
        var text = new StringBuilder();
        var html = new StringBuilder();
        foreach (var block in blocks) Block(block, text, html);
        if (label is not null)
        {
            // Номер абзаца «(1) » — в начало первого абзаца, как в Официальном журнале (его отделяет ParagraphNumber на сайте)
            text.Insert(0, label);
            var at = html.ToString().IndexOf("<p>", StringComparison.Ordinal);
            if (at >= 0) html.Insert(at + 3, Escape(label)); else html.Insert(0, $"<p>{Escape(label)}</p>");
        }
        var plain = string.Join('\n', text.ToString().Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0));
        return new GiiSubsection(number, plain, html.ToString(), ReferenceExtractor.Extract(plain));
    }

    /// <summary>Блок: абзац текста или перечень (таблица «метка | текст», вложенные перечни — внутри текста пункта).</summary>
    private static void Block(XElement e, StringBuilder text, StringBuilder html)
    {
        if (Skipped(e)) return;
        var leafDiv = e.Name == X + "div" && (HasClass(e, "inline-element") || HasClass(e, "list"))
            && !e.Elements(X + "div").Any() && !e.Elements(X + "p").Any();
        if (e.Name == X + "p" || leafDiv)
        {
            var inline = Inline(e);
            if (inline.Text.Length == 0) return;
            text.Append(inline.Text).Append('\n');
            html.Append("<p>").Append(inline.Html).Append("</p>");
        }
        else if (e.Name == X + "table" && _annexNotes is not null)
        {
            // Таблица в приложении (Entsprechungstabelle) — таблицей, как у немецких законов (gp-table)
            html.Append("<div class=\"gp-table\"><table><tbody>");
            foreach (var row in e.Descendants(X + "tr").Where(r => r.Ancestors(X + "table").First() == e))
            {
                var cells = row.Elements(X + "td").Select(c => Inline(c)).ToList();
                text.Append(string.Join(" | ", cells.Select(c => c.Text))).Append('\n');
                html.Append("<tr>").Append(string.Concat(cells.Select(c => $"<td>{c.Html}</td>"))).Append("</tr>");
            }
            html.Append("</tbody></table></div>");
        }
        else if (e.Name == X + "table")
        {
            html.Append("<dl class=\"gp-list\">");
            foreach (var row in e.Descendants(X + "tr").Where(r => r.Ancestors(X + "table").First() == e))
            {
                var cells = row.Elements(X + "td").ToList();
                if (cells.Count < 2) { foreach (var c in cells) foreach (var b in c.Elements()) Block(b, text, html); continue; }
                var label = Inline(cells[0]).Text;
                text.Append(label).Append(' ');
                html.Append("<dt>").Append(Escape(label)).Append("</dt><dd>");
                foreach (var b in cells[1].Elements()) Block(b, text, html);
                html.Append("</dd>");
            }
            html.Append("</dl>");
        }
        else if (e.Name == X + "div" && HasClass(e, "grid-container"))
        {
            // Сводная редакция: перечень «метка | текст» — <div class="grid-list-column-1"> и <div class="grid-list-column-2">
            var label = e.Elements(X + "div").FirstOrDefault(d => HasClass(d, "grid-list-column-1")) is { } l1 ? Inline(l1).Text : "";
            text.Append(label).Append(' ');
            html.Append("<dl class=\"gp-list\"><dt>").Append(Escape(label)).Append("</dt><dd>");
            if (e.Elements(X + "div").FirstOrDefault(d => HasClass(d, "grid-list-column-2")) is { } c2)
                foreach (var b in c2.Elements()) Block(b, text, html);
            html.Append("</dd></dl>");
        }
        else foreach (var child in e.Elements()) Block(child, text, html);
    }

    private static bool IsMarker(string value)
    {
        var v = value.Trim();
        return v == "◄" || (v.Length is > 1 and < 6 && (v[0] == '►' || v[0] == '▼'));
    }

    /// <summary>Служебные строки сводной редакции (▼M1, ►C1), сноски и разделители — не текст нормы.</summary>
    private static bool Skipped(XElement e) =>
        HasClass(e, "modref") || HasClass(e, "arrow") || HasClass(e, "footnote") || e.Name == X + "hr";

    /// <summary>Строчный текст: курсив и жирный — как в законах; маркеры сносок «(1)» убираются.</summary>
    private static (string Text, string Html) Inline(XElement e)
    {
        var text = new StringBuilder();
        var html = new StringBuilder();
        void Walk(XNode node)
        {
            switch (node)
            {
                case XText t:
                    text.Append(t.Value);
                    html.Append(Escape(t.Value));
                    break;
                // Сноски: «<a href="#ntr…">(1)</a>» в журнале, «(<a href="#E0001">1</a>)» в сводной редакции
                case XElement el when el.Name == X + "a" && ((string?)el.Attribute("href"))?.StartsWith('#') == true:
                    if (_annexNotes is not null)
                    {
                        // В приложении сноска сохраняется: «Kosovo (1)»; текст сноски — в конце приложения
                        var target = ((string)el.Attribute("href")!)[1..];
                        if (!_annexNotes.Contains(target)) _annexNotes.Add(target);
                        var n = (_annexNotes.IndexOf(target) + 1).ToString(CultureInfo.InvariantCulture);
                        var mark = el.Value.Contains('(') ? $"({n})" : n;
                        text.Append(mark);
                        html.Append(mark);
                    }
                    break;
                case XElement el when el.Name == X + "img":
                    text.Append("[Abbildung]");
                    html.Append("<span class=\"gp-figure\">[Abbildung]</span>");
                    break;
                // Метки сводной редакции внутри текста: «►C1 Unionsebene ◄» → «Unionsebene»
                case XElement el when IsMarker(el.Value):
                    break;
                case XElement el when el.Name == X + "span" && HasClass(el, "italics"):
                    html.Append("<em>"); foreach (var c in el.Nodes()) Walk(c); html.Append("</em>");
                    break;
                case XElement el when el.Name == X + "span" && HasClass(el, "subscript"):
                    html.Append("<sub>"); foreach (var c in el.Nodes()) Walk(c); html.Append("</sub>");
                    break;
                case XElement el when el.Name == X + "span" && HasClass(el, "superscript"):
                    html.Append("<sup>"); foreach (var c in el.Nodes()) Walk(c); html.Append("</sup>");
                    break;
                case XElement el when el.Name == X + "span" && HasClass(el, "boldface"):
                    html.Append("<strong>"); foreach (var c in el.Nodes()) Walk(c); html.Append("</strong>");
                    break;
                case XElement el when el.Name == X + "span" && HasClass(el, "oj-italic"):
                    html.Append("<em>"); foreach (var c in el.Nodes()) Walk(c); html.Append("</em>");
                    break;
                case XElement el when el.Name == X + "span" && HasClass(el, "oj-bold"):
                    html.Append("<strong>"); foreach (var c in el.Nodes()) Walk(c); html.Append("</strong>");
                    break;
                case XElement el when el.Name == X + "span" && HasClass(el, "oj-super"):
                    html.Append("<sup>"); foreach (var c in el.Nodes()) Walk(c); html.Append("</sup>");
                    break;
                case XElement el:
                    foreach (var c in el.Nodes()) Walk(c);
                    break;
            }
        }
        foreach (var n in e.Nodes()) Walk(n);
        return (Tidy(text.ToString()), TidyHtml(html.ToString()));
    }

    private static string TextOf(XElement e) => Inline(e).Text;

    /// <summary>Экранирование только служебных знаков HTML: буквы (ü, „“) остаются как есть, неразрывный пробел — обычный.</summary>
    private static string Escape(string s) =>
        s.Replace('\u00a0', ' ').Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    private static string Tidy(string s) =>
        SpaceBeforePunctuationRegex().Replace(EmptyNoteRegex().Replace(SpacesRegex().Replace(s.Replace('\u00a0', ' '), " "), ""), "$1").Trim();

    private static string TidyHtml(string s) =>
        SpaceBeforePunctuationRegex().Replace(EmptyNoteRegex().Replace(SpacesRegex().Replace(s.Replace('\u00a0', ' '), " "), ""), "$1").Trim();

    private static bool HasClass(XElement e, string cls) =>
        ((string?)e.Attribute("class"))?.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(cls) == true;

    /// <summary>Вид акта для сокращения: Verordnung → «VO», Richtlinie → «RL», Durchführungsverordnung → «DVO».</summary>
    private static (string Abbreviation, string Name) ActTypeName(string firstTitleLine)
    {
        var upper = firstTitleLine.ToUpperInvariant();
        if (upper.StartsWith("DURCHFÜHRUNGSVERORDNUNG", StringComparison.Ordinal)) return ("DVO", "Durchführungsverordnung");
        if (upper.StartsWith("DELEGIERTE VERORDNUNG", StringComparison.Ordinal)) return ("Delegierte VO", "Delegierte Verordnung");
        if (upper.StartsWith("VERORDNUNG", StringComparison.Ordinal)) return ("VO", "Verordnung");
        if (upper.StartsWith("RICHTLINIE", StringComparison.Ordinal)) return ("RL", "Richtlinie");
        return ("EU-Rechtsakt", "Rechtsakt");
    }

    /// <summary>Заголовки ЕС набраны прописными: «VERORDNUNG (EU) 2024/1348 DES EUROPÄISCHEN PARLAMENTS UND DES RATES».</summary>
    public static string NormalizeCase(string s)
    {
        if (s.Any(char.IsLower)) return s;
        var words = s.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var lowerWords = new HashSet<string>(StringComparer.Ordinal) { "DES", "DER", "UND", "DIE", "DEN", "DEM", "ZUR", "ZUM", "VON", "VOM", "FÜR", "IN", "IM", "MIT", "ÜBER", "BEI", "AUF", "ZU", "AUS" };
        return string.Join(' ', words.Select((w, i) =>
            i > 0 && lowerWords.Contains(w) ? w.ToLowerInvariant()
            : RomanRegex().IsMatch(w) || w.Any(char.IsDigit) || w.StartsWith('(') ? w
            : char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant()));
    }

    private static DateOnly? EnactedOn(IEnumerable<string> titles)
    {
        foreach (var t in titles)
            if (DateRegex().Match(t) is { Success: true } m
                && DateOnly.TryParseExact($"{m.Groups[1].Value}. {m.Groups[2].Value} {m.Groups[3].Value}", "d. MMMM yyyy",
                    CultureInfo.GetCultureInfo("de-DE"), DateTimeStyles.None, out var date))
                return date;
        return null;
    }

    [GeneratedRegex(@"\d{4}/\d+")]
    private static partial Regex ActNumberRegex();

    [GeneratedRegex(@"^anx_\s*([IVXLC]+|\d+)$")]
    private static partial Regex AnnexIdRegex();

    [GeneratedRegex(@"\bAnhang(?:es)?\s+([IVX]+|\d+)\b")]
    private static partial Regex AnnexReferenceRegex();

    /// <summary>После «Anhang II» сразу (через «Nummer …», «Teil …») назван другой акт: «der Verordnung (EU) 2021/1060».</summary>
    [GeneratedRegex(@"^(?:\s+(?:Nummer|Nummern|Teil|Tabelle|Abschnitt|Buchstabe|Buchstaben|Punkt|Spalte)\s+[\w.]+(?:\s*(?:,|und|bis)\s*[\w.]+)*)*\s+(?:der|des|zur)\s+(?!vorliegenden)(?:Delegierten\s+)?(?:Verordnung|Richtlinie|Beschlusses|Beschluss|Durchführungsverordnung)\b")]
    private static partial Regex OtherActAfterRegex();

    [GeneratedRegex(@"vom ([\d.]+), S\.")]
    private static partial Regex OjReferenceRegex();

    [GeneratedRegex(@"0\d{4}[RL]\d{4} — [A-Z]{2} — (\d{2}\.\d{2}\.\d{4})")]
    private static partial Regex ConsolidationDateRegex();

    [GeneratedRegex(@"^\((\d+[a-zA-Z]?)\)$")]
    private static partial Regex ParagraphLabelRegex();

    /// <summary>Пустые скобки после убранной сноски: «2002/584/JI ( ) ausgestellt» → «2002/584/JI ausgestellt».</summary>
    [GeneratedRegex(@" ?\(\s*\)")]
    private static partial Regex EmptyNoteRegex();

    /// <summary>Пробел перед запятой или точкой, оставшийся от сноски: «Rates ,» → «Rates,».</summary>
    [GeneratedRegex(@" ([,.;:])(?=\s|$)")]
    private static partial Regex SpaceBeforePunctuationRegex();

    [GeneratedRegex(@"^(?:(?:prt|cpt|sct|tis)_[^.]+)(?:\.(?:prt|cpt|sct|tis)_[^.]+)*$")]
    private static partial Regex StructureIdRegex();

    [GeneratedRegex(@"^art_([^.]+)$")]
    private static partial Regex ArticleIdRegex();

    [GeneratedRegex(@"^\d{3}\.(\d{3})([A-Za-z]?)$")]
    private static partial Regex ParagraphIdRegex();

    [GeneratedRegex(@"vom (\d{1,2})\. (\p{L}+) (\d{4})")]
    private static partial Regex DateRegex();

    [GeneratedRegex(@"^[IVXLC]+$")]
    private static partial Regex RomanRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpacesRegex();
}
