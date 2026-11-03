using GesetzPortal.Infrastructure.Search;

namespace GesetzPortal.Tests.Search;

/// <summary>Исправление опечаток без модели (S14c): словарь переводов и основы словаря синонимов.</summary>
public class TypoCorrectorTests
{
    private static readonly TypoCorrector Corrector = new(
        TypoCorrector.CountWords(["Ординарное расторжение договора найма", "Безбилетный проезд", "Путь на работу и заработная плата",
            "Возврат залога", "Контролёры транспорта", "Обжалование решения ведомства"]),
        ["высел", "контролер", "увол", "залог"]);

    [Theory]
    [InlineData("хозяин хочет меня веселить", "хозяин хочет меня выселить")]   // настоящее слово, рядом юридическая основа
    [InlineData("езжу на роботу", "езжу на работу")]                          // одна буква — слово словаря
    [InlineData("тут зашли канролери", "тут зашли контролери")]               // основа от 8 букв — две правки
    [InlineData("сламалса кран", "сламался кран")]                            // окончание «-лса»
    public void Typos_are_corrected(string query, string expected) => Assert.Equal(expected, Corrector.Correct(query));

    [Theory]
    [InlineData("Сколько дней отпуска положено?")]   // незнакомые, но без близкого слова в словаре — не трогаем
    [InlineData("Kündigung Mietvertrag")]            // не кириллица
    [InlineData("умолять")]                          // короткая основа «увол» — только точное совпадение
    public void Correct_or_unknown_words_stay(string query) => Assert.Null(Corrector.Correct(query));

    [Theory]
    [InlineData("работа", "работу", 1)]
    [InlineData("канролер", "контролер", 2)]
    [InlineData("ab", "ba", 1)]   // перестановка соседних
    public void Distance_counts_edits(string a, string b, int expected) => Assert.Equal(expected, TypoCorrector.Distance(a, b));
}
