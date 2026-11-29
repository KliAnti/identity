using Xunit;

namespace Identity.Tests.Tests;

/// <summary>Объединяет Identity HTTP integration-тесты в общую fixture.</summary>
[CollectionDefinition(Name)]
public sealed class IdentityApiCollection : ICollectionFixture<IdentityApiFixture>
{
    public const string Name = "Identity API";
}