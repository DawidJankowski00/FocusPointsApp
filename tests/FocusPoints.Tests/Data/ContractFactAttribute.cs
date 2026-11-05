using Xunit.Abstractions;
using Xunit.Sdk;

namespace FocusPoints.Tests.Data;

/// <summary>Test kontraktu repozytorium; klasy Cosmos są pomijane bez FOCUSPOINTS_COSMOS_TESTS=1.</summary>
[XunitTestCaseDiscoverer("FocusPoints.Tests.Data.ContractFactDiscoverer", "FocusPoints.Tests")]
[AttributeUsage(AttributeTargets.Method)]
public sealed class ContractFactAttribute : FactAttribute;

public sealed class ContractFactDiscoverer(IMessageSink diagnosticMessageSink) : IXunitTestCaseDiscoverer
{
    private readonly FactDiscoverer _inner = new(diagnosticMessageSink);

    public IEnumerable<IXunitTestCase> Discover(ITestFrameworkDiscoveryOptions discoveryOptions, ITestMethod testMethod, IAttributeInfo factAttribute)
    {
        var isCosmos = testMethod.TestClass.Class.Name.Contains("Cosmos", StringComparison.Ordinal);
        if (isCosmos && Environment.GetEnvironmentVariable("FOCUSPOINTS_COSMOS_TESTS") != "1")
        {
            return
            [
                new XunitSkippedDataRowTestCase(
                    diagnosticMessageSink,
                    discoveryOptions.MethodDisplayOrDefault(),
                    discoveryOptions.MethodDisplayOptionsOrDefault(),
                    testMethod,
                    "Ustaw FOCUSPOINTS_COSMOS_TESTS=1 i uruchom emulator Cosmos DB."),
            ];
        }

        return _inner.Discover(discoveryOptions, testMethod, factAttribute);
    }
}
