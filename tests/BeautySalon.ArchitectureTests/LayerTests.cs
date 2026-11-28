using System.Reflection;
using BeautySalon.Domain.Common;
using NetArchTest.Rules;

namespace BeautySalon.ArchitectureTests;

/// <summary>Keeps the dependency rule honest: Api → Infrastructure → Domain, never backwards.</summary>
public class LayerTests
{
    private static readonly Assembly Domain = typeof(Entity).Assembly;
    private static readonly Assembly Infrastructure = typeof(BeautySalon.Infrastructure.DependencyInjection).Assembly;

    [Fact]
    public void Domain_has_no_framework_or_outer_layer_dependencies()
    {
        var result = Types.InAssembly(Domain)
            .ShouldNot()
            .HaveDependencyOnAny(
                "Microsoft.EntityFrameworkCore",
                "Microsoft.AspNetCore",
                "Npgsql",
                "BeautySalon.Infrastructure",
                "BeautySalon.Api")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Fact]
    public void Infrastructure_does_not_depend_on_api()
    {
        var result = Types.InAssembly(Infrastructure)
            .ShouldNot()
            .HaveDependencyOnAny("BeautySalon.Api")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Fact]
    public void Domain_entities_are_sealed()
    {
        var result = Types.InAssembly(Domain)
            .That().Inherit<Entity>()
            .Should().BeSealed()
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    private static string Describe(NetArchTest.Rules.TestResult result) =>
        "Violations: " + string.Join(", ", result.FailingTypes?.Select(t => t.FullName) ?? []);
}
