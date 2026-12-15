using System.Reflection;
using NetArchTest.Rules;
using NUnit.Framework;
using UnderEkat.Api.Application;
using UnderEkat.Api.Domain.Entities;
using UnderEkat.Api.Infrastructure;

namespace UnderEkat.Api.Tests;

/// <summary>
/// Проверяет, что ddd-слои (отдельные проекты .csproj) зависят друг от друга только в разрешенном направлении
/// Класс из слоя X не должен зависеть от слоя Y
/// </summary>
public class ArchitectureTests
{
    private const string Root = "UnderEkat.Api";

    private static readonly Assembly[] AllAssemblies =
    [
        typeof(Place).Assembly,
        typeof(PlaceService).Assembly,
        typeof(UnderEkatDbContext).Assembly,
        typeof(Program).Assembly,
    ];

    [TestCase("Domain", "Application")]
    [TestCase("Domain", "Infrastructure")]
    [TestCase("Domain", "Controllers")]
    [TestCase("Domain", "Contracts")]
    [TestCase("Domain", "Configuration")]
    [TestCase("Application", "Infrastructure")]
    [TestCase("Application", "Controllers")]
    [TestCase("Application", "Configuration")]
    [TestCase("Infrastructure", "Controllers")]
    [TestCase("Infrastructure", "Contracts")]
    [TestCase("Infrastructure", "Configuration")]
    [TestCase("Contracts", "Application")]
    [TestCase("Contracts", "Infrastructure")]
    [TestCase("Contracts", "Controllers")]
    [TestCase("Contracts", "Configuration")]
    [TestCase("Controllers", "Infrastructure")]
    public void Layer_ForbiddenDependency(string layer, string forbidden)
    {
        var result = Types.InAssemblies(AllAssemblies)
            .That().ResideInNamespaceStartingWith($"{Root}.{layer}")
            .ShouldNot().HaveDependencyOn($"{Root}.{forbidden}")
            .GetResult();

        var failing = string.Join(", ", result.FailingTypeNames ?? []);
        Assert.That(result.IsSuccessful, Is.True, $"{layer} depends on {forbidden}: {failing}");
    }
}
