using Rentar.Modules.Findeks.Domain;

namespace Rentar.Modules.Findeks.Presentation.Endpoints.V2;

/// <summary>A customer's scores as v2 returns them.</summary>
public sealed record CustomerScoreResponse(int CustomerId, int FindeksRating)
{
    internal static CustomerScoreResponse From(CustomerScore score)
    {
        return new CustomerScoreResponse(score.CustomerId, score.FindeksRating);
    }
}
