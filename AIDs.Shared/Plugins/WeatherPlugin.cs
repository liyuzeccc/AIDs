using Microsoft.SemanticKernel;
using System.ComponentModel;

namespace AIDs.Shared.Plugins;

public sealed class WeatherPlugin
{
    [KernelFunction, Description("Get current weather for a city")]
    public string GetWeather(
        [Description("City name, e.g. Beijing")]
        string city)
    {
        // Demo implementation. Replace with a real weather API call.
        // Keep output short and tool-friendly.
        return $"Weather in {city}: Sunny, 26°„C";
    }
}
