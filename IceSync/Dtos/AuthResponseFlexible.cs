using System.Text.Json.Serialization;

namespace IceSync.Dtos
{
    public sealed class AuthResponseFlexible
    {
        [JsonPropertyName("token")]
        public string? Token { get; set; }
    }
}
