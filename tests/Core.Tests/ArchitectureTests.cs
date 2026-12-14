using Core.Domain;

namespace Core.Tests;

// Падає, якщо Core почне посилатися на EF Core, ASP.NET або інші проєкти рішення
public class ArchitectureTests
{
    [Fact]
    public void Core_DoesNotReference_Infrastructure_Technologies()
    {
        string[] forbiddenPrefixes = ["Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Scalar"];
        string[] forbiddenProjects = ["Infrastructure", "Api", "Web", "Cli", "Contracts"];

        string[] references = typeof(Order).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? "")
            .ToArray();

        Assert.DoesNotContain(references, r => forbiddenPrefixes.Any(p => r.StartsWith(p, StringComparison.Ordinal)));
        Assert.DoesNotContain(references, r => forbiddenProjects.Contains(r));
    }
}
