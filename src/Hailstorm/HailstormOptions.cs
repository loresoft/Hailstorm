namespace Hailstorm;

/// <summary>
/// Settings for a test run, bound from the <c>Hailstorm</c> configuration section.
/// </summary>
public class HailstormOptions
{
    /// <summary>
    /// The name of the configuration section.
    /// </summary>
    public const string SectionName = "Hailstorm";

    /// <summary>
    /// The name of the environment under test, shown in the report.
    /// </summary>
    public string? Environment { get; set; }

    /// <summary>
    /// The address of the API under test.
    /// </summary>
    public Uri? Host { get; set; }

    /// <summary>
    /// The addresses of the individual servers behind <see cref="Host"/>, by name.
    /// </summary>
    public Dictionary<string, Uri> Nodes { get; set; } = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    /// The name of the node to test instead of <see cref="Host"/>.
    /// </summary>
    public string? Node { get; set; }

    /// <summary>
    /// The directory the markdown report is written to. The default is <c>TestResults</c>.
    /// </summary>
    public string ReportPath { get; set; } = "TestResults";

    /// <summary>
    /// Parameters passed to every scenario.
    /// </summary>
    public Dictionary<string, string?> Parameters { get; set; } = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    /// Scenario settings, by scenario name. Keyed by name, not a list, so that another configuration source can override one value.
    /// </summary>
    public Dictionary<string, ScenarioOptions> Scenarios { get; set; } = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    /// Gets the address to send requests to: the selected <see cref="Node"/>, otherwise <see cref="Host"/>.
    /// </summary>
    /// <remarks>
    /// The path ends with a slash, because <see cref="HttpClient.BaseAddress"/> would otherwise drop its last segment.
    /// </remarks>
    /// <returns>The address, or <see langword="null"/> when neither is configured.</returns>
    /// <exception cref="InvalidOperationException">The selected node is not in <see cref="Nodes"/>, or the address is not an absolute http or https URL.</exception>
    public Uri? GetAddress()
    {
        if (string.IsNullOrWhiteSpace(Node))
            return Host is null ? null : Normalize(Host, "The host");

        if (Nodes.TryGetValue(Node, out var address))
            return Normalize(address, $"Node '{Node}'");

        throw new InvalidOperationException($"Node '{Node}' is not configured. Available nodes: {string.Join(", ", Nodes.Keys)}");
    }

    /// <summary>
    /// Indicates whether requests can be sent to an address. The scheme of <c>localhost:5080</c> is <c>localhost</c>, for example.
    /// </summary>
    /// <param name="address">The address to check.</param>
    /// <returns><see langword="true"/> when it is an absolute http or https URL.</returns>
    internal static bool IsHttpAddress(Uri address)
        => address.IsAbsoluteUri && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps);

    private static Uri Normalize(Uri address, string source)
    {
        // the address is left out of the message because it can contain a password
        if (!IsHttpAddress(address))
            throw new InvalidOperationException($"{source} must be an absolute URL that starts with http:// or https://.");

        return address.AbsolutePath.EndsWith('/')
            ? address
            : new UriBuilder(address) { Path = address.AbsolutePath + "/" }.Uri;
    }
}
