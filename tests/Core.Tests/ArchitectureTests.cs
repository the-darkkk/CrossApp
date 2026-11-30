using Core.Domain;

namespace Core.Tests;

public sealed class ArchitectureTests
{
    [Fact]
    public void Core_Should_Not_Reference_Infrastructure_Or_Web_Assemblies()
    {
        var referencedAssemblies = typeof(Book).Assembly
            .GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(name => name is not null)
            .ToList();

        string[] forbiddenPrefixes =
        [
            "Microsoft.EntityFrameworkCore",
            "Microsoft.AspNetCore",
            "Microsoft.Data.Sqlite",
            "Scalar.AspNetCore",
            "Infrastructure",
            "Api",
            "Web",
            "Cli"
        ];

        foreach (var prefix in forbiddenPrefixes)
        {
            Assert.DoesNotContain(
                referencedAssemblies,
                name => name!.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        }
    }
}
