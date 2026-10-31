namespace GesetzPortal.Core.Laws;

/// <summary>
/// Элемент оглавления закона: Buch, Teil, Abschnitt, Titel, Untertitel …
/// Образует дерево через <see cref="Parent"/>.
/// </summary>
public sealed class StructureNode
{
    public int Id { get; set; }

    public int LawId { get; set; }
    public Law Law { get; set; } = null!;

    public int? ParentId { get; set; }
    public StructureNode? Parent { get; set; }
    public List<StructureNode> Children { get; } = [];

    /// <summary>Код уровня из XML (gliederungskennzahl): "020", "020080".</summary>
    public required string Code { get; set; }

    /// <summary>Обозначение: "Buch 2", "Abschnitt 8".</summary>
    public required string Designation { get; set; }

    /// <summary>Название: "Recht der Schuldverhältnisse".</summary>
    public string? Title { get; set; }

    /// <summary>Порядок внутри закона.</summary>
    public int Order { get; set; }

    public List<Norm> Norms { get; } = [];
}
