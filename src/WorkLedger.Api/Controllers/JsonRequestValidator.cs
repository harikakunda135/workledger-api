using System.Text.Json;

namespace WorkLedger.Api.Controllers;

internal static class JsonRequestValidator
{
    public static bool IsValid(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
