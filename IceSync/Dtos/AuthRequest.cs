using System.Text.Json.Serialization;

namespace IceSync.Dtos;

public record AuthRequest(
    [property: JsonPropertyName("apiCompanyId")] string ApiCompanyId,
    [property: JsonPropertyName("apiUserId")] string ApiUserId,
    [property: JsonPropertyName("apiUserSecret")] string ApiUserSecret);
