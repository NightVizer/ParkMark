namespace ParkMark.Input.Api.Results;

/// <summary>Пишет ответ об ошибке из промежуточных обработчиков, у которых нет результата действия MVC.</summary>
internal static class ApiProblemWriter
{
    /// <summary>Ставит статус из каталога и пишет <see cref="Contracts.ApiProblem"/> по коду.</summary>
    public static async Task WriteAsync(
        HttpContext http,
        string code,
        IReadOnlyDictionary<string, string[]>? errors = null,
        CancellationToken ct = default)
    {
        var problem = http.RequestServices.GetRequiredService<IApiProblemFactory>().Create(code, errors);
        http.Response.StatusCode = problem.Status;
        await http.Response.WriteAsJsonAsync(problem, options: null, IApiProblemFactory.MediaType, ct);
    }
}
