using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Http.FluentValidation;

namespace HelpDesk.Api.Common;

// Ошибки валидации в том же виде, что и остальные ошибки API (Result<T>): { code, isSuccess, message, errors: [...] }.
// Поля RFC 7807 (status, title) сохранены, так что ответ остаётся и корректным ProblemDetails
public class ResultProblemDetailSource<T> : IProblemDetailSource<T>
{
    public const string Message = "Ошибка проверки данных";

    public ProblemDetails Create(T message, IReadOnlyList<ValidationFailure> failures) => new()
    {
        Status = StatusCodes.Status400BadRequest,
        Title = Message,
        Extensions =
        {
            ["code"] = StatusCodes.Status400BadRequest,
            ["isSuccess"] = false,
            ["message"] = Message,
            ["errors"] = failures.Select(f => f.ErrorMessage).Distinct().ToList()
        }
    };
}
