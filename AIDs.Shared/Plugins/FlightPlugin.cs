using Microsoft.SemanticKernel;
using System.ComponentModel;

namespace AIDs.Shared.Plugins;

public sealed class FlightPlugin
{
    [KernelFunction, Description("Search flights between two cities")]
    public string SearchFlights(
        [Description("Origin city, e.g. Shanghai")]
        string from,
        [Description("Destination city, e.g. Tokyo")]
        string to,
        [Description("Departure date in YYYY-MM-DD")]
        string date)
    {
        // Demo implementation. Replace with a real flight/OTA API call.
        return $"Sample flights {from}->{to} on {date}:\n- DS101 09:10-13:05 ?1899\n- DS203 14:30-18:20 ?2099";
    }
}
