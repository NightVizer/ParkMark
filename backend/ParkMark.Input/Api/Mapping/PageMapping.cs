using ParkMark.Coordination;
using ParkMark.Input.Api.Contracts;

namespace ParkMark.Input.Api.Mapping;

/// <summary>Страница координации → страница контракта через перевод одного элемента.</summary>
internal static class PageMapping
{
    /// <summary>Переводит элементы страницы и сохраняет курсор следующей страницы.</summary>
    public static Page<TDto> ToResponse<TView, TDto>(PageView<TView> page, Func<TView, TDto> map) => new()
    {
        Items = page.Items.Select(map).ToArray(),
        NextCursor = page.NextCursor
    };
}
