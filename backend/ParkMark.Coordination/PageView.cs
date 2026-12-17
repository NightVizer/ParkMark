namespace ParkMark.Coordination;

/// <summary>Страница списка и курсор следующей страницы.</summary>
/// <param name="Items">Элементы страницы.</param>
/// <param name="NextCursor">Курсор следующей страницы или <see langword="null"/>, если страница последняя.</param>
public sealed record PageView<T>(IReadOnlyList<T> Items, string? NextCursor);
