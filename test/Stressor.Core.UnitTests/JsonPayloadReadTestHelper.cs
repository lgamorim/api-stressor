namespace Stressor.Core.UnitTests;

using Stressor.Core;

internal static class JsonPayloadReadTestHelper
{
    public static JsonPayloadReadResult Result(params string[] payloads) => new(payloads, []);

    public static JsonPayloadReadResult Result(IReadOnlyList<string> payloads, IReadOnlyList<string> environmentVariableNames) =>
        new(payloads, environmentVariableNames);
}
