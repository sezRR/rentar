using FluentValidation.Results;
using System.Collections.Generic;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Rentar.Shared.Presentation.Errors;

public class ErrorDetails
{
    /// <summary>
    /// v1 error bodies keep the PascalCase names v1 clients read (no naming policy) and write characters such as
    /// <c>'</c> as they are, as they always have. They are only ever sent as application/json, never embedded in HTML.
    /// </summary>
    private static readonly JsonSerializerOptions V1Options = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public string Message { get; set; }
    public int StatusCode { get; set; }

    public override string ToString()
    {
        // The runtime type, so a ValidationErrorDetails writes its errors too.
        return JsonSerializer.Serialize(this, GetType(), V1Options);
    }
}

public class ValidationErrorDetails : ErrorDetails
{
    public IEnumerable<ValidationFailure> Errors { get; set; }
}
