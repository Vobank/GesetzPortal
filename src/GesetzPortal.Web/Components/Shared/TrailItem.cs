namespace GesetzPortal.Web.Components.Shared;

/// <summary>Элемент цепочки «где я» (<see cref="Trail"/>): текст, ссылка (null — без ссылки), язык текста, подсказка.</summary>
public sealed record TrailItem(string Text, string? Href = null, string? Lang = null, string? Title = null);
